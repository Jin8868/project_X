namespace Game.Battle
{
    /// <summary>
    /// 行为动作原子接口：每个原子只负责单一正交职责。
    /// </summary>
    public interface IAction
    {
        /// <summary>
        /// 执行动作逻辑。
        /// </summary>
        /// <param name="unit">所属战斗单位。</param>
        /// <param name="state">当前行为绑定的状态槽。</param>
        void Execute(CombatUnitBase unit, BehaviorState state);
    }

    /// <summary>
    /// 带施法时间轴（delay）的动作接口，供执行壳识别并驱动 casting 独占状态。
    /// </summary>
    public interface ITimelineAction : IAction
    {
        /// <summary>
        /// 获取该动作是否包含至少一个延迟步骤（需要进入 casting 施法态）。
        /// </summary>
        bool HasDelayedSteps { get; }

        /// <summary>
        /// 获取按执行顺序排列的步骤只读列表。
        /// </summary>
        System.Collections.Generic.IReadOnlyList<BehaviorTimelineStep> Steps { get; }
    }
}
