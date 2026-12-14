using System;
using System.Collections.Generic;

namespace Game.Data
{
    /// <summary>
    /// 玩家本地持久化主存档数据结构（适配 Unity JsonUtility 全平台序列化）。
    /// </summary>
    [Serializable]
    public sealed class PlayerSaveData
    {
        /// <summary>存档结构版本号，用于后续迁移兼容。</summary>
        public int SchemaVersion = 5;

        /// <summary>背景音乐是否开启。</summary>
        public bool MusicEnabled = true;

        /// <summary>背景音乐音量（0~1）。</summary>
        public float MusicVolume = 1f;

        /// <summary>游戏音效是否开启。</summary>
        public bool SfxEnabled = true;

        /// <summary>游戏音效音量（0~1）。</summary>
        public float SfxVolume = 1f;

        /// <summary>目标渲染帧率（30 或 60）。</summary>
        public int TargetFrameRate = 60;

        /// <summary>当前已通关的最高关卡 ID，0 表示尚未通关任何关卡。</summary>
        public int HighestClearedLevelID;

        /// <summary>当前体力点数。</summary>
        public int CurrentStamina;

        /// <summary>上次体力恢复结算的 UTC 时间戳（秒）。</summary>
        public long LastStaminaRegenUtcSeconds;

        /// <summary>上次执行每日次数重置的本地日期键（yyyyMMdd）。</summary>
        public string DailyResetDateKey;

        /// <summary>下一件新获得装备分配的唯一实例 ID。</summary>
        public int NextEquipmentUid = 1;

        /// <summary>玩家持有的货币与道具数量清单。</summary>
        public List<ItemCountSaveEntry> Items = new List<ItemCountSaveEntry>();

        /// <summary>当日各货币补给档位的已使用次数记录。</summary>
        public List<DailySupplyUsageEntry> DailySupplyUsages = new List<DailySupplyUsageEntry>();

        /// <summary>各抽卡卡池的保底抽数、每日免费单抽次数与广告十连进度记录。</summary>
        public List<GachaBannerSaveEntry> GachaBanners = new List<GachaBannerSaveEntry>();

        /// <summary>玩家背包内全部正式装备实例清单（含已穿戴与未穿戴装备）。</summary>
        public List<EquipmentSaveEntry> Equipments = new List<EquipmentSaveEntry>();

        /// <summary>幸运转盘上次按凌晨 5:00 刷新的日期键（yyyyMMdd）。</summary>
        public string WheelDailyResetDateKey;

        /// <summary>幸运转盘当日已使用的免费抽奖次数。</summary>
        public int WheelDailyFreeUsed;

        /// <summary>幸运转盘当日已使用的看视频抽奖次数。</summary>
        public int WheelDailyAdUsed;

        /// <summary>幸运转盘历史累计抽奖次数。</summary>
        public int WheelTotalSpins;

        /// <summary>七日签到上次计入登录天数的凌晨 5:00 日期键（yyyyMMdd）。</summary>
        public string SevenDayLastLoginDateKey;

        /// <summary>七日签到累计登录天数（1~7）。</summary>
        public int SevenDayLoginDays = 1;

        /// <summary>七日签到已领取天数位掩码（bit 0~6 对应第 1~7 天）。</summary>
        public int SevenDayClaimedMask;
    }

    /// <summary>
    /// 单个道具或货币的存档数量条目。
    /// </summary>
    [Serializable]
    public sealed class ItemCountSaveEntry
    {
        /// <summary>道具配置 ID。</summary>
        public int ItemID;

        /// <summary>当前持有数量。</summary>
        public long Count;
    }

    /// <summary>
    /// 单条货币补给档位的当日使用次数条目。
    /// </summary>
    [Serializable]
    public sealed class DailySupplyUsageEntry
    {
        /// <summary>货币补给档位配置 ID。</summary>
        public int OfferID;

        /// <summary>当日已领取或兑换次数。</summary>
        public int UsedCount;
    }

    /// <summary>
    /// 单个抽卡卡池的持久化状态条目。
    /// </summary>
    [Serializable]
    public sealed class GachaBannerSaveEntry
    {
        /// <summary>卡池配置 ID。</summary>
        public int BannerID;

        /// <summary>当前距离史诗大保底已累计的抽数。</summary>
        public int PityCount;

        /// <summary>当日已消耗的激励视频免费单抽次数（跨日清零）。</summary>
        public int DailyAdSingleUsed;

        /// <summary>免费广告十连当前累计观看进度（跨日保留，达标触发十连后清零）。</summary>
        public int AdTenProgress;
    }

    /// <summary>
    /// 单件玩家装备实例的持久化存档条目。
    /// </summary>
    [Serializable]
    public sealed class EquipmentSaveEntry
    {
        /// <summary>装备实例唯一标识。</summary>
        public int Uid;

        /// <summary>对应 EquipmentConfigTable 的配置 ID。</summary>
        public int ConfigID;

        /// <summary>当前强化等级（从 1 开始）。</summary>
        public int Level = 1;

        /// <summary>当前升阶突破阶数（0~3）。</summary>
        public int AscendTier;

        /// <summary>当前是否穿戴在对应槽位上。</summary>
        public bool IsEquipped;
    }
}
