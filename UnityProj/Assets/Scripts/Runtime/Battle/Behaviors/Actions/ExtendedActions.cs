using System;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>aoe 动作强类型参数。</summary>
    public sealed class AoeActionArgs
    {
        /// <summary>以自身为圆心的范围半径。</summary>
        public float Radius { get; set; }

        /// <summary>攻击力倍率。</summary>
        public float AtkRatio { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码（如 !boss 不伤 Boss）。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>范围结算动作（aoe）：以自身为中心对符合标签过滤条件的敌方单位结算范围伤害。</summary>
    public sealed class AoeAction : IAction
    {
        private readonly float m_radius; // 范围半径。
        private readonly float m_atkRatio; // 攻击力倍率。
        private readonly EUnitTag m_requiredTags; // 要求包含的标签。
        private readonly EUnitTag m_excludedTags; // 要求排除的标签。

        /// <summary>构造范围伤害动作。</summary>
        /// <param name="args">强类型参数。</param>
        public AoeAction(AoeActionArgs args)
        {
            m_radius = Mathf.Max(0.1f, args.Radius);
            m_atkRatio = Mathf.Max(0f, args.AtkRatio);
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (unit.Simulation == null)
            {
                return;
            }

            float damage = unit.Attr.Get(EAttrType.Atk) * m_atkRatio;
            unit.Simulation.DealAreaDamage(
                unit,
                unit.Position,
                m_radius,
                damage,
                m_requiredTags,
                m_excludedTags);
        }
    }

    /// <summary>aoe 动作构建器。</summary>
    public sealed class AoeActionBuilder : IActionBuilder<AoeActionArgs>
    {
        /// <inheritdoc/>
        public AoeActionArgs ParseArgs(ActionBuildContext context)
        {
            float radius = context.Args.GetRequiredFloat("radius");
            float atkRatio = context.Args.GetOptionalFloat("atkRatio", 1f);
            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            return new AoeActionArgs
            {
                Radius = radius,
                AtkRatio = atkRatio,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            };
        }

        /// <inheritdoc/>
        public IAction Build(AoeActionArgs args)
        {
            return new AoeAction(args);
        }
    }

    /// <summary>notify_display 动作强类型参数。</summary>
    public sealed class NotifyDisplayActionArgs
    {
        /// <summary>表现事件语义名称（如 camera_shake、roar、warn_circle）。</summary>
        public string EventName { get; set; }
    }

    /// <summary>表现事件通知动作（notify_display）：只发语义表现事件，无逻辑副作用。</summary>
    public sealed class NotifyDisplayAction : IAction
    {
        private readonly string m_eventName; // 语义表现事件名。

        /// <summary>构造表现通知动作。</summary>
        /// <param name="args">强类型参数。</param>
        public NotifyDisplayAction(NotifyDisplayActionArgs args)
        {
            m_eventName = args.EventName;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            unit.RaiseDisplayEvent(m_eventName);
        }
    }

    /// <summary>notify_display 动作构建器。</summary>
    public sealed class NotifyDisplayActionBuilder : IActionBuilder<NotifyDisplayActionArgs>
    {
        /// <inheritdoc/>
        public NotifyDisplayActionArgs ParseArgs(ActionBuildContext context)
        {
            string eventName = context.Args.GetRequiredString("name");
            return new NotifyDisplayActionArgs { EventName = eventName };
        }

        /// <inheritdoc/>
        public IAction Build(NotifyDisplayActionArgs args)
        {
            return new NotifyDisplayAction(args);
        }
    }

    /// <summary>cast_display 动作强类型参数。</summary>
    public sealed class CastDisplayActionArgs
    {
        /// <summary>语义动画名（如 skill1，由表现层经 art 表 animMap 映射真实 Spine 动画名）。</summary>
        public string AnimKey { get; set; }
    }

    /// <summary>施法表现动作（cast_display）：仅发 OnCastStart 语义事件，逻辑侧无操作。</summary>
    public sealed class CastDisplayAction : IAction
    {
        private readonly string m_animKey; // 语义动画名。

        /// <summary>构造施法表现动作。</summary>
        /// <param name="args">强类型参数。</param>
        public CastDisplayAction(CastDisplayActionArgs args)
        {
            m_animKey = args.AnimKey;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            unit.RaiseCastStart(m_animKey);
        }
    }

    /// <summary>cast_display 动作构建器。</summary>
    public sealed class CastDisplayActionBuilder : IActionBuilder<CastDisplayActionArgs>
    {
        /// <inheritdoc/>
        public CastDisplayActionArgs ParseArgs(ActionBuildContext context)
        {
            string animKey = context.Args.GetRequiredString("animKey");
            return new CastDisplayActionArgs { AnimKey = animKey };
        }

        /// <inheritdoc/>
        public IAction Build(CastDisplayActionArgs args)
        {
            return new CastDisplayAction(args);
        }
    }

    /// <summary>dash 动作强类型参数。</summary>
    public sealed class DashActionArgs
    {
        /// <summary>冲锋速度（单位/秒）。</summary>
        public float Speed { get; set; }

        /// <summary>冲锋持续时长（秒）。</summary>
        public float Duration { get; set; }

        /// <summary>冲锋目标选择策略。</summary>
        public ETargetStrategy Strategy { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>冲锋动作（dash）：朝目标方向高速位移，期间覆盖普通移动意图。</summary>
    public sealed class DashAction : IAction
    {
        private readonly float m_speed; // 冲锋速度。
        private readonly float m_duration; // 冲锋持续时长。
        private readonly ETargetStrategy m_strategy; // 目标选择策略。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。

        /// <summary>构造冲锋动作。</summary>
        /// <param name="args">强类型参数。</param>
        public DashAction(DashActionArgs args)
        {
            m_speed = Mathf.Max(0.1f, args.Speed);
            m_duration = Mathf.Max(0.05f, args.Duration);
            m_strategy = args.Strategy;
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            Vector2 direction = unit.ForwardDirection;
            if (unit.Simulation != null)
            {
                CombatUnitBase target = unit.Simulation.UnitManager.FindEnemyTarget(
                    unit,
                    m_strategy,
                    0f,
                    m_requiredTags,
                    m_excludedTags);
                if (target != null && (target.Position - unit.Position).sqrMagnitude > 0.0001f)
                {
                    direction = (target.Position - unit.Position).normalized;
                }
            }

            unit.StartDash(direction, m_speed, m_duration);
        }
    }

    /// <summary>dash 动作构建器。</summary>
    public sealed class DashActionBuilder : IActionBuilder<DashActionArgs>
    {
        /// <inheritdoc/>
        public DashActionArgs ParseArgs(ActionBuildContext context)
        {
            float speed = context.Args.GetRequiredFloat("speed");
            float duration = context.Args.GetRequiredFloat("duration");
            string strategyRaw = context.Args.GetOptionalString("strategy", "nearest");
            ETargetStrategy strategy = context.Args.ParseEnum<ETargetStrategy>(strategyRaw, "strategy");
            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            return new DashActionArgs
            {
                Speed = speed,
                Duration = duration,
                Strategy = strategy,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            };
        }

        /// <inheritdoc/>
        public IAction Build(DashActionArgs args)
        {
            return new DashAction(args);
        }
    }

    /// <summary>spawn 动作强类型参数。</summary>
    public sealed class SpawnActionArgs
    {
        /// <summary>要召唤的单位配置 ID。</summary>
        public int MonsterID { get; set; }

        /// <summary>单次召唤数量。</summary>
        public int Count { get; set; }

        /// <summary>多只召唤时的横向散开间距。</summary>
        public float Spread { get; set; }
    }

    /// <summary>召唤动作（spawn）：通过 UnitFactory 生成新单位，由 mark &amp; sweep 延迟入列保证遍历安全。</summary>
    public sealed class SpawnAction : IAction
    {
        private readonly int m_monsterID; // 被召唤单位的配置 ID。
        private readonly int m_count; // 召唤数量。
        private readonly float m_spread; // 横向散开间距。

        /// <summary>构造召唤动作。</summary>
        /// <param name="args">强类型参数。</param>
        public SpawnAction(SpawnActionArgs args)
        {
            m_monsterID = args.MonsterID;
            m_count = Mathf.Max(1, args.Count);
            m_spread = Mathf.Max(0f, args.Spread);
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (unit.Simulation == null)
            {
                return;
            }

            float halfOffset = (m_count - 1) * 0.5f;
            for (int index = 0; index < m_count; index++)
            {
                float offsetX = (index - halfOffset) * m_spread;
                Vector2 spawnPosition = unit.Position + new Vector2(offsetX, 0f);
                unit.Simulation.SpawnConfiguredUnit(m_monsterID, spawnPosition);
            }
        }
    }

    /// <summary>spawn 动作构建器。</summary>
    public sealed class SpawnActionBuilder : IActionBuilder<SpawnActionArgs>
    {
        /// <inheritdoc/>
        public SpawnActionArgs ParseArgs(ActionBuildContext context)
        {
            int monsterID = context.Args.GetRequiredInt("monsterId");
            int count = context.Args.GetOptionalInt("count", 1);
            if (count <= 0)
            {
                throw new FormatException($"[SpawnAction] {context.SourceContext} 的 count 必须大于 0。");
            }

            float spread = context.Args.GetOptionalFloat("spread", 0.8f);
            return new SpawnActionArgs
            {
                MonsterID = monsterID,
                Count = count,
                Spread = spread,
            };
        }

        /// <inheritdoc/>
        public IAction Build(SpawnActionArgs args)
        {
            return new SpawnAction(args);
        }
    }
}
