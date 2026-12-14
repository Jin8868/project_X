using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>apply_buff 动作强类型参数。</summary>
    public sealed class ApplyBuffActionArgs
    {
        /// <summary>要施加的 Buff 配置 ID。</summary>
        public int BuffID { get; set; }

        /// <summary>目标范围枚举（Self / AllEnemies / AllAllies / Target）。</summary>
        public EBuffTargetScope TargetScope { get; set; }

        /// <summary>单次施加的层数（默认 1）。</summary>
        public int StackCount { get; set; }

        /// <summary>可选范围半径（小于等于 0 表示全场圈人，大于 0 表示以自身为圆心圈人）。</summary>
        public float Radius { get; set; }

        /// <summary>要求目标包含的标签掩码（可由 AllAllies+summon 或 tagFilter 解析）。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>
    /// 施加 Buff 动作（apply_buff）：复用 CombatUnitManager 零分配圈人逻辑按阵营与标签批量挂 Buff。
    /// </summary>
    public sealed class ApplyBuffAction : IAction
    {
        private readonly int m_buffID; // 目标 Buff ID。
        private readonly EBuffTargetScope m_targetScope; // 目标范围枚举。
        private readonly int m_stackCount; // 单次施加层数。
        private readonly float m_radius; // 可选光环作用半径。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。
        private readonly List<CombatUnitBase> m_targetBuffer = new List<CombatUnitBase>(); // 零分配圈人复用缓冲。

        /// <summary>构造施加 Buff 动作。</summary>
        /// <param name="args">强类型参数。</param>
        public ApplyBuffAction(ApplyBuffActionArgs args)
        {
            m_buffID = args.BuffID;
            m_targetScope = args.TargetScope;
            m_stackCount = args.StackCount > 0 ? args.StackCount : 1;
            m_radius = Mathf.Max(0f, args.Radius);
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <summary>获取引用的 Buff 配置 ID（供静态校验器校验引用完整性）。</summary>
        public int BuffID => m_buffID;

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (unit == null)
            {
                return;
            }

            switch (m_targetScope)
            {
                case EBuffTargetScope.Self:
                    if (UnitTagRegistry.Matches(unit.Tags, m_requiredTags, m_excludedTags))
                    {
                        unit.Buffs.AddBuff(m_buffID, unit, m_stackCount);
                        if (unit is PlayerUnit auraPlayer && auraPlayer.Simulation != null)
                        {
                            auraPlayer.Simulation.SyncPlayerGlobalAurasToAllEnemies(auraPlayer);
                        }
                    }

                    break;

                case EBuffTargetScope.Target:
                    ApplyToLockedOrNearestTarget(unit, state);
                    break;

                case EBuffTargetScope.AllAllies:
                    ApplyToFaction(unit, unit.Faction, includeUntargetable: true);
                    break;

                case EBuffTargetScope.AllEnemies:
                    EBattleFaction enemyFaction = unit.Faction == EBattleFaction.Player
                        ? EBattleFaction.Enemy
                        : EBattleFaction.Player;
                    ApplyToFaction(unit, enemyFaction, includeUntargetable: false);
                    break;
            }
        }

        private void ApplyToLockedOrNearestTarget(CombatUnitBase unit, BehaviorState state)
        {
            CombatUnitBase target = state.LockedTarget;
            if ((target == null || !target.IsAlive) && unit.Simulation != null)
            {
                target = unit.Simulation.UnitManager.FindEnemyTarget(
                    unit,
                    ETargetStrategy.Nearest,
                    m_radius,
                    m_requiredTags,
                    m_excludedTags);
            }

            if (target != null && UnitTagRegistry.Matches(target.Tags, m_requiredTags, m_excludedTags))
            {
                target.Buffs.AddBuff(m_buffID, unit, m_stackCount);
            }
        }

        private void ApplyToFaction(CombatUnitBase source, EBattleFaction faction, bool includeUntargetable)
        {
            if (source.Simulation == null)
            {
                return;
            }

            source.Simulation.UnitManager.QueryUnitsByFaction(
                faction,
                source.Position,
                m_radius,
                m_requiredTags,
                m_excludedTags,
                includeUntargetable,
                m_targetBuffer);

            for (int index = 0; index < m_targetBuffer.Count; index++)
            {
                m_targetBuffer[index].Buffs.AddBuff(m_buffID, source, m_stackCount);
            }

            m_targetBuffer.Clear();
        }
    }

    /// <summary>ApplyBuff 动作工厂构建器（仅在工厂边界读取 ApplyBuffStepConfig，零字符串拼接解析）。</summary>
    public sealed class ApplyBuffActionBuilder : IActionBuilder<ApplyBuffStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(ApplyBuffStepConfig config, ActionBuildContext context)
        {
            if (context.Repository != null && !context.Repository.TryGetBuffDefinition(config.BuffId, out _))
            {
                throw new FormatException(
                    $"[ApplyBuffAction] {context.SourceContext} 引用的 buff_id={config.BuffId} 在 buffs 表中不存在。");
            }

            if (!Enum.IsDefined(typeof(EBuffTargetScope), config.TargetScope))
            {
                throw new FormatException($"[ApplyBuffAction] {context.SourceContext} 的 target_scope 非法。");
            }

            if (config.StackCount <= 0)
            {
                throw new FormatException($"[ApplyBuffAction] {context.SourceContext} 的 stack_count 必须大于 0。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            return new ApplyBuffAction(new ApplyBuffActionArgs
            {
                BuffID = config.BuffId,
                TargetScope = config.TargetScope,
                StackCount = config.StackCount,
                Radius = config.Radius,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            });
        }
    }
}
