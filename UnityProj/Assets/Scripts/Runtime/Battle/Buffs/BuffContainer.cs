using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 单位 Buff 容器：管理挂载、叠层、到期、全清、标签过滤/免疫、周期跳伤，并作为唯一属性/受击修正提供者。
    /// </summary>
    public sealed class BuffContainer : IAttrModifierProvider, IDamageModifier
    {
        private readonly CombatUnitBase m_owner; // 所属战斗单位。
        private readonly List<BuffInstance> m_buffs = new List<BuffInstance>(); // 当前生效的 Buff 实例列表。
        private BattleConfigRepository m_repository; // Buff 定义查询仓库。

        /// <summary>
        /// 构造归属指定战斗单位的 Buff 容器。
        /// </summary>
        /// <param name="owner">所属战斗单位。</param>
        /// <exception cref="ArgumentNullException">所属单位为空时抛出。</exception>
        public BuffContainer(CombatUnitBase owner)
        {
            m_owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        /// <summary>新 Buff 首次挂载成功时触发。</summary>
        public event Action<CombatUnitBase, BuffInstance> OnBuffAdded;

        /// <summary>Buff 到期、被移除或 Clear 全清时触发。</summary>
        public event Action<CombatUnitBase, BuffInstance> OnBuffRemoved;

        /// <summary>Buff 层数发生变化时触发（参数：单位、实例、旧层数、新层数）。</summary>
        public event Action<CombatUnitBase, BuffInstance, int, int> OnBuffStackChanged;

        /// <summary>获取当前挂载的 Buff 只读列表。</summary>
        public IReadOnlyList<BuffInstance> ActiveBuffs => m_buffs;

        /// <summary>获取当前挂载的 Buff 数量。</summary>
        public int Count => m_buffs.Count;

        /// <summary>
        /// 绑定 Buff 配置查询仓库（通常在单位入场或装配时注入）。
        /// </summary>
        /// <param name="repository">配置仓库。</param>
        public void SetConfigRepository(BattleConfigRepository repository)
        {
            m_repository = repository;
        }

        /// <summary>
        /// 按配置 ID 挂载指定层数的 Buff。
        /// </summary>
        /// <param name="buffID">buffs 表中的 Buff ID。</param>
        /// <param name="source">施加来源单位（可为空）。</param>
        /// <param name="stackCount">本次施加层数（默认 1）。</param>
        /// <returns>成功挂载或刷新/叠层时返回 true；未找到定义、affectTags 不匹配或 Once 重复时返回 false。</returns>
        public bool AddBuff(int buffID, CombatUnitBase source, int stackCount = 1)
        {
            BattleConfigRepository repo = ResolveRepository();
            BuffDefinition definition;
            if (repo == null || !repo.TryGetBuffDefinition(buffID, out definition))
            {
                return false;
            }

            return AddBuff(definition, source, stackCount);
        }

        /// <summary>
        /// 按运行时 BuffDefinition 挂载指定层数的 Buff（便于无表单元测试与直接调用）。
        /// </summary>
        /// <param name="definition">聚合后的 Buff 定义。</param>
        /// <param name="source">施加来源单位。</param>
        /// <param name="stackCount">本次施加层数（默认 1）。</param>
        /// <returns>挂载、刷新或叠层成功返回 true，被 affectTags 拒绝或 Once 忽略返回 false。</returns>
        public bool AddBuff(BuffDefinition definition, CombatUnitBase source, int stackCount = 1)
        {
            if (definition == null || !m_owner.IsAlive)
            {
                return false;
            }

            // 1. 阶段 6.1：检查 affectTags——单位不具备要求标签时直接拒绝挂载。
            if (definition.AffectTags != EUnitTag.None &&
                (m_owner.Tags & definition.AffectTags) != definition.AffectTags)
            {
                return false;
            }

            int addStacks = stackCount > 0 ? stackCount : 1;
            BuffInstance existing = FindInstance(definition.Id);
            float previousMaxHp = definition.AffectsMaxHp ? m_owner.Attr.Get(EAttrType.MaxHp) : 0f;

            // 2. 已有同 ID Buff 时，按 stackRule（Refresh / Stack / Once）处理。
            if (existing != null)
            {
                switch (definition.StackRule)
                {
                    case EBuffStackRule.Once:
                        return false;

                    case EBuffStackRule.Refresh:
                        existing.Source = source;
                        if (!existing.IsPermanent)
                        {
                            existing.RemainingDuration = definition.Duration;
                        }

                        return true;

                    case EBuffStackRule.Stack:
                        int oldStack = existing.Stack;
                        int newStack = Mathf.Min(definition.MaxStack, oldStack + addStacks);
                        existing.Source = source;
                        if (!existing.IsPermanent)
                        {
                            existing.RemainingDuration = definition.Duration;
                        }

                        if (newStack != oldStack)
                        {
                            existing.Stack = newStack;
                            if (definition.AffectsMaxHp)
                            {
                                m_owner.Attr.SyncCurrentHpWithMaxHpDelta(previousMaxHp);
                            }

                            OnBuffStackChanged?.Invoke(m_owner, existing, oldStack, newStack);
                        }

                        return true;
                }
            }

            // 3. 首次挂载：限制初始层数不超过 maxStack，触发 MaxHp 联动与表现事件。
            int initialStack = definition.StackRule == EBuffStackRule.Stack
                ? Mathf.Min(definition.MaxStack, addStacks)
                : 1;
            BuffInstance created = new BuffInstance(definition, source, initialStack);
            m_buffs.Add(created);

            if (definition.AffectsMaxHp)
            {
                m_owner.Attr.SyncCurrentHpWithMaxHpDelta(previousMaxHp);
            }

            OnBuffAdded?.Invoke(m_owner, created);
            return true;
        }

        /// <summary>
        /// 主动移除指定 ID 的 Buff。
        /// </summary>
        /// <param name="buffID">目标 Buff ID。</param>
        /// <returns>找到并移除返回 true，否则返回 false。</returns>
        public bool RemoveBuff(int buffID)
        {
            for (int index = m_buffs.Count - 1; index >= 0; index--)
            {
                if (m_buffs[index].BuffID == buffID)
                {
                    RemoveAt(index);
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 推进全部 Buff 计时与周期型 DoT/HoT 结算，并自动清理到期 Buff（duration = -1 永久不过期）。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Update(float deltaTime)
        {
            if (deltaTime <= 0f || m_buffs.Count == 0)
            {
                return;
            }

            // 倒序遍历以便安全移除到期 Buff，同时处理周期跳伤/回血。
            for (int index = m_buffs.Count - 1; index >= 0; index--)
            {
                if (index >= m_buffs.Count)
                {
                    continue;
                }

                BuffInstance instance = m_buffs[index];
                BuffDefinition def = instance.Definition;

                // 阶段 7：周期型 Buff（如灼烧/中毒/回复），免疫不生效，走标准 TakeDamage / Heal 流水线。
                if (def.TickInterval > 0f && !Mathf.Approximately(def.TickValue, 0f) && IsBuffEffective(instance))
                {
                    instance.TickTimer += deltaTime;
                    while (instance.TickTimer + 0.00001f >= def.TickInterval && m_owner.IsAlive)
                    {
                        instance.TickTimer -= def.TickInterval;
                        float tickAmount = def.TickValue * instance.Stack;
                        if (tickAmount < 0f)
                        {
                            m_owner.TakeDamage(instance.Source, -tickAmount);
                        }
                        else
                        {
                            m_owner.Heal(tickAmount);
                        }
                    }

                    // 周期扣血致死后立刻停止后续跳数与计时。
                    if (!m_owner.IsAlive)
                    {
                        return;
                    }
                }

                // 永久 Buff（duration < 0）永不到期，仅随 Clear 清除。
                if (instance.IsPermanent)
                {
                    continue;
                }

                instance.RemainingDuration -= deltaTime;
                if (instance.RemainingDuration <= 0f)
                {
                    RemoveAt(index);
                }
            }
        }

        /// <summary>
        /// 清空容器内全部 Buff（单位 OnDisable 时调用，保证池化复用零残留）。
        /// </summary>
        public void Clear()
        {
            if (m_buffs.Count == 0)
            {
                return;
            }

            for (int index = m_buffs.Count - 1; index >= 0; index--)
            {
                BuffInstance removed = m_buffs[index];
                m_buffs.RemoveAt(index);
                OnBuffRemoved?.Invoke(m_owner, removed);
            }
        }

        /// <summary>
        /// 释放全部表现事件订阅（仅在单位彻底 OnDestroy 时调用）。
        /// </summary>
        public void DisposeEvents()
        {
            OnBuffAdded = null;
            OnBuffRemoved = null;
            OnBuffStackChanged = null;
            m_repository = null;
        }

        /// <summary>判断单位当前是否挂有指定 ID 的 Buff。</summary>
        /// <param name="buffID">目标 Buff ID。</param>
        /// <returns>存在返回 true。</returns>
        public bool HasBuff(int buffID)
        {
            return FindInstance(buffID) != null;
        }

        /// <summary>获取指定 ID 的 Buff 当前层数（未挂载返回 0）。</summary>
        /// <param name="buffID">目标 Buff ID。</param>
        /// <returns>当前层数。</returns>
        public int GetStack(int buffID)
        {
            BuffInstance instance = FindInstance(buffID);
            return instance != null ? instance.Stack : 0;
        }

        /// <summary>获取指定 ID 的 Buff 剩余时长（未挂载返回 0，永久 Buff 返回 -1）。</summary>
        /// <param name="buffID">目标 Buff ID。</param>
        /// <returns>剩余时长秒数。</returns>
        public float GetRemainingDuration(int buffID)
        {
            BuffInstance instance = FindInstance(buffID);
            return instance != null ? instance.RemainingDuration : 0f;
        }

        /// <summary>
        /// 判断当前是否存在未免疫且生效的指定属性修正（例如判断单位是否处于有效眩晕态）。
        /// </summary>
        /// <param name="buffAttr">目标 Buff 属性枚举。</param>
        /// <returns>存在有效修正返回 true。</returns>
        public bool HasEffectiveAttr(EBuffAttr buffAttr)
        {
            for (int index = 0; index < m_buffs.Count; index++)
            {
                BuffInstance instance = m_buffs[index];
                if (!IsBuffEffective(instance))
                {
                    continue;
                }

                IReadOnlyList<ModifierData> mods = instance.Definition.Modifiers;
                for (int modIndex = 0; modIndex < mods.Count; modIndex++)
                {
                    if (mods[modIndex].Attr == buffAttr && !Mathf.Approximately(mods[modIndex].Value, 0f))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 判断某条已挂载 Buff 对当前单位是否实际生效（immuneTags 命中时挂得上但不生效）。
        /// </summary>
        /// <param name="instance">Buff 运行时实例。</param>
        /// <returns>未被免疫返回 true，被免疫返回 false。</returns>
        public bool IsBuffEffective(BuffInstance instance)
        {
            if (instance == null)
            {
                return false;
            }

            EUnitTag immuneTags = instance.Definition.ImmuneTags;
            if (immuneTags != EUnitTag.None && (m_owner.Tags & immuneTags) != EUnitTag.None)
            {
                return false;
            }

            return true;
        }

        /// <inheritdoc/>
        public float GetAdditiveBonus(EAttrType attrType)
        {
            if (attrType > EAttrType.MoveSpeed)
            {
                return 0f;
            }

            return ComputeAdditiveSum((EBuffAttr)attrType);
        }

        /// <inheritdoc/>
        public float GetMultiplierFactor(EAttrType attrType)
        {
            if (attrType > EAttrType.MoveSpeed)
            {
                return 1f;
            }

            return ComputeMultiplierProduct((EBuffAttr)attrType);
        }

        /// <inheritdoc/>
        public float ModifyIncomingDamage(CombatUnitBase target, CombatUnitBase attacker, float damage)
        {
            // 阶段 2.3：受入伤害同样采用三层统一合成规则 (raw + Σadd) × Π(1 + (value - 1) × stack)。
            float add = ComputeAdditiveSum(EBuffAttr.IncomingDamage);
            float mul = ComputeMultiplierProduct(EBuffAttr.IncomingDamage);
            return Mathf.Max(0f, (damage + add) * mul);
        }

        private float ComputeAdditiveSum(EBuffAttr targetAttr)
        {
            float totalAdd = 0f;
            for (int index = 0; index < m_buffs.Count; index++)
            {
                BuffInstance instance = m_buffs[index];
                if (!IsBuffEffective(instance))
                {
                    continue;
                }

                IReadOnlyList<ModifierData> mods = instance.Definition.Modifiers;
                for (int modIndex = 0; modIndex < mods.Count; modIndex++)
                {
                    ModifierData mod = mods[modIndex];
                    if (mod.Attr == targetAttr && mod.Op == EBuffModifierOp.Add)
                    {
                        // 同 buff 层数线性叠加：value × 层数。
                        totalAdd += mod.Value * instance.Stack;
                    }
                }
            }

            return totalAdd;
        }

        private float ComputeMultiplierProduct(EBuffAttr targetAttr)
        {
            float totalMul = 1f;
            for (int index = 0; index < m_buffs.Count; index++)
            {
                BuffInstance instance = m_buffs[index];
                if (!IsBuffEffective(instance))
                {
                    continue;
                }

                IReadOnlyList<ModifierData> mods = instance.Definition.Modifiers;
                for (int modIndex = 0; modIndex < mods.Count; modIndex++)
                {
                    ModifierData mod = mods[modIndex];
                    if (mod.Attr == targetAttr && mod.Op == EBuffModifierOp.Mul)
                    {
                        // 同 buff 线性增量：1 + (value - 1) × 层数；不同 buff 之间互相累乘。
                        float buffMul = Mathf.Max(0f, 1f + (mod.Value - 1f) * instance.Stack);
                        totalMul *= buffMul;
                    }
                }
            }

            return totalMul;
        }

        private void RemoveAt(int index)
        {
            BuffInstance removed = m_buffs[index];
            float previousMaxHp = removed.Definition.AffectsMaxHp ? m_owner.Attr.Get(EAttrType.MaxHp) : 0f;
            m_buffs.RemoveAt(index);

            if (removed.Definition.AffectsMaxHp)
            {
                m_owner.Attr.SyncCurrentHpWithMaxHpDelta(previousMaxHp);
            }

            OnBuffRemoved?.Invoke(m_owner, removed);
        }

        private BuffInstance FindInstance(int buffID)
        {
            for (int index = 0; index < m_buffs.Count; index++)
            {
                if (m_buffs[index].BuffID == buffID)
                {
                    return m_buffs[index];
                }
            }

            return null;
        }

        private BattleConfigRepository ResolveRepository()
        {
            if (m_repository != null)
            {
                return m_repository;
            }

            return m_owner.Simulation != null ? m_owner.Simulation.ConfigRepository : null;
        }
    }
}
