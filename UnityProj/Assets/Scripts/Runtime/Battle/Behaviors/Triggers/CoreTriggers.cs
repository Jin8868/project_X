using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>无参数占位类型。</summary>
    public readonly struct EmptyBehaviorArgs
    {
    }

    /// <summary>恒成立轮询触发器（Always，纯运行时对象，不持有配置表引用）。</summary>
    public sealed class AlwaysTrigger : ITrigger
    {
        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            return true;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
        }
    }

    /// <summary>Always 触发器工厂构建器。</summary>
    public sealed class AlwaysTriggerBuilder : ITriggerBuilder<AlwaysConditionConfig>
    {
        /// <inheritdoc/>
        public ITrigger Build(AlwaysConditionConfig config, TriggerBuildContext context)
        {
            return new AlwaysTrigger();
        }
    }

    /// <summary>InRange 触发器纯运行时参数（不依赖 Luban 配置类，便于动态技能与单元测试构造）。</summary>
    public sealed class InRangeTriggerArgs
    {
        /// <summary>检测距离上限（单位）。</summary>
        public float Range { get; set; }

        /// <summary>索敌排序策略（默认最近）。</summary>
        public ETargetStrategy Strategy { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>距离触发器（InRange）：射程内存在符合标签过滤条件的存活敌方单位时成立。</summary>
    public sealed class InRangeTrigger : ITrigger
    {
        private readonly float m_range; // 检测射程半径。
        private readonly ETargetStrategy m_strategy; // 索敌策略。
        private readonly EUnitTag m_requiredTags; // 要求包含的标签。
        private readonly EUnitTag m_excludedTags; // 要求排除的标签。

        /// <summary>构造距离触发器。</summary>
        /// <param name="args">纯运行时参数对象。</param>
        public InRangeTrigger(InRangeTriggerArgs args)
        {
            m_range = Mathf.Max(0.01f, args.Range);
            m_strategy = args.Strategy;
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            if (unit.Simulation == null)
            {
                state.LockedTarget = null;
                return false;
            }

            CombatUnitBase target = unit.Simulation.UnitManager.FindEnemyTarget(
                unit,
                m_strategy,
                m_range,
                m_requiredTags,
                m_excludedTags);
            state.LockedTarget = target;
            return target != null;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
        }
    }

    /// <summary>InRange 触发器工厂构建器（仅在工厂边界读取 InRangeConditionConfig）。</summary>
    public sealed class InRangeTriggerBuilder : ITriggerBuilder<InRangeConditionConfig>
    {
        /// <inheritdoc/>
        public ITrigger Build(InRangeConditionConfig config, TriggerBuildContext context)
        {
            if (config.Range <= 0f)
            {
                throw new FormatException($"[InRangeTrigger] {context.SourceContext} 的 range 必须大于 0。");
            }

            if (!Enum.IsDefined(typeof(ETargetStrategy), config.Strategy))
            {
                throw new FormatException($"[InRangeTrigger] {context.SourceContext} 的 strategy 非法。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            return new InRangeTrigger(new InRangeTriggerArgs
            {
                Range = config.Range,
                Strategy = config.Strategy,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            });
        }
    }

    /// <summary>Interval 触发器纯运行时参数。</summary>
    public sealed class IntervalTriggerArgs
    {
        /// <summary>触发周期（秒）。</summary>
        public float Period { get; set; }
    }

    /// <summary>周期触发器（Interval）：遵循瞬时闩锁语义，到期置位后保持到最外层执行壳消费。</summary>
    public sealed class IntervalTrigger : ITrigger
    {
        private readonly float m_period; // 触发间隔周期（秒）。

        /// <summary>构造周期触发器。</summary>
        /// <param name="args">纯运行时参数。</param>
        public IntervalTrigger(IntervalTriggerArgs args)
        {
            m_period = Mathf.Max(0.01f, args.Period);
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            if (!state.IsLatched)
            {
                state.Timer += deltaTime;
                if (state.Timer >= m_period)
                {
                    state.IsLatched = true;
                }
            }

            // 只读返回闩锁，不在此处消费，留给最外层执行壳统一 Consume。
            return state.IsLatched;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            if (!state.IsLatched)
            {
                return;
            }

            state.IsLatched = false;
            state.Timer = Mathf.Max(0f, state.Timer - m_period);
        }
    }

    /// <summary>Interval 触发器工厂构建器。</summary>
    public sealed class IntervalTriggerBuilder : ITriggerBuilder<IntervalConditionConfig>
    {
        /// <inheritdoc/>
        public ITrigger Build(IntervalConditionConfig config, TriggerBuildContext context)
        {
            if (config.Period <= 0f)
            {
                throw new FormatException($"[IntervalTrigger] {context.SourceContext} 的 period 必须大于 0。");
            }

            return new IntervalTrigger(new IntervalTriggerArgs { Period = config.Period });
        }
    }

    /// <summary>HpBelow 触发器纯运行时参数。</summary>
    public sealed class HpBelowTriggerArgs
    {
        /// <summary>触发血量阈值比例（0~1）。</summary>
        public float Ratio { get; set; }

        /// <summary>是否默认仅触发一次（重置后可再次触发）。</summary>
        public bool Once { get; set; }
    }

    /// <summary>低血量触发器（HpBelow）：血量比例小于等于阈值时成立。</summary>
    public sealed class HpBelowTrigger : ITrigger
    {
        private readonly float m_ratio; // 血量阈值比例。
        private readonly bool m_once; // 是否为一次性触发。

        /// <summary>构造低血量触发器。</summary>
        /// <param name="args">纯运行时参数。</param>
        public HpBelowTrigger(HpBelowTriggerArgs args)
        {
            m_ratio = Mathf.Clamp01(args.Ratio);
            m_once = args.Once;
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            if (m_once && state.Fired)
            {
                return false;
            }

            return unit.Attr.HpRatio <= m_ratio;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            if (m_once)
            {
                state.Fired = true;
            }
        }
    }

    /// <summary>HpBelow 触发器工厂构建器。</summary>
    public sealed class HpBelowTriggerBuilder : ITriggerBuilder<HpBelowConditionConfig>
    {
        /// <inheritdoc/>
        public ITrigger Build(HpBelowConditionConfig config, TriggerBuildContext context)
        {
            if (config.Ratio < 0f || config.Ratio > 1f)
            {
                throw new FormatException($"[HpBelowTrigger] {context.SourceContext} 的 ratio 必须在 [0, 1] 范围内。");
            }

            return new HpBelowTrigger(new HpBelowTriggerArgs
            {
                Ratio = config.Ratio,
                Once = config.Once,
            });
        }
    }

    /// <summary>OnEvent 触发器纯运行时参数。</summary>
    public sealed class OnEventTriggerArgs
    {
        /// <summary>监听的战斗事件枚举。</summary>
        public EGameEvent GameEvent { get; set; }
    }

    /// <summary>事件触发器（OnEvent）：事件到达时置位闩锁，Check 只读不消费，最外层消费后清零。</summary>
    public sealed class OnEventTrigger : IEventTrigger
    {
        private readonly EGameEvent m_gameEvent; // 订阅的战斗事件类型。

        /// <summary>构造事件触发器。</summary>
        /// <param name="args">纯运行时参数。</param>
        public OnEventTrigger(OnEventTriggerArgs args)
        {
            m_gameEvent = args.GameEvent;
        }

        /// <inheritdoc/>
        public void CollectSubscribedEvents(List<EGameEvent> events)
        {
            if (!events.Contains(m_gameEvent))
            {
                events.Add(m_gameEvent);
            }
        }

        /// <inheritdoc/>
        public void OnEvent(EGameEvent gameEvent, CombatUnitBase unit, BehaviorState state)
        {
            if (gameEvent == m_gameEvent)
            {
                state.IsLatched = true;
            }
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            return state.IsLatched;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            state.IsLatched = false;
        }
    }

    /// <summary>OnEvent 触发器工厂构建器。</summary>
    public sealed class OnEventTriggerBuilder : ITriggerBuilder<OnEventConditionConfig>
    {
        /// <inheritdoc/>
        public ITrigger Build(OnEventConditionConfig config, TriggerBuildContext context)
        {
            if (!Enum.IsDefined(typeof(EGameEvent), config.GameEvent))
            {
                throw new FormatException($"[OnEventTrigger] {context.SourceContext} 的 game_event 非法。");
            }

            return new OnEventTrigger(new OnEventTriggerArgs { GameEvent = config.GameEvent });
        }
    }
}
