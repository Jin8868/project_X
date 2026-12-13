using System;
using System.Collections.Generic;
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
    /// 独立提升装备界面控制器：集成通用顶部货币栏、星阶展示台、前后属性跃升对比、所需材料（需要/当前拥有红绿着色）、提升/重置/分解全流程。
    /// </summary>
    public sealed class EquipmentUpgradeUIController :
        UIController<EquipmentUpgradeUIView, EquipmentUpgradeUIData>
    {
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿装底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝装底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫装底框地址。
        private const string PURPLEGLOWLOCATION = "Atlas/UI/Common/PurpleGlowFrame"; // 紫装呼吸流光地址。
        private const string CURRENCYHEADERLOCATION = "Prefabs/UIWidgets/Common/CurrencyHeader"; // 顶部通用货币栏预制地址。
        private const string ENOUGHCOLORHEX = "#6BFF72"; // 材料足够时“当前拥有”数字亮绿色。
        private const string SHORTAGECOLORHEX = "#FF5C5C"; // 材料不足时“当前拥有”数字亮红色。

        private static readonly Color m_greenQualityColor = new Color(0.52f, 0.96f, 0.42f, 1f); // 绿装标题色。
        private static readonly Color m_blueQualityColor = new Color(0.30f, 0.78f, 1f, 1f); // 蓝装标题色。
        private static readonly Color m_purpleQualityColor = new Color(0.92f, 0.62f, 1f, 1f); // 紫装标题色。
        private static readonly Color m_normalStatColor = new Color(1f, 0.976f, 0.91f, 1f); // 已解锁常规属性色。
        private static readonly Color m_nextBonusColor = new Color(0.42f, 1f, 0.45f, 1f); // 下一级/下一阶增益亮绿色。
        private static readonly Color m_lockedTraitColor = new Color(0.71f, 0.682f, 0.647f, 1f); // 未解锁词条浅暖灰配色。
        private static readonly Color m_awakeningUnlockedColor = new Color(0.96f, 0.78f, 1f, 1f); // 紫装3阶觉醒已解锁高亮紫。

        private IAssetHandle<GameObject> m_currencyHeaderHandle; // 动态加载顶部通用货币栏的资产句柄。
        private GameObject m_currencyHeaderInstance; // 动态实例化的顶部通用货币栏对象。
        private CurrencyHeaderWidget m_currencyHeader; // 顶部通用货币栏组件引用。
        private int m_equipmentUid; // 当前强化的装备实例 Uid。
        private int m_loadedConfigID; // 已加载图标对应的装备配置 ID。
        private int m_loadVersion; // 图标异步加载版本号。
        private bool m_isSubscribed; // 是否已订阅装备与背包事件。
        private bool m_isDismantleArmed; // 分解按钮是否处于二次确认状态。
        private bool m_isOpeningSubPopup; // 是否正在打开补给或奖励子弹窗。
        private CancellationTokenSource m_loadCts; // 图标异步加载取消令牌源。
        private Sprite m_slotGreenSprite; // 缓存绿框精灵。
        private Sprite m_slotBlueSprite; // 缓存蓝框精灵。
        private Sprite m_slotPurpleSprite; // 缓存紫框精灵。
        private Sprite m_purpleGlowSprite; // 缓存紫装流光精灵。
        private Sprite m_goldIconSprite; // 缓存金币图标精灵。
        private Sprite m_partIconSprite; // 缓存强化零件图标精灵。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            View.BtnUpgrade?.onClick.AddListener(HandleUpgradeClicked);
            View.BtnReset?.onClick.AddListener(HandleResetClicked);
            View.BtnDismantle?.onClick.AddListener(HandleDismantleClicked);
        }

        // 每次打开前预加载顶部货币栏预制体、品质底框、流光与基础材料图标。
        protected override async UniTask OnPrepareAsync(
            EquipmentUpgradeUIData data,
            CancellationToken cancellationToken)
        {
            await EnsureCurrencyHeaderLoadedAsync(cancellationToken);
            await EnsureStaticSpritesLoadedAsync(cancellationToken);
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(EquipmentUpgradeUIData data)
        {
            m_equipmentUid = data != null ? data.EquipmentUid : 0;
            m_loadedConfigID = 0;
            m_isDismantleArmed = false;
            m_isOpeningSubPopup = false;
            View.ResetUpgradePulse();
            SetStatusTip(string.Empty);
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
            SubscribeModels();
            RefreshView(true);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(EquipmentUpgradeUIData data)
        {
            int nextUid = data != null ? data.EquipmentUid : 0;
            bool changedItem = nextUid != m_equipmentUid;
            m_equipmentUid = nextUid;
            if (changedItem)
            {
                m_loadedConfigID = 0;
                m_isDismantleArmed = false;
                SetStatusTip(string.Empty);
            }

            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
            SubscribeModels();
            RefreshView(changedItem);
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
            View.ResetUpgradePulse();
            m_isDismantleArmed = false;
            m_isOpeningSubPopup = false;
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
            ReleaseCurrencyHeader();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnUpgrade?.onClick.RemoveListener(HandleUpgradeClicked);
            View.BtnReset?.onClick.RemoveListener(HandleResetClicked);
            View.BtnDismantle?.onClick.RemoveListener(HandleDismantleClicked);
        }

        private async UniTask EnsureCurrencyHeaderLoadedAsync(CancellationToken cancellationToken)
        {
            if (m_currencyHeader != null || View == null || View.RtCurrencyHeaderSlot == null)
            {
                return;
            }

            if (ResourceManager.Instance == null)
            {
                return;
            }

            // 通过 YooAsset 异步加载通用货币栏预制体并挂入顶部槽位，避免在弹窗预制体中硬嵌套。
            IAssetHandle<GameObject> handle = await ResourceManager.Instance.LoadAssetAsync<GameObject>(
                CURRENCYHEADERLOCATION,
                cancellationToken: cancellationToken);
            if (handle == null || handle.Asset == null)
            {
                handle?.Dispose();
                return;
            }

            if (View == null || View.RtCurrencyHeaderSlot == null || m_currencyHeader != null)
            {
                handle.Dispose();
                return;
            }

            m_currencyHeaderHandle = handle;
            m_currencyHeaderInstance = UnityEngine.Object.Instantiate(handle.Asset, View.RtCurrencyHeaderSlot, false);
            m_currencyHeaderInstance.name = "CurrencyHeader";

            RectTransform headerRect = m_currencyHeaderInstance.transform as RectTransform;
            if (headerRect != null)
            {
                headerRect.anchorMin = Vector2.zero;
                headerRect.anchorMax = Vector2.one;
                headerRect.offsetMin = Vector2.zero;
                headerRect.offsetMax = Vector2.zero;
                headerRect.localScale = Vector3.one;
                headerRect.localRotation = Quaternion.identity;
            }

            m_currencyHeader = m_currencyHeaderInstance.GetComponent<CurrencyHeaderWidget>();
        }

        private void ReleaseCurrencyHeader()
        {
            m_currencyHeader = null;
            if (m_currencyHeaderInstance != null)
            {
                UnityEngine.Object.Destroy(m_currencyHeaderInstance);
                m_currencyHeaderInstance = null;
            }

            if (m_currencyHeaderHandle != null)
            {
                m_currencyHeaderHandle.Dispose();
                m_currencyHeaderHandle = null;
            }
        }

        private async UniTask EnsureStaticSpritesLoadedAsync(CancellationToken cancellationToken)
        {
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

            if (m_goldIconSprite == null)
            {
                CurrencyIconLoadResult goldRes =
                    await CurrencyIconCache.LoadItemIconAsync(GameDefine.ItemID.GOLD, cancellationToken);
                m_goldIconSprite = goldRes.Sprite;
            }

            if (m_partIconSprite == null)
            {
                CurrencyIconLoadResult partRes =
                    await CurrencyIconCache.LoadItemIconAsync(GameDefine.ItemID.GEARPART, cancellationToken);
                m_partIconSprite = partRes.Sprite;
            }
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<EquipmentModel>().EquipmentChanged += HandleEquipmentChanged;
            ModelManager.Instance.Get<InventoryModel>().ItemChanged += HandleItemChanged;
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
            ModelManager.Instance.Get<InventoryModel>().ItemChanged -= HandleItemChanged;
            m_isSubscribed = false;
        }

        private void RefreshView(bool forceReloadIcon)
        {
            if (ModelManager.Instance == null || View == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            if (!equipmentModel.TryGetSnapshot(m_equipmentUid, out EquipmentItemSnapshot snapshot))
            {
                CloseAsync().Forget();
                return;
            }

            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            long ownedGold = inventory.GetCount(GameDefine.ItemID.GOLD);
            long ownedParts = inventory.GetCount(GameDefine.ItemID.GEARPART);

            // 1. 顶部标题与核心展示台（品质框、紫装流光、星阶、名称与等级胶囊）。
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "提升装备";
            }

            Sprite qualityFrame = ResolveQualityFrame(snapshot.Quality);
            if (View.ImgQualityFrame != null && qualityFrame != null)
            {
                View.ImgQualityFrame.sprite = qualityFrame;
            }

            if (View.ImgDupFrame != null && qualityFrame != null)
            {
                View.ImgDupFrame.sprite = qualityFrame;
            }

            if (View.ImgPurpleGlow != null)
            {
                bool showPurpleGlow = snapshot.Quality == EEquipmentQuality.Purple;
                if (showPurpleGlow && m_purpleGlowSprite != null)
                {
                    View.ImgPurpleGlow.sprite = m_purpleGlowSprite;
                }

                View.ImgPurpleGlow.gameObject.SetActive(showPurpleGlow);
            }

            if (View.TmpStars != null)
            {
                View.TmpStars.text = BuildStarRow(snapshot.AscendTier, snapshot.MaxAscend);
            }

            if (View.TmpName != null)
            {
                View.TmpName.text = snapshot.DisplayName;
                View.TmpName.color = ResolveQualityColor(snapshot.Quality);
            }

            if (View.TmpLevelInfo != null)
            {
                string stageSuffix = snapshot.IsMaxed
                    ? " · 已满级"
                    : snapshot.IsBlockedByAscend
                        ? " · 升阶节点"
                        : string.Empty;
                View.TmpLevelInfo.text = $"Lv.{snapshot.Level} / {snapshot.MaxLevel}{stageSuffix}";
            }

            if (forceReloadIcon || m_loadedConfigID != snapshot.ConfigID)
            {
                m_loadedConfigID = snapshot.ConfigID;
                LoadEquipmentIconAsync(snapshot.ConfigID);
            }

            // 2. 属性跃升对比区与 3 阶觉醒说明。
            RefreshStatComparison(snapshot);

            // 3. 所需材料区（标题 + 严格“需要/当前拥有”红绿着色 + 同名格无多余文字）。
            RefreshCostSection(snapshot, ownedGold, ownedParts);

            // 4. 主操作与底部重置/分解按钮状态。
            RefreshActionButtons(snapshot);
        }

        private void RefreshStatComparison(EquipmentItemSnapshot snapshot)
        {
            string primaryLabel = snapshot.PrimaryAttr == EEquipmentPrimaryAttr.Atk ? "攻击" : "生命";
            int currentVal = Mathf.RoundToInt(snapshot.PrimaryValue);
            if (View.TmpPrimaryName != null)
            {
                View.TmpPrimaryName.text = primaryLabel;
            }

            if (View.TmpPrimaryCurrent != null)
            {
                View.TmpPrimaryCurrent.text = $"+{currentVal}";
            }

            if (View.TmpPrimaryNext != null)
            {
                if (snapshot.IsMaxed)
                {
                    View.TmpPrimaryNext.text = "已满级";
                }
                else
                {
                    float nextRaw = snapshot.IsBlockedByAscend
                        ? snapshot.NextAscendPrimaryValue
                        : snapshot.NextLevelPrimaryValue;
                    int nextVal = Mathf.RoundToInt(nextRaw);
                    int delta = Math.Max(0, nextVal - currentVal);
                    View.TmpPrimaryNext.text = $"+{nextVal} (+{delta})";
                }
            }

            bool hasSubAttr = snapshot.AscendSubAttr != EEquipmentAscendAttr.None;
            if (View.GoSubRow != null)
            {
                View.GoSubRow.SetActive(hasSubAttr);
            }

            if (hasSubAttr)
            {
                bool isSubLocked = snapshot.AscendTier <= 0;
                Color subColor = isSubLocked ? m_lockedTraitColor : m_normalStatColor;

                if (View.ImgSubLock != null)
                {
                    View.ImgSubLock.gameObject.SetActive(isSubLocked);
                }

                if (View.TmpSubName != null)
                {
                    View.TmpSubName.text = EquipmentModel.GetAscendSubAttrName(snapshot.AscendSubAttr);
                    View.TmpSubName.color = subColor;
                }

                // 未解锁时展示“0 -> 1阶 对应属性”并整体浅暖灰置灰，小锁固定在行最右侧。
                string curSubText = isSubLocked
                    ? "0"
                    : EquipmentModel.FormatAscendSubAttrValue(snapshot.AscendSubAttr, snapshot.CurrentSubValue);
                if (View.TmpSubCurrent != null)
                {
                    View.TmpSubCurrent.text = curSubText;
                    View.TmpSubCurrent.color = subColor;
                }

                if (View.TmpSubArrow != null)
                {
                    View.TmpSubArrow.color = subColor;
                }

                if (View.TmpSubNext != null)
                {
                    if (snapshot.AscendTier >= snapshot.MaxAscend)
                    {
                        View.TmpSubNext.text = "已满阶";
                        View.TmpSubNext.color = m_normalStatColor;
                    }
                    else
                    {
                        string nextSubVal = EquipmentModel.FormatAscendSubAttrValue(
                            snapshot.AscendSubAttr,
                            snapshot.NextAscendSubValue);
                        View.TmpSubNext.text = isSubLocked
                            ? $"1阶 {nextSubVal}"
                            : snapshot.IsBlockedByAscend
                                ? nextSubVal
                                : $"{snapshot.AscendTier + 1}阶 {nextSubVal}";
                        View.TmpSubNext.color = isSubLocked ? m_lockedTraitColor : m_nextBonusColor;
                    }
                }
            }

            bool hasAwakening = !string.IsNullOrEmpty(snapshot.AwakeningDescription);
            if (View.GoAwakeningRow != null)
            {
                View.GoAwakeningRow.SetActive(hasAwakening);
            }

            if (hasAwakening)
            {
                bool isAwakeningLocked = snapshot.AscendTier < 3;
                if (View.ImgAwakeningLock != null)
                {
                    View.ImgAwakeningLock.gameObject.SetActive(isAwakeningLocked);
                }

                if (View.TmpAwakening != null)
                {
                    View.TmpAwakening.color = isAwakeningLocked ? m_lockedTraitColor : m_awakeningUnlockedColor;
                    View.TmpAwakening.text = isAwakeningLocked
                        ? snapshot.AwakeningDescription
                        : $"【已觉醒】{snapshot.AwakeningDescription}";
                }
            }
        }

        private void RefreshCostSection(EquipmentItemSnapshot snapshot, long ownedGold, long ownedParts)
        {
            if (View.TmpCostTitle != null)
            {
                View.TmpCostTitle.text = "所需材料";
            }

            if (View.ImgGoldIcon != null && m_goldIconSprite != null)
            {
                View.ImgGoldIcon.sprite = m_goldIconSprite;
            }

            if (View.ImgPartIcon != null && m_partIconSprite != null)
            {
                View.ImgPartIcon.sprite = m_partIconSprite;
            }

            bool isMaxed = snapshot.IsMaxed;
            if (View.GoCostSlotsRow != null)
            {
                View.GoCostSlotsRow.SetActive(!isMaxed);
            }

            if (View.TmpMaxTip != null)
            {
                View.TmpMaxTip.gameObject.SetActive(isMaxed);
                if (isMaxed)
                {
                    View.TmpMaxTip.text = "该装备已达最高等级与升阶上限";
                }
            }

            if (isMaxed)
            {
                return;
            }

            int needGold = snapshot.IsBlockedByAscend ? snapshot.AscendGoldCost : snapshot.UpgradeGoldCost;
            int needParts = snapshot.IsBlockedByAscend ? snapshot.AscendPartCost : snapshot.UpgradePartCost;

            if (View.GoGoldCostSlot != null)
            {
                View.GoGoldCostSlot.SetActive(needGold > 0);
            }

            if (View.TmpGoldCost != null)
            {
                View.TmpGoldCost.text = FormatNeedOverOwned(needGold, ownedGold);
            }

            if (View.GoPartCostSlot != null)
            {
                View.GoPartCostSlot.SetActive(needParts > 0);
            }

            if (View.TmpPartCost != null)
            {
                View.TmpPartCost.text = FormatNeedOverOwned(needParts, ownedParts);
            }

            if (View.GoDupCostSlot != null)
            {
                View.GoDupCostSlot.SetActive(snapshot.IsBlockedByAscend);
            }

            if (snapshot.IsBlockedByAscend && View.TmpDupCost != null)
            {
                // 同名装备材料槽不附加额外文字，直接展示“需要/当前拥有”并按是否足够红绿着色。
                View.TmpDupCost.text = FormatNeedOverOwned(1, snapshot.DuplicateAvailableCount);
            }
        }

        private void RefreshActionButtons(EquipmentItemSnapshot snapshot)
        {
            if (View.BtnUpgrade != null)
            {
                View.BtnUpgrade.interactable = !snapshot.IsMaxed;
            }

            if (View.TmpUpgradeLabel != null)
            {
                View.TmpUpgradeLabel.text = snapshot.IsMaxed ? "已满级" : "提升";
            }

            bool canReset = snapshot.Level > 1;
            if (View.BtnReset != null)
            {
                View.BtnReset.interactable = canReset;
            }

            if (View.TmpResetLabel != null)
            {
                View.TmpResetLabel.text = "重置";
            }

            bool canDismantle = !snapshot.IsEquipped;
            if (View.BtnDismantle != null)
            {
                View.BtnDismantle.interactable = canDismantle;
            }

            if (View.TmpDismantleLabel != null)
            {
                if (!canDismantle)
                {
                    View.TmpDismantleLabel.text = "穿戴中";
                }
                else
                {
                    View.TmpDismantleLabel.text = m_isDismantleArmed ? "确认分解" : "分解";
                }
            }
        }

        private void LoadEquipmentIconAsync(int configID)
        {
            CancelIconLoading();
            m_loadVersion++;
            m_loadCts = new CancellationTokenSource();
            LoadIconInternalAsync(configID, m_loadVersion, m_loadCts.Token).Forget();
        }

        private async UniTaskVoid LoadIconInternalAsync(
            int configID,
            int version,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadEquipmentIconAsync(
                    configID,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_loadVersion || View == null)
                {
                    return;
                }

                if (result.Sprite != null)
                {
                    if (View.ImgIcon != null)
                    {
                        View.ImgIcon.sprite = result.Sprite;
                        View.ImgIcon.color = Color.white;
                    }

                    if (View.ImgDupIcon != null)
                    {
                        View.ImgDupIcon.sprite = result.Sprite;
                        View.ImgDupIcon.color = Color.white;
                    }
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

        private static string FormatNeedOverOwned(long need, long owned)
        {
            string colorHex = owned >= need ? ENOUGHCOLORHEX : SHORTAGECOLORHEX;
            string needText = CurrencyNumberFormatter.FormatAmount(need);
            string ownedText = CurrencyNumberFormatter.FormatAmount(owned);
            return $"{needText}/<color={colorHex}>{ownedText}</color>";
        }

        private static string BuildStarRow(int currentTier, int maxTier)
        {
            if (maxTier <= 0)
            {
                return string.Empty;
            }

            char[] chars = new char[maxTier];
            for (int index = 0; index < maxTier; index++)
            {
                chars[index] = index < currentTier ? '★' : '☆';
            }

            return new string(chars);
        }

        private void SetStatusTip(string message)
        {
            if (View == null || View.TmpStatusTip == null)
            {
                return;
            }

            bool hasMessage = !string.IsNullOrEmpty(message);
            View.TmpStatusTip.gameObject.SetActive(hasMessage);
            if (hasMessage)
            {
                View.TmpStatusTip.text = message;
            }
        }

        private void HandleEquipmentChanged()
        {
            RefreshView(false);
        }

        private void HandleItemChanged(int itemID, long oldCount, long newCount)
        {
            RefreshView(false);
        }

        private void HandleUpgradeClicked()
        {
            m_isDismantleArmed = false;
            if (ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            if (!equipmentModel.TryGetSnapshot(m_equipmentUid, out EquipmentItemSnapshot snapshot))
            {
                return;
            }

            EquipmentOperationResult result = snapshot.IsBlockedByAscend
                ? equipmentModel.TryAscend(m_equipmentUid)
                : equipmentModel.TryUpgrade(m_equipmentUid);

            if (result.Succeeded)
            {
                View.PlayUpgradePulse();
                SetStatusTip(result.Message);
                RefreshView(false);
                return;
            }

            SetStatusTip(result.Message);
            if (result.NeedsSupply && result.MissingCurrencyID > 0)
            {
                OpenCurrencySupplyAsync(result.MissingCurrencyID).Forget();
            }
        }

        private void HandleResetClicked()
        {
            m_isDismantleArmed = false;
            if (ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            EquipmentOperationResult result = equipmentModel.TryResetLevel(m_equipmentUid);
            SetStatusTip(result.Message);
            if (result.Succeeded && (result.RefundGold > 0 || result.RefundParts > 0))
            {
                OpenRefundRewardPopupAsync("无损重置返还", "100% 全额返还已投入升级材料", result.RefundGold, result.RefundParts)
                    .Forget();
            }

            RefreshView(false);
        }

        private void HandleDismantleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            if (!equipmentModel.TryGetSnapshot(m_equipmentUid, out EquipmentItemSnapshot snapshot))
            {
                return;
            }

            if (snapshot.IsEquipped)
            {
                SetStatusTip("已穿戴装备不可分解，请先卸下");
                return;
            }

            if (!m_isDismantleArmed)
            {
                m_isDismantleArmed = true;
                SetStatusTip(
                    $"分解返还 {snapshot.DismantleRefundGold} 金币 + {snapshot.DismantleRefundParts} 零件（含30%损耗），再次点击确认");
                RefreshView(false);
                return;
            }

            m_isDismantleArmed = false;
            EquipmentOperationResult result = equipmentModel.TryDismantle(m_equipmentUid);
            if (!result.Succeeded)
            {
                SetStatusTip(result.Message);
                RefreshView(false);
                return;
            }

            OpenRefundAndCloseAsync("分解获得", "已返还基础产出与 70% 强化投入", result.RefundGold, result.RefundParts)
                .Forget();
        }

        private async UniTaskVoid OpenCurrencySupplyAsync(int currencyID)
        {
            if (m_isOpeningSubPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningSubPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.CurrencySupplyUI,
                    new CurrencySupplyUIData(currencyID));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUpgradeUI] 打开货币补给弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningSubPopup = false;
            }
        }

        private async UniTaskVoid OpenRefundRewardPopupAsync(
            string title,
            string subtitle,
            long gold,
            long parts)
        {
            if (m_isOpeningSubPopup || UIManager.Instance == null)
            {
                return;
            }

            List<RewardPopupEntry> entries = BuildRefundEntries(gold, parts);
            if (entries.Count == 0)
            {
                return;
            }

            m_isOpeningSubPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.RewardPopupUI,
                    new RewardPopupUIData(entries, title, subtitle));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUpgradeUI] 打开返还奖励弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningSubPopup = false;
            }
        }

        private async UniTaskVoid OpenRefundAndCloseAsync(
            string title,
            string subtitle,
            long gold,
            long parts)
        {
            List<RewardPopupEntry> entries = BuildRefundEntries(gold, parts);
            await CloseAsync();
            if (entries.Count > 0 && UIManager.Instance != null)
            {
                try
                {
                    await UIManager.Instance.OpenAsync(
                        GameUI.RewardPopupUI,
                        new RewardPopupUIData(entries, title, subtitle));
                }
                catch (Exception exception)
                {
                    AlloyDebug.Error($"[EquipmentUpgradeUI] 打开分解奖励弹窗失败：{exception}");
                }
            }
        }

        private static List<RewardPopupEntry> BuildRefundEntries(long gold, long parts)
        {
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(2);
            if (gold > 0)
            {
                entries.Add(new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GOLD, gold));
            }

            if (parts > 0)
            {
                entries.Add(new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GEARPART, parts));
            }

            return entries;
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }
    }
}
