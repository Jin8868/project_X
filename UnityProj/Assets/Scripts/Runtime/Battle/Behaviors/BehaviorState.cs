using System.Collections.Generic;

namespace Game.Battle
{
    /// <summary>
    /// 单条行为的运行时状态槽（包含计时、冷却、触发次数、闩锁状态与子条件状态槽）。
    /// </summary>
    public sealed class BehaviorState
    {
        private readonly List<BehaviorState> m_childStates = new List<BehaviorState>(); // 组合器子触发器独立状态槽。

        /// <summary>获取或设置累计计时器（秒）。</summary>
        public float Timer { get; set; }

        /// <summary>获取或设置剩余冷却时间（秒）。</summary>
        public float Cooldown { get; set; }

        /// <summary>获取或设置该行为累计已触发执行的次数。</summary>
        public int TriggeredCount { get; set; }

        /// <summary>获取或设置一次性触发或瞬时事件闩锁是否已置位。</summary>
        public bool Fired { get; set; }

        /// <summary>获取或设置本帧是否已处于瞬时闩锁等待消费状态。</summary>
        public bool IsLatched { get; set; }

        /// <summary>获取或设置动作内部冷却计时器（如 shoot 按 attackSpeed 节流）。</summary>
        public float ActionCooldown { get; set; }

        /// <summary>获取或设置本次执行锁定的首选目标单位（可为空）。</summary>
        public CombatUnitBase LockedTarget { get; set; }

        /// <summary>
        /// 获取指定索引的子触发器独立状态槽，不足时自动扩展。
        /// </summary>
        /// <param name="index">子触发器索引。</param>
        /// <returns>对应的子状态槽实例。</returns>
        public BehaviorState GetOrCreateChildState(int index)
        {
            while (m_childStates.Count <= index)
            {
                m_childStates.Add(new BehaviorState());
            }

            return m_childStates[index];
        }

        /// <summary>
        /// 递归清零本状态及全部子条件状态槽（池化复用或重置行为时调用）。
        /// </summary>
        public void Reset()
        {
            Timer = 0f;
            Cooldown = 0f;
            TriggeredCount = 0;
            Fired = false;
            IsLatched = false;
            ActionCooldown = 0f;
            LockedTarget = null;

            for (int index = 0; index < m_childStates.Count; index++)
            {
                m_childStates[index].Reset();
            }
        }
    }
}
