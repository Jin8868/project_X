using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// 全局业务常量与配置标识定义，集中收口避免业务代码出现魔法数字。
    /// </summary>
    public static partial class GameDefine
    {
        /// <summary>
        /// 道具与货币配置 ID（对应 ItemConfigTable）。
        /// </summary>
        public static class ItemID
        {
            /// <summary>金币。</summary>
            public const int GOLD = 1001;

            /// <summary>钻石。</summary>
            public const int GEM = 1002;

            /// <summary>通用强化零件。</summary>
            public const int GEARPART = 1003;

            /// <summary>盲盒抽卡券。</summary>
            public const int GACHATICKET = 1004;

            /// <summary>体力电池（消耗品，使用后恢复体力）。</summary>
            public const int STAMINABATTERY = 1005;

            /// <summary>紫装碎片（集齐 20 片合成随机紫装）。</summary>
            public const int PURPLEFRAGMENT = 1006;

            /// <summary>体力（带上限与自然恢复倒计时的核心资源）。</summary>
            public const int STAMINA = 1007;
        }

        /// <summary>
        /// 各主界面顶部货币栏常用展示预设。
        /// </summary>
        public static class CurrencyPresets
        {
            /// <summary>首页默认顶部货币列表：体力、金币、钻石。</summary>
            public static readonly List<int> Home = new List<int>
            {
                ItemID.STAMINA,
                ItemID.GOLD,
                ItemID.GEM,
            };

            /// <summary>装备页默认顶部货币列表：强化零件、金币、钻石。</summary>
            public static readonly List<int> Equipment = new List<int>
            {
                ItemID.GEARPART,
                ItemID.GOLD,
                ItemID.GEM,
            };

            /// <summary>抽卡页默认顶部货币列表：盲盒券、金币、钻石。</summary>
            public static readonly List<int> Draw = new List<int>
            {
                ItemID.GACHATICKET,
                ItemID.GOLD,
                ItemID.GEM,
            };
        }

        /// <summary>
        /// 全局平衡配置 ID（对应 GameBalanceConfigTable）。
        /// </summary>
        public static class BalanceID
        {
            /// <summary>全局唯一平衡配置条目 ID。</summary>
            public const int DEFAULT = 1;
        }

        /// <summary>
        /// 关卡与章节批次相关常量。
        /// </summary>
        public static class LevelID
        {
            /// <summary>首个关卡 ID。</summary>
            public const int FIRST = 1001;

            /// <summary>每个关卡批次包含的关卡数量。</summary>
            public const int STAGESPERBATCH = 10;
        }

        /// <summary>
        /// 抽卡卡池配置 ID（对应 GachaBannerConfigTable）。
        /// </summary>
        public static class GachaBannerID
        {
            /// <summary>默认玩具盲盒常规卡池 ID。</summary>
            public const int DEFAULT = 1;
        }

        /// <summary>
        /// 激励视频广告位标识。
        /// </summary>
        public static class AdPlacement
        {
            /// <summary>顶部体力补给激励视频广告位。</summary>
            public const string STAMINASUPPLY = "reward_stamina_supply";

            /// <summary>顶部金币补给激励视频广告位。</summary>
            public const string GOLDSUPPLY = "reward_gold_supply";

            /// <summary>顶部钻石补给激励视频广告位。</summary>
            public const string GEMSUPPLY = "reward_gem_supply";

            /// <summary>盲盒免费广告单抽激励视频广告位。</summary>
            public const string GACHAFREESINGLE = "reward_gacha_free_single";

            /// <summary>盲盒免费广告十连进度激励视频广告位。</summary>
            public const string GACHAFREETEN = "reward_gacha_free_ten";

            /// <summary>局内三选一看视频刷新技能激励视频广告位。</summary>
            public const string SKILLREROLL = "reward_skill_reroll";

            /// <summary>局内三选一看视频全部获得技能激励视频广告位。</summary>
            public const string SKILLCLAIMALL = "reward_skill_claim_all";

            /// <summary>战斗失败看视频原地复活激励视频广告位。</summary>
            public const string BATTLEREVIVE = "reward_battle_revive";

            /// <summary>战斗胜利看视频双倍领取奖励激励视频广告位（不限次数）。</summary>
            public const string BATTLEDOUBLE = "reward_battle_double";

            /// <summary>幸运转盘看视频额外抽奖激励视频广告位。</summary>
            public const string WHEELSPIN = "reward_wheel_spin";
        }

        /// <summary>
        /// 本地存档键名常量。
        /// </summary>
        public static class SaveKey
        {
            /// <summary>玩家主进度存档键。</summary>
            public const string PLAYERDATA = "player_save_v1";
        }

        /// <summary>
        /// 通用 UI 资产路径常量（相对 Assets/Res/ 且不含扩展名）。
        /// </summary>
        public static class AssetPath
        {
            /// <summary>货币图标缺失时的兜底占位精灵地址。</summary>
            public const string FALLBACKCURRENCYICON = "Atlas/UI/Icons/Item_Coin";

            /// <summary>激励视频图标精灵地址。</summary>
            public const string REWARDVIDEOICON = "Atlas/UI/Common/RewardVideo";

            /// <summary>转盘高速拨钉音效地址。</summary>
            public const string WHEELTICKSFX = "Audio/WheelUI/WheelTick";

            /// <summary>转盘尾段悬念拨钉音效地址。</summary>
            public const string WHEELTICKSLOWSFX = "Audio/WheelUI/WheelTickSlow";

            /// <summary>转盘常规中奖音效地址。</summary>
            public const string WHEELWINSFX = "Audio/WheelUI/WheelWin";

            /// <summary>蓝色大奖揭晓音效地址。</summary>
            public const string REVEALBLUESFX = "Audio/DrawUI/RevealBlue";

            /// <summary>紫色头奖揭晓音效地址。</summary>
            public const string REVEALPURPLESFX = "Audio/DrawUI/RevealPurple";
        }
    }
}
