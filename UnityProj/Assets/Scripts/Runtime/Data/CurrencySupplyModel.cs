using System;
using System.Collections.Generic;
using AlloyFramework;
using AlloyFramework.Ads;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 货币补给档位当前的交互可用状态。
    /// </summary>
    public enum ECurrencySupplyOfferState
    {
        /// <summary>当前可领取或可兑换。</summary>
        Available = 0,

        /// <summary>今日次数已用完。</summary>
        DailyLimitReached = 1,

        /// <summary>所需货币或背包消耗品数量不足。</summary>
        InsufficientCost = 2,

        /// <summary>正在播放激励视频中，暂不可重复触发。</summary>
        Busy = 3,
    }

    /// <summary>
    /// 单条货币补给档位的只读领域快照，避免 UI 层直接依赖 Luban 配置对象。
    /// </summary>
    public readonly struct CurrencySupplyOfferSnapshot
    {
        /// <summary>档位唯一 ID。</summary>
        public readonly int OfferID;

        /// <summary>目标补给货币 ID。</summary>
        public readonly int CurrencyID;

        /// <summary>排序值，越小越靠前。</summary>
        public readonly int SortOrder;

        /// <summary>补给渠道类型。</summary>
        public readonly ECurrencySupplyType SupplyType;

        /// <summary>档位标题。</summary>
        public readonly string Title;

        /// <summary>本次实际发放的目标货币数量。</summary>
        public readonly int RewardAmount;

        /// <summary>消耗货币或消耗品 ID；激励视频类型为 0。</summary>
        public readonly int CostItemID;

        /// <summary>消耗数量；激励视频类型为 0。</summary>
        public readonly int CostCount;

        /// <summary>每日上限次数，0 表示不限次。</summary>
        public readonly int DailyLimit;

        /// <summary>当日已使用次数。</summary>
        public readonly int UsedToday;

        /// <summary>当日剩余可用次数，不限次时为 -1。</summary>
        public readonly int RemainingToday;

        /// <summary>当前是否可点击执行。</summary>
        public readonly ECurrencySupplyOfferState State;

        /// <summary>激励视频广告位 ID，非视频补给档位为空字符串。</summary>
        public readonly string AdPlacementID;

        /// <summary>
        /// 构造货币补给档位快照。
        /// </summary>
        /// <param name="offerID">档位唯一 ID。</param>
        /// <param name="currencyID">目标货币 ID。</param>
        /// <param name="sortOrder">排序值。</param>
        /// <param name="supplyType">补给渠道类型。</param>
        /// <param name="title">展示标题。</param>
        /// <param name="rewardAmount">本次发放量。</param>
        /// <param name="costItemID">消耗道具 ID。</param>
        /// <param name="costCount">消耗数量。</param>
        /// <param name="dailyLimit">每日限次。</param>
        /// <param name="usedToday">当日已用次数。</param>
        /// <param name="remainingToday">当日剩余次数。</param>
        /// <param name="state">当前可用状态。</param>
        /// <param name="adPlacementID">激励视频广告位 ID。</param>
        public CurrencySupplyOfferSnapshot(
            int offerID,
            int currencyID,
            int sortOrder,
            ECurrencySupplyType supplyType,
            string title,
            int rewardAmount,
            int costItemID,
            int costCount,
            int dailyLimit,
            int usedToday,
            int remainingToday,
            ECurrencySupplyOfferState state,
            string adPlacementID = "")
        {
            OfferID = offerID;
            CurrencyID = currencyID;
            SortOrder = sortOrder;
            SupplyType = supplyType;
            Title = title;
            RewardAmount = rewardAmount;
            CostItemID = costItemID;
            CostCount = costCount;
            DailyLimit = dailyLimit;
            UsedToday = usedToday;
            RemainingToday = remainingToday;
            State = state;
            AdPlacementID = adPlacementID ?? string.Empty;
        }
    }

    /// <summary>
    /// 执行一次货币补给档位后的结果反馈。
    /// </summary>
    public readonly struct CurrencySupplyExecuteResult
    {
        /// <summary>是否发放成功。</summary>
        public readonly bool Succeeded;

        /// <summary>执行的档位 ID。</summary>
        public readonly int OfferID;

        /// <summary>发放的目标货币 ID。</summary>
        public readonly int CurrencyID;

        /// <summary>实际获得的数量。</summary>
        public readonly int RewardAmount;

        /// <summary>面向界面的结果提示文案。</summary>
        public readonly string Message;

        /// <summary>
        /// 构造补给执行结果。
        /// </summary>
        /// <param name="succeeded">是否成功。</param>
        /// <param name="offerID">档位 ID。</param>
        /// <param name="currencyID">目标货币 ID。</param>
        /// <param name="rewardAmount">实际获得数量。</param>
        /// <param name="message">结果提示文案。</param>
        public CurrencySupplyExecuteResult(
            bool succeeded,
            int offerID,
            int currencyID,
            int rewardAmount,
            string message)
        {
            Succeeded = succeeded;
            OfferID = offerID;
            CurrencyID = currencyID;
            RewardAmount = rewardAmount;
            Message = message;
        }
    }

    /// <summary>
    /// 通用货币补给业务模型，统一驱动顶栏加号显隐、档位快照生成及看视频/兑换/消耗道具结算。
    /// </summary>
    public sealed class CurrencySupplyModel : ModelBase
    {
        private readonly OfferSnapshotComparer m_snapshotComparer =
            new OfferSnapshotComparer(); // 补给档位排序比较器，避免排序产生闭包。

        private int m_pendingAdOfferID; // 当前正在播放激励视频对应的档位 ID，0 表示空闲。
        private Action<CurrencySupplyExecuteResult> m_pendingAdCallback; // 当前激励视频完成后的业务回调。

        /// <summary>
        /// 任意补给档位执行成功并更新次数或资产后触发（参数：目标货币 ID）。
        /// </summary>
        public event Action<int> SupplyStateChanged;

        /// <summary>
        /// 获取当前是否正处于激励视频播放流程中。
        /// </summary>
        public bool IsWatchingAd => m_pendingAdOfferID != 0;

        /// <summary>
        /// 检查指定货币是否配置了至少一条已启用的补给档位，用于控制顶部货币栏加号显隐。
        /// </summary>
        /// <param name="currencyID">目标货币配置 ID。</param>
        /// <returns>存在可用补给配置时返回 true，否则返回 false。</returns>
        public bool HasEnabledSupply(int currencyID)
        {
            CurrencySupplyConfigTable table = ResolveSupplyTable();
            if (table == null)
            {
                return false;
            }

            IReadOnlyList<CurrencySupplyConfig> list = table.DataList;
            for (int index = 0; index < list.Count; index++)
            {
                CurrencySupplyConfig config = list[index];
                if (config != null && config.IsEnabled && config.CurrencyId == currencyID)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 收集指定货币当前全部已启用补给档位的实时快照，并按 SortOrder 升序排列。
        /// </summary>
        /// <param name="currencyID">目标货币配置 ID。</param>
        /// <param name="results">用于接收结果的复用列表。</param>
        public void CollectOfferSnapshots(int currencyID, List<CurrencySupplyOfferSnapshot> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            CurrencySupplyConfigTable table = ResolveSupplyTable();
            if (table == null)
            {
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            saveModel.EnsureDailyReset();
            int currentBatch = saveModel.GetCurrentStageBatch();

            IReadOnlyList<CurrencySupplyConfig> list = table.DataList;
            for (int index = 0; index < list.Count; index++)
            {
                CurrencySupplyConfig config = list[index];
                if (config == null || !config.IsEnabled || config.CurrencyId != currencyID)
                {
                    continue;
                }

                results.Add(BuildSnapshot(config, saveModel, inventoryModel, currentBatch));
            }

            results.Sort(m_snapshotComparer);
        }

        /// <summary>
        /// 收集全部配置了每日免费领取类型的补给档位快照，供红点系统汇总各货币免费领取红点。
        /// </summary>
        /// <param name="results">用于接收结果的复用列表。</param>
        public void CollectDailyFreeSnapshots(List<CurrencySupplyOfferSnapshot> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            CurrencySupplyConfigTable table = ResolveSupplyTable();
            if (table == null)
            {
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            saveModel.EnsureDailyReset();
            int currentBatch = saveModel.GetCurrentStageBatch();

            IReadOnlyList<CurrencySupplyConfig> list = table.DataList;
            for (int index = 0; index < list.Count; index++)
            {
                if (!(list[index] is FreeCurrencySupplyConfig freeConfig))
                {
                    continue;
                }

                if (!freeConfig.IsEnabled)
                {
                    results.Add(new CurrencySupplyOfferSnapshot(
                        freeConfig.Id,
                        freeConfig.CurrencyId,
                        freeConfig.SortOrder,
                        ECurrencySupplyType.DailyFree,
                        freeConfig.Title,
                        0,
                        0,
                        0,
                        freeConfig.DailyLimit,
                        freeConfig.DailyLimit,
                        0,
                        ECurrencySupplyOfferState.DailyLimitReached));
                    continue;
                }

                results.Add(BuildSnapshot(freeConfig, saveModel, inventoryModel, currentBatch));
            }
        }

        /// <summary>
        /// 统一激励视频按钮观看完成后的结算入口（不重复拉起广告，直接校验限次并发放奖励）。
        /// </summary>
        /// <param name="offerID">货币补给档位 ID。</param>
        /// <returns>本次激励视频补给结算结果。</returns>
        public CurrencySupplyExecuteResult CompleteRewardedVideoOffer(int offerID)
        {
            CurrencySupplyConfigTable table = ResolveSupplyTable();
            AdCurrencySupplyConfig adConfig =
                table != null ? table.GetOrDefault(offerID) as AdCurrencySupplyConfig : null;
            if (adConfig == null || !adConfig.IsEnabled)
            {
                return new CurrencySupplyExecuteResult(false, offerID, 0, 0, "该补给档位暂不可用");
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            saveModel.EnsureDailyReset();
            if (IsDailyLimitReached(adConfig, saveModel))
            {
                SupplyStateChanged?.Invoke(adConfig.CurrencyId);
                return new CurrencySupplyExecuteResult(
                    false,
                    offerID,
                    adConfig.CurrencyId,
                    0,
                    "今日次数已用完");
            }

            int rewardAmount = CalculateBatchRewardAmount(
                adConfig.RewardBase,
                adConfig.RewardPerBatch,
                saveModel.GetCurrentStageBatch());
            saveModel.IncrementDailySupplyUsedCount(offerID);
            inventoryModel.AddItem(adConfig.CurrencyId, rewardAmount);
            string currencyName = inventoryModel.GetDisplayName(adConfig.CurrencyId);
            SupplyStateChanged?.Invoke(adConfig.CurrencyId);
            return new CurrencySupplyExecuteResult(
                true,
                offerID,
                adConfig.CurrencyId,
                rewardAmount,
                $"已获得 {currencyName} +{rewardAmount}");
        }

        /// <summary>
        /// 执行指定补给档位（看激励视频、钻石兑换或使用背包消耗品）。
        /// </summary>
        /// <param name="offerID">货币补给档位 ID。</param>
        /// <param name="onCompleted">执行完成后的具名结果回调。</param>
        /// <returns>已成功启动或同步完成时返回 true。</returns>
        public bool TryExecuteOffer(int offerID, Action<CurrencySupplyExecuteResult> onCompleted)
        {
            CurrencySupplyConfigTable table = ResolveSupplyTable();
            CurrencySupplyConfig config = table != null ? table.GetOrDefault(offerID) : null;
            if (config == null || !config.IsEnabled)
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(false, offerID, 0, 0, "该补给档位暂不可用"));
                return false;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            saveModel.EnsureDailyReset();

            if (IsDailyLimitReached(config, saveModel))
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(false, offerID, config.CurrencyId, 0, "今日次数已用完"));
                return false;
            }

            if (config is AdCurrencySupplyConfig adConfig)
            {
                return StartRewardedVideoOffer(adConfig, onCompleted);
            }

            if (config is FreeCurrencySupplyConfig freeConfig)
            {
                return ExecuteFreeOffer(freeConfig, saveModel, inventoryModel, onCompleted);
            }

            if (config is ExchangeCurrencySupplyConfig exchangeConfig)
            {
                return ExecuteItemExchangeOffer(exchangeConfig, saveModel, inventoryModel, onCompleted);
            }

            if (config is ConsumableCurrencySupplyConfig consumableConfig)
            {
                return ExecuteConsumableOffer(consumableConfig, saveModel, inventoryModel, onCompleted);
            }

            InvokeCompleted(
                onCompleted,
                new CurrencySupplyExecuteResult(false, offerID, config.CurrencyId, 0, "未知的补给类型"));
            return false;
        }

        protected override void OnReset()
        {
            m_pendingAdOfferID = 0;
            m_pendingAdCallback = null;
        }

        protected override void OnDispose()
        {
            m_pendingAdOfferID = 0;
            m_pendingAdCallback = null;
            SupplyStateChanged = null;
        }

        private CurrencySupplyOfferSnapshot BuildSnapshot(
            CurrencySupplyConfig config,
            PlayerSaveModel saveModel,
            InventoryModel inventoryModel,
            int currentBatch)
        {
            int usedToday = saveModel.GetDailySupplyUsedCount(config.Id);
            int remainingToday = config.DailyLimit > 0 ? Math.Max(0, config.DailyLimit - usedToday) : -1;
            bool limitReached = config.DailyLimit > 0 && usedToday >= config.DailyLimit;

            ECurrencySupplyType supplyType = ECurrencySupplyType.RewardedVideo;
            int rewardAmount = 0;
            int costItemID = 0;
            int costCount = 0;
            string adPlacementID = string.Empty;

            if (config is AdCurrencySupplyConfig adConfig)
            {
                supplyType = ECurrencySupplyType.RewardedVideo;
                rewardAmount = CalculateBatchRewardAmount(
                    adConfig.RewardBase,
                    adConfig.RewardPerBatch,
                    currentBatch);
                adPlacementID = adConfig.AdPlacementId ?? string.Empty;
            }
            else if (config is FreeCurrencySupplyConfig freeConfig)
            {
                supplyType = ECurrencySupplyType.DailyFree;
                rewardAmount = CalculateBatchRewardAmount(
                    freeConfig.RewardBase,
                    freeConfig.RewardPerBatch,
                    currentBatch);
            }
            else if (config is ExchangeCurrencySupplyConfig exchangeConfig)
            {
                supplyType = ECurrencySupplyType.ItemExchange;
                costItemID = exchangeConfig.CostItemId;
                costCount = exchangeConfig.CostCount;
                rewardAmount = exchangeConfig.RewardCount;
            }
            else if (config is ConsumableCurrencySupplyConfig consumableConfig)
            {
                supplyType = ECurrencySupplyType.UseConsumable;
                costItemID = consumableConfig.ConsumableItemId;
                costCount = consumableConfig.ConsumeCount;
                rewardAmount = consumableConfig.RewardCount;
            }

            ECurrencySupplyOfferState state = ECurrencySupplyOfferState.Available;
            if (limitReached)
            {
                state = ECurrencySupplyOfferState.DailyLimitReached;
            }
            else if (supplyType == ECurrencySupplyType.RewardedVideo && IsWatchingAd)
            {
                state = ECurrencySupplyOfferState.Busy;
            }
            else if (costItemID > 0 && !inventoryModel.HasEnough(costItemID, costCount))
            {
                state = ECurrencySupplyOfferState.InsufficientCost;
            }

            return new CurrencySupplyOfferSnapshot(
                config.Id,
                config.CurrencyId,
                config.SortOrder,
                supplyType,
                config.Title,
                rewardAmount,
                costItemID,
                costCount,
                config.DailyLimit,
                usedToday,
                remainingToday,
                state,
                adPlacementID);
        }

        private bool StartRewardedVideoOffer(
            AdCurrencySupplyConfig adConfig,
            Action<CurrencySupplyExecuteResult> onCompleted)
        {
            if (IsWatchingAd)
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(
                        false,
                        adConfig.Id,
                        adConfig.CurrencyId,
                        0,
                        "正在播放激励视频，请稍候"));
                return false;
            }

            if (AdManager.Instance == null)
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(
                        false,
                        adConfig.Id,
                        adConfig.CurrencyId,
                        0,
                        "广告服务尚未就绪"));
                return false;
            }

            // 记录当前广告上下文，使用具名方法接收回调以杜绝运行时闭包。
            m_pendingAdOfferID = adConfig.Id;
            m_pendingAdCallback = onCompleted;
            AdManager.Instance.ShowRewardedVideo(adConfig.AdPlacementId, HandleRewardedVideoFinished);
            return true;
        }

        private void HandleRewardedVideoFinished(bool isCompleted)
        {
            int offerID = m_pendingAdOfferID;
            Action<CurrencySupplyExecuteResult> callback = m_pendingAdCallback;
            m_pendingAdOfferID = 0;
            m_pendingAdCallback = null;

            CurrencySupplyConfigTable table = ResolveSupplyTable();
            AdCurrencySupplyConfig adConfig =
                table != null ? table.GetOrDefault(offerID) as AdCurrencySupplyConfig : null;
            if (adConfig == null)
            {
                InvokeCompleted(
                    callback,
                    new CurrencySupplyExecuteResult(false, offerID, 0, 0, "补给档位配置不存在"));
                return;
            }

            if (!isCompleted)
            {
                InvokeCompleted(
                    callback,
                    new CurrencySupplyExecuteResult(
                        false,
                        offerID,
                        adConfig.CurrencyId,
                        0,
                        "未完整观看视频，未获得奖励"));
                SupplyStateChanged?.Invoke(adConfig.CurrencyId);
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            saveModel.EnsureDailyReset();
            if (IsDailyLimitReached(adConfig, saveModel))
            {
                InvokeCompleted(
                    callback,
                    new CurrencySupplyExecuteResult(false, offerID, adConfig.CurrencyId, 0, "今日次数已用完"));
                SupplyStateChanged?.Invoke(adConfig.CurrencyId);
                return;
            }

            int rewardAmount = CalculateBatchRewardAmount(
                adConfig.RewardBase,
                adConfig.RewardPerBatch,
                saveModel.GetCurrentStageBatch());
            saveModel.IncrementDailySupplyUsedCount(offerID);
            inventoryModel.AddItem(adConfig.CurrencyId, rewardAmount);
            string currencyName = inventoryModel.GetDisplayName(adConfig.CurrencyId);
            SupplyStateChanged?.Invoke(adConfig.CurrencyId);
            InvokeCompleted(
                callback,
                new CurrencySupplyExecuteResult(
                    true,
                    offerID,
                    adConfig.CurrencyId,
                    rewardAmount,
                    $"已获得 {currencyName} +{rewardAmount}"));
        }

        private bool ExecuteFreeOffer(
            FreeCurrencySupplyConfig freeConfig,
            PlayerSaveModel saveModel,
            InventoryModel inventoryModel,
            Action<CurrencySupplyExecuteResult> onCompleted)
        {
            int rewardAmount = CalculateBatchRewardAmount(
                freeConfig.RewardBase,
                freeConfig.RewardPerBatch,
                saveModel.GetCurrentStageBatch());
            if (freeConfig.DailyLimit > 0)
            {
                saveModel.IncrementDailySupplyUsedCount(freeConfig.Id);
            }

            inventoryModel.AddItem(freeConfig.CurrencyId, rewardAmount);
            string currencyName = inventoryModel.GetDisplayName(freeConfig.CurrencyId);
            SupplyStateChanged?.Invoke(freeConfig.CurrencyId);
            InvokeCompleted(
                onCompleted,
                new CurrencySupplyExecuteResult(
                    true,
                    freeConfig.Id,
                    freeConfig.CurrencyId,
                    rewardAmount,
                    $"领取成功，获得 {currencyName} +{rewardAmount}"));
            return true;
        }

        private bool ExecuteItemExchangeOffer(
            ExchangeCurrencySupplyConfig exchangeConfig,
            PlayerSaveModel saveModel,
            InventoryModel inventoryModel,
            Action<CurrencySupplyExecuteResult> onCompleted)
        {
            string costName = inventoryModel.GetDisplayName(exchangeConfig.CostItemId);
            if (!inventoryModel.TryConsume(exchangeConfig.CostItemId, exchangeConfig.CostCount))
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(
                        false,
                        exchangeConfig.Id,
                        exchangeConfig.CurrencyId,
                        0,
                        $"{costName}不足"));
                return false;
            }

            if (exchangeConfig.DailyLimit > 0)
            {
                saveModel.IncrementDailySupplyUsedCount(exchangeConfig.Id);
            }

            inventoryModel.AddItem(exchangeConfig.CurrencyId, exchangeConfig.RewardCount);
            string currencyName = inventoryModel.GetDisplayName(exchangeConfig.CurrencyId);
            SupplyStateChanged?.Invoke(exchangeConfig.CurrencyId);
            InvokeCompleted(
                onCompleted,
                new CurrencySupplyExecuteResult(
                    true,
                    exchangeConfig.Id,
                    exchangeConfig.CurrencyId,
                    exchangeConfig.RewardCount,
                    $"兑换成功，获得 {currencyName} +{exchangeConfig.RewardCount}"));
            return true;
        }

        private bool ExecuteConsumableOffer(
            ConsumableCurrencySupplyConfig consumableConfig,
            PlayerSaveModel saveModel,
            InventoryModel inventoryModel,
            Action<CurrencySupplyExecuteResult> onCompleted)
        {
            string itemName = inventoryModel.GetDisplayName(consumableConfig.ConsumableItemId);
            if (!inventoryModel.TryConsume(consumableConfig.ConsumableItemId, consumableConfig.ConsumeCount))
            {
                InvokeCompleted(
                    onCompleted,
                    new CurrencySupplyExecuteResult(
                        false,
                        consumableConfig.Id,
                        consumableConfig.CurrencyId,
                        0,
                        $"背包内{itemName}不足"));
                return false;
            }

            if (consumableConfig.DailyLimit > 0)
            {
                saveModel.IncrementDailySupplyUsedCount(consumableConfig.Id);
            }

            inventoryModel.AddItem(consumableConfig.CurrencyId, consumableConfig.RewardCount);
            string currencyName = inventoryModel.GetDisplayName(consumableConfig.CurrencyId);
            SupplyStateChanged?.Invoke(consumableConfig.CurrencyId);
            InvokeCompleted(
                onCompleted,
                new CurrencySupplyExecuteResult(
                    true,
                    consumableConfig.Id,
                    consumableConfig.CurrencyId,
                    consumableConfig.RewardCount,
                    $"使用成功，获得 {currencyName} +{consumableConfig.RewardCount}"));
            return true;
        }

        private static bool IsDailyLimitReached(CurrencySupplyConfig config, PlayerSaveModel saveModel)
        {
            if (config.DailyLimit <= 0)
            {
                return false;
            }

            return saveModel.GetDailySupplyUsedCount(config.Id) >= config.DailyLimit;
        }

        private static int CalculateBatchRewardAmount(int rewardBase, int rewardPerBatch, int currentBatch)
        {
            int batchOffset = currentBatch > 1 ? currentBatch - 1 : 0;
            return rewardBase + (rewardPerBatch * batchOffset);
        }

        private static CurrencySupplyConfigTable ResolveSupplyTable()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.CurrencySupplyConfigTable;
        }

        private static void InvokeCompleted(
            Action<CurrencySupplyExecuteResult> callback,
            CurrencySupplyExecuteResult result)
        {
            callback?.Invoke(result);
        }

        private sealed class OfferSnapshotComparer : IComparer<CurrencySupplyOfferSnapshot>
        {
            public int Compare(CurrencySupplyOfferSnapshot left, CurrencySupplyOfferSnapshot right)
            {
                int orderComparison = left.SortOrder.CompareTo(right.SortOrder);
                return orderComparison != 0 ? orderComparison : left.OfferID.CompareTo(right.OfferID);
            }
        }
    }
}
