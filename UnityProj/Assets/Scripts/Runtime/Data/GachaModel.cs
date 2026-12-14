using System;
using System.Collections.Generic;
using AlloyFramework;
using AlloyFramework.Ads;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 抽卡执行失败原因分类。
    /// </summary>
    public enum EGachaDrawFailureReason
    {
        /// <summary>无错误。</summary>
        None = 0,

        /// <summary>卡池或掉落池配置缺失。</summary>
        ConfigMissing = 1,

        /// <summary>盲盒券与钻石均不足。</summary>
        InsufficientCost = 2,

        /// <summary>今日免费广告单抽次数已用尽。</summary>
        DailyAdLimitReached = 3,

        /// <summary>广告服务尚未初始化。</summary>
        AdServiceUnavailable = 4,

        /// <summary>玩家中途退出了激励视频。</summary>
        AdNotCompleted = 5,

        /// <summary>当前已有激励视频正在播放。</summary>
        Busy = 6,
    }

    /// <summary>
    /// 单次抽卡结算得到的领域奖励条目（屏蔽 Luban 配置表对象）。
    /// </summary>
    public readonly struct GachaRewardEntry
    {
        /// <summary>奖励大类（道具或装备）。</summary>
        public readonly EGachaRewardType RewardType;

        /// <summary>目标道具 ID 或装备配置 ID。</summary>
        public readonly int TargetID;

        /// <summary>本次获得的数量。</summary>
        public readonly int Count;

        /// <summary>展示品质档位。</summary>
        public readonly EEquipmentQuality Quality;

        /// <summary>本次命中是否重置大保底计数。</summary>
        public readonly bool ResetsPity;

        /// <summary>本次是否触发了 50 抽纯紫大保底。</summary>
        public readonly bool TriggeredPity;

        /// <summary>本次是否触发了十连保底池。</summary>
        public readonly bool TriggeredTenGuarantee;

        /// <summary>
        /// 构造单条抽卡奖励结果。
        /// </summary>
        /// <param name="rewardType">奖励类型。</param>
        /// <param name="targetID">目标道具或装备 ID。</param>
        /// <param name="count">获得数量。</param>
        /// <param name="quality">品质档位。</param>
        /// <param name="resetsPity">是否重置保底。</param>
        /// <param name="triggeredPity">是否由大保底池抽出。</param>
        /// <param name="triggeredTenGuarantee">是否由十连保底池抽出。</param>
        public GachaRewardEntry(
            EGachaRewardType rewardType,
            int targetID,
            int count,
            EEquipmentQuality quality,
            bool resetsPity,
            bool triggeredPity,
            bool triggeredTenGuarantee)
        {
            RewardType = rewardType;
            TargetID = targetID;
            Count = count;
            Quality = quality;
            ResetsPity = resetsPity;
            TriggeredPity = triggeredPity;
            TriggeredTenGuarantee = triggeredTenGuarantee;
        }
    }

    /// <summary>
    /// 抽卡卡池面向 UI 展示的只读状态快照。
    /// </summary>
    public readonly struct GachaBannerSnapshot
    {
        /// <summary>配置是否有效。</summary>
        public readonly bool IsValid;

        /// <summary>卡池配置 ID。</summary>
        public readonly int BannerID;

        /// <summary>基础货币道具 ID（钻石）。</summary>
        public readonly int CostItemID;

        /// <summary>优先抵扣的免费券道具 ID（盲盒券）。</summary>
        public readonly int TicketItemID;

        /// <summary>单抽货币价格。</summary>
        public readonly int SingleCost;

        /// <summary>十连货币价格。</summary>
        public readonly int TenCost;

        /// <summary>当前持有盲盒券数量。</summary>
        public readonly long OwnedTicketCount;

        /// <summary>当前持有基础货币数量。</summary>
        public readonly long OwnedCostCurrencyCount;

        /// <summary>当前单抽是否优先消耗盲盒券。</summary>
        public readonly bool UseTicketForSingle;

        /// <summary>当前十连是否优先消耗盲盒券。</summary>
        public readonly bool UseTicketForTen;

        /// <summary>单抽按钮当前展示的消耗道具 ID。</summary>
        public readonly int SingleDisplayItemID;

        /// <summary>单抽按钮当前展示的消耗数量。</summary>
        public readonly int SingleDisplayCost;

        /// <summary>十连按钮当前展示的消耗道具 ID。</summary>
        public readonly int TenDisplayItemID;

        /// <summary>十连按钮当前展示的消耗数量。</summary>
        public readonly int TenDisplayCost;

        /// <summary>当前已累计的保底抽数。</summary>
        public readonly int PityCount;

        /// <summary>大保底触发阈值。</summary>
        public readonly int PityThreshold;

        /// <summary>距离下次必得史诗装备的剩余抽数。</summary>
        public readonly int PityRemaining;

        /// <summary>保底进度条填充比例（0~1）。</summary>
        public readonly float PityProgress;

        /// <summary>当日免费广告单抽已用次数。</summary>
        public readonly int DailyAdSingleUsed;

        /// <summary>当日免费广告单抽总上限。</summary>
        public readonly int DailyAdSingleLimit;

        /// <summary>当日免费广告单抽剩余次数。</summary>
        public readonly int DailyAdSingleRemaining;

        /// <summary>免费广告十连当前累计进度。</summary>
        public readonly int AdTenProgress;

        /// <summary>免费广告十连目标进度。</summary>
        public readonly int AdTenProgressTarget;

        /// <summary>当前是否正在观看抽卡激励视频。</summary>
        public readonly bool IsWatchingAd;

        /// <summary>
        /// 构造卡池状态快照。
        /// </summary>
        /// <param name="isValid">配置是否有效。</param>
        /// <param name="bannerID">卡池 ID。</param>
        /// <param name="costItemID">货币 ID。</param>
        /// <param name="ticketItemID">抽卡券 ID。</param>
        /// <param name="singleCost">单抽货币价。</param>
        /// <param name="tenCost">十连货币价。</param>
        /// <param name="ownedTicketCount">持有券数。</param>
        /// <param name="ownedCostCurrencyCount">持有货币数。</param>
        /// <param name="useTicketForSingle">单抽是否用券。</param>
        /// <param name="useTicketForTen">十连是否用券。</param>
        /// <param name="pityCount">已累计保底抽数。</param>
        /// <param name="pityThreshold">大保底抽数阈值。</param>
        /// <param name="dailyAdSingleUsed">当日免费单抽已用次数。</param>
        /// <param name="dailyAdSingleLimit">当日免费单抽上限。</param>
        /// <param name="adTenProgress">广告十连当前进度。</param>
        /// <param name="adTenProgressTarget">广告十连目标进度。</param>
        /// <param name="isWatchingAd">是否正在播广告。</param>
        public GachaBannerSnapshot(
            bool isValid,
            int bannerID,
            int costItemID,
            int ticketItemID,
            int singleCost,
            int tenCost,
            long ownedTicketCount,
            long ownedCostCurrencyCount,
            bool useTicketForSingle,
            bool useTicketForTen,
            int pityCount,
            int pityThreshold,
            int dailyAdSingleUsed,
            int dailyAdSingleLimit,
            int adTenProgress,
            int adTenProgressTarget,
            bool isWatchingAd)
        {
            IsValid = isValid;
            BannerID = bannerID;
            CostItemID = costItemID;
            TicketItemID = ticketItemID;
            SingleCost = singleCost;
            TenCost = tenCost;
            OwnedTicketCount = ownedTicketCount;
            OwnedCostCurrencyCount = ownedCostCurrencyCount;
            UseTicketForSingle = useTicketForSingle;
            UseTicketForTen = useTicketForTen;
            SingleDisplayItemID = useTicketForSingle ? ticketItemID : costItemID;
            SingleDisplayCost = useTicketForSingle ? 1 : singleCost;
            TenDisplayItemID = useTicketForTen ? ticketItemID : costItemID;
            TenDisplayCost = useTicketForTen ? 10 : tenCost;
            PityCount = pityCount;
            PityThreshold = pityThreshold > 0 ? pityThreshold : 1;
            PityRemaining = Math.Max(1, PityThreshold - pityCount);
            PityProgress = Math.Min(1f, Math.Max(0f, (float)pityCount / PityThreshold));
            DailyAdSingleUsed = dailyAdSingleUsed;
            DailyAdSingleLimit = dailyAdSingleLimit;
            DailyAdSingleRemaining = Math.Max(0, dailyAdSingleLimit - dailyAdSingleUsed);
            AdTenProgress = adTenProgress;
            AdTenProgressTarget = adTenProgressTarget > 0 ? adTenProgressTarget : 1;
            IsWatchingAd = isWatchingAd;
        }
    }

    /// <summary>
    /// 执行单抽、十连或广告免费抽后的结果反馈。
    /// </summary>
    public readonly struct GachaDrawExecuteResult
    {
        /// <summary>操作是否成功。</summary>
        public readonly bool Succeeded;

        /// <summary>失败原因分类。</summary>
        public readonly EGachaDrawFailureReason FailureReason;

        /// <summary>是否因基础货币不足而建议弹出补给弹窗。</summary>
        public readonly bool NeedsCostSupply;

        /// <summary>建议打开补给弹窗的目标货币 ID。</summary>
        public readonly int RequiredSupplyCurrencyID;

        /// <summary>是否仅推进了免费十连广告进度而尚未触发发奖。</summary>
        public readonly bool AdProgressOnly;

        /// <summary>本次操作后的广告十连累计进度。</summary>
        public readonly int AdTenProgress;

        /// <summary>广告十连触发目标进度。</summary>
        public readonly int AdTenProgressTarget;

        /// <summary>本次抽中的奖励列表（单抽 1 条，十连 10 条，仅推进进度或失败时为空）。</summary>
        public readonly IReadOnlyList<GachaRewardEntry> Rewards;

        /// <summary>面向界面的状态提示文案。</summary>
        public readonly string Message;

        /// <summary>
        /// 构造抽卡执行结果。
        /// </summary>
        /// <param name="succeeded">是否成功。</param>
        /// <param name="failureReason">失败原因。</param>
        /// <param name="needsCostSupply">是否需要跳转货币补给。</param>
        /// <param name="requiredSupplyCurrencyID">需要补给的货币 ID。</param>
        /// <param name="adProgressOnly">是否仅推进了广告进度。</param>
        /// <param name="adTenProgress">当前广告十连进度。</param>
        /// <param name="adTenProgressTarget">广告十连目标进度。</param>
        /// <param name="rewards">本次获得的奖励集合。</param>
        /// <param name="message">面向界面的反馈文案。</param>
        public GachaDrawExecuteResult(
            bool succeeded,
            EGachaDrawFailureReason failureReason,
            bool needsCostSupply,
            int requiredSupplyCurrencyID,
            bool adProgressOnly,
            int adTenProgress,
            int adTenProgressTarget,
            IReadOnlyList<GachaRewardEntry> rewards,
            string message)
        {
            Succeeded = succeeded;
            FailureReason = failureReason;
            NeedsCostSupply = needsCostSupply;
            RequiredSupplyCurrencyID = requiredSupplyCurrencyID;
            AdProgressOnly = adProgressOnly;
            AdTenProgress = adTenProgress;
            AdTenProgressTarget = adTenProgressTarget;
            Rewards = rewards;
            Message = message;
        }
    }

    /// <summary>
    /// 抽卡卡池业务模型，负责消费校验、权重随机、十连保底、50 抽纯紫大保底、广告免费抽及奖励落盘。
    /// </summary>
    public sealed class GachaModel : ModelBase
    {
        private const int TENDRAWCOUNT = 10; // 十连抽固定抽取次数。
        private const int SINGLETICKETCOST = 1; // 单抽优先消耗的盲盒券张数。
        private const int TENTICKETCOST = 10; // 十连优先消耗的盲盒券张数。

        private readonly Random m_random = new Random(); // 抽卡权重与数量随机源。
        private readonly List<GachaPoolConfig> m_poolCandidateBuffer =
            new List<GachaPoolConfig>(); // 按池 ID 筛选掉落条目的复用缓冲。

        private EPendingAdDrawMode m_pendingAdMode; // 当前正在播放的抽卡激励视频模式。
        private int m_pendingAdBannerID; // 当前激励视频归属的卡池 ID。
        private Action<GachaDrawExecuteResult> m_pendingAdCallback; // 当前激励视频完成回调。

        /// <summary>
        /// 卡池保底、免费次数或广告十连进度发生变化时触发（参数：卡池 ID）。
        /// </summary>
        public event Action<int> BannerStateChanged;

        /// <summary>
        /// 获取当前是否正处于抽卡激励视频播放流程中。
        /// </summary>
        public bool IsWatchingAd => m_pendingAdMode != EPendingAdDrawMode.None;

        /// <summary>
        /// 构建指定卡池面向 UI 展示的只读状态快照。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>包含消耗方式、保底进度与免费广告次数的只读快照。</returns>
        public GachaBannerSnapshot GetBannerSnapshot(int bannerID)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                return default;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);

            long ownedTickets = banner.TicketItemId > 0 ? inventoryModel.GetCount(banner.TicketItemId) : 0;
            long ownedCurrency = banner.CostItemId > 0 ? inventoryModel.GetCount(banner.CostItemId) : 0;
            bool useTicketForSingle = banner.TicketItemId > 0 && ownedTickets >= SINGLETICKETCOST;
            bool useTicketForTen = banner.TicketItemId > 0 && ownedTickets >= TENTICKETCOST;

            return new GachaBannerSnapshot(
                true,
                banner.Id,
                banner.CostItemId,
                banner.TicketItemId,
                banner.SingleCost,
                banner.TenCost,
                ownedTickets,
                ownedCurrency,
                useTicketForSingle,
                useTicketForTen,
                state.PityCount,
                banner.PityThreshold,
                state.DailyAdSingleUsed,
                banner.DailyAdSingleLimit,
                state.AdTenProgress,
                banner.AdTenProgressTarget,
                IsWatchingAd);
        }

        /// <summary>
        /// 判断指定卡池是否存在可免费抽取的红点提示（有盲盒券或今日免费单抽尚有余额）。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>存在可免费抽取项时返回 true。</returns>
        public bool HasDrawNotice(int bannerID)
        {
            GachaBannerSnapshot snapshot = GetBannerSnapshot(bannerID);
            if (!snapshot.IsValid)
            {
                return false;
            }

            return snapshot.OwnedTicketCount >= SINGLETICKETCOST || snapshot.DailyAdSingleRemaining > 0;
        }

        /// <summary>
        /// 执行一次付费单抽：优先扣除 1 张盲盒券，券不足时扣除配置数量钻石；均不足时提示打开补给弹窗。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>包含结算奖励或失败/补给指引的执行结果。</returns>
        public GachaDrawExecuteResult TryPaidDrawSingle(int bannerID)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失");
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();

            // 严格优先消耗盲盒抽卡券，券不足时回退扣除基础货币（钻石）。
            bool paidByTicket = banner.TicketItemId > 0 &&
                inventoryModel.TryConsume(banner.TicketItemId, SINGLETICKETCOST);
            if (!paidByTicket && !inventoryModel.TryConsume(banner.CostItemId, banner.SingleCost))
            {
                string currencyName = inventoryModel.GetDisplayName(banner.CostItemId);
                return new GachaDrawExecuteResult(
                    false,
                    EGachaDrawFailureReason.InsufficientCost,
                    true,
                    banner.CostItemId,
                    false,
                    0,
                    banner.AdTenProgressTarget,
                    Array.Empty<GachaRewardEntry>(),
                    $"{currencyName}不足，请先获取补给");
            }

            return RollAndGrantSingle(banner);
        }

        /// <summary>
        /// 执行一次付费十连：优先扣除 10 张盲盒券，券不足时扣除配置十连钻石；均不足时提示打开补给弹窗。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>包含 10 项结算奖励或失败/补给指引的执行结果。</returns>
        public GachaDrawExecuteResult TryPaidDrawTen(int bannerID)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失");
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();

            // 盲盒券达到 10 张时整组优先抵扣，否则切换扣除钻石十连价。
            bool paidByTicket = banner.TicketItemId > 0 &&
                inventoryModel.TryConsume(banner.TicketItemId, TENTICKETCOST);
            if (!paidByTicket && !inventoryModel.TryConsume(banner.CostItemId, banner.TenCost))
            {
                string currencyName = inventoryModel.GetDisplayName(banner.CostItemId);
                return new GachaDrawExecuteResult(
                    false,
                    EGachaDrawFailureReason.InsufficientCost,
                    true,
                    banner.CostItemId,
                    false,
                    0,
                    banner.AdTenProgressTarget,
                    Array.Empty<GachaRewardEntry>(),
                    $"{currencyName}不足，请先获取补给");
            }

            return RollAndGrantTen(banner);
        }

        /// <summary>
        /// 发起看激励视频免费单抽（受每日限次约束）。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <param name="onCompleted">激励视频完成后的具名结果回调。</param>
        /// <returns>成功调起激励视频时返回 true。</returns>
        public bool TryStartFreeAdSingle(int bannerID, Action<GachaDrawExecuteResult> onCompleted)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                InvokeCompleted(onCompleted, CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失"));
                return false;
            }

            if (IsWatchingAd)
            {
                InvokeCompleted(onCompleted, CreateFailure(EGachaDrawFailureReason.Busy, "正在播放激励视频，请稍候"));
                return false;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);
            if (banner.DailyAdSingleLimit > 0 && state.DailyAdSingleUsed >= banner.DailyAdSingleLimit)
            {
                InvokeCompleted(
                    onCompleted,
                    CreateFailure(EGachaDrawFailureReason.DailyAdLimitReached, "今日免费单抽次数已用完"));
                return false;
            }

            if (AdManager.Instance == null)
            {
                InvokeCompleted(
                    onCompleted,
                    CreateFailure(EGachaDrawFailureReason.AdServiceUnavailable, "广告服务尚未就绪"));
                return false;
            }

            m_pendingAdMode = EPendingAdDrawMode.FreeSingle;
            m_pendingAdBannerID = banner.Id;
            m_pendingAdCallback = onCompleted;
            AdManager.Instance.ShowRewardedVideo(GameDefine.AdPlacement.GACHAFREESINGLE, HandleRewardedVideoFinished);
            return true;
        }

        /// <summary>
        /// 发起看激励视频推进免费十连进度（跨日保留，每次进度 +1，集满目标立即触发十连并清零）。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <param name="onCompleted">激励视频完成后的具名结果回调。</param>
        /// <returns>成功调起激励视频时返回 true。</returns>
        public bool TryStartFreeAdTen(int bannerID, Action<GachaDrawExecuteResult> onCompleted)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                InvokeCompleted(onCompleted, CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失"));
                return false;
            }

            if (IsWatchingAd)
            {
                InvokeCompleted(onCompleted, CreateFailure(EGachaDrawFailureReason.Busy, "正在播放激励视频，请稍候"));
                return false;
            }

            if (AdManager.Instance == null)
            {
                InvokeCompleted(
                    onCompleted,
                    CreateFailure(EGachaDrawFailureReason.AdServiceUnavailable, "广告服务尚未就绪"));
                return false;
            }

            m_pendingAdMode = EPendingAdDrawMode.FreeTenProgress;
            m_pendingAdBannerID = banner.Id;
            m_pendingAdCallback = onCompleted;
            AdManager.Instance.ShowRewardedVideo(GameDefine.AdPlacement.GACHAFREETEN, HandleRewardedVideoFinished);
            return true;
        }

        /// <summary>
        /// 在 UIAdButton 完整观看激励视频后结算一次今日免费单抽。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>本次免费单抽的执行结果。</returns>
        public GachaDrawExecuteResult CompleteFreeAdSingle(int bannerID)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失");
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);
            if (banner.DailyAdSingleLimit > 0 && state.DailyAdSingleUsed >= banner.DailyAdSingleLimit)
            {
                BannerStateChanged?.Invoke(banner.Id);
                return CreateFailure(EGachaDrawFailureReason.DailyAdLimitReached, "今日免费单抽次数已用完");
            }

            state.DailyAdSingleUsed++;
            return RollAndGrantSingle(banner);
        }

        /// <summary>
        /// 在 UIAdButton 完整观看激励视频后推进一次免费十连累计进度，集满目标立即结算十连。
        /// </summary>
        /// <param name="bannerID">卡池配置 ID。</param>
        /// <returns>进度推进或免费十连的执行结果。</returns>
        public GachaDrawExecuteResult CompleteFreeAdTen(int bannerID)
        {
            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失");
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);
            int target = banner.AdTenProgressTarget > 0 ? banner.AdTenProgressTarget : 1;
            state.AdTenProgress++;
            if (state.AdTenProgress >= target)
            {
                state.AdTenProgress = 0;
                return RollAndGrantTen(banner);
            }

            saveModel.RequestSave();
            BannerStateChanged?.Invoke(banner.Id);
            return new GachaDrawExecuteResult(
                true,
                EGachaDrawFailureReason.None,
                false,
                0,
                true,
                state.AdTenProgress,
                target,
                Array.Empty<GachaRewardEntry>(),
                $"免费十连进度 {state.AdTenProgress}/{target}");
        }

        protected override void OnReset()
        {
            m_pendingAdMode = EPendingAdDrawMode.None;
            m_pendingAdBannerID = 0;
            m_pendingAdCallback = null;
        }

        protected override void OnDispose()
        {
            m_pendingAdMode = EPendingAdDrawMode.None;
            m_pendingAdBannerID = 0;
            m_pendingAdCallback = null;
            BannerStateChanged = null;
        }

        private void HandleRewardedVideoFinished(bool isCompleted)
        {
            EPendingAdDrawMode mode = m_pendingAdMode;
            int bannerID = m_pendingAdBannerID;
            Action<GachaDrawExecuteResult> callback = m_pendingAdCallback;
            m_pendingAdMode = EPendingAdDrawMode.None;
            m_pendingAdBannerID = 0;
            m_pendingAdCallback = null;

            GachaBannerConfig banner = ResolveBannerConfig(bannerID);
            if (banner == null)
            {
                InvokeCompleted(callback, CreateFailure(EGachaDrawFailureReason.ConfigMissing, "卡池配置缺失"));
                return;
            }

            if (!isCompleted)
            {
                BannerStateChanged?.Invoke(banner.Id);
                InvokeCompleted(
                    callback,
                    CreateFailure(EGachaDrawFailureReason.AdNotCompleted, "未完整观看视频，未获得奖励"));
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);

            if (mode == EPendingAdDrawMode.FreeSingle)
            {
                if (banner.DailyAdSingleLimit > 0 && state.DailyAdSingleUsed >= banner.DailyAdSingleLimit)
                {
                    BannerStateChanged?.Invoke(banner.Id);
                    InvokeCompleted(
                        callback,
                        CreateFailure(EGachaDrawFailureReason.DailyAdLimitReached, "今日免费单抽次数已用完"));
                    return;
                }

                state.DailyAdSingleUsed++;
                GachaDrawExecuteResult singleResult = RollAndGrantSingle(banner);
                InvokeCompleted(callback, singleResult);
                return;
            }

            if (mode == EPendingAdDrawMode.FreeTenProgress)
            {
                int target = banner.AdTenProgressTarget > 0 ? banner.AdTenProgressTarget : 1;
                state.AdTenProgress++;
                if (state.AdTenProgress >= target)
                {
                    // 集满目标次数后清零进度并立即结算免费十连。
                    state.AdTenProgress = 0;
                    GachaDrawExecuteResult tenResult = RollAndGrantTen(banner);
                    InvokeCompleted(callback, tenResult);
                    return;
                }

                saveModel.RequestSave();
                BannerStateChanged?.Invoke(banner.Id);
                InvokeCompleted(
                    callback,
                    new GachaDrawExecuteResult(
                        true,
                        EGachaDrawFailureReason.None,
                        false,
                        0,
                        true,
                        state.AdTenProgress,
                        target,
                        Array.Empty<GachaRewardEntry>(),
                        $"免费十连进度 {state.AdTenProgress}/{target}"));
            }
        }

        private GachaDrawExecuteResult RollAndGrantSingle(GachaBannerConfig banner)
        {
            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);

            if (!TryRollOne(banner, state, false, out GachaRewardEntry reward))
            {
                return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "掉落池配置缺失");
            }

            GachaRewardEntry[] rewards = new GachaRewardEntry[1];
            rewards[0] = reward;
            GrantRewards(rewards);
            saveModel.RequestSave();
            BannerStateChanged?.Invoke(banner.Id);

            return new GachaDrawExecuteResult(
                true,
                EGachaDrawFailureReason.None,
                false,
                0,
                false,
                state.AdTenProgress,
                banner.AdTenProgressTarget,
                rewards,
                string.Empty);
        }

        private GachaDrawExecuteResult RollAndGrantTen(GachaBannerConfig banner)
        {
            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            GachaBannerSaveEntry state = saveModel.GetOrCreateGachaBannerEntry(banner.Id);

            GachaRewardEntry[] rewards = new GachaRewardEntry[TENDRAWCOUNT];
            bool hasBlueOrHigherEquipment = false;

            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                // 第 10 抽若前 9 抽未产出蓝装及以上装备，则强制走十连保底池（50 抽大保底优先级更高）。
                bool forceTenGuarantee = index == TENDRAWCOUNT - 1 && !hasBlueOrHigherEquipment;
                if (!TryRollOne(banner, state, forceTenGuarantee, out GachaRewardEntry reward))
                {
                    return CreateFailure(EGachaDrawFailureReason.ConfigMissing, "掉落池配置缺失");
                }

                if (reward.RewardType == EGachaRewardType.Equipment &&
                    reward.Quality >= EEquipmentQuality.Blue)
                {
                    hasBlueOrHigherEquipment = true;
                }

                rewards[index] = reward;
            }

            GrantRewards(rewards);
            saveModel.RequestSave();
            BannerStateChanged?.Invoke(banner.Id);

            return new GachaDrawExecuteResult(
                true,
                EGachaDrawFailureReason.None,
                false,
                0,
                false,
                state.AdTenProgress,
                banner.AdTenProgressTarget,
                rewards,
                string.Empty);
        }

        private bool TryRollOne(
            GachaBannerConfig banner,
            GachaBannerSaveEntry state,
            bool forceTenGuarantee,
            out GachaRewardEntry reward)
        {
            bool triggerPity = banner.PityThreshold > 0 && state.PityCount + 1 >= banner.PityThreshold;
            bool triggerTenGuarantee = !triggerPity && forceTenGuarantee;

            int poolID = triggerPity
                ? banner.PityPoolId
                : (triggerTenGuarantee ? banner.TenGuaranteePoolId : banner.NormalPoolId);

            GachaPoolConfig chosen = RollWeightedEntry(poolID);
            if (chosen == null && poolID != banner.NormalPoolId)
            {
                chosen = RollWeightedEntry(banner.NormalPoolId);
            }

            if (chosen == null)
            {
                reward = default;
                return false;
            }

            int minCount = Math.Max(1, chosen.CountMin);
            int maxCount = Math.Max(minCount, chosen.CountMax);
            int count = minCount == maxCount ? minCount : m_random.Next(minCount, maxCount + 1);

            if (chosen.ResetsPity || triggerPity)
            {
                state.PityCount = 0;
            }
            else
            {
                state.PityCount++;
            }

            reward = new GachaRewardEntry(
                chosen.RewardType,
                chosen.TargetId,
                count,
                chosen.Quality,
                chosen.ResetsPity,
                triggerPity,
                triggerTenGuarantee);
            return true;
        }

        private GachaPoolConfig RollWeightedEntry(int poolID)
        {
            GachaPoolConfigTable table = ResolvePoolTable();
            if (table == null)
            {
                return null;
            }

            m_poolCandidateBuffer.Clear();
            int totalWeight = 0;
            IReadOnlyList<GachaPoolConfig> entries = table.DataList;
            for (int index = 0; index < entries.Count; index++)
            {
                GachaPoolConfig entry = entries[index];
                if (entry != null && entry.PoolId == poolID && entry.Weight > 0 && IsPoolEntryOnline(entry))
                {
                    m_poolCandidateBuffer.Add(entry);
                    totalWeight += entry.Weight;
                }
            }

            if (m_poolCandidateBuffer.Count == 0 || totalWeight <= 0)
            {
                return null;
            }

            int roll = m_random.Next(totalWeight);
            int accumulated = 0;
            for (int index = 0; index < m_poolCandidateBuffer.Count; index++)
            {
                GachaPoolConfig candidate = m_poolCandidateBuffer[index];
                accumulated += candidate.Weight;
                if (roll < accumulated)
                {
                    return candidate;
                }
            }

            return m_poolCandidateBuffer[m_poolCandidateBuffer.Count - 1];
        }

        private static void GrantRewards(IReadOnlyList<GachaRewardEntry> rewards)
        {
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();

            for (int index = 0; index < rewards.Count; index++)
            {
                GachaRewardEntry reward = rewards[index];
                if (reward.RewardType == EGachaRewardType.Item)
                {
                    inventoryModel.AddItem(reward.TargetID, reward.Count);
                }
                else if (reward.RewardType == EGachaRewardType.Equipment)
                {
                    equipmentModel.AddEquipment(reward.TargetID, reward.Count);
                }
            }
        }

        private static GachaBannerConfig ResolveBannerConfig(int bannerID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.GachaBannerConfigTable.GetOrDefault(bannerID);
        }

        private static GachaPoolConfigTable ResolvePoolTable()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.GachaPoolConfigTable;
        }

        private static bool IsPoolEntryOnline(GachaPoolConfig entry)
        {
            if (entry == null)
            {
                return false;
            }

            if (entry.RewardType != EGachaRewardType.Equipment)
            {
                return true;
            }

            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return true;
            }

            EquipmentConfig equipment = GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(entry.TargetId);
            return equipment != null && equipment.IsOnline;
        }

        private static GachaDrawExecuteResult CreateFailure(EGachaDrawFailureReason reason, string message)
        {
            return new GachaDrawExecuteResult(
                false,
                reason,
                false,
                0,
                false,
                0,
                0,
                Array.Empty<GachaRewardEntry>(),
                message);
        }

        private static void InvokeCompleted(
            Action<GachaDrawExecuteResult> callback,
            GachaDrawExecuteResult result)
        {
            callback?.Invoke(result);
        }

        private enum EPendingAdDrawMode
        {
            None = 0,
            FreeSingle = 1,
            FreeTenProgress = 2,
        }
    }
}
