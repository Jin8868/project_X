using System;

namespace Game.Battle
{
    /// <summary>
    /// 通用表现事件总线（供 notify_display 发出的震屏、吼叫、红圈等语义事件广播，逻辑层不依赖表现层）。
    /// </summary>
    public sealed class BattleDisplayBus
    {
        /// <summary>
        /// 当任意逻辑单位发出语义表现事件时触发（参数：来源单位、语义事件名）。
        /// </summary>
        public event Action<CombatUnitBase, string> DisplayEventRaised;

        /// <summary>
        /// 发布一条语义表现事件。
        /// </summary>
        /// <param name="source">触发事件的逻辑单位（可为空）。</param>
        /// <param name="eventName">表现语义名（如 camera_shake、roar、warn_circle）。</param>
        public void Publish(CombatUnitBase source, string eventName)
        {
            if (string.IsNullOrWhiteSpace(eventName))
            {
                return;
            }

            DisplayEventRaised?.Invoke(source, eventName);
        }

        /// <summary>
        /// 清空全部表现订阅。
        /// </summary>
        public void Clear()
        {
            DisplayEventRaised = null;
        }
    }
}
