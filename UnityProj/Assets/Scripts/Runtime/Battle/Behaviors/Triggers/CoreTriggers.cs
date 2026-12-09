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

    /// <summary>恒成立轮询触发器（always）。</summary>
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

    /// <summary>always 触发器构建器。</summary>
    public sealed class AlwaysTriggerBuilder : ITriggerBuilder<EmptyBehaviorArgs>
    {
        /// <inheritdoc/>
        public EmptyBehaviorArgs ParseArgs(TriggerBuildContext context)
        {
            return default;
        }

        /// <inheritdoc/>
        public ITrigger Build(EmptyBehaviorArgs args)
        {
            return new AlwaysTrigger();
        }
    }

    /// <summary>in_range 触发器强类型参数。</summary>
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

    /// <summary>距离触发器（in_range）：射程内存在符合标签过滤条件的存活敌方单位时成立。</summary>
    public sealed class InRangeTrigger : ITrigger
    {
        private readonly float m_range; // 检测射程半径。
        private readonly ETargetStrategy m_strategy; // 索敌策略。
        private readonly EUnitTag m_requiredTags; // 要求包含的标签。
        private readonly EUnitTag m_excludedTags; // 要求排除的标签。

        /// <summary>构造距离触发器。</summary>
        /// <param name="args">强类型参数对象。</param>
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

    /// <summary>in_range 触发器构建器。</summary>
    public sealed class InRangeTriggerBuilder : ITriggerBuilder<InRangeTriggerArgs>
    {
        /// <inheritdoc/>
        public InRangeTriggerArgs ParseArgs(TriggerBuildContext context)
        {
            float range = context.Args.GetRequiredFloat("range");
            string strategyRaw = context.Args.GetOptionalString("strategy", "nearest");
            ETargetStrategy strategy = context.Args.ParseEnum<ETargetStrategy>(strategyRaw, "strategy");
            string tagFilterRaw = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilterRaw, context.SourceContext, out requiredTags, out excludedTags);

            return new InRangeTriggerArgs
            {
                Range = range,
                Strategy = strategy,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            };
        }

        /// <inheritdoc/>
        public ITrigger Build(InRangeTriggerArgs args)
        {
            return new InRangeTrigger(args);
        }
    }

    /// <summary>interval 触发器强类型参数。</summary>
    public sealed class IntervalTriggerArgs
    {
        /// <summary>触发周期（秒）。</summary>
        public float Period { get; set; }
    }

    /// <summary>周期触发器（interval）：遵循瞬时闩锁语义，到期置位后保持到最外层执行壳消费。</summary>
    public sealed class IntervalTrigger : ITrigger
    {
        private readonly float m_period; // 触发间隔周期（秒）。

        /// <summary>构造周期触发器。</summary>
        /// <param name="args">强类型参数。</param>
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

    /// <summary>interval 触发器构建器。</summary>
    public sealed class IntervalTriggerBuilder : ITriggerBuilder<IntervalTriggerArgs>
    {
        /// <inheritdoc/>
        public IntervalTriggerArgs ParseArgs(TriggerBuildContext context)
        {
            float period = context.Args.GetRequiredFloat("period");
            if (period <= 0f)
            {
                throw new FormatException($"[IntervalTrigger] {context.SourceContext} 的 period 必须大于 0。");
            }

            return new IntervalTriggerArgs { Period = period };
        }

        /// <inheritdoc/>
        public ITrigger Build(IntervalTriggerArgs args)
        {
            return new IntervalTrigger(args);
        }
    }

    /// <summary>hp_below 触发器强类型参数。</summary>
    public sealed class HpBelowTriggerArgs
    {
        /// <summary>触发血量阈值比例（0~1）。</summary>
        public float Ratio { get; set; }

        /// <summary>是否默认仅触发一次（重置后可再次触发）。</summary>
        public bool Once { get; set; }
    }

    /// <summary>低血量触发器（hp_below）：血量比例小于等于阈值时成立，默认一次性触发。</summary>
    public sealed class HpBelowTrigger : ITrigger
    {
        private readonly float m_ratio; // 血量阈值比例。
        private readonly bool m_once; // 是否为一次性触发。

        /// <summary>构造低血量触发器。</summary>
        /// <param name="args">强类型参数。</param>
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

    /// <summary>hp_below 触发器构建器。</summary>
    public sealed class HpBelowTriggerBuilder : ITriggerBuilder<HpBelowTriggerArgs>
    {
        /// <inheritdoc/>
        public HpBelowTriggerArgs ParseArgs(TriggerBuildContext context)
        {
            float ratio = context.Args.GetRequiredFloat("ratio");
            bool once = context.Args.GetOptionalBool("once", true);
            return new HpBelowTriggerArgs { Ratio = ratio, Once = once };
        }

        /// <inheritdoc/>
        public ITrigger Build(HpBelowTriggerArgs args)
        {
            return new HpBelowTrigger(args);
        }
    }

    /// <summary>on_event 触发器强类型参数。</summary>
    public sealed class OnEventTriggerArgs
    {
        /// <summary>监听的战斗事件枚举。</summary>
        public EGameEvent GameEvent { get; set; }
    }

    /// <summary>事件触发器（on_event）：事件到达时置位闩锁，Check 只读不消费，最外层消费后清零。</summary>
    public sealed class OnEventTrigger : IEventTrigger
    {
        private readonly EGameEvent m_gameEvent; // 订阅的战斗事件类型。

        /// <summary>构造事件触发器。</summary>
        /// <param name="args">强类型参数。</param>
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

    /// <summary>on_event 触发器构建器。</summary>
    public sealed class OnEventTriggerBuilder : ITriggerBuilder<OnEventTriggerArgs>
    {
        /// <inheritdoc/>
        public OnEventTriggerArgs ParseArgs(TriggerBuildContext context)
        {
            string eventRaw = context.Args.GetRequiredString("event");
            EGameEvent gameEvent = context.Args.ParseEnum<EGameEvent>(eventRaw, "event");
            return new OnEventTriggerArgs { GameEvent = gameEvent };
        }

        /// <inheritdoc/>
        public ITrigger Build(OnEventTriggerArgs args)
        {
            return new OnEventTrigger(args);
        }
    }
}
