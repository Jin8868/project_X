using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 逻辑与组合器（AllOf）：所有子条件各自持有独立状态槽且只读评估，全部成立时返回 true。
    /// </summary>
    public sealed class AllOfTrigger : IEventTrigger
    {
        private readonly ITrigger[] m_children; // 子触发器列表。

        /// <summary>构造逻辑与组合器。</summary>
        /// <param name="children">非空子触发器数组。</param>
        public AllOfTrigger(ITrigger[] children)
        {
            if (children == null || children.Length == 0)
            {
                throw new ArgumentException("AllOf 至少需要一个子触发器。", nameof(children));
            }

            m_children = children;
        }

        /// <inheritdoc/>
        public void CollectSubscribedEvents(List<EGameEvent> events)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                IEventTrigger eventChild = m_children[index] as IEventTrigger;
                eventChild?.CollectSubscribedEvents(events);
            }
        }

        /// <inheritdoc/>
        public void OnEvent(EGameEvent gameEvent, CombatUnitBase unit, BehaviorState state)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                IEventTrigger eventChild = m_children[index] as IEventTrigger;
                if (eventChild != null)
                {
                    eventChild.OnEvent(gameEvent, unit, state.GetOrCreateChildState(index));
                }
            }
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            // 不短路评估所有子触发器，保证周期类子触发器的计时器正常推进且只读不消费。
            bool allMatched = true;
            for (int index = 0; index < m_children.Length; index++)
            {
                BehaviorState childState = state.GetOrCreateChildState(index);
                if (!m_children[index].Check(unit, childState, deltaTime))
                {
                    allMatched = false;
                }
            }

            return allMatched;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                m_children[index].Consume(state.GetOrCreateChildState(index));
            }
        }
    }

    /// <summary>
    /// 逻辑或组合器（AnyOf）：任一子条件成立时返回 true，子条件各自持独立状态槽且只读不消费。
    /// </summary>
    public sealed class AnyOfTrigger : IEventTrigger
    {
        private readonly ITrigger[] m_children; // 子触发器列表。

        /// <summary>构造逻辑或组合器。</summary>
        /// <param name="children">非空子触发器数组。</param>
        public AnyOfTrigger(ITrigger[] children)
        {
            if (children == null || children.Length == 0)
            {
                throw new ArgumentException("AnyOf 至少需要一个子触发器。", nameof(children));
            }

            m_children = children;
        }

        /// <inheritdoc/>
        public void CollectSubscribedEvents(List<EGameEvent> events)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                IEventTrigger eventChild = m_children[index] as IEventTrigger;
                eventChild?.CollectSubscribedEvents(events);
            }
        }

        /// <inheritdoc/>
        public void OnEvent(EGameEvent gameEvent, CombatUnitBase unit, BehaviorState state)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                IEventTrigger eventChild = m_children[index] as IEventTrigger;
                if (eventChild != null)
                {
                    eventChild.OnEvent(gameEvent, unit, state.GetOrCreateChildState(index));
                }
            }
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            bool anyMatched = false;
            for (int index = 0; index < m_children.Length; index++)
            {
                BehaviorState childState = state.GetOrCreateChildState(index);
                if (m_children[index].Check(unit, childState, deltaTime))
                {
                    anyMatched = true;
                }
            }

            return anyMatched;
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            for (int index = 0; index < m_children.Length; index++)
            {
                m_children[index].Consume(state.GetOrCreateChildState(index));
            }
        }
    }

    /// <summary>
    /// 逻辑非组合器（Not）：对单个子触发器取反。
    /// </summary>
    public sealed class NotTrigger : IEventTrigger
    {
        private readonly ITrigger m_child; // 被取反的单个子触发器。

        /// <summary>构造逻辑非组合器。</summary>
        /// <param name="child">子触发器实例。</param>
        public NotTrigger(ITrigger child)
        {
            m_child = child ?? throw new ArgumentNullException(nameof(child));
        }

        /// <inheritdoc/>
        public void CollectSubscribedEvents(List<EGameEvent> events)
        {
            IEventTrigger eventChild = m_child as IEventTrigger;
            eventChild?.CollectSubscribedEvents(events);
        }

        /// <inheritdoc/>
        public void OnEvent(EGameEvent gameEvent, CombatUnitBase unit, BehaviorState state)
        {
            IEventTrigger eventChild = m_child as IEventTrigger;
            eventChild?.OnEvent(gameEvent, unit, state.GetOrCreateChildState(0));
        }

        /// <inheritdoc/>
        public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
        {
            return !m_child.Check(unit, state.GetOrCreateChildState(0), deltaTime);
        }

        /// <inheritdoc/>
        public void Consume(BehaviorState state)
        {
            m_child.Consume(state.GetOrCreateChildState(0));
        }
    }

    /// <summary>AllOf 触发器组合器工厂构建器。</summary>
    public sealed class AllOfTriggerBuilder : ITriggerBuilder<AllOfConditionConfig>
    {
        private readonly TriggerFactory m_factory; // 触发器工厂引用。

        /// <summary>构造 AllOf 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        public AllOfTriggerBuilder(TriggerFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public ITrigger Build(AllOfConditionConfig config, TriggerBuildContext context)
        {
            ITrigger[] children = TriggerCombinatorHelper.BuildChildren(
                m_factory,
                config.CondIds,
                context);
            return new AllOfTrigger(children);
        }
    }

    /// <summary>AnyOf 触发器组合器工厂构建器。</summary>
    public sealed class AnyOfTriggerBuilder : ITriggerBuilder<AnyOfConditionConfig>
    {
        private readonly TriggerFactory m_factory; // 触发器工厂引用。

        /// <summary>构造 AnyOf 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        public AnyOfTriggerBuilder(TriggerFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public ITrigger Build(AnyOfConditionConfig config, TriggerBuildContext context)
        {
            ITrigger[] children = TriggerCombinatorHelper.BuildChildren(
                m_factory,
                config.CondIds,
                context);
            return new AnyOfTrigger(children);
        }
    }

    /// <summary>Not 触发器组合器工厂构建器。</summary>
    public sealed class NotTriggerBuilder : ITriggerBuilder<NotConditionConfig>
    {
        private readonly TriggerFactory m_factory; // 触发器工厂引用。

        /// <summary>构造 Not 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        public NotTriggerBuilder(TriggerFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public ITrigger Build(NotConditionConfig config, TriggerBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[TriggerCombinator] {context.SourceContext} 缺少 BattleConfigRepository。");
            }

            ITrigger child = m_factory.CreateByID(
                config.CondId,
                context.Repository,
                context.Depth + 1,
                context.SourceContext);
            return new NotTrigger(child);
        }
    }

    internal static class TriggerCombinatorHelper
    {
        public static ITrigger[] BuildChildren(
            TriggerFactory factory,
            List<int> condIDs,
            TriggerBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[TriggerCombinator] {context.SourceContext} 缺少 BattleConfigRepository。");
            }

            if (condIDs == null || condIDs.Count == 0)
            {
                throw new FormatException(
                    $"[TriggerCombinator] {context.SourceContext} 的 cond_ids 不能为空。");
            }

            ITrigger[] children = new ITrigger[condIDs.Count];
            for (int index = 0; index < condIDs.Count; index++)
            {
                children[index] = factory.CreateByID(
                    condIDs[index],
                    context.Repository,
                    context.Depth + 1,
                    context.SourceContext);
            }

            return children;
        }
    }
}
