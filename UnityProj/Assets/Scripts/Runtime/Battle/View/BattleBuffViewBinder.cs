using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// Buff 图标表现数据快照（供己方 Buff 图标条与敌方头顶 Debuff 提示统一消费）。
    /// </summary>
    public readonly struct BuffIconSnapshot
    {
        /// <summary>构造 Buff 图标表现快照。</summary>
        /// <param name="buffID">Buff 配置 ID。</param>
        /// <param name="stack">当前层数。</param>
        /// <param name="remainingDuration">剩余时长（永久 Buff 为 -1）。</param>
        /// <param name="totalDuration">总时长（永久 Buff 为 -1）。</param>
        /// <param name="isFromEnemy">是否来自敌方单位（用于图标边框区分增益/减益）。</param>
        /// <param name="isImmune">当前单位是否免疫该 Buff。</param>
        public BuffIconSnapshot(
            int buffID,
            int stack,
            float remainingDuration,
            float totalDuration,
            bool isFromEnemy,
            bool isImmune)
        {
            BuffID = buffID;
            Stack = stack;
            RemainingDuration = remainingDuration;
            TotalDuration = totalDuration;
            IsFromEnemy = isFromEnemy;
            IsImmune = isImmune;
        }

        /// <summary>获取 Buff ID。</summary>
        public int BuffID { get; }

        /// <summary>获取当前层数。</summary>
        public int Stack { get; }

        /// <summary>获取剩余时长（秒）。</summary>
        public float RemainingDuration { get; }

        /// <summary>获取总时长（秒）。</summary>
        public float TotalDuration { get; }

        /// <summary>获取剩余时长比例（0~1，永久 Buff 返回 1）。</summary>
        public float NormalizedRemaining =>
            TotalDuration <= 0f ? 1f : (RemainingDuration > 0f ? RemainingDuration / TotalDuration : 0f);

        /// <summary>获取来源是否为敌对阵营。</summary>
        public bool IsFromEnemy { get; }

        /// <summary>获取该 Buff 在目标身上是否被免疫。</summary>
        public bool IsImmune { get; }
    }

    /// <summary>
    /// 可整体拔插的 Buff 表现绑定器：订阅所有单位的 BuffContainer 事件，向 UI 图标条和怪头提示推送快照。
    /// </summary>
    public sealed class BattleBuffViewBinder : IDisposable
    {
        private readonly BattleSimulation m_simulation; // 监听的纯 C# 战斗世界。
        private readonly HashSet<CombatUnitBase> m_subscribedUnits =
            new HashSet<CombatUnitBase>(); // 已订阅 Buff 事件的单位集合。
        private bool m_isDisposed; // 是否已整体拔除释放。

        /// <summary>
        /// 构造 Buff 表现绑定器并开始监听单位注册与 Buff 变更事件。
        /// </summary>
        /// <param name="simulation">纯 C# 战斗世界。</param>
        public BattleBuffViewBinder(BattleSimulation simulation)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            m_simulation.UnitManager.UnitRegistered += HandleUnitRegistered;
            m_simulation.UnitManager.UnitUnregistered += HandleUnitUnregistered;

            // 绑定前已存在的活跃单位同步补订事件。
            IReadOnlyList<CombatUnitBase> existingUnits = m_simulation.UnitManager.ActiveUnits;
            for (int index = 0; index < existingUnits.Count; index++)
            {
                SubscribeUnit(existingUnits[index]);
            }
        }

        /// <summary>某单位新增 Buff 图标时触发（UI 图标条 / 怪头图标订阅）。</summary>
        public event Action<CombatUnitBase, BuffIconSnapshot> BuffIconAdded;

        /// <summary>某单位移除 Buff 图标时触发（参数：单位、Buff ID）。</summary>
        public event Action<CombatUnitBase, int> BuffIconRemoved;

        /// <summary>某单位 Buff 层数变化时触发。</summary>
        public event Action<CombatUnitBase, BuffIconSnapshot> BuffIconStackChanged;

        /// <summary>
        /// 读取指定单位当前全部 Buff 图标快照（用于每帧刷新剩余时间环进度，复用外部列表零分配）。
        /// </summary>
        /// <param name="unit">目标战斗单位。</param>
        /// <param name="results">外部传入的快照接收列表。</param>
        public void CollectUnitSnapshots(CombatUnitBase unit, List<BuffIconSnapshot> results)
        {
            results.Clear();
            if (unit == null)
            {
                return;
            }

            IReadOnlyList<BuffInstance> activeBuffs = unit.Buffs.ActiveBuffs;
            for (int index = 0; index < activeBuffs.Count; index++)
            {
                results.Add(BuildSnapshot(unit, activeBuffs[index]));
            }
        }

        /// <summary>
        /// 整体拔除 Buff 表现绑定器，不影响战斗逻辑运行。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_simulation.UnitManager.UnitRegistered -= HandleUnitRegistered;
            m_simulation.UnitManager.UnitUnregistered -= HandleUnitUnregistered;

            foreach (CombatUnitBase unit in m_subscribedUnits)
            {
                UnsubscribeUnitEvents(unit);
            }

            m_subscribedUnits.Clear();
            BuffIconAdded = null;
            BuffIconRemoved = null;
            BuffIconStackChanged = null;
        }

        private void HandleUnitRegistered(CombatUnitBase unit)
        {
            if (!m_isDisposed)
            {
                SubscribeUnit(unit);
            }
        }

        private void HandleUnitUnregistered(CombatUnitBase unit)
        {
            if (unit != null && m_subscribedUnits.Remove(unit))
            {
                UnsubscribeUnitEvents(unit);
            }
        }

        private void SubscribeUnit(CombatUnitBase unit)
        {
            if (unit == null || !m_subscribedUnits.Add(unit))
            {
                return;
            }

            unit.Buffs.OnBuffAdded += HandleBuffAdded;
            unit.Buffs.OnBuffRemoved += HandleBuffRemoved;
            unit.Buffs.OnBuffStackChanged += HandleBuffStackChanged;
        }

        private void UnsubscribeUnitEvents(CombatUnitBase unit)
        {
            unit.Buffs.OnBuffAdded -= HandleBuffAdded;
            unit.Buffs.OnBuffRemoved -= HandleBuffRemoved;
            unit.Buffs.OnBuffStackChanged -= HandleBuffStackChanged;
        }

        private void HandleBuffAdded(CombatUnitBase unit, BuffInstance instance)
        {
            BuffIconAdded?.Invoke(unit, BuildSnapshot(unit, instance));
        }

        private void HandleBuffRemoved(CombatUnitBase unit, BuffInstance instance)
        {
            BuffIconRemoved?.Invoke(unit, instance.BuffID);
        }

        private void HandleBuffStackChanged(CombatUnitBase unit, BuffInstance instance, int oldStack, int newStack)
        {
            BuffIconStackChanged?.Invoke(unit, BuildSnapshot(unit, instance));
        }

        private static BuffIconSnapshot BuildSnapshot(CombatUnitBase unit, BuffInstance instance)
        {
            bool isFromEnemy = instance.Source != null && instance.Source.Faction != unit.Faction;
            bool isImmune = !unit.Buffs.IsBuffEffective(instance);
            return new BuffIconSnapshot(
                instance.BuffID,
                instance.Stack,
                instance.RemainingDuration,
                instance.Definition.Duration,
                isFromEnemy,
                isImmune);
        }
    }
}
