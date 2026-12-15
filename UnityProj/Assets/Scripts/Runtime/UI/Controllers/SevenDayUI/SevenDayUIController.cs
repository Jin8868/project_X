using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using Game.RedDot;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 七日登录签到界面控制器：左侧时间轴进度条、右侧 7 行三区横向奖励卡（动态创建通用 RewardItem）与领奖落盘。
    /// </summary>
    public sealed class SevenDayUIController : UIController<SevenDayUIView>
    {
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 普通道具品质底框地址。
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿色装备品质底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝色装备品质底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫色装备品质底框地址。

        private static readonly Color m_blueEquipmentNameColor =
            new Color(0.302f, 0.784f, 1f, 1f); // 蓝装名称统一高亮色（#4DC8FF）。
        private static readonly Color m_purpleEquipmentNameColor =
            new Color(0.92f, 0.62f, 1f, 1f); // 紫装名称统一高亮色。
        private static readonly Color m_greenEquipmentNameColor =
            new Color(0.52f, 0.96f, 0.42f, 1f); // 绿装名称统一高亮色。

        private readonly List<SevenDayCardItem> m_cardItems =
            new List<SevenDayCardItem>(7); // 预制体中第 1~7 天的全部行卡片组件引用。

        private Sprite m_slotGraySprite; // 普通道具底框精灵。
        private Sprite m_slotGreenSprite; // 绿装底框精灵。
        private Sprite m_slotBlueSprite; // 蓝装底框精灵。
        private Sprite m_slotPurpleSprite; // 紫装底框精灵。
        private CancellationTokenSource m_loadCts; // 图标异步加载取消源。
        private int m_loadVersion; // 图标加载版本号，防止旧任务写回已回收卡片。
        private bool m_isSubscribed; // 是否已订阅 SevenDayModel 状态事件。
        private bool m_isOpeningDetail; // 是否正在打开物品/装备详情弹窗，防连点重入。
        private RedDotViewHandle m_claimRedDotHandle; // 底部领取按钮红点视图句柄。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnClaim?.onClick.AddListener(HandleClaimClicked);
            if (View.GoRewardItemTemplate != null)
            {
                View.GoRewardItemTemplate.SetActive(false);
            }

            CacheCardItems();
            m_claimRedDotHandle = GameRedDot.Instance.CreateRedDotView(
                RedDotPaths.HOMECHECKINCLAIMABLE,
                GameRedDot.FindMount(View.BtnClaim),
                ERedDotStyle.Number);
        }

        // 每次打开前预加载四档通用品质底框精灵。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await EnsureFrameSpritesLoadedAsync(cancellationToken);
        }

        // 每次打开时初始化全部 7 天卡片、通用奖励项与进度条状态，并自动定位到当前可领/已解锁天数。
        protected override void OnInitData(UIEmptyData data)
        {
            SubscribeModel();
            RefreshView();
            ScrollToFocusDay();
        }

        protected override void OnRefresh(UIEmptyData data)
        {
            SubscribeModel();
            RefreshView();
            ScrollToFocusDay();
        }

        protected override void OnStartOpenAnimation()
        {
        }

        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndOpenAnimation()
        {
        }

        protected override void OnOpen()
        {
        }

        protected override void OnPause()
        {
        }

        protected override void OnResume()
        {
            RefreshView();
        }

        protected override void OnClose()
        {
            CancelIconLoading();
            UnsubscribeModel();
        }

        protected override void OnStartCloseAnimation()
        {
        }

        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 彻底释放时解绑监听并清理缓存引用。
        protected override void OnDispose()
        {
            CancelIconLoading();
            UnsubscribeModel();
            GameRedDot.Instance.DeleteRedDotView(m_claimRedDotHandle);
            m_claimRedDotHandle = RedDotViewHandle.Invalid;
            ClearFrameSprites();
            for (int index = 0; index < m_cardItems.Count; index++)
            {
                SevenDayCardItem card = m_cardItems[index];
                if (card != null)
                {
                    card.Clicked -= HandleDayCardClicked;
                    card.RewardItemClicked -= HandleRewardItemClicked;
                }
            }

            m_cardItems.Clear();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnClaim?.onClick.RemoveListener(HandleClaimClicked);
        }

        private void CacheCardItems()
        {
            m_cardItems.Clear();
            if (View.RtDayGrid == null)
            {
                return;
            }

            int childCount = View.RtDayGrid.childCount;
            for (int index = 0; index < childCount; index++)
            {
                SevenDayCardItem card = View.RtDayGrid.GetChild(index).GetComponent<SevenDayCardItem>();
                RegisterCard(card);
            }
        }

        private void RegisterCard(SevenDayCardItem card)
        {
            if (card == null)
            {
                return;
            }

            card.Clicked += HandleDayCardClicked;
            card.RewardItemClicked += HandleRewardItemClicked;
            m_cardItems.Add(card);
        }

        private void SubscribeModel()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SevenDayModel>().StateChanged += HandleModelStateChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModel()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<SevenDayModel>().StateChanged -= HandleModelStateChanged;
            m_isSubscribed = false;
        }

        private void HandleModelStateChanged()
        {
            RefreshView();
        }

        private void RefreshView()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            CancelIconLoading();
            m_loadCts = new CancellationTokenSource();
            CancellationToken token = m_loadCts.Token;
            int version = m_loadVersion;

            SevenDayModel sevenDayModel = ModelManager.Instance.Get<SevenDayModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            IReadOnlyList<SevenDayEntrySnapshot> entries = sevenDayModel.GetEntries();

            if (View.TmpSubtitle != null)
            {
                string day7RewardName = ResolveDay7RewardDisplayName(entries, inventoryModel);
                View.TmpSubtitle.text =
                    $"累计登录领好礼 · 第5天送<color=#C93310>十连抽</color>，第7天送<color=#146BD6>{day7RewardName}</color>！";
            }

            GameObject templateGo = View.GoRewardItemTemplate;
            if (templateGo == null)
            {
                Transform fallback = View.transform.Find("SafeAreaContent/MainPanel/go_RewardItemTemplate");
                templateGo = fallback != null ? fallback.gameObject : null;
            }

            if (templateGo != null && templateGo.activeSelf)
            {
                templateGo.SetActive(false);
            }

            RewardPopupCardItem itemTemplate = templateGo != null
                ? templateGo.GetComponent<RewardPopupCardItem>()
                : null;
            if (itemTemplate == null)
            {
                AlloyDebug.Error("[SevenDayUI] 缺少通用奖励模板 go_RewardItemTemplate 或 RewardPopupCardItem 组件。");
            }

            // 按 Day 编号精准匹配每行横向卡片、动态填充通用 RewardItem 并刷新左侧进度条。
            int highestUnlockedDay = 1;
            for (int index = 0; index < entries.Count; index++)
            {
                SevenDayEntrySnapshot entry = entries[index];
                if (entry.Status != ESevenDayStatus.Locked && entry.Day > highestUnlockedDay)
                {
                    highestUnlockedDay = entry.Day;
                }

                SevenDayCardItem card = FindCardByDay(entry.Day);
                if (card == null)
                {
                    continue;
                }

                card.BindState(entry, $"第{entry.Day}天");
                PopulateRowRewardItems(card, itemTemplate, entry, inventoryModel, version, token);
            }

            RefreshTimelineFill(highestUnlockedDay);
            RefreshBottomClaimButton(sevenDayModel, entries);
        }

        private void PopulateRowRewardItems(
            SevenDayCardItem rowCard,
            RewardPopupCardItem itemTemplate,
            SevenDayEntrySnapshot entry,
            InventoryModel inventoryModel,
            int loadVersion,
            CancellationToken token)
        {
            rowCard.RecycleRewardItems();
            if (itemTemplate == null)
            {
                return;
            }

            // 1. 主奖励通用 Item。
            ERewardDisplayKind mainKind = entry.MainRewardType == EGachaRewardType.Equipment
                ? ERewardDisplayKind.Equipment
                : ERewardDisplayKind.Item;
            EEquipmentQuality mainQuality = mainKind == ERewardDisplayKind.Equipment
                ? ResolveEquipmentQuality(entry.MainTargetID)
                : EEquipmentQuality.Green;
            RewardPopupEntry mainPopupEntry = new RewardPopupEntry(
                mainKind,
                entry.MainTargetID,
                entry.MainCount,
                mainKind == ERewardDisplayKind.Equipment,
                mainQuality);
            BindSingleRewardItem(rowCard, itemTemplate, mainPopupEntry, inventoryModel, loadVersion, token);

            // 2. 副奖励通用 Item（有配置时自动横向追加）。
            if (entry.SubItemID > 0 && entry.SubItemCount > 0)
            {
                RewardPopupEntry subPopupEntry = new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    entry.SubItemID,
                    entry.SubItemCount,
                    false,
                    EEquipmentQuality.Green);
                BindSingleRewardItem(rowCard, itemTemplate, subPopupEntry, inventoryModel, loadVersion, token);
            }

            rowCard.RebuildRewardLayout();
        }

        private void BindSingleRewardItem(
            SevenDayCardItem rowCard,
            RewardPopupCardItem itemTemplate,
            RewardPopupEntry popupEntry,
            InventoryModel inventoryModel,
            int loadVersion,
            CancellationToken token)
        {
            RewardPopupCardItem item = rowCard.AcquireRewardItem(itemTemplate);
            if (item == null)
            {
                return;
            }

            string displayName = popupEntry.Kind == ERewardDisplayKind.Equipment
                ? (inventoryModel != null
                    ? inventoryModel.GetEquipmentDisplayName(popupEntry.TargetID)
                    : "装备")
                : (inventoryModel != null
                    ? inventoryModel.GetDisplayName(popupEntry.TargetID)
                    : "道具");
            Sprite frameSprite = ResolveFrameSprite(popupEntry);
            item.Bind(popupEntry, displayName, popupEntry.Count, frameSprite);
            if (popupEntry.HasQualityFrame)
            {
                item.SetNameColor(ResolveQualityNameColor(popupEntry.Quality));
            }
            else
            {
                item.ResetNameColor();
            }

            LoadRewardItemIconAsync(item, popupEntry, loadVersion, token).Forget();
        }

        private async UniTaskVoid LoadRewardItemIconAsync(
            RewardPopupCardItem item,
            RewardPopupEntry popupEntry,
            int loadVersion,
            CancellationToken token)
        {
            try
            {
                CurrencyIconLoadResult result = popupEntry.Kind == ERewardDisplayKind.Equipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(popupEntry.TargetID, token)
                    : await CurrencyIconCache.LoadItemIconAsync(popupEntry.TargetID, token);
                if (token.IsCancellationRequested || loadVersion != m_loadVersion || item == null)
                {
                    return;
                }

                item.SetIconSprite(result.Sprite, result.IsFallback);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void RefreshTimelineFill(int highestUnlockedDay)
        {
            if (View.ImgTimelineFill == null)
            {
                return;
            }

            // 7 行高度统一为 230、间距 16（步进 246，总跨度 1476），进度按 6 等分精准对齐各节点中心。
            float clamped = ComputeTimelineProgress(highestUnlockedDay);
            RectTransform fillRect = View.ImgTimelineFill.rectTransform;
            fillRect.anchorMin = new Vector2(0f, 1f - clamped);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.offsetMin = new Vector2(3f, 0f);
            fillRect.offsetMax = new Vector2(-3f, 0f);
            View.ImgTimelineFill.gameObject.SetActive(clamped > 0.001f);
        }

        private void ScrollToFocusDay()
        {
            if (ModelManager.Instance == null || View.RtDayGrid == null)
            {
                return;
            }

            if (!(View.RtDayGrid.parent is RectTransform contentRect))
            {
                return;
            }

            ScrollRect scrollRect = contentRect.GetComponentInParent<ScrollRect>();
            RectTransform viewportRect = scrollRect != null && scrollRect.viewport != null
                ? scrollRect.viewport
                : contentRect.parent as RectTransform;
            if (viewportRect == null)
            {
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(viewportRect);
            float contentHeight = contentRect.rect.height;
            float viewportHeight = viewportRect.rect.height;
            float maxScrollY = Mathf.Max(0f, contentHeight - viewportHeight);
            if (maxScrollY <= 0.01f)
            {
                contentRect.anchoredPosition = Vector2.zero;
                return;
            }

            // 优先定位当前可领天数；无待领项时定位最高已解锁天数，使第 6~7 天打开即完整落在可见区域内。
            int focusDay = ResolveFocusDay();
            SevenDayCardItem targetCard = FindCardByDay(focusDay);
            float targetScrollY = 0f;
            if (targetCard != null && targetCard.transform is RectTransform rowRect)
            {
                float rowCenterFromTop = -rowRect.anchoredPosition.y;
                targetScrollY = Mathf.Clamp(rowCenterFromTop - (viewportHeight * 0.5f), 0f, maxScrollY);
            }

            if (scrollRect != null)
            {
                scrollRect.StopMovement();
            }

            contentRect.anchoredPosition = new Vector2(0f, targetScrollY);
        }

        private int ResolveFocusDay()
        {
            SevenDayModel sevenDayModel = ModelManager.Instance.Get<SevenDayModel>();
            int nextClaimableDay = sevenDayModel.GetNextClaimableDay();
            if (nextClaimableDay > 0)
            {
                return nextClaimableDay;
            }

            IReadOnlyList<SevenDayEntrySnapshot> entries = sevenDayModel.GetEntries();
            int highestUnlockedDay = 1;
            for (int index = 0; index < entries.Count; index++)
            {
                SevenDayEntrySnapshot entry = entries[index];
                if (entry.Status != ESevenDayStatus.Locked && entry.Day > highestUnlockedDay)
                {
                    highestUnlockedDay = entry.Day;
                }
            }

            return highestUnlockedDay;
        }

        private static float ComputeTimelineProgress(int highestUnlockedDay)
        {
            int clampedDay = Mathf.Clamp(highestUnlockedDay, 1, 7);
            return (clampedDay - 1) / 6f;
        }

        private void RefreshBottomClaimButton(
            SevenDayModel sevenDayModel,
            IReadOnlyList<SevenDayEntrySnapshot> entries)
        {
            int nextClaimableDay = sevenDayModel.GetNextClaimableDay();
            bool hasClaimable = nextClaimableDay > 0;

            if (View.BtnClaim != null)
            {
                View.BtnClaim.interactable = hasClaimable;
            }

            if (View.TmpClaimLabel != null)
            {
                if (hasClaimable)
                {
                    View.TmpClaimLabel.text = $"领取第 {nextClaimableDay} 天";
                }
                else
                {
                    bool allClaimed = AreAllDaysClaimed(entries);
                    View.TmpClaimLabel.text = allClaimed ? "已全部领取" : "今日已领取";
                }
            }
        }

        private static bool AreAllDaysClaimed(IReadOnlyList<SevenDayEntrySnapshot> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return false;
            }

            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Status != ESevenDayStatus.Claimed)
                {
                    return false;
                }
            }

            return true;
        }

        private SevenDayCardItem FindCardByDay(int day)
        {
            for (int index = 0; index < m_cardItems.Count; index++)
            {
                SevenDayCardItem card = m_cardItems[index];
                if (card != null && card.DayIndex == day)
                {
                    return card;
                }
            }

            return null;
        }

        private Sprite ResolveFrameSprite(RewardPopupEntry entry)
        {
            if (!entry.HasQualityFrame)
            {
                return m_slotGraySprite;
            }

            switch (entry.Quality)
            {
                case EEquipmentQuality.Purple:
                    return m_slotPurpleSprite ?? m_slotGraySprite;
                case EEquipmentQuality.Blue:
                    return m_slotBlueSprite ?? m_slotGraySprite;
                case EEquipmentQuality.Green:
                    return m_slotGreenSprite ?? m_slotGraySprite;
                default:
                    return m_slotGraySprite;
            }
        }

        private static Color ResolveQualityNameColor(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple:
                    return m_purpleEquipmentNameColor;
                case EEquipmentQuality.Blue:
                    return m_blueEquipmentNameColor;
                default:
                    return m_greenEquipmentNameColor;
            }
        }

        private async UniTask EnsureFrameSpritesLoadedAsync(CancellationToken cancellationToken)
        {
            // EquipmentUI 品质底框按 SpriteAtlas 收集，统一经 CurrencyIconCache 按图集解析子精灵。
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
        }

        private void ClearFrameSprites()
        {
            m_slotGraySprite = null;
            m_slotGreenSprite = null;
            m_slotBlueSprite = null;
            m_slotPurpleSprite = null;
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }

        private void HandleClaimClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            int targetDay = ModelManager.Instance.Get<SevenDayModel>().GetNextClaimableDay();
            if (targetDay > 0)
            {
                TryClaimDay(targetDay);
            }
        }

        private void HandleDayCardClicked(int day)
        {
            TryClaimDay(day);
        }

        private void HandleRewardItemClicked(RewardPopupEntry entry)
        {
            if (m_isOpeningDetail || UIManager.Instance == null || entry.TargetID <= 0)
            {
                return;
            }

            OpenItemDetailAsync(entry).Forget();
        }

        private async UniTaskVoid OpenItemDetailAsync(RewardPopupEntry entry)
        {
            m_isOpeningDetail = true;
            try
            {
                ItemDetailPopupUIData data = entry.Kind == ERewardDisplayKind.Equipment
                    ? ItemDetailPopupUIData.ForEquipmentPreview(entry.TargetID)
                    : ItemDetailPopupUIData.ForItem(entry.TargetID);
                await UIManager.Instance.OpenAsync(GameUI.ItemDetailPopupUI, data);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[SevenDayUI] 打开物品详情弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningDetail = false;
            }
        }

        private void TryClaimDay(int day)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SevenDayModel sevenDayModel = ModelManager.Instance.Get<SevenDayModel>();
            SevenDayClaimResult result = sevenDayModel.TryClaimDay(day);
            if (!result.Succeeded)
            {
                return;
            }

            OpenRewardPopupAsync(result).Forget();
        }

        private async UniTaskVoid OpenRewardPopupAsync(SevenDayClaimResult result)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(2);
            ERewardDisplayKind mainKind = result.MainRewardType == EGachaRewardType.Equipment
                ? ERewardDisplayKind.Equipment
                : ERewardDisplayKind.Item;
            EEquipmentQuality mainQuality = mainKind == ERewardDisplayKind.Equipment
                ? ResolveEquipmentQuality(result.MainTargetID)
                : EEquipmentQuality.Green;
            entries.Add(new RewardPopupEntry(
                mainKind,
                result.MainTargetID,
                result.MainCount,
                mainKind == ERewardDisplayKind.Equipment,
                mainQuality));

            if (result.SubItemID > 0 && result.SubItemCount > 0)
            {
                entries.Add(new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    result.SubItemID,
                    result.SubItemCount,
                    false,
                    EEquipmentQuality.Green));
            }

            try
            {
                RewardPopupUIData popupData = new RewardPopupUIData(
                    entries,
                    "恭喜获得",
                    $"第 {result.Day} 天签到奖励");
                await UIManager.Instance.OpenAsync(GameUI.RewardPopupUI, popupData);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[SevenDayUI] 打开恭喜获得弹窗失败：{exception}");
            }
        }

        private static EEquipmentQuality ResolveEquipmentQuality(int equipmentConfigID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return EEquipmentQuality.Blue;
            }

            EquipmentConfig config = GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(equipmentConfigID);
            return config != null ? config.Quality : EEquipmentQuality.Blue;
        }

        private static string ResolveDay7RewardDisplayName(
            IReadOnlyList<SevenDayEntrySnapshot> entries,
            InventoryModel inventoryModel)
        {
            if (entries != null)
            {
                for (int index = 0; index < entries.Count; index++)
                {
                    SevenDayEntrySnapshot entry = entries[index];
                    if (entry.Day != 7)
                    {
                        continue;
                    }

                    if (inventoryModel != null)
                    {
                        return entry.MainRewardType == EGachaRewardType.Equipment
                            ? inventoryModel.GetEquipmentDisplayName(entry.MainTargetID)
                            : inventoryModel.GetDisplayName(entry.MainTargetID);
                    }
                }
            }

            return "冰霜十字弓";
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
    }
}
