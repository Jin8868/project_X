using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Ads;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 战斗胜利结算界面控制器，负责使用通用奖励卡片展示本关通关奖励，并支持点击查看道具详情、返回主界面与双倍领取。
    /// </summary>
    public sealed class VictoryUIController : UIController<VictoryUIView>
    {
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 普通道具默认底框地址。
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿色品质底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝色品质底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫色品质底框地址。

        private readonly List<RewardPopupCardItem> m_activeRewardCards =
            new List<RewardPopupCardItem>(); // 当前正在展示的通用奖励卡片列表。

        private readonly Stack<RewardPopupCardItem> m_pooledRewardCards =
            new Stack<RewardPopupCardItem>(); // 回收复用的通用奖励卡片对象池。

        private readonly List<RewardPopupEntry> m_rewardEntries =
            new List<RewardPopupEntry>(); // 本次结算对应的通用奖励条目缓冲。

        private int m_loadVersion; // 异步图标与底框加载版本号，防止旧任务写回过期卡片。
        private bool m_isOpeningDetail; // 是否正在异步打开通用物品详情弹窗。
        private CancellationTokenSource m_loadCts; // 当前打开周期内的异步图标加载取消源。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnReturn?.onClick.AddListener(HandleReturnClicked);
            View.AdbtnDoubleReward?.AddListener(HandleDoubleRewardAdFinished);
            if (View.GoRewardItemTemplate != null)
            {
                View.GoRewardItemTemplate.SetActive(false);
            }
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(UIEmptyData data)
        {
            RefreshRewards();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            RefreshRewards();
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(
            CancellationToken cancellationToken)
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
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelLoading();
            RecycleAllRewardCards();
            m_rewardEntries.Clear();
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(
            CancellationToken cancellationToken)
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
            CancelLoading();
            DestroyAllRewardCards();
            m_rewardEntries.Clear();
            View.BtnReturn?.onClick.RemoveListener(HandleReturnClicked);
            View.AdbtnDoubleReward?.RemoveListener(HandleDoubleRewardAdFinished);
        }

        private void RefreshRewards()
        {
            CancelLoading();
            RecycleAllRewardCards();
            m_rewardEntries.Clear();

            GameObject templateObject = View.GoRewardItemTemplate;
            RectTransform listRoot = View.RtRewardList;
            if (templateObject == null || listRoot == null)
            {
                return;
            }

            // 隐藏模板节点，并从战斗结算上下文收集待展示的通用奖励条目。
            templateObject.SetActive(false);
            RewardPopupCardItem templateCard = templateObject.GetComponent<RewardPopupCardItem>();
            if (templateCard == null)
            {
                AlloyDebug.Error("[VictoryUI] go_RewardItemTemplate 缺少 RewardPopupCardItem 组件。");
                return;
            }

            IReadOnlyList<ItemReward> rewards = BattleFlowManager.Instance.Context.PendingRewards;
            RefreshDoubleRewardButtonState();
            if (rewards == null || rewards.Count == 0)
            {
                return;
            }

            int multiplier = BattleFlowManager.Instance.Context.HasClaimedDoubleVictoryRewards ? 2 : 1;
            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;

            for (int index = 0; index < rewards.Count; index++)
            {
                ItemReward reward = rewards[index];
                if (reward == null || reward.ItemId <= 0 || reward.Count <= 0)
                {
                    continue;
                }

                bool isPurpleFragment = reward.ItemId == GameDefine.ItemID.PURPLEFRAGMENT;
                int displayCount = reward.Count * multiplier;
                RewardPopupEntry entry = new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    reward.ItemId,
                    displayCount,
                    isPurpleFragment,
                    isPurpleFragment ? EEquipmentQuality.Purple : EEquipmentQuality.Green);
                m_rewardEntries.Add(entry);

                RewardPopupCardItem card = AcquireRewardCard(templateCard, listRoot);
                card.gameObject.name = $"RewardItem_{index}_{entry.TargetID}";
                card.transform.SetAsLastSibling();

                string displayName = ResolveDisplayName(entry, inventoryModel);
                card.Bind(entry, displayName, entry.Count, null);
                card.gameObject.SetActive(true);
                m_activeRewardCards.Add(card);
            }

            LoadAllRewardVisuals();
        }

        private RewardPopupCardItem AcquireRewardCard(
            RewardPopupCardItem template,
            RectTransform listRoot)
        {
            if (m_pooledRewardCards.Count > 0)
            {
                return m_pooledRewardCards.Pop();
            }

            RewardPopupCardItem created = UnityEngine.Object.Instantiate(template, listRoot);
            created.Clicked += HandleRewardCardClicked;
            return created;
        }

        private void RecycleAllRewardCards()
        {
            for (int index = m_activeRewardCards.Count - 1; index >= 0; index--)
            {
                RewardPopupCardItem card = m_activeRewardCards[index];
                if (card != null)
                {
                    card.gameObject.SetActive(false);
                    m_pooledRewardCards.Push(card);
                }
            }

            m_activeRewardCards.Clear();
        }

        private void DestroyAllRewardCards()
        {
            for (int index = 0; index < m_activeRewardCards.Count; index++)
            {
                RewardPopupCardItem card = m_activeRewardCards[index];
                if (card != null)
                {
                    card.Clicked -= HandleRewardCardClicked;
                    UnityEngine.Object.Destroy(card.gameObject);
                }
            }

            m_activeRewardCards.Clear();

            while (m_pooledRewardCards.Count > 0)
            {
                RewardPopupCardItem card = m_pooledRewardCards.Pop();
                if (card != null)
                {
                    card.Clicked -= HandleRewardCardClicked;
                    UnityEngine.Object.Destroy(card.gameObject);
                }
            }
        }

        private void LoadAllRewardVisuals()
        {
            if (m_activeRewardCards.Count == 0)
            {
                return;
            }

            m_loadVersion++;
            m_loadCts = new CancellationTokenSource();
            int version = m_loadVersion;
            CancellationToken token = m_loadCts.Token;

            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;

            for (int index = 0;
                index < m_activeRewardCards.Count && index < m_rewardEntries.Count;
                index++)
            {
                RewardPopupCardItem card = m_activeRewardCards[index];
                RewardPopupEntry entry = m_rewardEntries[index];
                string displayName = ResolveDisplayName(entry, inventoryModel);
                LoadSingleCardVisualsAsync(card, entry, displayName, version, token).Forget();
            }
        }

        private async UniTaskVoid LoadSingleCardVisualsAsync(
            RewardPopupCardItem card,
            RewardPopupEntry entry,
            string displayName,
            int version,
            CancellationToken cancellationToken)
        {
            if (card == null)
            {
                return;
            }

            try
            {
                string frameAddress = ResolveFrameAddress(entry);
                Sprite frameSprite = await CurrencyIconCache.TryLoadSpriteAsync(
                    frameAddress,
                    cancellationToken);
                CurrencyIconLoadResult iconResult = entry.Kind == ERewardDisplayKind.Equipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(
                        entry.TargetID,
                        cancellationToken)
                    : await CurrencyIconCache.LoadItemIconAsync(
                        entry.TargetID,
                        cancellationToken);

                if (cancellationToken.IsCancellationRequested
                    || version != m_loadVersion
                    || card == null)
                {
                    return;
                }

                card.Bind(entry, displayName, entry.Count, frameSprite);
                card.SetIconSprite(iconResult.Sprite, iconResult.IsFallback);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelLoading()
        {
            m_loadVersion++;
            if (m_loadCts != null)
            {
                m_loadCts.Cancel();
                m_loadCts.Dispose();
                m_loadCts = null;
            }
        }

        private static string ResolveDisplayName(
            RewardPopupEntry entry,
            InventoryModel inventoryModel)
        {
            if (!string.IsNullOrEmpty(entry.CustomName))
            {
                return entry.CustomName;
            }

            if (inventoryModel == null)
            {
                return entry.Kind == ERewardDisplayKind.Equipment
                    ? $"装备{entry.TargetID}"
                    : $"道具{entry.TargetID}";
            }

            return entry.Kind == ERewardDisplayKind.Equipment
                ? inventoryModel.GetEquipmentDisplayName(entry.TargetID)
                : inventoryModel.GetDisplayName(entry.TargetID);
        }

        private static string ResolveFrameAddress(RewardPopupEntry entry)
        {
            if (entry.Kind == ERewardDisplayKind.Item && !entry.HasQualityFrame)
            {
                return SLOTGRAYLOCATION;
            }

            EEquipmentQuality quality = entry.Quality;
            if (entry.Kind == ERewardDisplayKind.Equipment
                && !entry.HasQualityFrame
                && ModelManager.Instance != null)
            {
                quality = ModelManager.Instance.Get<InventoryModel>()
                    .GetEquipmentQuality(entry.TargetID);
            }

            switch (quality)
            {
                case EEquipmentQuality.Purple:
                    return SLOTPURPLELOCATION;
                case EEquipmentQuality.Blue:
                    return SLOTBLUELOCATION;
                default:
                    return SLOTGREENLOCATION;
            }
        }

        private void HandleRewardCardClicked(RewardPopupEntry entry)
        {
            OpenItemDetailAsync(entry).Forget();
        }

        private async UniTaskVoid OpenItemDetailAsync(RewardPopupEntry entry)
        {
            if (m_isOpeningDetail || UIManager.Instance == null || entry.TargetID <= 0)
            {
                return;
            }

            ItemDetailPopupUIData detailData = entry.Kind == ERewardDisplayKind.Equipment
                ? ItemDetailPopupUIData.ForEquipmentPreview(entry.TargetID)
                : ItemDetailPopupUIData.ForItem(entry.TargetID);

            m_isOpeningDetail = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.ItemDetailPopupUI, detailData);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[VictoryUI] 打开奖励详情弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningDetail = false;
            }
        }

        private void RefreshDoubleRewardButtonState()
        {
            BattleContext context = BattleFlowManager.Instance.Context;
            bool hasRewards = context.PendingRewards != null && context.PendingRewards.Count > 0;
            bool canDouble = hasRewards && !context.HasClaimedDoubleVictoryRewards && !context.IsTrainingSandbox;
            if (View.AdbtnDoubleReward != null)
            {
                View.AdbtnDoubleReward.SetVisible(canDouble);
                View.AdbtnDoubleReward.Interactable = canDouble && !View.AdbtnDoubleReward.IsPlaying;
            }
        }

        private void HandleReturnClicked()
        {
            if (View.AdbtnDoubleReward != null && View.AdbtnDoubleReward.IsPlaying)
            {
                return;
            }

            BattleFlowManager.Instance.ConfirmExitResult();
        }

        private void HandleDoubleRewardAdFinished(bool isCompleted)
        {
            if (isCompleted)
            {
                GrantDoubleRewardsAndRefresh();
                return;
            }

            RefreshDoubleRewardButtonState();
        }

        private void GrantDoubleRewardsAndRefresh()
        {
            BattleContext context = BattleFlowManager.Instance.Context;
            if (context.HasClaimedDoubleVictoryRewards)
            {
                RefreshDoubleRewardButtonState();
                return;
            }

            context.HasClaimedDoubleVictoryRewards = true;
            // 基础 1 倍已在进入结算状态时发放入包，此处看视频额外补发 1 倍（无每日次数限制）。
            IReadOnlyList<ItemReward> rewards = context.PendingRewards;
            if (rewards != null && ModelManager.Instance != null)
            {
                InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
                for (int index = 0; index < rewards.Count; index++)
                {
                    ItemReward reward = rewards[index];
                    if (reward != null && reward.ItemId > 0 && reward.Count > 0)
                    {
                        inventoryModel.AddItem(reward.ItemId, reward.Count);
                    }
                }
            }

            RefreshRewards();
        }
    }
}
