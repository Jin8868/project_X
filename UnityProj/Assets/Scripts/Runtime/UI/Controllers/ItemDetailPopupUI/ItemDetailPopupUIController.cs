using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 通用物品/装备详情弹窗控制器：支持装备背包交互模式（穿戴/卸下 + 跳转提升装备）、抽奖只读装备预览与通用道具详情。
    /// </summary>
    public sealed class ItemDetailPopupUIController :
        UIController<ItemDetailPopupUIView, ItemDetailPopupUIData>
    {
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 普通道具默认底框地址。
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿色品质底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝色品质底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫色品质底框地址。
        private const string PURPLEGLOWLOCATION = "Atlas/UI/Common/PurpleGlowFrame"; // 紫装外围流光贴图地址。
        private const string ICONSTARLOCATION = "Atlas/UI/Common/IconStar"; // 已激活金色星图标地址。
        private const string ICONSTAREMPTYLOCATION = "Atlas/UI/Common/IconStarEmpty"; // 未激活灰色星图标地址。
        private const int MAXDETAILSTARS = 3; // 详情页图标顶部最大星槽数量。
        private const string GREENQUALITYHEX = "#84F56B"; // 绿装富文本配色。
        private const string BLUEQUALITYHEX = "#4DC8FF"; // 蓝装富文本配色。
        private const string PURPLEQUALITYHEX = "#EB9EFF"; // 紫装富文本配色。
        private const string EQUIPPEDSTATUSHEX = "#FFE066"; // 已穿戴状态富文本亮金配色。
        private const string UNEQUIPPEDSTATUSHEX = "#ABA69E"; // 未穿戴状态富文本柔和灰配色。
        private const string WEAPONTRAITLABELHEX = "#5CE8FF"; // 武器自带特性标签亮青配色。
        private const string MULTISHOTVALUEHEX = "#FFD84D"; // 多弹道射速高亮亮金配色。

        private static readonly Color m_greenQualityColor = new Color(0.52f, 0.96f, 0.42f, 1f); // 绿装标题配色。
        private static readonly Color m_blueQualityColor = new Color(0.30f, 0.78f, 1f, 1f); // 蓝装标题配色。
        private static readonly Color m_purpleQualityColor = new Color(0.92f, 0.62f, 1f, 1f); // 紫装标题配色。
        private static readonly Color m_itemTitleColor = new Color(1f, 0.976f, 0.91f, 1f); // 通用道具标题与常规属性配色。
        private static readonly Color m_awakeningDescColor = new Color(0.96f, 0.78f, 1f, 1f); // 紫武觉醒已解锁说明配色。
        private static readonly Color m_lockedTraitColor = new Color(0.71f, 0.682f, 0.647f, 1f); // 未解锁词条浅暖灰置灰配色。
        private static readonly Color m_itemDescColor = new Color(1f, 0.96f, 0.88f, 1f); // 通用道具说明配色。

        private EItemDetailMode m_mode; // 当前详情展示模式。
        private int m_targetID; // 当前目标装备 Uid、装备配置 ID 或道具配置 ID。
        private int m_loadedIconKey; // 已发起加载的图标组合键，防止重复异步拉图。
        private int m_loadVersion; // 图标异步加载版本号。
        private bool m_isSubscribed; // 是否已订阅装备变更事件。
        private bool m_isOpeningUpgrade; // 是否正在切换打开提升装备界面，防止连点。
        private CancellationTokenSource m_loadCts; // 本次打开周期内的异步取消源。
        private Sprite m_slotGraySprite; // 缓存的灰框精灵。
        private Sprite m_slotGreenSprite; // 缓存的绿框精灵。
        private Sprite m_slotBlueSprite; // 缓存的蓝框精灵。
        private Sprite m_slotPurpleSprite; // 缓存的紫框精灵。
        private Sprite m_purpleGlowSprite; // 缓存的紫装流光精灵。
        private Sprite m_starActiveSprite; // 缓存的已激活金色星精灵。
        private Sprite m_starEmptySprite; // 缓存的未激活灰色星精灵。
        private GameObject m_detailStarRow; // 装备图标顶部星级图片行容器。
        private UnityEngine.UI.Image[] m_detailStarImages; // 装备图标顶部复用的 3 颗星图标。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            View.BtnEquipToggle?.onClick.AddListener(HandleEquipToggleClicked);
            View.BtnOpenUpgrade?.onClick.AddListener(HandleOpenUpgradeClicked);
            CachePrefabDetailStarRow();
        }

        // 每次打开前预加载品质底框与紫装流光精灵。
        protected override async UniTask OnPrepareAsync(
            ItemDetailPopupUIData data,
            CancellationToken cancellationToken)
        {
            await EnsureFrameSpritesLoadedAsync(cancellationToken);
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(ItemDetailPopupUIData data)
        {
            ApplyData(data, true);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(ItemDetailPopupUIData data)
        {
            ApplyData(data, false);
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 打开动画执行完成后调用。
        protected override void OnEndOpenAnimation()
        {
        }

        // 界面完成打开并可以交互后调用。
        protected override void OnOpen()
        {
        }

        // 界面被更高层界面暂停时调用。
        protected override void OnPause()
        {
        }

        // 界面从暂停状态恢复时调用。
        protected override void OnResume()
        {
            RefreshView(false);
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelIconLoading();
            UnsubscribeModels();
            m_isOpeningUpgrade = false;
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 关闭动画执行完成后调用。
        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时调用。
        protected override void OnDispose()
        {
            CancelIconLoading();
            UnsubscribeModels();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnEquipToggle?.onClick.RemoveListener(HandleEquipToggleClicked);
            View.BtnOpenUpgrade?.onClick.RemoveListener(HandleOpenUpgradeClicked);
        }

        private void ApplyData(ItemDetailPopupUIData data, bool forceReload)
        {
            EItemDetailMode nextMode = data != null ? data.Mode : EItemDetailMode.Item;
            int nextTargetID = data != null ? data.TargetID : 0;
            bool changed = forceReload || nextMode != m_mode || nextTargetID != m_targetID;

            m_mode = nextMode;
            m_targetID = nextTargetID;
            m_isOpeningUpgrade = false;
            if (changed)
            {
                m_loadedIconKey = 0;
            }

            if (m_mode == EItemDetailMode.OwnedEquipment)
            {
                SubscribeModels();
            }
            else
            {
                UnsubscribeModels();
            }

            RefreshView(changed);
        }

        private async UniTask EnsureFrameSpritesLoadedAsync(CancellationToken cancellationToken)
        {
            if (m_slotGraySprite == null)
            {
                m_slotGraySprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTGRAYLOCATION, cancellationToken);
            }

            if (m_slotGreenSprite == null)
            {
                m_slotGreenSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTGREENLOCATION, cancellationToken);
            }

            if (m_slotBlueSprite == null)
            {
                m_slotBlueSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTBLUELOCATION, cancellationToken);
            }

            if (m_slotPurpleSprite == null)
            {
                m_slotPurpleSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTPURPLELOCATION, cancellationToken);
            }

            if (m_purpleGlowSprite == null)
            {
                m_purpleGlowSprite = await CurrencyIconCache.TryLoadSpriteAsync(PURPLEGLOWLOCATION, cancellationToken);
            }

            if (m_starActiveSprite == null)
            {
                m_starActiveSprite = await CurrencyIconCache.TryLoadSpriteAsync(ICONSTARLOCATION, cancellationToken);
            }

            if (m_starEmptySprite == null)
            {
                m_starEmptySprite = await CurrencyIconCache.TryLoadSpriteAsync(
                    ICONSTAREMPTYLOCATION,
                    cancellationToken);
            }
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<EquipmentModel>().EquipmentChanged += HandleEquipmentChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<EquipmentModel>().EquipmentChanged -= HandleEquipmentChanged;
            m_isSubscribed = false;
        }

        private void RefreshView(bool forceReloadIcon)
        {
            if (View == null || ModelManager.Instance == null)
            {
                return;
            }

            if (m_mode == EItemDetailMode.Item)
            {
                RefreshItemDetail(forceReloadIcon);
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            EquipmentItemSnapshot snapshot;
            bool found = m_mode == EItemDetailMode.OwnedEquipment
                ? equipmentModel.TryGetSnapshot(m_targetID, out snapshot)
                : equipmentModel.TryBuildPreviewSnapshot(m_targetID, out snapshot);
            if (!found)
            {
                CloseAsync().Forget();
                return;
            }

            RefreshEquipmentDetail(equipmentModel, snapshot, forceReloadIcon);
        }

        private void RefreshEquipmentDetail(
            EquipmentModel equipmentModel,
            EquipmentItemSnapshot snapshot,
            bool forceReloadIcon)
        {
            bool isOwnedMode = m_mode == EItemDetailMode.OwnedEquipment;

            // 1. 顶部标题与装备基础信息。
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "装备详情";
            }

            if (View.TmpName != null)
            {
                View.TmpName.text = snapshot.DisplayName;
                View.TmpName.color = ResolveQualityColor(snapshot.Quality);
            }

            if (View.TmpCategory != null)
            {
                string qualityName = EquipmentModel.GetQualityDisplayName(snapshot.Quality);
                string slotName = EquipmentModel.GetSlotDisplayName(snapshot.Slot);
                string qualityHex = ResolveQualityColorHex(snapshot.Quality);
                string qualityLabel = $"<color={qualityHex}>{qualityName}{slotName}</color>";
                View.TmpCategory.color = m_itemTitleColor;
                if (isOwnedMode)
                {
                    string statusHex = snapshot.IsEquipped ? EQUIPPEDSTATUSHEX : UNEQUIPPEDSTATUSHEX;
                    string statusLabel = snapshot.IsEquipped ? "已穿戴" : "未穿戴";
                    View.TmpCategory.text = $"{qualityLabel}   <color={statusHex}>{statusLabel}</color>";
                }
                else
                {
                    View.TmpCategory.text = qualityLabel;
                }
            }

            if (View.TmpLevelAndStars != null)
            {
                View.TmpLevelAndStars.gameObject.SetActive(true);
                View.TmpLevelAndStars.text = $"Lv.{snapshot.Level}/{snapshot.MaxLevel}";
            }

            // 2. 品质底框、紫装流光、顶部双态星槽与装备图标。
            ApplyFrameAndGlow(ResolveQualityFrame(snapshot.Quality), snapshot.Quality == EEquipmentQuality.Purple);
            ApplyDetailStarBar(snapshot.AscendTier, snapshot.MaxAscend);
            LoadIconIfNeeded(true, snapshot.ConfigID, forceReloadIcon);

            // 2.5 武器自带特性独立卡片（紧跟装备名称下方，无锁图标，与 3 阶觉醒彻底分离）。
            string weaponTrait = snapshot.WeaponID > 0
                ? EquipmentModel.ResolveWeaponTraitDescription(snapshot.WeaponID)
                : string.Empty;
            bool hasWeaponTrait = !string.IsNullOrEmpty(weaponTrait);
            if (View.GoWeaponTraitBox != null)
            {
                View.GoWeaponTraitBox.SetActive(hasWeaponTrait);
            }

            if (hasWeaponTrait && View.TmpWeaponTrait != null)
            {
                View.TmpWeaponTrait.color = m_itemDescColor;
                View.TmpWeaponTrait.text = $"<color={WEAPONTRAITLABELHEX}>【武器特性】</color>{weaponTrait}";
            }

            // 3. 等高属性行（攻击/生命、武器射速、升阶副属性统一字号排布）。
            if (View.GoStatBox != null)
            {
                View.GoStatBox.SetActive(true);
            }

            string primaryName = snapshot.PrimaryAttr == EEquipmentPrimaryAttr.Atk ? "攻击" : "生命";
            string primaryValue = $"+{Mathf.RoundToInt(snapshot.PrimaryValue)}";
            SetStatRow(View.TmpStat1Name, View.TmpStat1Value, primaryName, primaryValue);

            float shotsPerSecond = 0f;
            int bulletCount = 0;
            bool hasFireRate = snapshot.WeaponID > 0 &&
                equipmentModel.TryGetWeaponFireRate(snapshot.WeaponID, out shotsPerSecond, out bulletCount);
            bool hasSubAttr = snapshot.AscendSubAttr != EEquipmentAscendAttr.None;

            string subName = EquipmentModel.GetAscendSubAttrName(snapshot.AscendSubAttr);
            string subValue = BuildSubAttrSummary(snapshot);
            bool isSubLocked = hasSubAttr && snapshot.AscendTier <= 0;

            if (hasFireRate)
            {
                string fireValue = bulletCount > 1
                    ? $"{shotsPerSecond:0.0}/秒 <color={MULTISHOTVALUEHEX}>({bulletCount}连发)</color>"
                    : $"{shotsPerSecond:0.0}/秒";
                SetOptionalStatRow(
                    View.GoStatRow2,
                    View.TmpStat2Name,
                    View.TmpStat2Value,
                    View.ImgStat2Lock,
                    true,
                    false,
                    "射速",
                    fireValue);
                SetOptionalStatRow(
                    View.GoStatRow3,
                    View.TmpStat3Name,
                    View.TmpStat3Value,
                    View.ImgStat3Lock,
                    hasSubAttr,
                    isSubLocked,
                    subName,
                    subValue);
            }
            else
            {
                SetOptionalStatRow(
                    View.GoStatRow2,
                    View.TmpStat2Name,
                    View.TmpStat2Value,
                    View.ImgStat2Lock,
                    hasSubAttr,
                    isSubLocked,
                    subName,
                    subValue);
                SetOptionalStatRow(
                    View.GoStatRow3,
                    View.TmpStat3Name,
                    View.TmpStat3Value,
                    View.ImgStat3Lock,
                    false,
                    false,
                    string.Empty,
                    string.Empty);
            }

            // 4. 紫装 3 阶觉醒独立卡片（未达 3 阶时置灰并在右侧居中显示小锁，与武器特性互不干扰）。
            bool hasAwakening = !string.IsNullOrEmpty(snapshot.AwakeningDescription);
            if (View.GoDescBox != null)
            {
                View.GoDescBox.SetActive(hasAwakening);
            }

            if (hasAwakening)
            {
                bool isAwakeningLocked = snapshot.AscendTier < 3;
                if (View.ImgDescLock != null)
                {
                    View.ImgDescLock.gameObject.SetActive(isAwakeningLocked);
                }

                if (View.TmpDesc != null)
                {
                    View.TmpDesc.color = isAwakeningLocked ? m_lockedTraitColor : m_awakeningDescColor;
                    View.TmpDesc.text = isAwakeningLocked
                        ? FormatLockedAwakeningText(snapshot.AwakeningDescription)
                        : $"【已觉醒】{snapshot.AwakeningDescription}";
                }
            }

            // 5. 底部双按钮（仅背包已拥有模式显示：左“卸下/穿戴”，右“提升装备”）。
            if (View.GoActionRow != null)
            {
                View.GoActionRow.SetActive(isOwnedMode);
            }

            if (isOwnedMode)
            {
                if (View.TmpEquipToggleLabel != null)
                {
                    View.TmpEquipToggleLabel.text = snapshot.IsEquipped ? "卸下" : "穿戴";
                }

                if (View.TmpOpenUpgradeLabel != null)
                {
                    View.TmpOpenUpgradeLabel.text = "提升装备";
                }
            }
        }

        private void RefreshItemDetail(bool forceReloadIcon)
        {
            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            string itemName = inventory.GetDisplayName(m_targetID);
            long ownedCount = m_targetID == GameDefine.ItemID.STAMINA
                ? ModelManager.Instance.Get<StaminaModel>().CurrentStamina
                : inventory.GetCount(m_targetID);
            string desc = inventory.GetItemDescription(m_targetID);
            string sourceTip = inventory.GetSourceTip(m_targetID);

            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "物品详情";
            }

            if (View.TmpName != null)
            {
                View.TmpName.text = itemName;
                View.TmpName.color = m_itemTitleColor;
            }

            if (View.TmpCategory != null)
            {
                View.TmpCategory.color = m_itemTitleColor;
                View.TmpCategory.text = $"当前拥有：{CurrencyNumberFormatter.FormatAmount(ownedCount)}";
            }

            if (View.TmpLevelAndStars != null)
            {
                View.TmpLevelAndStars.gameObject.SetActive(false);
            }

            bool isPurpleShard = m_targetID == GameDefine.ItemID.PURPLEFRAGMENT;
            Sprite frame = isPurpleShard ? m_slotPurpleSprite : m_slotGraySprite;
            ApplyFrameAndGlow(frame, isPurpleShard);
            ApplyDetailStarBar(0, 0);
            LoadIconIfNeeded(false, m_targetID, forceReloadIcon);

            if (View.GoWeaponTraitBox != null)
            {
                View.GoWeaponTraitBox.SetActive(false);
            }

            if (View.GoStatBox != null)
            {
                View.GoStatBox.SetActive(false);
            }

            if (View.GoDescBox != null)
            {
                View.GoDescBox.SetActive(true);
            }

            if (View.ImgDescLock != null)
            {
                View.ImgDescLock.gameObject.SetActive(false);
            }

            if (View.TmpDesc != null)
            {
                View.TmpDesc.color = m_itemDescColor;
                View.TmpDesc.text = string.IsNullOrEmpty(sourceTip)
                    ? desc
                    : $"{desc}\n获取途径：{sourceTip}";
            }

            if (View.GoActionRow != null)
            {
                View.GoActionRow.SetActive(false);
            }
        }

        private void ApplyFrameAndGlow(Sprite frameSprite, bool showPurpleGlow)
        {
            if (View.ImgQualityFrame != null && frameSprite != null)
            {
                View.ImgQualityFrame.sprite = frameSprite;
            }

            if (View.ImgPurpleGlow != null)
            {
                if (showPurpleGlow && m_purpleGlowSprite != null)
                {
                    View.ImgPurpleGlow.sprite = m_purpleGlowSprite;
                }

                View.ImgPurpleGlow.gameObject.SetActive(showPurpleGlow);
            }
        }

        private void LoadIconIfNeeded(bool isEquipment, int configID, bool forceReload)
        {
            int key = (isEquipment ? 1000000 : 2000000) + configID;
            if (!forceReload && m_loadedIconKey == key)
            {
                return;
            }

            m_loadedIconKey = key;
            CancelIconLoading();
            m_loadVersion++;
            m_loadCts = new CancellationTokenSource();
            LoadIconInternalAsync(isEquipment, configID, m_loadVersion, m_loadCts.Token).Forget();
        }

        private async UniTaskVoid LoadIconInternalAsync(
            bool isEquipment,
            int configID,
            int version,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result = isEquipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(configID, cancellationToken)
                    : await CurrencyIconCache.LoadItemIconAsync(configID, cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_loadVersion || View == null)
                {
                    return;
                }

                if (View.ImgIcon != null && result.Sprite != null)
                {
                    View.ImgIcon.sprite = result.Sprite;
                    View.ImgIcon.color = Color.white;
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelIconLoading()
        {
            m_loadVersion++;
            if (m_loadCts != null)
            {
                m_loadCts.Cancel();
                m_loadCts.Dispose();
                m_loadCts = null;
            }
        }

        private Sprite ResolveQualityFrame(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple: return m_slotPurpleSprite;
                case EEquipmentQuality.Blue: return m_slotBlueSprite;
                default: return m_slotGreenSprite;
            }
        }

        private static Color ResolveQualityColor(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple: return m_purpleQualityColor;
                case EEquipmentQuality.Blue: return m_blueQualityColor;
                default: return m_greenQualityColor;
            }
        }

        private static string ResolveQualityColorHex(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple: return PURPLEQUALITYHEX;
                case EEquipmentQuality.Blue: return BLUEQUALITYHEX;
                default: return GREENQUALITYHEX;
            }
        }

        private void ApplyDetailStarBar(int currentTier, int maxTier)
        {
            if (m_detailStarRow == null || m_detailStarImages == null)
            {
                return;
            }

            int clampedMax = Mathf.Clamp(maxTier, 0, m_detailStarImages.Length);
            int clampedCurrent = Mathf.Clamp(currentTier, 0, clampedMax);
            if (clampedMax <= 0)
            {
                m_detailStarRow.SetActive(false);
                return;
            }

            m_detailStarRow.SetActive(true);
            m_detailStarRow.transform.SetAsLastSibling();

            for (int index = 0; index < m_detailStarImages.Length; index++)
            {
                UnityEngine.UI.Image starImg = m_detailStarImages[index];
                if (starImg == null)
                {
                    continue;
                }

                bool isSlotVisible = index < clampedMax;
                starImg.gameObject.SetActive(isSlotVisible);
                if (!isSlotVisible)
                {
                    continue;
                }

                bool isActivated = index < clampedCurrent;
                Sprite targetSprite = isActivated ? m_starActiveSprite : m_starEmptySprite;
                if (targetSprite != null)
                {
                    starImg.sprite = targetSprite;
                }

                starImg.enabled = starImg.sprite != null;
                starImg.color = Color.white;
            }
        }

        private void CachePrefabDetailStarRow()
        {
            if (View == null || View.ImgQualityFrame == null || View.ImgQualityFrame.transform.parent == null)
            {
                return;
            }

            Transform rowTf = View.ImgQualityFrame.transform.parent.Find("DetailTopStarRow");
            if (rowTf == null)
            {
                return;
            }

            m_detailStarRow = rowTf.gameObject;
            m_detailStarImages = new UnityEngine.UI.Image[MAXDETAILSTARS];
            for (int index = 0; index < MAXDETAILSTARS; index++)
            {
                Transform starTf = rowTf.Find($"Star_{index + 1}");
                m_detailStarImages[index] = starTf != null ? starTf.GetComponent<UnityEngine.UI.Image>() : null;
            }

            m_detailStarRow.SetActive(false);
        }

        private static string BuildSubAttrSummary(EquipmentItemSnapshot snapshot)
        {
            if (snapshot.AscendSubAttr == EEquipmentAscendAttr.None)
            {
                return string.Empty;
            }

            if (snapshot.AscendTier <= 0)
            {
                string nextVal = EquipmentModel.FormatAscendSubAttrValue(
                    snapshot.AscendSubAttr,
                    snapshot.NextAscendSubValue);
                return $"0 -> 1阶 {nextVal}";
            }

            string curVal = EquipmentModel.FormatAscendSubAttrValue(
                snapshot.AscendSubAttr,
                snapshot.CurrentSubValue);
            if (snapshot.AscendTier < snapshot.MaxAscend)
            {
                string nextVal = EquipmentModel.FormatAscendSubAttrValue(
                    snapshot.AscendSubAttr,
                    snapshot.NextAscendSubValue);
                return $"{curVal}（{snapshot.AscendTier + 1}阶 {nextVal}）";
            }

            return $"{curVal}（满阶）";
        }

        private static string FormatLockedAwakeningText(string description)
        {
            if (string.IsNullOrEmpty(description))
            {
                return string.Empty;
            }

            // 将“3阶觉醒：xxx”折分为两行，与右侧固定锁栏形成整齐的双行卡片排版。
            int colonIndex = description.IndexOf('：');
            if (colonIndex > 0 && colonIndex + 1 < description.Length)
            {
                return $"{description.Substring(0, colonIndex)}\n{description.Substring(colonIndex + 1)}";
            }

            return description;
        }

        private static void SetStatRow(
            TMPro.TMP_Text nameText,
            TMPro.TMP_Text valueText,
            string label,
            string value)
        {
            if (nameText != null)
            {
                nameText.text = label;
            }

            if (valueText != null)
            {
                valueText.text = value;
            }
        }

        private static void SetOptionalStatRow(
            GameObject rowObject,
            TMPro.TMP_Text nameText,
            TMPro.TMP_Text valueText,
            UnityEngine.UI.Image lockIcon,
            bool isVisible,
            bool isLocked,
            string label,
            string value)
        {
            if (rowObject != null)
            {
                rowObject.SetActive(isVisible);
            }

            if (!isVisible)
            {
                return;
            }

            SetStatRow(nameText, valueText, label, value);
            Color rowColor = isLocked ? m_lockedTraitColor : m_itemTitleColor;
            if (nameText != null)
            {
                nameText.color = rowColor;
            }

            if (valueText != null)
            {
                valueText.color = rowColor;
            }

            if (lockIcon != null)
            {
                lockIcon.gameObject.SetActive(isLocked);
            }
        }

        private void HandleEquipmentChanged()
        {
            RefreshView(false);
        }

        private void HandleEquipToggleClicked()
        {
            if (m_mode != EItemDetailMode.OwnedEquipment || ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            if (!equipmentModel.TryGetSnapshot(m_targetID, out EquipmentItemSnapshot snapshot))
            {
                return;
            }

            if (snapshot.IsEquipped)
            {
                equipmentModel.TryUnequip(m_targetID);
            }
            else
            {
                equipmentModel.TryEquip(m_targetID);
            }

            RefreshView(false);
        }

        private void HandleOpenUpgradeClicked()
        {
            if (m_mode != EItemDetailMode.OwnedEquipment)
            {
                return;
            }

            OpenEquipmentUpgradeAsync().Forget();
        }

        private async UniTaskVoid OpenEquipmentUpgradeAsync()
        {
            if (m_isOpeningUpgrade || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningUpgrade = true;
            int uid = m_targetID;
            try
            {
                await CloseAsync();
                await UIManager.Instance.OpenAsync(
                    GameUI.EquipmentUpgradeUI,
                    new EquipmentUpgradeUIData(uid));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[ItemDetailPopupUI] 打开提升装备界面失败：{exception}");
            }
            finally
            {
                m_isOpeningUpgrade = false;
            }
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }
    }
}
