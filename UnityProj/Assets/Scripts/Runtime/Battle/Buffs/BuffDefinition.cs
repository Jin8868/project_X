using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 运行时聚合后的只读 Buff 定义（同 id 多行修正自动合并，运行态绝不写回本定义）。
    /// </summary>
    public sealed class BuffDefinition
    {
        private readonly List<ModifierData> m_modifiers; // 该 Buff 携带的全部修正三元组。
        private readonly bool m_affectsMaxHp; // 是否包含 MaxHp 修正，用于触发特殊血量联动语义。

        /// <summary>
        /// 构造聚合后的只读 Buff 定义。
        /// </summary>
        /// <param name="id">Buff 配置 ID。</param>
        /// <param name="duration">持续秒数（-1 表示永久，随 Clear 消失）。</param>
        /// <param name="stackRule">重复挂载叠加规则。</param>
        /// <param name="maxStack">叠层上限（Stack 规则生效）。</param>
        /// <param name="affectTags">仅对具备这些标签的单位可挂载（None 表示不限）。</param>
        /// <param name="immuneTags">带这些标签的单位可挂载但不生效（免疫）。</param>
        /// <param name="tickInterval">周期触发间隔秒数（小于等于 0 表示非周期型）。</param>
        /// <param name="tickValue">每跳固定数值（负数走 TakeDamage 扣血，正数走 Heal 回血）。</param>
        /// <param name="modifiers">聚合后的修正三元组列表。</param>
        /// <param name="tickAtkRatio">按施法者攻击力比例结算的周期跳伤系数（负数伤害，0 时回退固定 tickValue）。</param>
        /// <param name="vfxArtID">挂载在目标身上的状态常驻特效美术 ID（0 表示无）。</param>
        /// <param name="statusTag">语义状态标签（如 burn / freeze / slow / armor_break / vuln）。</param>
        /// <param name="isOnline">是否已上线（false 时战斗中不允许挂载生效）。</param>
        public BuffDefinition(
            int id,
            float duration,
            EBuffStackRule stackRule,
            int maxStack,
            EUnitTag affectTags,
            EUnitTag immuneTags,
            float tickInterval,
            float tickValue,
            List<ModifierData> modifiers,
            float tickAtkRatio = 0f,
            int vfxArtID = 0,
            string statusTag = "",
            bool isOnline = true)
        {
            Id = id;
            Duration = duration;
            StackRule = stackRule;
            MaxStack = maxStack > 0 ? maxStack : 1;
            AffectTags = affectTags;
            ImmuneTags = immuneTags;
            TickInterval = tickInterval > 0f ? tickInterval : 0f;
            TickValue = tickValue;
            TickAtkRatio = tickAtkRatio;
            VfxArtID = vfxArtID;
            StatusTag = statusTag ?? string.Empty;
            IsOnline = isOnline;
            m_modifiers = modifiers ?? new List<ModifierData>();

            for (int index = 0; index < m_modifiers.Count; index++)
            {
                if (m_modifiers[index].Attr == EBuffAttr.MaxHp)
                {
                    m_affectsMaxHp = true;
                    break;
                }
            }
        }

        /// <summary>获取 Buff ID。</summary>
        public int Id { get; }

        /// <summary>获取持续秒数（-1 表示永久）。</summary>
        public float Duration { get; }

        /// <summary>获取是否为永久 Buff。</summary>
        public bool IsPermanent => Duration < 0f;

        /// <summary>获取叠加规则枚举。</summary>
        public EBuffStackRule StackRule { get; }

        /// <summary>获取叠层上限。</summary>
        public int MaxStack { get; }

        /// <summary>获取生效前置标签掩码（None 表示不限）。</summary>
        public EUnitTag AffectTags { get; }

        /// <summary>获取免疫标签掩码（挂得上但修正与周期效果均不生效）。</summary>
        public EUnitTag ImmuneTags { get; }

        /// <summary>获取周期结算间隔秒数（0 表示非周期型）。</summary>
        public float TickInterval { get; }

        /// <summary>获取每跳固定数值（负数伤害，正数治疗）。</summary>
        public float TickValue { get; }

        /// <summary>获取按施法者攻击力比例结算的周期跳伤系数（负数伤害）。</summary>
        public float TickAtkRatio { get; }

        /// <summary>获取目标身上常驻状态特效的美术 ID（0 表示无）。</summary>
        public int VfxArtID { get; }

        /// <summary>获取语义状态标签（如 burn / freeze / slow）。</summary>
        public string StatusTag { get; }

        /// <summary>获取该 Buff 是否已上线。</summary>
        public bool IsOnline { get; }

        /// <summary>获取是否包含 MaxHp 修正。</summary>
        public bool AffectsMaxHp => m_affectsMaxHp;

        /// <summary>获取只读修正三元组列表。</summary>
        public IReadOnlyList<ModifierData> Modifiers => m_modifiers;
    }

    /// <summary>
    /// 单个 Buff 运行时实例（全部运行态均驻留本对象，绝不修改 BuffDefinition）。
    /// </summary>
    public sealed class BuffInstance
    {
        /// <summary>
        /// 构造 Buff 运行时实例。
        /// </summary>
        /// <param name="definition">聚合后的只读 Buff 定义。</param>
        /// <param name="source">施加来源单位（用于表现层区分敌我与 DoT 归属）。</param>
        /// <param name="initialStack">初始层数。</param>
        /// <exception cref="ArgumentNullException">定义为空时抛出。</exception>
        public BuffInstance(BuffDefinition definition, CombatUnitBase source, int initialStack)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Source = source;
            RemainingDuration = definition.Duration;
            Stack = initialStack > 0 ? initialStack : 1;
            TickTimer = 0f;
        }

        /// <summary>获取只读 Buff 定义。</summary>
        public BuffDefinition Definition { get; }

        /// <summary>获取 Buff ID。</summary>
        public int BuffID => Definition.Id;

        /// <summary>获取或设置最近一次施加来源单位。</summary>
        public CombatUnitBase Source { get; set; }

        /// <summary>获取或设置剩余时长（永久 Buff 为 -1）。</summary>
        public float RemainingDuration { get; set; }

        /// <summary>获取或设置当前叠加层数。</summary>
        public int Stack { get; set; }

        /// <summary>获取或设置周期型 Buff 的跳数累计计时器。</summary>
        public float TickTimer { get; set; }

        /// <summary>获取当前实例是否为永久 Buff。</summary>
        public bool IsPermanent => Definition.IsPermanent;
    }
}
