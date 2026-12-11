using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class EquipmentConfigTableProvider : IAlloyConfigTable<EquipmentConfig>
    {
        private readonly EquipmentConfigTable m_table; // Luban 生成的装备配置表。

        public EquipmentConfigTableProvider(EquipmentConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按装备 ID 获取装备配置。</summary>
        /// <param name="configID">装备配置的唯一标识。</param>
        /// <param name="config">成功时返回装备配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out EquipmentConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class EquipmentQualityRuleConfigTableProvider : IAlloyConfigTable<EquipmentQualityRuleConfig>
    {
        private readonly EquipmentQualityRuleConfigTable m_table; // Luban 生成的装备品质升级规则表。

        public EquipmentQualityRuleConfigTableProvider(EquipmentQualityRuleConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按规则 ID 获取装备品质升级规则。</summary>
        /// <param name="configID">规则 ID。</param>
        /// <param name="config">成功时返回品质规则配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out EquipmentQualityRuleConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class GachaBannerConfigTableProvider : IAlloyConfigTable<GachaBannerConfig>
    {
        private readonly GachaBannerConfigTable m_table; // Luban 生成的抽卡卡池主表。

        public GachaBannerConfigTableProvider(GachaBannerConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按卡池 ID 获取抽卡卡池配置。</summary>
        /// <param name="configID">卡池 ID。</param>
        /// <param name="config">成功时返回卡池配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out GachaBannerConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class GachaPoolConfigTableProvider : IAlloyConfigTable<GachaPoolConfig>
    {
        private readonly GachaPoolConfigTable m_table; // Luban 生成的抽卡掉落池明细表。

        public GachaPoolConfigTableProvider(GachaPoolConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按条目 ID 获取抽卡掉落条目配置。</summary>
        /// <param name="configID">掉落条目 ID。</param>
        /// <param name="config">成功时返回掉落条目配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out GachaPoolConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class WheelConfigTableProvider : IAlloyConfigTable<WheelConfig>
    {
        private readonly WheelConfigTable m_table; // Luban 生成的每日转盘 10 格配置表。

        public WheelConfigTableProvider(WheelConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按格号 ID 获取转盘配置。</summary>
        /// <param name="configID">转盘格号 ID（1~10）。</param>
        /// <param name="config">成功时返回转盘格子配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out WheelConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class SevenDayConfigTableProvider : IAlloyConfigTable<SevenDayConfig>
    {
        private readonly SevenDayConfigTable m_table; // Luban 生成的 7 天登录留存活动配置表。

        public SevenDayConfigTableProvider(SevenDayConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按配置 ID 获取 7 天活动奖励配置。</summary>
        /// <param name="configID">配置 ID（1~7）。</param>
        /// <param name="config">成功时返回当日奖励配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out SevenDayConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class GameBalanceConfigTableProvider : IAlloyConfigTable<GameBalanceConfig>
    {
        private readonly GameBalanceConfigTable m_table; // Luban 生成的全局战斗与经济平衡配置表。

        public GameBalanceConfigTableProvider(GameBalanceConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按 ID 获取全局平衡配置（默认 ID=1）。</summary>
        /// <param name="configID">配置 ID。</param>
        /// <param name="config">成功时返回全局平衡配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out GameBalanceConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class SystemPowerBudgetConfigTableProvider : IAlloyConfigTable<SystemPowerBudgetConfig>
    {
        private readonly SystemPowerBudgetConfigTable m_table; // Luban 生成的未来扩展系统战力预算表。

        public SystemPowerBudgetConfigTableProvider(SystemPowerBudgetConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按 ID 获取单系统战力预算配置。</summary>
        /// <param name="configID">配置 ID。</param>
        /// <param name="config">成功时返回系统预算配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out SystemPowerBudgetConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class CurrencySupplyConfigTableProvider : IAlloyConfigTable<CurrencySupplyConfig>
    {
        private readonly CurrencySupplyConfigTable m_table; // Luban 生成的货币补给档位配置表。

        public CurrencySupplyConfigTableProvider(CurrencySupplyConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按档位 ID 获取货币补给配置。</summary>
        /// <param name="configID">补给档位 ID。</param>
        /// <param name="config">成功时返回对应多态补给配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out CurrencySupplyConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
