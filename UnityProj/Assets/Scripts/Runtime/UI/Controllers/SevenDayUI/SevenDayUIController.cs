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
    /// 七日登录签到界面控制器：展示 7 天登录奖励（不含视频双倍）、高亮当前可领天数、点击直接领奖并弹出恭喜获得。
    /// </summary>
    public sealed class SevenDayUIController : UIController<SevenDayUIView>
    {
        private readonly List<SevenDayCardItem> m_cardItems =
            new List<SevenDayCardItem>(7); // 预制体中第 1~7 天的全部卡片组件引用。

        private CancellationTokenSource m_loadCts; // 图标异步加载取消源。
        private bool m_isSubscribed; // 是否已订阅 SevenDayModel 状态事件。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnClaim?.onClick.AddListener(HandleClaimClicked);
            CacheCardItems();
        }

        protected override UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化全部 7 天卡片与领取按钮状态。
        protected override void OnInitData(UIEmptyData data)
        {
            SubscribeModel();
            RefreshView();
        }

        protected override void OnRefresh(UIEmptyData data)
        {
            SubscribeModel();
            RefreshView();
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

        // Controller 彻底释放时解绑全部按钮与卡片点击监听。
        protected override void OnDispose()
        {
            CancelIconLoading();
            UnsubscribeModel();
            for (int index = 0; index < m_cardItems.Count; index++)
            {
                if (m_cardItems[index] != null)
                {
                    m_cardItems[index].Clicked -= HandleDayCardClicked;
                }
            }

            m_cardItems.Clear();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnClaim?.onClick.RemoveListener(HandleClaimClicked);
        }

        private void CacheCardItems()
        {
            m_cardItems.Clear();
            if (View.RtDayGrid != null)
            {
                int childCount = View.RtDayGrid.childCount;
                for (int index = 0; index < childCount; index++)
                {
                    SevenDayCardItem card = View.RtDayGrid.GetChild(index).GetComponent<SevenDayCardItem>();
                    RegisterCard(card);
                }
            }

            if (View.GoDay7Card != null)
            {
                RegisterCard(View.GoDay7Card.GetComponent<SevenDayCardItem>());
            }
        }

        private void RegisterCard(SevenDayCardItem card)
        {
            if (card == null)
            {
                return;
            }

            card.Clicked += HandleDayCardClicked;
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

            SevenDayModel sevenDayModel = ModelManager.Instance.Get<SevenDayModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            IReadOnlyList<SevenDayEntrySnapshot> entries = sevenDayModel.GetEntries();

            if (View.TmpSubtitle != null)
            {
                View.TmpSubtitle.text = "累计登录领好礼 · 第5天送十连抽，第7天送蓝武！";
            }

            // 按 Day 编号精准匹配每张卡片并异步加载主副奖励图标。
            for (int index = 0; index < entries.Count; index++)
            {
                SevenDayEntrySnapshot entry = entries[index];
                SevenDayCardItem card = FindCardByDay(entry.Day);
                if (card == null)
                {
                    continue;
                }

                string dayTitle = entry.Day == 7 ? "第7天终极豪礼" : $"第{entry.Day}天";
                string mainLabel = FormatMainLabel(entry, inventoryModel);
                string subLabel = FormatSubLabel(entry, inventoryModel);
                string badgeText = ResolveHighlightBadgeText(entry);
                card.Bind(entry, dayTitle, mainLabel, subLabel, badgeText);
                LoadCardIconsAsync(card, entry, token).Forget();
            }

            RefreshBottomClaimButton(sevenDayModel, entries);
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

        private static string FormatMainLabel(SevenDayEntrySnapshot entry, InventoryModel inventoryModel)
        {
            if (entry.MainRewardType == EGachaRewardType.Equipment)
            {
                string equipName = inventoryModel != null
                    ? inventoryModel.GetEquipmentDisplayName(entry.MainTargetID)
                    : "蓝色装备";
                return entry.Day == 7 ? $"{equipName} ×{entry.MainCount}" : $"×{entry.MainCount}";
            }

            return $"×{entry.MainCount}";
        }

        private static string FormatSubLabel(SevenDayEntrySnapshot entry, InventoryModel inventoryModel)
        {
            if (entry.SubItemID <= 0 || entry.SubItemCount <= 0)
            {
                return string.Empty;
            }

            string subName = inventoryModel != null
                ? inventoryModel.GetDisplayName(entry.SubItemID)
                : "奖励";
            string prefix = entry.Day == 7 ? "附赠 " : string.Empty;
            return $"{prefix}{subName}×{entry.SubItemCount}";
        }

        private static string ResolveHighlightBadgeText(SevenDayEntrySnapshot entry)
        {
            if (entry.Day == 3)
            {
                return "防具大奖";
            }

            if (entry.Day == 5)
            {
                return "十连豪礼";
            }

            return string.Empty;
        }

        private static async UniTaskVoid LoadCardIconsAsync(
            SevenDayCardItem card,
            SevenDayEntrySnapshot entry,
            CancellationToken token)
        {
            if (card == null)
            {
                return;
            }

            try
            {
                CurrencyIconLoadResult mainResult = entry.MainRewardType == EGachaRewardType.Equipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(entry.MainTargetID, token)
                    : await CurrencyIconCache.LoadItemIconAsync(entry.MainTargetID, token);
                Sprite subSprite = null;
                if (entry.SubItemID > 0)
                {
                    CurrencyIconLoadResult subResult =
                        await CurrencyIconCache.LoadItemIconAsync(entry.SubItemID, token);
                    subSprite = subResult.Sprite;
                }

                if (!token.IsCancellationRequested && card != null)
                {
                    card.SetIcons(mainResult.Sprite, subSprite);
                }
            }
            catch (OperationCanceledException)
            {
            }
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

            int nextDay = ModelManager.Instance.Get<SevenDayModel>().GetNextClaimableDay();
            if (nextDay > 0)
            {
                ClaimDay(nextDay);
            }
        }

        private void HandleDayCardClicked(int day)
        {
            ClaimDay(day);
        }

        private void ClaimDay(int day)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SevenDayClaimResult result = ModelManager.Instance.Get<SevenDayModel>().TryClaimDay(day);
            if (!result.Succeeded)
            {
                return;
            }

            OpenClaimRewardPopupAsync(result).Forget();
        }

        private static async UniTaskVoid OpenClaimRewardPopupAsync(SevenDayClaimResult result)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(2);
            if (result.MainTargetID > 0 && result.MainCount > 0)
            {
                ERewardDisplayKind kind = result.MainRewardType == EGachaRewardType.Equipment
                    ? ERewardDisplayKind.Equipment
                    : ERewardDisplayKind.Item;
                EEquipmentQuality quality = kind == ERewardDisplayKind.Equipment
                    ? EEquipmentQuality.Blue
                    : EEquipmentQuality.Green;
                entries.Add(new RewardPopupEntry(
                    kind,
                    result.MainTargetID,
                    result.MainCount,
                    kind == ERewardDisplayKind.Equipment,
                    quality));
            }

            if (result.SubItemID > 0 && result.SubItemCount > 0)
            {
                entries.Add(new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    result.SubItemID,
                    result.SubItemCount));
            }

            if (entries.Count == 0)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.RewardPopupUI,
                    new RewardPopupUIData(entries, "签到成功", $"已领取第 {result.Day} 天登录奖励"));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[SevenDayUI] 打开签到奖励弹窗失败：{exception}");
            }
        }

        private void CancelIconLoading()
        {
            if (m_loadCts != null)
            {
                if (!m_loadCts.IsCancellationRequested)
                {
                    m_loadCts.Cancel();
                }

                m_loadCts.Dispose();
                m_loadCts = null;
            }
        }
    }
}
