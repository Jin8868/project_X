using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 七日签到单日领奖状态。
    /// </summary>
    public enum ESevenDayStatus
    {
        /// <summary>尚未达到登录天数，锁定中。</summary>
        Locked = 0,

        /// <summary>已解锁且未领取，可立即领取。</summary>
        Claimable = 1,

        /// <summary>已领取。</summary>
        Claimed = 2,
    }

    /// <summary>
    /// 七日签到单日展示快照（屏蔽 Luban 配置表对象）。
    /// </summary>
    public readonly struct SevenDayEntrySnapshot
    {
        /// <summary>签到天数（1~7）。</summary>
        public readonly int Day;

        /// <summary>主奖励类型（道具或装备）。</summary>
        public readonly EGachaRewardType MainRewardType;

        /// <summary>主奖励目标道具或装备 ID。</summary>
        public readonly int MainTargetID;

        /// <summary>主奖励数量。</summary>
        public readonly int MainCount;

        /// <summary>副奖励道具 ID（0 表示无副奖励）。</summary>
        public readonly int SubItemID;

        /// <summary>副奖励道具数量。</summary>
        public readonly int SubItemCount;

        /// <summary>当日领奖状态。</summary>
        public readonly ESevenDayStatus Status;

        /// <summary>是否为高亮重点大奖日（如第 3 天防具、第 5 天十连券、第 7 天蓝武）。</summary>
        public readonly bool IsHighlightDay;

        /// <summary>
        /// 构造七日签到单日展示快照。
        /// </summary>
        /// <param name="day">天数（1~7）。</param>
        /// <param name="mainRewardType">主奖励类型。</param>
        /// <param name="mainTargetID">主奖励目标 ID。</param>
        /// <param name="mainCount">主奖励数量。</param>
        /// <param name="subItemID">副奖励道具 ID。</param>
        /// <param name="subItemCount">副奖励数量。</param>
        /// <param name="status">领奖状态。</param>
        public SevenDayEntrySnapshot(
            int day,
            EGachaRewardType mainRewardType,
            int mainTargetID,
            int mainCount,
            int subItemID,
            int subItemCount,
            ESevenDayStatus status)
        {
            Day = day;
            MainRewardType = mainRewardType;
            MainTargetID = mainTargetID;
            MainCount = mainCount;
            SubItemID = subItemID;
            SubItemCount = subItemCount;
            Status = status;
            IsHighlightDay = mainRewardType == EGachaRewardType.Equipment || day == 5 || day == 7;
        }
    }

    /// <summary>
    /// 七日签到单次领取结果。
    /// </summary>
    public readonly struct SevenDayClaimResult
    {
        /// <summary>是否领取成功。</summary>
        public readonly bool Succeeded;

        /// <summary>领取的签到天数（1~7）。</summary>
        public readonly int Day;

        /// <summary>实际发放的主奖励类型。</summary>
        public readonly EGachaRewardType MainRewardType;

        /// <summary>主奖励目标 ID。</summary>
        public readonly int MainTargetID;

        /// <summary>主奖励数量。</summary>
        public readonly int MainCount;

        /// <summary>副奖励道具 ID。</summary>
        public readonly int SubItemID;

        /// <summary>副奖励数量。</summary>
        public readonly int SubItemCount;

        /// <summary>
        /// 构造七日签到领取结果。
        /// </summary>
        /// <param name="succeeded">是否成功。</param>
        /// <param name="day">天数。</param>
        /// <param name="mainRewardType">主奖励类型。</param>
        /// <param name="mainTargetID">主奖励目标 ID。</param>
        /// <param name="mainCount">主奖励数量。</param>
        /// <param name="subItemID">副奖励道具 ID。</param>
        /// <param name="subItemCount">副奖励数量。</param>
        public SevenDayClaimResult(
            bool succeeded,
            int day,
            EGachaRewardType mainRewardType,
            int mainTargetID,
            int mainCount,
            int subItemID,
            int subItemCount)
        {
            Succeeded = succeeded;
            Day = day;
            MainRewardType = mainRewardType;
            MainTargetID = mainTargetID;
            MainCount = mainCount;
            SubItemID = subItemID;
            SubItemCount = subItemCount;
        }

        /// <summary>
        /// 构造失败的领取结果。
        /// </summary>
        /// <returns>失败结果。</returns>
        public static SevenDayClaimResult Fail()
        {
            return new SevenDayClaimResult(false, 0, EGachaRewardType.Item, 0, 0, 0, 0);
        }
    }

    /// <summary>
    /// 七日登录签到业务模型：管理累计登录天数（凌晨 5:00 跨日）、7 天奖励领取（不含视频双倍）与首页红点。
    /// </summary>
    public sealed class SevenDayModel : ModelBase
    {
        private const int MAXSIGNINDAYS = 7; // 七日签到总天数。

        private readonly List<SevenDayEntrySnapshot> m_entriesBuffer =
            new List<SevenDayEntrySnapshot>(MAXSIGNINDAYS); // 7 日展示条目缓存。
        private bool m_isSubscribedSaveReset; // 是否已订阅存档重置事件。

        /// <summary>
        /// 签到登录天数或领取状态变化时触发（供首页红点与七日界面同步刷新）。
        /// </summary>
        public event Action StateChanged;

        /// <summary>
        /// 获取当前是否存在任意已解锁但未领取的七日签到奖励（用于首页红点显示）。
        /// </summary>
        public bool HasClaimableReward => GetNextClaimableDay() > 0;

        /// <summary>
        /// 获取当前玩家累计登录天数（1~7）。
        /// </summary>
        public int CurrentLoginDays
        {
            get
            {
                EnsureSaveAndProgress();
                return ModelManager.Instance != null
                    ? ModelManager.Instance.Get<PlayerSaveModel>().Data.SevenDayLoginDays
                    : 1;
            }
        }

        /// <summary>
        /// 获取全部 7 天签到的只读展示条目列表（按 Day 1~7 排序）。
        /// </summary>
        /// <returns>七日展示快照只读列表。</returns>
        public IReadOnlyList<SevenDayEntrySnapshot> GetEntries()
        {
            EnsureSaveAndProgress();
            m_entriesBuffer.Clear();
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null || ModelManager.Instance == null)
            {
                return m_entriesBuffer;
            }

            PlayerSaveData data = ModelManager.Instance.Get<PlayerSaveModel>().Data;
            int loginDays = data.SevenDayLoginDays;
            int claimedMask = data.SevenDayClaimedMask;

            IReadOnlyList<SevenDayConfig> configs = GameConfig.StartupTables.SevenDayConfigTable.DataList;
            for (int index = 0; index < configs.Count; index++)
            {
                SevenDayConfig config = configs[index];
                if (config == null || config.Day < 1 || config.Day > MAXSIGNINDAYS)
                {
                    continue;
                }

                ESevenDayStatus status = ResolveDayStatus(config.Day, loginDays, claimedMask);
                int subItemID = 0;
                int subItemCount = 0;
                if (config.SubRewards != null && config.SubRewards.Count > 0 && config.SubRewards[0] != null)
                {
                    subItemID = config.SubRewards[0].ItemId;
                    subItemCount = config.SubRewards[0].Count;
                }

                m_entriesBuffer.Add(new SevenDayEntrySnapshot(
                    config.Day,
                    config.MainRewardType,
                    config.MainTargetId,
                    config.MainCount,
                    subItemID,
                    subItemCount,
                    status));
            }

            return m_entriesBuffer;
        }

        /// <summary>
        /// 获取当前最早一个可领取的签到天数（1~7）；全部已领或无配置时返回 0。
        /// </summary>
        /// <returns>最早可领取天数，不存在时返回 0。</returns>
        public int GetNextClaimableDay()
        {
            IReadOnlyList<SevenDayEntrySnapshot> entries = GetEntries();
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Status == ESevenDayStatus.Claimable)
                {
                    return entries[index].Day;
                }
            }

            return 0;
        }

        /// <summary>
        /// 领取指定天数的签到奖励（单次直接入包落盘，不支持看视频双倍）。
        /// </summary>
        /// <param name="day">目标签到天数（1~7）。</param>
        /// <returns>领取结算结果。</returns>
        public SevenDayClaimResult TryClaimDay(int day)
        {
            EnsureSaveAndProgress();
            if (day < 1 || day > MAXSIGNINDAYS ||
                !GameConfig.IsStartupLoaded ||
                GameConfig.StartupTables == null ||
                ModelManager.Instance == null)
            {
                return SevenDayClaimResult.Fail();
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            PlayerSaveData data = saveModel.Data;
            if (ResolveDayStatus(day, data.SevenDayLoginDays, data.SevenDayClaimedMask) != ESevenDayStatus.Claimable)
            {
                return SevenDayClaimResult.Fail();
            }

            SevenDayConfig config = FindDayConfig(day);
            if (config == null)
            {
                return SevenDayClaimResult.Fail();
            }

            // 发放主奖励（装备入装备背包，道具/货币/体力入道具背包）。
            int mainCount = Math.Max(1, config.MainCount);
            if (config.MainRewardType == EGachaRewardType.Equipment)
            {
                ModelManager.Instance.Get<EquipmentModel>().AddEquipment(config.MainTargetId, mainCount);
            }
            else
            {
                ModelManager.Instance.Get<InventoryModel>().AddItem(config.MainTargetId, mainCount);
            }

            // 发放全部副奖励。
            int firstSubID = 0;
            int firstSubCount = 0;
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            if (config.SubRewards != null)
            {
                for (int index = 0; index < config.SubRewards.Count; index++)
                {
                    ItemReward sub = config.SubRewards[index];
                    if (sub == null || sub.ItemId <= 0 || sub.Count <= 0)
                    {
                        continue;
                    }

                    inventoryModel.AddItem(sub.ItemId, sub.Count);
                    if (firstSubID == 0)
                    {
                        firstSubID = sub.ItemId;
                        firstSubCount = sub.Count;
                    }
                }
            }

            data.SevenDayClaimedMask |= 1 << (day - 1);
            saveModel.RequestSave();
            StateChanged?.Invoke();

            return new SevenDayClaimResult(
                true,
                day,
                config.MainRewardType,
                config.MainTargetId,
                mainCount,
                firstSubID,
                firstSubCount);
        }

        /// <summary>
        /// 调试专用：手动推进七日签到累计登录天数 +1 天（最高 7 天）。
        /// </summary>
        /// <returns>推进后的累计登录天数。</returns>
        public int AdvanceOneDayForDebug()
        {
            if (ModelManager.Instance == null)
            {
                return 1;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            if (saveModel.Data.SevenDayLoginDays < MAXSIGNINDAYS)
            {
                saveModel.Data.SevenDayLoginDays++;
            }

            saveModel.Data.SevenDayLastLoginDateKey = PlayerSaveModel.GetFiveAmDateKey();
            saveModel.RequestSave();
            StateChanged?.Invoke();
            return saveModel.Data.SevenDayLoginDays;
        }

        /// <summary>
        /// 调试专用：重置七日签到回到第 1 天未领取状态。
        /// </summary>
        public void ResetForDebug()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            saveModel.Data.SevenDayLoginDays = 1;
            saveModel.Data.SevenDayClaimedMask = 0;
            saveModel.Data.SevenDayLastLoginDateKey = PlayerSaveModel.GetFiveAmDateKey();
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
            m_entriesBuffer.Clear();
            StateChanged = null;
        }

        private void EnsureSaveAndProgress()
        {
            if (!m_isSubscribedSaveReset && ModelManager.Instance != null)
            {
                ModelManager.Instance.Get<PlayerSaveModel>().SaveReset += HandleSaveReset;
                m_isSubscribedSaveReset = true;
            }

            if (ModelManager.Instance == null)
            {
                return;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            if (saveModel.EnsureSevenDayLoginProgress())
            {
                saveModel.RequestSave();
            }
        }

        private static ESevenDayStatus ResolveDayStatus(int day, int loginDays, int claimedMask)
        {
            int bit = 1 << (day - 1);
            if ((claimedMask & bit) != 0)
            {
                return ESevenDayStatus.Claimed;
            }

            return day <= loginDays ? ESevenDayStatus.Claimable : ESevenDayStatus.Locked;
        }

        private static SevenDayConfig FindDayConfig(int day)
        {
            IReadOnlyList<SevenDayConfig> configs = GameConfig.StartupTables.SevenDayConfigTable.DataList;
            for (int index = 0; index < configs.Count; index++)
            {
                SevenDayConfig config = configs[index];
                if (config != null && config.Day == day)
                {
                    return config;
                }
            }

            return null;
        }

        private void HandleSaveReset()
        {
            StateChanged?.Invoke();
        }
    }
}
