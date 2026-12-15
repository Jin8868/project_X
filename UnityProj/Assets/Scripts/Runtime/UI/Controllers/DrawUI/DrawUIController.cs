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
    /// 抽卡盲盒界面控制器，负责盲盒券/钻石抽卡、广告免费抽、保底展示、框架动画演出与主导航切换。
    /// </summary>
    public sealed class DrawUIController : UIController<DrawUIView>
    {
        private readonly List<GachaRewardEntry> m_pendingPopupRewards =
            new List<GachaRewardEntry>(); // 开盒演出结束后待交由通用恭喜获得弹窗展示的奖励缓存。
        private readonly List<RedDotViewHandle> m_redDotHandles =
            new List<RedDotViewHandle>(5); // 抽卡界面按钮及底部页签的全部红点视图句柄。

        private bool m_isSwitchingTab; // 是否正处于底部页签切换过程中。
        private bool m_isProcessingDraw; // 是否正处于广告等待、图标准备或开盒演出锁定状态。
        private bool m_isSubscribed; // 是否已订阅背包与卡池状态变更事件。
        private bool m_isOpeningSupply; // 是否正在打开货币补给弹窗，防止连点重入。
        private int m_singleIconLoadVersion; // 单抽消耗图标异步加载版本号，防止旧回调覆盖。
        private int m_tenIconLoadVersion; // 十连消耗图标异步加载版本号，防止旧回调覆盖。
        private int m_singleDisplayedIconItemID; // 单抽按钮当前已展示的消耗道具 ID。
        private int m_tenDisplayedIconItemID; // 十连按钮当前已展示的消耗道具 ID。
        private CancellationTokenSource m_asyncCts; // 本次界面打开周期内的异步取消令牌源。
        private CurrencyHeaderWidget m_currencyHeader; // 抽卡界面顶部通用货币栏组件引用。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            m_currencyHeader = View.GoCurrencyHeader != null
                ? View.GoCurrencyHeader.GetComponent<CurrencyHeaderWidget>()
                : null;

            // 注册框架动效帧事件音效、跳过开盒、开盒结束弹窗回调、四类抽卡按钮与底部导航页签。
            View.SkipRevealButton?.onClick.AddListener(View.SkipRemainingReveals);
            View.RevealSequenceCompleted += HandleRevealSequenceCompleted;
            View.AnimationEventReceived += View.PlayRevealSound;
            View.BtnDraw1?.onClick.AddListener(HandleDraw1Clicked);
            View.BtnDraw10?.onClick.AddListener(HandleDraw10Clicked);
            View.AdbtnFreeDraw1?.AddListener(HandleFreeDraw1AdFinished);
            View.AdbtnFreeDraw10?.AddListener(HandleFreeDraw10AdFinished);
            View.BtnTabHome?.onClick.AddListener(HandleTabHomeClicked);
            View.BtnTabEquipment?.onClick.AddListener(HandleTabEquipmentClicked);

            // 挂载底部导航页签、盲盒券单抽与今日免费广告单抽红点视图。
            MountRedDot(RedDotPaths.HOME, View.RtTabHomeRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.DRAW, View.RtTabDrawRedDot, ERedDotStyle.Exclamation);
            MountRedDot(RedDotPaths.EQUIPMENT, View.RtTabEquipmentRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.DRAWTICKET, GameRedDot.FindMount(View.BtnDraw1), ERedDotStyle.Number);
            MountRedDot(RedDotPaths.DRAWFREEADSINGLE, GameRedDot.FindMount(View.AdbtnFreeDraw1), ERedDotStyle.Dot);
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
            m_isSwitchingTab = false;
            m_isProcessingDraw = false;
            m_isOpeningSupply = false;
            m_singleDisplayedIconItemID = 0;
            m_tenDisplayedIconItemID = 0;
            ResetAsyncToken();
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Draw);
            SubscribeModels();
            RefreshBannerView(true);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Draw);
            SubscribeModels();
            RefreshBannerView(false);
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

        // 界面从暂停状态恢复时调用（如从钻石补给弹窗返回后立即刷新消耗状态）。
        protected override void OnResume()
        {
            RefreshBannerView(false);
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelAsyncOperations();
            UnsubscribeModels();
            m_pendingPopupRewards.Clear();
            m_isProcessingDraw = false;
            m_isOpeningSupply = false;
            View.CancelDrawResult();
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
            CancelAsyncOperations();
            UnsubscribeModels();
            ReleaseAllRedDots();
            m_pendingPopupRewards.Clear();
            View.SkipRevealButton?.onClick.RemoveListener(View.SkipRemainingReveals);
            View.RevealSequenceCompleted -= HandleRevealSequenceCompleted;
            View.AnimationEventReceived -= View.PlayRevealSound;
            View.BtnDraw1?.onClick.RemoveListener(HandleDraw1Clicked);
            View.BtnDraw10?.onClick.RemoveListener(HandleDraw10Clicked);
            View.AdbtnFreeDraw1?.RemoveListener(HandleFreeDraw1AdFinished);
            View.AdbtnFreeDraw10?.RemoveListener(HandleFreeDraw10AdFinished);
            View.BtnTabHome?.onClick.RemoveListener(HandleTabHomeClicked);
            View.BtnTabEquipment?.onClick.RemoveListener(HandleTabEquipmentClicked);
        }

        private void MountRedDot(string path, Transform parent, ERedDotStyle style)
        {
            RedDotViewHandle handle = GameRedDot.Instance.CreateRedDotView(path, parent, style);
            if (handle.IsValid)
            {
                m_redDotHandles.Add(handle);
            }
        }

        private void ReleaseAllRedDots()
        {
            for (int index = 0; index < m_redDotHandles.Count; index++)
            {
                GameRedDot.Instance.DeleteRedDotView(m_redDotHandles[index]);
            }

            m_redDotHandles.Clear();
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<InventoryModel>().ItemChanged += HandleItemChanged;
            ModelManager.Instance.Get<GachaModel>().BannerStateChanged += HandleBannerStateChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<InventoryModel>().ItemChanged -= HandleItemChanged;
            ModelManager.Instance.Get<GachaModel>().BannerStateChanged -= HandleBannerStateChanged;
            m_isSubscribed = false;
        }

        private void ResetAsyncToken()
        {
            CancelAsyncOperations();
            m_asyncCts = new CancellationTokenSource();
        }

        private void CancelAsyncOperations()
        {
            m_singleIconLoadVersion++;
            m_tenIconLoadVersion++;
            if (m_asyncCts != null)
            {
                m_asyncCts.Cancel();
                m_asyncCts.Dispose();
                m_asyncCts = null;
            }
        }

        private void RefreshBannerView(bool forceReloadCostIcons)
        {
            if (ModelManager.Instance == null || View == null)
            {
                return;
            }

            GachaModel gachaModel = ModelManager.Instance.Get<GachaModel>();
            GachaBannerSnapshot snapshot = gachaModel.GetBannerSnapshot(GameDefine.GachaBannerID.DEFAULT);
            if (!snapshot.IsValid)
            {
                SetAllDrawButtonsInteractable(false, false);
                return;
            }

            // 刷新 50 抽大保底进度条（九宫格遮罩裁切）与剩余抽数文案。
            View.SetGuaranteeProgress(snapshot.PityProgress);

            if (View.TmpGuaranteeRemaining != null)
            {
                View.TmpGuaranteeRemaining.text = $"再抽 {snapshot.PityRemaining} 次必得紫色装备";
            }

            // 刷新单抽与十连的价格文案及优先消耗图标（盲盒券充足时切券，不足时切钻石）。
            if (View.TmpDraw1Cost != null)
            {
                View.TmpDraw1Cost.text = CurrencyNumberFormatter.FormatAmount(snapshot.SingleDisplayCost);
            }

            if (View.TmpDraw10Cost != null)
            {
                View.TmpDraw10Cost.text = CurrencyNumberFormatter.FormatAmount(snapshot.TenDisplayCost);
            }

            RefreshCostButtonIcons(snapshot, forceReloadCostIcons);

            // 刷新免费看视频单抽剩余次数与看视频十连累计进度，明确标注“看视频”和次数。
            if (View.TmpFreeDraw1Label != null)
            {
                View.TmpFreeDraw1Label.text = snapshot.DailyAdSingleRemaining > 0
                    ? $"看视频抽1次 ({snapshot.DailyAdSingleRemaining}/{snapshot.DailyAdSingleLimit})"
                    : $"今日视频已用完 (0/{snapshot.DailyAdSingleLimit})";
            }

            if (View.TmpFreeDraw10Label != null)
            {
                View.TmpFreeDraw10Label.text =
                    $"看{snapshot.AdTenProgressTarget}次视频十连 ({snapshot.AdTenProgress}/{snapshot.AdTenProgressTarget})";
            }

            bool isBusy = m_isProcessingDraw || snapshot.IsWatchingAd || View.IsPlayingReveal;
            SetAllDrawButtonsInteractable(!isBusy, !isBusy && snapshot.DailyAdSingleRemaining > 0);
        }

        private void RefreshCostButtonIcons(GachaBannerSnapshot snapshot, bool forceReload)
        {
            if (m_asyncCts == null)
            {
                return;
            }

            CancellationToken token = m_asyncCts.Token;

            if (View.ImgDraw1CostIcon != null &&
                (forceReload || m_singleDisplayedIconItemID != snapshot.SingleDisplayItemID))
            {
                m_singleDisplayedIconItemID = snapshot.SingleDisplayItemID;
                m_singleIconLoadVersion++;
                LoadCostIconAsync(
                    View.ImgDraw1CostIcon,
                    snapshot.SingleDisplayItemID,
                    true,
                    m_singleIconLoadVersion,
                    token).Forget();
            }

            if (View.ImgDraw10CostIcon != null &&
                (forceReload || m_tenDisplayedIconItemID != snapshot.TenDisplayItemID))
            {
                m_tenDisplayedIconItemID = snapshot.TenDisplayItemID;
                m_tenIconLoadVersion++;
                LoadCostIconAsync(
                    View.ImgDraw10CostIcon,
                    snapshot.TenDisplayItemID,
                    false,
                    m_tenIconLoadVersion,
                    token).Forget();
            }
        }

        private async UniTaskVoid LoadCostIconAsync(
            Image targetImage,
            int itemID,
            bool isSingleButton,
            int version,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadItemIconAsync(itemID, cancellationToken);
                int currentVersion = isSingleButton ? m_singleIconLoadVersion : m_tenIconLoadVersion;
                if (cancellationToken.IsCancellationRequested ||
                    version != currentVersion ||
                    targetImage == null ||
                    result.Sprite == null)
                {
                    return;
                }

                targetImage.sprite = result.Sprite;
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void SetAllDrawButtonsInteractable(bool interactable, bool freeSingleInteractable)
        {
            if (View.BtnDraw1 != null)
            {
                View.BtnDraw1.interactable = interactable;
            }

            if (View.BtnDraw10 != null)
            {
                View.BtnDraw10.interactable = interactable;
            }

            if (View.AdbtnFreeDraw1 != null)
            {
                View.AdbtnFreeDraw1.Interactable = freeSingleInteractable;
            }

            if (View.AdbtnFreeDraw10 != null)
            {
                View.AdbtnFreeDraw10.Interactable = interactable;
            }
        }

        private bool IsDrawBusy()
        {
            if (m_isProcessingDraw || View == null || View.IsPlayingReveal || ModelManager.Instance == null)
            {
                return true;
            }

            return ModelManager.Instance.Get<GachaModel>().IsWatchingAd;
        }

        private void HandleDraw1Clicked()
        {
            if (IsDrawBusy())
            {
                return;
            }

            GachaModel gachaModel = ModelManager.Instance.Get<GachaModel>();
            GachaDrawExecuteResult result = gachaModel.TryPaidDrawSingle(GameDefine.GachaBannerID.DEFAULT);
            HandlePaidDrawResult(result);
        }

        private void HandleDraw10Clicked()
        {
            if (IsDrawBusy())
            {
                return;
            }

            GachaModel gachaModel = ModelManager.Instance.Get<GachaModel>();
            GachaDrawExecuteResult result = gachaModel.TryPaidDrawTen(GameDefine.GachaBannerID.DEFAULT);
            HandlePaidDrawResult(result);
        }

        private void HandlePaidDrawResult(GachaDrawExecuteResult result)
        {
            if (!result.Succeeded)
            {
                if (result.NeedsCostSupply && result.RequiredSupplyCurrencyID > 0)
                {
                    OpenCurrencySupplyAsync(result.RequiredSupplyCurrencyID).Forget();
                }
                else if (!string.IsNullOrEmpty(result.Message))
                {
                    AlloyDebug.Warning($"[DrawUI] 抽卡失败：{result.Message}");
                }

                RefreshBannerView(false);
                return;
            }

            PlayDrawRewardsAsync(result.Rewards).Forget();
        }

        private void HandleFreeDraw1AdFinished(bool isCompleted)
        {
            if (!isCompleted || IsDrawBusy())
            {
                RefreshBannerView(false);
                return;
            }

            GachaDrawExecuteResult result = ModelManager.Instance.Get<GachaModel>()
                .CompleteFreeAdSingle(GameDefine.GachaBannerID.DEFAULT);
            HandleAdDrawCompleted(result);
        }

        private void HandleFreeDraw10AdFinished(bool isCompleted)
        {
            if (!isCompleted || IsDrawBusy())
            {
                RefreshBannerView(false);
                return;
            }

            GachaDrawExecuteResult result = ModelManager.Instance.Get<GachaModel>()
                .CompleteFreeAdTen(GameDefine.GachaBannerID.DEFAULT);
            HandleAdDrawCompleted(result);
        }

        private void HandleAdDrawCompleted(GachaDrawExecuteResult result)
        {
            if (!result.Succeeded || result.AdProgressOnly || result.Rewards == null || result.Rewards.Count == 0)
            {
                m_isProcessingDraw = false;
                if (!result.Succeeded && !string.IsNullOrEmpty(result.Message))
                {
                    AlloyDebug.Log($"[DrawUI] 广告抽卡未触发奖励：{result.Message}");
                }

                RefreshBannerView(false);
                return;
            }

            PlayDrawRewardsAsync(result.Rewards).Forget();
        }

        private async UniTaskVoid PlayDrawRewardsAsync(IReadOnlyList<GachaRewardEntry> rewards)
        {
            if (rewards == null || rewards.Count == 0 || m_asyncCts == null)
            {
                m_isProcessingDraw = false;
                RefreshBannerView(false);
                return;
            }

            m_isProcessingDraw = true;
            RefreshBannerView(false);
            CancellationToken token = m_asyncCts.Token;

            try
            {
                // 按本次结算顺序预加载所有奖励精灵，再交给框架 UIAnimationPlayer 驱动开盒演出。
                DrawRevealItem[] revealItems = new DrawRevealItem[rewards.Count];
                for (int index = 0; index < rewards.Count; index++)
                {
                    GachaRewardEntry entry = rewards[index];
                    Sprite icon = await LoadRewardSpriteAsync(entry, token);
                    if (token.IsCancellationRequested || View == null)
                    {
                        return;
                    }

                    EDrawRevealResult revealType = ResolveRevealType(entry);
                    bool usePurpleFrame = entry.RewardType == EGachaRewardType.Item &&
                        entry.Quality == EEquipmentQuality.Purple;
                    revealItems[index] = new DrawRevealItem(revealType, icon, entry.Count, usePurpleFrame);
                }

                // 缓存本轮结算奖励，待开盒演出完成或跳过后弹出通用恭喜获得弹窗（RewardPopupUI）。
                m_pendingPopupRewards.Clear();
                for (int index = 0; index < rewards.Count; index++)
                {
                    m_pendingPopupRewards.Add(rewards[index]);
                }

                // 单抽与十连先播放全屏盲盒开盒动画，结束后由 HandleRevealSequenceCompleted 打开通用恭喜获得弹窗。
                bool started = View.TryPlayDrawResults(revealItems);
                if (!started)
                {
                    m_pendingPopupRewards.Clear();
                    m_isProcessingDraw = false;
                    RefreshBannerView(false);
                }
            }
            catch (OperationCanceledException)
            {
                m_isProcessingDraw = false;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[DrawUI] 播放抽卡演出失败：{exception}");
                m_isProcessingDraw = false;
                RefreshBannerView(false);
            }
        }

        private static async UniTask<Sprite> LoadRewardSpriteAsync(
            GachaRewardEntry reward,
            CancellationToken cancellationToken)
        {
            CurrencyIconLoadResult result = reward.RewardType == EGachaRewardType.Equipment
                ? await CurrencyIconCache.LoadEquipmentIconAsync(reward.TargetID, cancellationToken)
                : await CurrencyIconCache.LoadItemIconAsync(reward.TargetID, cancellationToken);
            return result.Sprite;
        }

        private static EDrawRevealResult ResolveRevealType(GachaRewardEntry reward)
        {
            if (reward.RewardType == EGachaRewardType.Item)
            {
                return EDrawRevealResult.Item;
            }

            switch (reward.Quality)
            {
                case EEquipmentQuality.Purple:
                    return EDrawRevealResult.Purple;
                case EEquipmentQuality.Blue:
                    return EDrawRevealResult.Blue;
                default:
                    return EDrawRevealResult.Green;
            }
        }

        private void HandleRevealSequenceCompleted()
        {
            if (m_pendingPopupRewards.Count == 0 || UIManager.Instance == null)
            {
                m_pendingPopupRewards.Clear();
                m_isProcessingDraw = false;
                RefreshBannerView(false);
                return;
            }

            List<RewardPopupEntry> popupEntries = new List<RewardPopupEntry>(m_pendingPopupRewards.Count);
            for (int index = 0; index < m_pendingPopupRewards.Count; index++)
            {
                GachaRewardEntry entry = m_pendingPopupRewards[index];
                ERewardDisplayKind kind = entry.RewardType == EGachaRewardType.Equipment
                    ? ERewardDisplayKind.Equipment
                    : ERewardDisplayKind.Item;
                bool hasQualityFrame = kind == ERewardDisplayKind.Equipment ||
                    entry.Quality == EEquipmentQuality.Purple;
                popupEntries.Add(new RewardPopupEntry(
                    kind,
                    entry.TargetID,
                    entry.Count,
                    hasQualityFrame,
                    entry.Quality));
            }

            string subtitle = m_pendingPopupRewards.Count > 1 ? "玩具盲盒十连奖励" : "玩具盲盒单抽奖励";
            m_pendingPopupRewards.Clear();
            RewardPopupUIData popupData = new RewardPopupUIData(popupEntries, "恭喜获得", subtitle);
            OpenRewardPopupAsync(popupData).Forget();
        }

        private async UniTaskVoid OpenRewardPopupAsync(RewardPopupUIData popupData)
        {
            try
            {
                if (UIManager.Instance != null)
                {
                    await UIManager.Instance.OpenAsync(GameUI.RewardPopupUI, popupData);
                }
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[DrawUI] 打开通用恭喜获得弹窗失败：{exception}");
            }
            finally
            {
                m_isProcessingDraw = false;
                RefreshBannerView(false);
            }
        }

        private void HandleItemChanged(int itemID, long oldCount, long newCount)
        {
            RefreshBannerView(false);
        }

        private void HandleBannerStateChanged(int bannerID)
        {
            if (bannerID == GameDefine.GachaBannerID.DEFAULT)
            {
                RefreshBannerView(false);
            }
        }

        private async UniTaskVoid OpenCurrencySupplyAsync(int currencyID)
        {
            if (m_isOpeningSupply || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningSupply = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.CurrencySupplyUI,
                    new CurrencySupplyUIData(currencyID));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[DrawUI] 打开货币补给弹窗失败（currencyID={currencyID}）：{exception}");
            }
            finally
            {
                m_isOpeningSupply = false;
            }
        }

        private void HandleTabHomeClicked()
        {
            SwitchToHomeAsync().Forget();
        }

        private void HandleTabEquipmentClicked()
        {
            SwitchToEquipmentAsync().Forget();
        }

        private async UniTaskVoid SwitchToHomeAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            if (ModelManager.Instance != null && ModelManager.Instance.Get<GachaModel>().IsWatchingAd)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.HomeUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[DrawUI] 切换首页失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }

        private async UniTaskVoid SwitchToEquipmentAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            if (ModelManager.Instance != null && ModelManager.Instance.Get<GachaModel>().IsWatchingAd)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.EquipmentUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[DrawUI] 切换装备界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }
    }
}
