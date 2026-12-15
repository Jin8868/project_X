using Game.Config;

namespace Game.RedDot
{
    /// <summary>
    /// 项目全局红点路径常量定义：采用“|”分隔的前缀树层级，集中收口避免业务散落魔法字符串。
    /// </summary>
    public static class RedDotPaths
    {
        /// <summary>首页模块汇总路径。</summary>
        public const string HOME = "Home";

        /// <summary>首页七日签到入口汇总路径。</summary>
        public const string HOMECHECKIN = "Home|CheckIn";

        /// <summary>七日签到当前可领取奖励叶子路径。</summary>
        public const string HOMECHECKINCLAIMABLE = "Home|CheckIn|Claimable";

        /// <summary>首页幸运转盘入口汇总路径。</summary>
        public const string HOMEWHEEL = "Home|Wheel";

        /// <summary>幸运转盘今日免费抽奖次数叶子路径。</summary>
        public const string HOMEWHEELFREESPIN = "Home|Wheel|FreeSpin";

        /// <summary>盲盒抽卡页签汇总路径。</summary>
        public const string DRAW = "Draw";

        /// <summary>盲盒抽卡可用盲盒券叶子路径。</summary>
        public const string DRAWTICKET = "Draw|Ticket";

        /// <summary>盲盒抽卡今日免费看视频单抽叶子路径。</summary>
        public const string DRAWFREEADSINGLE = "Draw|FreeAdSingle";

        /// <summary>装备页签汇总路径。</summary>
        public const string EQUIPMENT = "Equipment";

        /// <summary>背包中存在可穿戴更优装备叶子路径。</summary>
        public const string EQUIPMENTBETTERGEAR = "Equipment|BetterGear";

        /// <summary>已穿戴装备可升级或可升阶汇总路径。</summary>
        public const string EQUIPMENTUPGRADEABLE = "Equipment|Upgradeable";

        /// <summary>武器槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADEWEAPON = "Equipment|Upgradeable|Weapon";

        /// <summary>手套槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADEGLOVES = "Equipment|Upgradeable|Gloves";

        /// <summary>电池槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADEBATTERY = "Equipment|Upgradeable|Battery";

        /// <summary>背心槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADEVEST = "Equipment|Upgradeable|Vest";

        /// <summary>头盔槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADEHELMET = "Equipment|Upgradeable|Helmet";

        /// <summary>弹簧槽位可强化或升阶叶子路径。</summary>
        public const string EQUIPMENTUPGRADESPRING = "Equipment|Upgradeable|Spring";

        /// <summary>紫装碎片满额可合成随机紫装叶子路径。</summary>
        public const string EQUIPMENTPURPLEFRAGMENT = "Equipment|PurpleFragment";

        /// <summary>通用货币补给模块汇总路径。</summary>
        public const string SUPPLY = "Supply";

        /// <summary>金币补给汇总路径（挂载在顶部金币栏红点位）。</summary>
        public const string SUPPLYGOLD = "Supply|Gold";

        /// <summary>钻石补给汇总路径（挂载在顶部钻石栏红点位）。</summary>
        public const string SUPPLYGEM = "Supply|Gem";

        /// <summary>体力补给汇总路径（挂载在顶部体力栏红点位）。</summary>
        public const string SUPPLYSTAMINA = "Supply|Stamina";

        /// <summary>
        /// 拼接父路径与子节点键生成标准红点路径（用于动态列表项红点）。
        /// </summary>
        /// <param name="parentPath">父级红点路径。</param>
        /// <param name="childKey">子节点键名。</param>
        /// <returns>拼接后的完整红点路径。</returns>
        public static string Combine(string parentPath, string childKey)
        {
            if (string.IsNullOrEmpty(parentPath))
            {
                return childKey ?? string.Empty;
            }

            if (string.IsNullOrEmpty(childKey))
            {
                return parentPath;
            }

            return parentPath + RedDotTree.PATHSEPARATORSTRING + childKey;
        }

        /// <summary>
        /// 获取指定装备部位对应的强化/升阶红点叶子路径。
        /// </summary>
        /// <param name="slot">目标装备部位枚举。</param>
        /// <returns>对应槽位的红点路径常量。</returns>
        public static string GetEquipmentSlotUpgradePath(EEquipmentSlot slot)
        {
            switch (slot)
            {
                case EEquipmentSlot.Weapon:
                    return EQUIPMENTUPGRADEWEAPON;
                case EEquipmentSlot.Gloves:
                    return EQUIPMENTUPGRADEGLOVES;
                case EEquipmentSlot.Battery:
                    return EQUIPMENTUPGRADEBATTERY;
                case EEquipmentSlot.Vest:
                    return EQUIPMENTUPGRADEVEST;
                case EEquipmentSlot.Helmet:
                    return EQUIPMENTUPGRADEHELMET;
                case EEquipmentSlot.Spring:
                    return EQUIPMENTUPGRADESPRING;
                default:
                    return EQUIPMENTUPGRADEABLE;
            }
        }

        /// <summary>
        /// 获取指定货币对应的顶部货币栏补给汇总红点路径。
        /// </summary>
        /// <param name="currencyID">目标货币配置 ID。</param>
        /// <returns>该货币对应的补给汇总红点路径；无效货币 ID 返回空字符串。</returns>
        public static string GetCurrencySupplyPath(int currencyID)
        {
            switch (currencyID)
            {
                case GameDefine.ItemID.GOLD:
                    return SUPPLYGOLD;
                case GameDefine.ItemID.GEM:
                    return SUPPLYGEM;
                case GameDefine.ItemID.STAMINA:
                    return SUPPLYSTAMINA;
                default:
                    return currencyID > 0 ? Combine(SUPPLY, currencyID.ToString()) : string.Empty;
            }
        }

        /// <summary>
        /// 获取指定货币下某条每日免费补给档位的红点叶子路径。
        /// </summary>
        /// <param name="currencyID">目标货币配置 ID。</param>
        /// <param name="offerID">货币补给档位配置 ID。</param>
        /// <returns>该免费档位对应的红点叶子路径；参数无效时返回空字符串。</returns>
        public static string GetCurrencySupplyOfferPath(int currencyID, int offerID)
        {
            string parentPath = GetCurrencySupplyPath(currencyID);
            if (string.IsNullOrEmpty(parentPath) || offerID <= 0)
            {
                return string.Empty;
            }

            return Combine(parentPath, $"Free_{offerID}");
        }
    }
}
