using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 单体命中策略（Single）：首次命中目标即标记回收。
    /// </summary>
    public sealed class SingleBulletHitType : IBulletHitType
    {
        /// <inheritdoc/>
        public int MaxHitsPerStep => 1;

        /// <inheritdoc/>
        public bool CanHit(CombatUnitBase target)
        {
            return target != null;
        }

        /// <inheritdoc/>
        public bool RegisterHitAndShouldRecycle(CombatUnitBase target)
        {
            return true;
        }

        /// <inheritdoc/>
        public void Reset()
        {
        }
    }

    /// <summary>
    /// 穿透命中策略（Pierce）：记录已命中目标防止重复结算，达到 maxHit 次后标记回收，启用与停用时双清零。
    /// </summary>
    public sealed class PierceBulletHitType : IBulletHitType
    {
        private readonly int m_maxHit; // 最大可穿透命中次数。
        private readonly List<CombatUnitBase> m_hitTargets; // 本次飞行已命中目标列表（复用防 GC）。
        private int m_hitCount; // 当前累计命中次数。

        /// <summary>
        /// 构造穿透命中策略。
        /// </summary>
        /// <param name="maxHit">最大命中次数（至少为 1）。</param>
        public PierceBulletHitType(int maxHit)
        {
            m_maxHit = Mathf.Max(1, maxHit);
            m_hitTargets = new List<CombatUnitBase>(m_maxHit);
        }

        /// <inheritdoc/>
        public int MaxHitsPerStep => m_maxHit;

        /// <summary>获取当前已累计命中次数（供验证与调试观测）。</summary>
        public int CurrentHitCount => m_hitCount;

        /// <inheritdoc/>
        public bool CanHit(CombatUnitBase target)
        {
            if (target == null || m_hitCount >= m_maxHit)
            {
                return false;
            }

            return !m_hitTargets.Contains(target);
        }

        /// <inheritdoc/>
        public bool RegisterHitAndShouldRecycle(CombatUnitBase target)
        {
            if (target != null && !m_hitTargets.Contains(target))
            {
                m_hitTargets.Add(target);
            }

            m_hitCount++;
            return m_hitCount >= m_maxHit;
        }

        /// <inheritdoc/>
        public void Reset()
        {
            m_hitTargets.Clear();
            m_hitCount = 0;
        }
    }

    /// <summary>单体命中策略构建器。</summary>
    public sealed class SingleHitTypeBuilder : IBulletHitTypeBuilder<EmptyBehaviorArgs>
    {
        /// <inheritdoc/>
        public EmptyBehaviorArgs ParseArgs(BehaviorArgsMap args, string sourceContext)
        {
            return default;
        }

        /// <inheritdoc/>
        public IBulletHitType Build(EmptyBehaviorArgs args)
        {
            return new SingleBulletHitType();
        }
    }

    /// <summary>穿透命中策略强类型参数。</summary>
    public sealed class PierceHitTypeArgs
    {
        /// <summary>最大可命中目标数。</summary>
        public int MaxHit { get; set; }
    }

    /// <summary>穿透命中策略构建器。</summary>
    public sealed class PierceHitTypeBuilder : IBulletHitTypeBuilder<PierceHitTypeArgs>
    {
        /// <inheritdoc/>
        public PierceHitTypeArgs ParseArgs(BehaviorArgsMap args, string sourceContext)
        {
            int maxHit = args.GetRequiredInt("maxHit");
            if (maxHit <= 0)
            {
                throw new FormatException($"[BulletHitType] {sourceContext} 的 maxHit 必须大于 0。");
            }

            return new PierceHitTypeArgs { MaxHit = maxHit };
        }

        /// <inheritdoc/>
        public IBulletHitType Build(PierceHitTypeArgs args)
        {
            return new PierceBulletHitType(args.MaxHit);
        }
    }
}
