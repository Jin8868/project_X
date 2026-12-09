using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 顺序执行动作组合器（Sequence）：全部 delay=0 时当帧顺序执行；任意步骤 delay>0 时自动走施法时间轴。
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
                throw new ArgumentException("Sequence 至少需要一个子动作步骤。", nameof(steps));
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

    /// <summary>
    /// 按权重随机执行单个子动作的组合器（RandomOne）。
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
                throw new ArgumentException("RandomOne 至少需要一个候选子动作。", nameof(actions));
            }

            if (weights == null || weights.Length != actions.Length)
            {
                throw new ArgumentException("RandomOne 权重数量必须与子动作数量一致。", nameof(weights));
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

    /// <summary>Sequence 动作组合器工厂构建器：仅在工厂边界读取 SequenceStepConfig 递归装配子动作。</summary>
    public sealed class SequenceActionBuilder : IActionBuilder<SequenceStepConfig>
    {
        private readonly ActionFactory m_factory; // 动作工厂引用。

        /// <summary>构造 Sequence 构建器。</summary>
        /// <param name="factory">动作工厂。</param>
        public SequenceActionBuilder(ActionFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public IAction Build(SequenceStepConfig config, ActionBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[SequenceAction] {context.SourceContext} 缺少 BattleConfigRepository。");
            }

            List<int> stepIDs = config.StepIds;
            if (stepIDs == null || stepIDs.Count == 0)
            {
                throw new FormatException($"[SequenceAction] {context.SourceContext} 的 step_ids 不能为空。");
            }

            BehaviorTimelineStep[] steps = new BehaviorTimelineStep[stepIDs.Count];
            for (int index = 0; index < stepIDs.Count; index++)
            {
                BehaviorStepConfig stepRow;
                if (!context.Repository.TryGetStep(stepIDs[index], out stepRow))
                {
                    throw new KeyNotFoundException(
                        $"[SequenceAction] {context.SourceContext} 引用了不存在的 behavior_steps ID={stepIDs[index]}。");
                }

                IAction subAction = m_factory.Create(stepRow, context.Depth + 1, context.Repository);
                steps[index] = new BehaviorTimelineStep(subAction, stepRow.Delay);
            }

            return new SequenceAction(steps);
        }
    }

    /// <summary>RandomOne 动作组合器工厂构建器：仅在工厂边界读取 RandomOneStepConfig 递归装配候选动作。</summary>
    public sealed class RandomOneActionBuilder : IActionBuilder<RandomOneStepConfig>
    {
        private readonly ActionFactory m_factory; // 动作工厂引用。

        /// <summary>构造 RandomOne 构建器。</summary>
        /// <param name="factory">动作工厂。</param>
        public RandomOneActionBuilder(ActionFactory factory)
        {
            m_factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        /// <inheritdoc/>
        public IAction Build(RandomOneStepConfig config, ActionBuildContext context)
        {
            if (context.Repository == null)
            {
                throw new InvalidOperationException(
                    $"[RandomOneAction] {context.SourceContext} 缺少 BattleConfigRepository。");
            }

            List<int> stepIDs = config.StepIds;
            if (stepIDs == null || stepIDs.Count == 0)
            {
                throw new FormatException($"[RandomOneAction] {context.SourceContext} 的 step_ids 不能为空。");
            }

            List<int> weightInts = config.Weights;
            IAction[] actions = new IAction[stepIDs.Count];
            float[] weights = new float[stepIDs.Count];

            for (int index = 0; index < stepIDs.Count; index++)
            {
                actions[index] = m_factory.CreateByID(
                    stepIDs[index],
                    context.Repository,
                    context.Depth + 1,
                    context.SourceContext);
                weights[index] = weightInts != null && index < weightInts.Count && weightInts[index] > 0
                    ? weightInts[index]
                    : 1f;
            }

            return new RandomOneAction(actions, weights);
        }
    }
}
