using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>sequence 动作组合器强类型参数。</summary>
    public sealed class SequenceActionArgs
    {
        /// <summary>按执行顺序排列的步骤列表（含每步 delay）。</summary>
        public BehaviorTimelineStep[] Steps { get; set; }
    }

    /// <summary>
    /// 顺序执行动作组合器（sequence）：全部 delay=0 时当帧顺序执行；任意步骤 delay>0 时自动走施法时间轴。
    /// </summary>
    public sealed class SequenceAction : ITimelineAction
    {
        private readonly BehaviorTimelineStep[] m_steps; // 有序动作步骤数组。
        private readonly bool m_hasDelayedSteps; // 是否包含任意 delay > 0 的施法时间轴步骤。

        /// <summary>构造顺序执行动作组合器。</summary>
        /// <param name="steps">非空步骤数组。</param>
        public SequenceAction(BehaviorTimelineStep[] steps)
        {
            if (steps == null || steps.Length == 0)
            {
                throw new ArgumentException("sequence 至少需要一个子动作步骤。", nameof(steps));
            }

            m_steps = steps;
            for (int index = 0; index < steps.Length; index++)
            {
                if (steps[index].Delay > 0f)
                {
                    m_hasDelayedSteps = true;
                    break;
                }
            }
        }

        /// <inheritdoc/>
        public bool HasDelayedSteps => m_hasDelayedSteps;

        /// <inheritdoc/>
        public IReadOnlyList<BehaviorTimelineStep> Steps => m_steps;

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            for (int index = 0; index < m_steps.Length; index++)
            {
                m_steps[index].Action.Execute(unit, state);
            }
        }
    }

    /// <summary>random_one 动作组合器强类型参数。</summary>
    public sealed class RandomOneActionArgs
    {
        /// <summary>候选动作数组。</summary>
        public IAction[] Actions { get; set; }

        /// <summary>对应权重数组。</summary>
        public float[] Weights { get; set; }
    }

    /// <summary>
    /// 按权重随机执行单个子动作的组合器（random_one）。
    /// </summary>
    public sealed class RandomOneAction : IAction
    {
        private readonly IAction[] m_actions; // 候选动作数组。
        private readonly float[] m_weights; // 对应权重数组。
        private readonly float m_totalWeight; // 权重总和。

        /// <summary>构造按权重随机动作组合器。</summary>
        /// <param name="actions">非空候选动作数组。</param>
        /// <param name="weights">与动作等长的正权重数组。</param>
        public RandomOneAction(IAction[] actions, float[] weights)
        {
            if (actions == null || actions.Length == 0)
            {
                throw new ArgumentException("random_one 至少需要一个候选子动作。", nameof(actions));
            }

            if (weights == null || weights.Length != actions.Length)
            {
                throw new ArgumentException("random_one 权重数量必须与子动作数量一致。", nameof(weights));
            }

            m_actions = actions;
            m_weights = weights;
            float sum = 0f;
            for (int index = 0; index < weights.Length; index++)
            {
                sum += weights[index] > 0f ? weights[index] : 1f;
            }

            m_totalWeight = sum;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            float roll = (unit.Simulation != null ? unit.Simulation.NextRandomFloat() : UnityEngine.Random.value)
                * m_totalWeight;
            float cumulative = 0f;
            for (int index = 0; index < m_actions.Length; index++)
            {
                cumulative += m_weights[index] > 0f ? m_weights[index] : 1f;
                if (roll <= cumulative)
                {
                    m_actions[index].Execute(unit, state);
                    return;
                }
            }

            m_actions[m_actions.Length - 1].Execute(unit, state);
        }
    }

    /// <summary>sequence 动作组合器构建器：从 behavior_steps 子表装配有序步骤与 delay 时间轴。</summary>
    public sealed class SequenceActionBuilder : IActionBuilder<SequenceActionArgs>
    {
        private readonly ActionFactory m_factory; // 动作工厂引用。

        /// <summary>构造 sequence 构建器。</summary>
        /// <param name="factory">动作工厂。</param>
        public SequenceActionBuilder(ActionFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public SequenceActionArgs ParseArgs(ActionBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[SequenceAction] {context.SourceContext} 缺少 BattleConfigRepository，无法装配子步骤表。");
            }

            List<int> explicitIds = context.Args.GetOptionalIntList("steps");
            List<BehaviorStepConfig> rows = explicitIds.Count > 0
                ? context.Repository.GetStepConfigsByIds(explicitIds, context.SourceContext)
                : context.Repository.GetStepConfigsByBehavior(context.BehaviorID);

            if (rows.Count == 0)
            {
                throw new FormatException(
                    $"[SequenceAction] {context.SourceContext} 未找到任何子步骤行（组合器参数不可为空）。");
            }

            BehaviorTimelineStep[] steps = new BehaviorTimelineStep[rows.Count];
            for (int index = 0; index < rows.Count; index++)
            {
                BehaviorStepConfig row = rows[index];
                string stepSource = $"behavior_steps#{row.Id}(behavior={context.BehaviorID})";
                IAction subAction = m_factory.Create(
                    row.Action,
                    row.ActionArgs,
                    context.BehaviorID,
                    stepSource,
                    context.Depth + 1,
                    context.Repository);
                steps[index] = new BehaviorTimelineStep(subAction, row.Delay);
            }

            return new SequenceActionArgs { Steps = steps };
        }

        /// <inheritdoc/>
        public IAction Build(SequenceActionArgs args)
        {
            return new SequenceAction(args.Steps);
        }
    }

    /// <summary>random_one 动作组合器构建器：从 behavior_steps 子表装配候选动作与权重。</summary>
    public sealed class RandomOneActionBuilder : IActionBuilder<RandomOneActionArgs>
    {
        private readonly ActionFactory m_factory; // 动作工厂引用。

        /// <summary>构造 random_one 构建器。</summary>
        /// <param name="factory">动作工厂。</param>
        public RandomOneActionBuilder(ActionFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public RandomOneActionArgs ParseArgs(ActionBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[RandomOneAction] {context.SourceContext} 缺少 BattleConfigRepository，无法装配子步骤表。");
            }

            List<int> explicitIds = context.Args.GetOptionalIntList("steps");
            List<BehaviorStepConfig> rows = explicitIds.Count > 0
                ? context.Repository.GetStepConfigsByIds(explicitIds, context.SourceContext)
                : context.Repository.GetStepConfigsByBehavior(context.BehaviorID);

            if (rows.Count == 0)
            {
                throw new FormatException(
                    $"[RandomOneAction] {context.SourceContext} 未找到任何候选子步骤行（组合器参数不可为空）。");
            }

            List<int> weightInts = context.Args.GetOptionalIntList("weights");
            IAction[] actions = new IAction[rows.Count];
            float[] weights = new float[rows.Count];

            for (int index = 0; index < rows.Count; index++)
            {
                BehaviorStepConfig row = rows[index];
                string stepSource = $"behavior_steps#{row.Id}(behavior={context.BehaviorID})";
                actions[index] = m_factory.Create(
                    row.Action,
                    row.ActionArgs,
                    context.BehaviorID,
                    stepSource,
                    context.Depth + 1,
                    context.Repository);
                weights[index] = index < weightInts.Count && weightInts[index] > 0 ? weightInts[index] : 1f;
            }

            return new RandomOneActionArgs
            {
                Actions = actions,
                Weights = weights,
            };
        }

        /// <inheritdoc/>
        public IAction Build(RandomOneActionArgs args)
        {
            return new RandomOneAction(args.Actions, args.Weights);
        }
    }
}
