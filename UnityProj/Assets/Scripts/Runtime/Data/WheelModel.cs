using System;
using System.Collections.Generic;
using AlloyFramework;
using AlloyFramework.Ads;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 幸运转盘抽奖失败原因分类。
    /// </summary>
    public enum EWheelSpinFailureReason
    {
        /// <summary>无错误。</summary>
        None = 0,

        /// <summary>转盘配置表缺失或无效。</summary>
        ConfigMissing = 1,

        /// <summary>今日免费次数已用尽。</summary>
        FreeLimitReached = 2,

        /// <summary>今日看视频抽奖次数已用尽。</summary>
        AdLimitReached = 3,

        /// <summary>广告服务尚未初始化。</summary>
        AdServiceUnavailable = 4,

        /// <summary>玩家中途退出了激励视频。</summary>
        AdNotCompleted = 5,

        /// <summary>当前已有激励视频或抽奖流程进行中。</summary>
        Busy = 6,
    }

    /// <summary>
    /// 转盘单个扇区格位的只读展示快照（屏蔽 Luban 配置表对象）。
    /// </summary>
    public readonly struct WheelSlotSnapshot
    {
        /// <summary>扇区编号（1~10）。</summary>
        public readonly int SlotID;

        /// <summary>扇区零基索引（0~9）。</summary>
        public readonly int SlotIndex;

        /// <summary>奖励类型（道具或装备）。</summary>
        public readonly EGachaRewardType RewardType;

        /// <summary>目标道具 ID 或装备配置 ID（0 表示按品质随机）。</summary>
        public readonly int TargetID;

        /// <summary>奖励数量。</summary>
        public readonly int Count;

        /// <summary>展示品质档位。</summary>
        public readonly EEquipmentQuality Quality;

        /// <summary>抽奖权重。</summary>
        public readonly int Weight;

        /// <summary>是否为紫色武器头奖格位。</summary>
        public readonly bool IsPurpleJackpot;

        /// <summary>
        /// 构造单个转盘格位展示快照。
        /// </summary>
        /// <param name="slotID">扇区编号（1~10）。</param>
        /// <param name="slotIndex">零基索引（0~9）。</param>
        /// <param name="rewardType">奖励类型。</param>
        /// <param name="targetID">目标道具或装备 ID。</param>
        /// <param name="count">奖励数量。</param>
        /// <param name="quality">品质档位。</param>
        /// <param name="weight">抽奖权重。</param>
        public WheelSlotSnapshot(
            int slotID,
            int slotIndex,
            EGachaRewardType rewardType,
            int targetID,
            int count,
            EEquipmentQuality quality,
            int weight)
        {
            SlotID = slotID;
            SlotIndex = slotIndex;
            RewardType = rewardType;
            TargetID = targetID;
            Count = count;
            Quality = quality;
            Weight = weight;
            IsPurpleJackpot = rewardType == EGachaRewardType.Equipment && quality == EEquipmentQuality.Purple;
        }
    }

    /// <summary>
    /// 幸运转盘当前面向 UI 展示的整体状态快照。
    /// </summary>
    public readonly struct WheelStateSnapshot
    {
        /// <summary>配置是否有效。</summary>
        public readonly bool IsValid;

        /// <summary>每日免费次数上限。</summary>
        public readonly int FreeLimit;

        /// <summary>今日已使用的免费次数。</summary>
        public readonly int FreeUsed;

        /// <summary>今日剩余免费次数。</summary>
        public readonly int FreeRemaining;

        /// <summary>每日看视频抽奖次数上限。</summary>
        public readonly int AdLimit;

        /// <summary>今日已使用的看视频抽奖次数。</summary>
        public readonly int AdUsed;

        /// <summary>今日剩余看视频抽奖次数。</summary>
        public readonly int AdRemaining;

        /// <summary>今日总剩余可抽奖次数。</summary>
        public readonly int TotalRemaining;

        /// <summary>历史累计抽奖总次数。</summary>
        public readonly int TotalSpins;

        /// <summary>当前是否正处于激励视频播放中。</summary>
        public readonly bool IsWatchingAd;

        /// <summary>
        /// 构造幸运转盘整体状态快照。
        /// </summary>
        /// <param name="isValid">配置是否有效。</param>
        /// <param name="freeLimit">免费上限。</param>
        /// <param name="freeUsed">已用免费次数。</param>
        /// <param name="adLimit">广告上限。</param>
        /// <param name="adUsed">已用广告次数。</param>
        /// <param name="totalSpins">历史累计抽数。</param>
        /// <param name="isWatchingAd">是否正在播放激励视频。</param>
        public WheelStateSnapshot(
            bool isValid,
            int freeLimit,
            int freeUsed,
            int adLimit,
            int adUsed,
            int totalSpins,
            bool isWatchingAd)
        {
            IsValid = isValid;
            FreeLimit = freeLimit;
            FreeUsed = freeUsed;
            FreeRemaining = Math.Max(0, freeLimit - freeUsed);
            AdLimit = adLimit;
            AdUsed = adUsed;
            AdRemaining = Math.Max(0, adLimit - adUsed);
            TotalRemaining = FreeRemaining + AdRemaining;
            TotalSpins = totalSpins;
            IsWatchingAd = isWatchingAd;
        }
    }

    /// <summary>
    /// 单次幸运转盘抽奖结算结果。
    /// </summary>
    public readonly struct WheelSpinResult
    {
        /// <summary>本次抽奖是否成功。</summary>
        public readonly bool Succeeded;

        /// <summary>失败原因。</summary>
        public readonly EWheelSpinFailureReason FailureReason;

        /// <summary>命中的扇区零基索引（0~9）。</summary>
        public readonly int SlotIndex;

        /// <summary>命中的扇区编号（1~10）。</summary>
        public readonly int SlotID;

        /// <summary>实际发放的奖励类型。</summary>
        public readonly EGachaRewardType RewardType;

        /// <summary>实际发放的目标道具或装备 ID。</summary>
        public readonly int ResolvedTargetID;

        /// <summary>实际发放的数量。</summary>
        public readonly int Count;

        /// <summary>奖励品质档位。</summary>
        public readonly EEquipmentQuality Quality;

        /// <summary>
        /// 构造单次转盘结算结果。
        /// </summary>
        /// <param name="succeeded">是否成功。</param>
        /// <param name="failureReason">失败原因。</param>
        /// <param name="slotIndex">命中格位零基索引。</param>
        /// <param name="slotID">命中格位编号。</param>
        /// <param name="rewardType">奖励类型。</param>
        /// <param name="resolvedTargetID">实际发放的目标 ID。</param>
        /// <param name="count">发放数量。</param>
        /// <param name="quality">奖励品质。</param>
        public WheelSpinResult(
            bool succeeded,
            EWheelSpinFailureReason failureReason,
            int slotIndex,
            int slotID,
            EGachaRewardType rewardType,
            int resolvedTargetID,
            int count,
            EEquipmentQuality quality)
        {
            Succeeded = succeeded;
            FailureReason = failureReason;
            SlotIndex = slotIndex;
            SlotID = slotID;
            RewardType = rewardType;
            ResolvedTargetID = resolvedTargetID;
            Count = count;
            Quality = quality;
        }

        /// <summary>
        /// 构造失败结果。
        /// </summary>
        /// <param name="reason">失败原因。</param>
        /// <returns>失败的结算结果对象。</returns>
        public static WheelSpinResult Fail(EWheelSpinFailureReason reason)
        {
            return new WheelSpinResult(
                false,
                reason,
                -1,
                0,
                EGachaRewardType.Item,
                0,
                0,
                EEquipmentQuality.Green);
        }
    }

    /// <summary>
    /// 10 格幸运转盘业务模型：管理每日凌晨 5:00 刷新（免费 1 次 + 看视频 1 次）、加权随机与发奖落盘。
    /// </summary>
    public sealed class WheelModel : ModelBase
    {
        private const int DEFAULTDAILYFREELIMIT = 1; // 默认每日免费抽奖次数上限。
        private const int DEFAULTDAILYADLIMIT = 1; // 默认每日看视频抽奖次数上限。

        private readonly List<WheelSlotSnapshot> m_slotBuffer =
            new List<WheelSlotSnapshot>(10); // 10 格展示快照缓存。
        private readonly List<int> m_randomEquipCandidates =
            new List<int>(16); // 按品质随机抽取装备时的候选 ID 缓冲。
        private readonly System.Random m_random = new System.Random(); // 伪随机数生成器。

        private bool m_isWatchingAd; // 是否正处于转盘激励视频广告播放中。
        private Action<WheelSpinResult> m_pendingAdCallback; // 当前激励视频结束后的业务回调。
        private bool m_isSubscribedSaveReset; // 是否已订阅存档重置事件。

        /// <summary>
        /// 转盘可用次数或状态发生变化时触发（供首页红点与转盘界面同步刷新）。
        /// </summary>
        public event Action StateChanged;

        /// <summary>
        /// 获取首页幸运转盘入口是否需要展示红点（今日免费次数大于 0 时点亮）。
        /// </summary>
        public bool HasRedDot
        {
            get
            {
                WheelStateSnapshot snapshot = GetSnapshot();
                return snapshot.IsValid && snapshot.FreeRemaining > 0;
            }
        }

        /// <summary>
        /// 获取全部 10 个转盘格位的只读展示快照（按格号 1~10 升序）。
        /// </summary>
        /// <returns>格位快照只读列表。</returns>
        public IReadOnlyList<WheelSlotSnapshot> GetSlots()
        {
            m_slotBuffer.Clear();
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return m_slotBuffer;
            }

            IReadOnlyList<WheelConfig> configs = GameConfig.StartupTables.WheelConfigTable.DataList;
            if (configs == null || configs.Count == 0)
            {
                return m_slotBuffer;
            }

            for (int index = 0; index < configs.Count; index++)
            {
                WheelConfig config = configs[index];
                if (config == null)
                {
                    continue;
                }

                m_slotBuffer.Add(new WheelSlotSnapshot(
                    config.Id,
                    m_slotBuffer.Count,
                    config.RewardType,
                    config.TargetId,
                    config.Count,
                    config.Quality,
                    config.Weight));
            }

            return m_slotBuffer;
        }

        /// <summary>
        /// 获取当前幸运转盘的只读状态快照（自动检查凌晨 5:00 跨天重置）。
        /// </summary>
        /// <returns>转盘状态快照。</returns>
        public WheelStateSnapshot GetSnapshot()
        {
            EnsureSaveResetSubscribed();
            bool hasConfig = GameConfig.IsStartupLoaded &&
                GameConfig.StartupTables != null &&
                GameConfig.StartupTables.WheelConfigTable.DataList.Count > 0;
            if (!hasConfig || ModelManager.Instance == null)
            {
                return new WheelStateSnapshot(false, 0, 0, 0, 0, 0, m_isWatchingAd);
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            if (saveModel.EnsureWheelDailyReset())
            {
                saveModel.RequestSave();
            }

            ResolveDailyLimits(out int freeLimit, out int adLimit);
            PlayerSaveData data = saveModel.Data;
            return new WheelStateSnapshot(
                true,
                freeLimit,
                data.WheelDailyFreeUsed,
                adLimit,
                data.WheelDailyAdUsed,
                data.WheelTotalSpins,
                m_isWatchingAd);
        }

        /// <summary>
        /// 尝试消耗今日免费次数进行一次幸运转盘抽奖并立即落盘奖励。
        /// </summary>
        /// <returns>单次转盘结算结果。</returns>
        public WheelSpinResult TrySpinFree()
        {
            if (m_isWatchingAd)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.Busy);
            }

            WheelStateSnapshot snapshot = GetSnapshot();
            if (!snapshot.IsValid)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.ConfigMissing);
            }

            if (snapshot.FreeRemaining <= 0)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.FreeLimitReached);
            }

            return ExecuteSpinAndGrant(isAdSpin: false);
        }

        /// <summary>
        /// 尝试通过观看激励视频进行一次幸运转盘抽奖，视频完整播完后立即结算落盘并回调。
        /// </summary>
        /// <param name="onCompleted">抽奖结束回调（包含命中格位或失败原因）。</param>
        public void TrySpinByAd(Action<WheelSpinResult> onCompleted)
        {
            if (m_isWatchingAd)
            {
                onCompleted?.Invoke(WheelSpinResult.Fail(EWheelSpinFailureReason.Busy));
                return;
            }

            WheelStateSnapshot snapshot = GetSnapshot();
            if (!snapshot.IsValid)
            {
                onCompleted?.Invoke(WheelSpinResult.Fail(EWheelSpinFailureReason.ConfigMissing));
                return;
            }

            if (snapshot.AdRemaining <= 0)
            {
                onCompleted?.Invoke(WheelSpinResult.Fail(EWheelSpinFailureReason.AdLimitReached));
                return;
            }

            if (AdManager.Instance == null)
            {
                onCompleted?.Invoke(WheelSpinResult.Fail(EWheelSpinFailureReason.AdServiceUnavailable));
                return;
            }

            m_isWatchingAd = true;
            m_pendingAdCallback = onCompleted;
            StateChanged?.Invoke();
            AdManager.Instance.ShowRewardedVideo(GameDefine.AdPlacement.WHEELSPIN, HandleAdVideoCompleted);
        }

        /// <summary>
        /// 在 UIAdButton 完成激励视频播放后立即结算一次看视频转盘抽奖并落盘。
        /// </summary>
        /// <returns>本次抽奖的结算结果。</returns>
        public WheelSpinResult CompleteAdSpin()
        {
            if (m_isWatchingAd)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.Busy);
            }

            WheelStateSnapshot snapshot = GetSnapshot();
            if (!snapshot.IsValid)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.ConfigMissing);
            }

            if (snapshot.AdRemaining <= 0)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.AdLimitReached);
            }

            return ExecuteSpinAndGrant(isAdSpin: true);
        }

        /// <summary>
        /// 调试专用：立即重置今日转盘免费次数与看视频次数。
        /// </summary>
        public void ResetTodayForDebug()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            saveModel.Data.WheelDailyFreeUsed = 0;
            saveModel.Data.WheelDailyAdUsed = 0;
            saveModel.Data.WheelDailyResetDateKey = PlayerSaveModel.GetFiveAmDateKey();
            saveModel.RequestSave();
            StateChanged?.Invoke();
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            if (m_isSubscribedSaveReset && ModelManager.Instance != null)
            {
                ModelManager.Instance.Get<PlayerSaveModel>().SaveReset -= HandleSaveReset;
            }

            m_isSubscribedSaveReset = false;
            m_isWatchingAd = false;
            m_pendingAdCallback = null;
            m_slotBuffer.Clear();
            m_randomEquipCandidates.Clear();
            StateChanged = null;
        }

        private void HandleAdVideoCompleted(bool isCompleted)
        {
            m_isWatchingAd = false;
            Action<WheelSpinResult> callback = m_pendingAdCallback;
            m_pendingAdCallback = null;

            if (!isCompleted)
            {
                StateChanged?.Invoke();
                callback?.Invoke(WheelSpinResult.Fail(EWheelSpinFailureReason.AdNotCompleted));
                return;
            }

            WheelSpinResult result = ExecuteSpinAndGrant(isAdSpin: true);
            callback?.Invoke(result);
        }

        private WheelSpinResult ExecuteSpinAndGrant(bool isAdSpin)
        {
            IReadOnlyList<WheelSlotSnapshot> slots = GetSlots();
            if (slots.Count == 0 || ModelManager.Instance == null)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.ConfigMissing);
            }

            int selectedIndex = RollWeightedSlotIndex(slots);
            if (selectedIndex < 0 || selectedIndex >= slots.Count)
            {
                return WheelSpinResult.Fail(EWheelSpinFailureReason.ConfigMissing);
            }

            WheelSlotSnapshot chosen = slots[selectedIndex];
            int resolvedTargetID = ResolveAndGrantReward(chosen);

            // 更新当日次数与累计抽数并立即异步持久化，防止动画中途退游丢奖。
            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            if (isAdSpin)
            {
                saveModel.Data.WheelDailyAdUsed++;
            }
            else
            {
                saveModel.Data.WheelDailyFreeUsed++;
            }

            saveModel.Data.WheelTotalSpins++;
            saveModel.RequestSave();
            StateChanged?.Invoke();

            return new WheelSpinResult(
                true,
                EWheelSpinFailureReason.None,
                selectedIndex,
                chosen.SlotID,
                chosen.RewardType,
                resolvedTargetID,
                chosen.Count,
                chosen.Quality);
        }

        private int RollWeightedSlotIndex(IReadOnlyList<WheelSlotSnapshot> slots)
        {
            int totalWeight = 0;
            for (int index = 0; index < slots.Count; index++)
            {
                WheelSlotSnapshot slot = slots[index];
                if (slot.Weight > 0 && IsSlotOnline(slot))
                {
                    totalWeight += slot.Weight;
                }
            }

            if (totalWeight <= 0)
            {
                return 0;
            }

            int roll = m_random.Next(0, totalWeight);
            int accumulated = 0;
            for (int index = 0; index < slots.Count; index++)
            {
                WheelSlotSnapshot slot = slots[index];
                int weight = slot.Weight;
                if (weight <= 0 || !IsSlotOnline(slot))
                {
                    continue;
                }

                accumulated += weight;
                if (roll < accumulated)
                {
                    return index;
                }
            }

            return slots.Count - 1;
        }

        private static bool IsSlotOnline(WheelSlotSnapshot slot)
        {
            if (slot.RewardType != EGachaRewardType.Equipment || slot.TargetID <= 0)
            {
                return true;
            }

            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return true;
            }

            EquipmentConfig equipment = GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(slot.TargetID);
            return equipment != null && equipment.IsOnline;
        }

        private int ResolveAndGrantReward(WheelSlotSnapshot slot)
        {
            int count = Math.Max(1, slot.Count);
            if (slot.RewardType == EGachaRewardType.Equipment)
            {
                int equipID = slot.TargetID > 0 ? slot.TargetID : RollRandomEquipmentByQuality(slot.Quality);
                if (equipID > 0)
                {
                    EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
                    equipmentModel.AddEquipment(equipID, count);
                }

                return equipID;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            inventoryModel.AddItem(slot.TargetID, count);
            return slot.TargetID;
        }

        private int RollRandomEquipmentByQuality(EEquipmentQuality quality)
        {
            m_randomEquipCandidates.Clear();
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return 0;
            }

            IReadOnlyList<EquipmentConfig> all = GameConfig.StartupTables.EquipmentConfigTable.DataList;
            for (int index = 0; index < all.Count; index++)
            {
                EquipmentConfig cfg = all[index];
                if (cfg != null && cfg.IsOnline && cfg.Quality == quality)
                {
                    m_randomEquipCandidates.Add(cfg.Id);
                }
            }

            if (m_randomEquipCandidates.Count == 0)
            {
                return 0;
            }

            return m_randomEquipCandidates[m_random.Next(0, m_randomEquipCandidates.Count)];
        }

        private static void ResolveDailyLimits(out int freeLimit, out int adLimit)
        {
            freeLimit = DEFAULTDAILYFREELIMIT;
            adLimit = DEFAULTDAILYADLIMIT;
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return;
            }

            GameBalanceConfig balance =
                GameConfig.StartupTables.GameBalanceConfigTable.GetOrDefault(GameDefine.BalanceID.DEFAULT);
            if (balance != null)
            {
                freeLimit = Math.Max(0, balance.WheelDailyFreeCount);
                adLimit = Math.Max(0, balance.WheelDailyAdLimit);
            }
        }

        private void EnsureSaveResetSubscribed()
        {
            if (m_isSubscribedSaveReset || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<PlayerSaveModel>().SaveReset += HandleSaveReset;
            m_isSubscribedSaveReset = true;
        }

        private void HandleSaveReset()
        {
            m_isWatchingAd = false;
            m_pendingAdCallback = null;
            StateChanged?.Invoke();
        }
    }
}
