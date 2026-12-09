using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class ArtConfigTableProvider : IAlloyConfigTable<ArtConfig>
    {
        private readonly ArtConfigTable m_table; // Luban 生成的美术表现配置表。

        public ArtConfigTableProvider(ArtConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按美术 ID 获取美术配置。</summary>
        /// <param name="configID">美术配置的唯一标识。</param>
        /// <param name="config">成功时返回美术配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out ArtConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class BehaviorConfigTableProvider : IAlloyConfigTable<BehaviorConfig>
    {
        private readonly BehaviorConfigTable m_table; // Luban 生成的行为配置表。

        public BehaviorConfigTableProvider(BehaviorConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按行为 ID 获取行为配置。</summary>
        /// <param name="configID">行为配置的唯一标识。</param>
        /// <param name="config">成功时返回行为配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out BehaviorConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class BehaviorConditionConfigTableProvider : IAlloyConfigTable<BehaviorConditionConfig>
    {
        private readonly BehaviorConditionConfigTable m_table; // Luban 生成的行为触发器子表。

        public BehaviorConditionConfigTableProvider(BehaviorConditionConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按子条件 ID 获取触发器子表记录。</summary>
        /// <param name="configID">子条件配置的唯一标识。</param>
        /// <param name="config">成功时返回子条件配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out BehaviorConditionConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class BehaviorStepConfigTableProvider : IAlloyConfigTable<BehaviorStepConfig>
    {
        private readonly BehaviorStepConfigTable m_table; // Luban 生成的行为动作子表。

        public BehaviorStepConfigTableProvider(BehaviorStepConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按子步骤 ID 获取动作子表记录。</summary>
        /// <param name="configID">子步骤配置的唯一标识。</param>
        /// <param name="config">成功时返回子步骤配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out BehaviorStepConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class UnitConfigTableProvider : IAlloyConfigTable<UnitConfig>
    {
        private readonly UnitConfigTable m_table; // Luban 生成的单位配置表。

        public UnitConfigTableProvider(UnitConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按单位 ID 获取单位配置。</summary>
        /// <param name="configID">单位配置的唯一标识。</param>
        /// <param name="config">成功时返回单位配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out UnitConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class SkillConfigTableProvider : IAlloyConfigTable<SkillConfig>
    {
        private readonly SkillConfigTable m_table; // Luban 生成的技能配置表。

        public SkillConfigTableProvider(SkillConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按技能 ID 获取技能配置。</summary>
        /// <param name="configID">技能配置的唯一标识。</param>
        /// <param name="config">成功时返回技能配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out SkillConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class BulletEffectConfigTableProvider : IAlloyConfigTable<BulletEffectConfig>
    {
        private readonly BulletEffectConfigTable m_table; // Luban 生成的子弹效果配置表。

        public BulletEffectConfigTableProvider(BulletEffectConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按效果 ID 获取子弹效果配置。</summary>
        /// <param name="configID">子弹效果配置的唯一标识。</param>
        /// <param name="config">成功时返回子弹效果配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out BulletEffectConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class BulletConfigTableProvider : IAlloyConfigTable<BulletConfig>
    {
        private readonly BulletConfigTable m_table; // Luban 生成的子弹配置表。

        public BulletConfigTableProvider(BulletConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按子弹 ID 获取子弹配置。</summary>
        /// <param name="configID">子弹配置的唯一标识。</param>
        /// <param name="config">成功时返回子弹配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out BulletConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }

    internal sealed class WeaponConfigTableProvider : IAlloyConfigTable<WeaponConfig>
    {
        private readonly WeaponConfigTable m_table; // Luban 生成的武器配置表。

        public WeaponConfigTableProvider(WeaponConfigTable table)
        {
            m_table = table;
        }

        /// <summary>尝试按武器 ID 获取武器配置。</summary>
        /// <param name="configID">武器配置的唯一标识。</param>
        /// <param name="config">成功时返回武器配置。</param>
        /// <returns>找到记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out WeaponConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
