using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>触发器组合器强类型参数。</summary>
    public sealed class TriggerCombinatorArgs
    {
        /// <summary>子触发器数组（深度严格为 1，不允许再包含组合器）。</summary>
        public ITrigger[] Children { get; set; }
    }

    /// <summary>
    /// 逻辑与组合器（all_of）：所有子条件各自持有独立状态槽且只读评估，全部成立时返回 true。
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
                throw new ArgumentException("all_of 至少需要一个子触发器。", nameof(children));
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
    /// 逻辑或组合器（any_of）：任一子条件成立时返回 true，子条件各自持独立状态槽且只读不消费。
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
                throw new ArgumentException("any_of 至少需要一个子触发器。", nameof(children));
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
    /// 逻辑非组合器（not）：对单个子触发器取反。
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

    /// <summary>
    /// 触发器组合器（all_of / any_of / not）统一构建器：从 behavior_conditions 子表递归装配子触发器。
    /// </summary>
    public sealed class TriggerCombinatorBuilder : ITriggerBuilder<TriggerCombinatorArgs>
    {
        private enum ECombinatorKind
        {
            AllOf,
            AnyOf,
            Not,
        }

        private readonly TriggerFactory m_factory; // 触发器工厂引用，用于递归构造子条件。
        private readonly ECombinatorKind m_kind; // 当前组合器类型。

        private TriggerCombinatorBuilder(TriggerFactory factory, ECombinatorKind kind)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
            m_kind = kind;
        }

        /// <summary>创建 all_of 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        /// <returns>all_of 构建器实例。</returns>
        public static TriggerCombinatorBuilder CreateAllOf(TriggerFactory factory)
        {
            return new TriggerCombinatorBuilder(factory, ECombinatorKind.AllOf);
        }

        /// <summary>创建 any_of 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        /// <returns>any_of 构建器实例。</returns>
        public static TriggerCombinatorBuilder CreateAnyOf(TriggerFactory factory)
        {
            return new TriggerCombinatorBuilder(factory, ECombinatorKind.AnyOf);
        }

        /// <summary>创建 not 构建器。</summary>
        /// <param name="factory">触发器工厂。</param>
        /// <returns>not 构建器实例。</returns>
        public static TriggerCombinatorBuilder CreateNot(TriggerFactory factory)
        {
            return new TriggerCombinatorBuilder(factory, ECombinatorKind.Not);
        }

        /// <inheritdoc/>
        public TriggerCombinatorArgs ParseArgs(TriggerBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[TriggerCombinator] {context.SourceContext} 缺少 BattleConfigRepository，无法装配子条件表。");
            }

            // 优先按 triggerArgs 中的 conds=id1,id2 装配；未填 conds 时自动读取 behavior_id 归属的全部子行。
            List<int> explicitIds = context.Args.GetOptionalIntList("conds");
            List<BehaviorConditionConfig> rows = explicitIds.Count > 0
                ? context.Repository.GetConditionConfigsByIds(explicitIds, context.SourceContext)
                : context.Repository.GetConditionConfigsByBehavior(context.BehaviorID);

            if (rows.Count == 0)
            {
                throw new FormatException(
                    $"[TriggerCombinator] {context.SourceContext} 未找到任何子条件行（组合器参数不可为空）。");
            }

            if (m_kind == ECombinatorKind.Not && rows.Count != 1)
            {
                throw new FormatException(
                    $"[TriggerCombinator] {context.SourceContext} 的 not 组合器必须且只能有 1 个子条件，当前={rows.Count}。");
            }

            ITrigger[] children = new ITrigger[rows.Count];
            for (int index = 0; index < rows.Count; index++)
            {
                BehaviorConditionConfig row = rows[index];
                string childSource = $"behavior_conditions#{row.Id}(behavior={context.BehaviorID})";
                children[index] = m_factory.Create(
                    row.Trigger,
                    row.TriggerArgs,
                    context.BehaviorID,
                    childSource,
                    context.Depth + 1,
                    context.Repository);
            }

            return new TriggerCombinatorArgs { Children = children };
        }

        /// <inheritdoc/>
        public ITrigger Build(TriggerCombinatorArgs args)
        {
            switch (m_kind)
            {
                case ECombinatorKind.AnyOf:
                    return new AnyOfTrigger(args.Children);
                case ECombinatorKind.Not:
                    return new NotTrigger(args.Children[0]);
                default:
                    return new AllOfTrigger(args.Children);
            }
        }
    }
}
