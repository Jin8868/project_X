using System;

namespace Game.Battle
{
    /// <summary>
    /// 施法时间轴中的单个动作步骤（delay 权威决定发射/结算时机，逻辑不依赖 Spine 动画事件）。
    /// </summary>
    public sealed class BehaviorTimelineStep
    {
        /// <summary>
        /// 构造单个时间轴步骤。
        /// </summary>
        /// <param name="action">到点执行的动作原子。</param>
        /// <param name="delay">执行本步骤前需要等待的秒数（大于等于 0）。</param>
        /// <exception cref="ArgumentNullException">动作为空时抛出。</exception>
        public BehaviorTimelineStep(IAction action, float delay)
        {
            Action = action ?? throw new ArgumentNullException(nameof(action));
            Delay = delay > 0f ? delay : 0f;
        }

        /// <summary>获取本步要执行的动作。</summary>
        public IAction Action { get; }

        /// <summary>获取本步执行前等待的延迟秒数。</summary>
        public float Delay { get; }
    }
}
