using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位总调度器与阵营索引表：统一驱动 CombatUnitBase 生命周期、帧末 mark &amp; sweep 清扫与零分配索敌。
    /// </summary>
    public sealed class CombatUnitManager
    {
        private readonly List<CombatUnitBase> m_activeUnits = new List<CombatUnitBase>(); // 当前活跃单位列表。
        private readonly List<CombatUnitBase> m_pendingAdds = new List<CombatUnitBase>(); // 遍历中延迟入列单位。
        private readonly HashSet<CombatUnitBase> m_unitSet = new HashSet<CombatUnitBase>(); // 防重复注册表。
        private readonly Dictionary<EBattleFaction, List<CombatUnitBase>> m_factionBuckets =
            new Dictionary<EBattleFaction, List<CombatUnitBase>>(); // 按阵营索引的活跃单位桶。
        private readonly List<CombatUnitBase> m_queryBuffer = new List<CombatUnitBase>(); // 零分配索敌复用缓冲区。

        private IBattleTimeSource m_timeSource; // 单一战斗时间源。
        private bool m_isUpdating; // 是否处于 OnUpdate 遍历阶段。
        private int m_nextInstanceID = 1; // 递增实例 ID 分配器。

        /// <summary>
        /// 构造战斗单位管理器并预建各阵营索引桶。
        /// </summary>
        /// <param name="timeSource">绑定的单一战斗时间源（可为空）。</param>
        public CombatUnitManager(IBattleTimeSource timeSource = null)
        {
            m_timeSource = timeSource;
            m_factionBuckets.Add(EBattleFaction.Player, new List<CombatUnitBase>());
            m_factionBuckets.Add(EBattleFaction.Enemy, new List<CombatUnitBase>());
            m_factionBuckets.Add(EBattleFaction.Neutral, new List<CombatUnitBase>());
        }

        /// <summary>
        /// 当新单位正式注册并启用时触发（供表现层绑定器自动挂接渲染对象）。
        /// </summary>
        public event Action<CombatUnitBase> UnitRegistered;

        /// <summary>
        /// 当单位在帧末清扫并停用后触发（供表现层回收视图对象）。
        /// </summary>
        public event Action<CombatUnitBase> UnitUnregistered;

        /// <summary>获取当前活跃单位总数（含本帧待并入的新单位）。</summary>
        public int ActiveCount => m_activeUnits.Count + m_pendingAdds.Count;

        /// <summary>获取只读活跃单位列表。</summary>
        public IReadOnlyList<CombatUnitBase> ActiveUnits => m_activeUnits;

        /// <summary>
        /// 按阵营获取只读活跃单位桶（零分配，供子弹扫掠碰撞检测按阵营直接遍历）。
        /// </summary>
        /// <param name="faction">目标阵营。</param>
        /// <returns>对应阵营的活跃单位只读列表；无记录时返回 null。</returns>
        public IReadOnlyList<CombatUnitBase> GetFactionBucket(EBattleFaction faction)
        {
            List<CombatUnitBase> bucket;
            return m_factionBuckets.TryGetValue(faction, out bucket) ? bucket : null;
        }

        /// <summary>获取当前绑定的单一时间源。</summary>
        public IBattleTimeSource TimeSource => m_timeSource;

        /// <summary>
        /// 绑定或替换单一战斗时间源。
        /// </summary>
        /// <param name="timeSource">战斗时间源。</param>
        public void SetTimeSource(IBattleTimeSource timeSource)
        {
            m_timeSource = timeSource;
        }

        /// <summary>
        /// 注册并启用战斗单位；更新遍历期间安全暂存，帧末自动并入。
        /// </summary>
        /// <param name="unit">要注册的战斗单位。</param>
        /// <returns>注册成功返回 true，已存在返回 false。</returns>
        /// <exception cref="ArgumentNullException">单位为空时抛出。</exception>
        public bool Register(CombatUnitBase unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            if (!m_unitSet.Add(unit))
            {
                return false;
            }

            if (unit.InstanceID <= 0)
            {
                unit.InstanceID = m_nextInstanceID++;
            }

            if (!unit.IsEnabled)
            {
                unit.OnEnable();
            }

            if (m_isUpdating)
            {
                m_pendingAdds.Add(unit);
            }
            else
            {
                AddUnitToIndices(unit);
            }

            UnitRegistered?.Invoke(unit);
            return true;
        }

        /// <summary>
        /// 注销单位；遍历期间仅打移除标记，非遍历期间立即清扫并调用 OnDisable。
        /// </summary>
        /// <param name="unit">要注销的单位。</param>
        /// <returns>曾注册时返回 true，否则返回 false。</returns>
        public bool Unregister(CombatUnitBase unit)
        {
            if (unit == null || !m_unitSet.Contains(unit))
            {
                return false;
            }

            unit.MarkForRemoval();
            if (!m_isUpdating)
            {
                SweepMarkedUnits();
            }

            return true;
        }

        /// <summary>
        /// 从绑定的单一时间源拉取缩放后的 dt 并驱动一帧更新与帧末清扫。
        /// </summary>
        /// <param name="rawDeltaTime">引擎原始帧间隔。</param>
        public void TickFromTimeSource(float rawDeltaTime)
        {
            if (m_timeSource == null || m_timeSource.IsPaused)
            {
                return;
            }

            float battleDeltaTime = m_timeSource.Advance(rawDeltaTime);
            if (battleDeltaTime <= 0f)
            {
                return;
            }

            Step(battleDeltaTime);
        }

        /// <summary>
        /// 按给定战斗步长驱动全部活跃单位 OnUpdate，并在帧末统一执行延迟入列与 mark &amp; sweep 清扫。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            // 1. Mark 阶段：统一 tick，期间只允许打移除标记与延迟入列。
            m_isUpdating = true;
            try
            {
                int count = m_activeUnits.Count;
                for (int index = 0; index < count; index++)
                {
                    CombatUnitBase unit = m_activeUnits[index];
                    if (unit.IsMarkedForRemoval || !unit.IsEnabled)
                    {
                        continue;
                    }

                    unit.OnUpdate(deltaTime);
                }
            }
            finally
            {
                m_isUpdating = false;
            }

            // 2. 合并本帧召唤产生的新单位。
            FlushPendingAdds();

            // 3. Sweep 阶段：帧末统一清扫死亡/标记移除单位并调 OnDisable。
            SweepMarkedUnits();
        }

        /// <summary>
        /// 统计指定阵营当前存活单位数量（不含已打死亡标记的单位）。
        /// </summary>
        /// <param name="faction">目标阵营。</param>
        /// <returns>存活单位数量。</returns>
        public int CountAlive(EBattleFaction faction)
        {
            List<CombatUnitBase> bucket;
            if (!m_factionBuckets.TryGetValue(faction, out bucket))
            {
                return 0;
            }

            int aliveCount = 0;
            for (int index = 0; index < bucket.Count; index++)
            {
                if (bucket[index].IsAlive)
                {
                    aliveCount++;
                }
            }

            return aliveCount;
        }

        /// <summary>
        /// 按阵营、射程、策略与可选 Tag 过滤器查找单个最优敌方目标（零 GC 分配）。
        /// </summary>
        /// <param name="requester">发起索敌的单位。</param>
        /// <param name="strategy">索敌策略（最近 / 最低血量 / 最靠前）。</param>
        /// <param name="maxRange">最大搜索距离（小于等于 0 表示全场不限距离）。</param>
        /// <param name="requiredTags">目标必须包含的标签掩码。</param>
        /// <param name="excludedTags">目标必须排除的标签掩码。</param>
        /// <returns>命中的最优敌方存活单位；无符合条件目标时返回 null。</returns>
        public CombatUnitBase FindEnemyTarget(
            CombatUnitBase requester,
            ETargetStrategy strategy,
            float maxRange = 0f,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None)
        {
            if (requester == null)
            {
                return null;
            }

            if (strategy == ETargetStrategy.Densest)
            {
                CombatUnitBase anchor;
                Vector2 center;
                bool found = FindDensestEnemyPoint(
                    requester,
                    2.5f,
                    maxRange,
                    requiredTags,
                    excludedTags,
                    out anchor,
                    out center);
                return found ? anchor : null;
            }

            EBattleFaction enemyFaction = ResolveEnemyFaction(requester.Faction);
            List<CombatUnitBase> candidates = QueryFactionUnitsIntoBuffer(
                enemyFaction,
                requester.Position,
                maxRange,
                requiredTags,
                excludedTags,
                includeTargetRadius: true);

            if (candidates.Count == 0)
            {
                return null;
            }

            CombatUnitBase bestTarget = candidates[0];
            float bestScore = EvaluateTargetScore(requester, bestTarget, strategy);
            for (int index = 1; index < candidates.Count; index++)
            {
                CombatUnitBase candidate = candidates[index];
                float score = EvaluateTargetScore(requester, candidate, strategy);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        /// <summary>
        /// 索敌策略 Densest：对敌方存活单位执行密度采样，选出怪最密集的簇并计算加权中心坐标（零 GC 分配）。
        /// </summary>
        /// <param name="requester">发起索敌的单位。</param>
        /// <param name="clusterRadius">单簇密度采样半径。</param>
        /// <param name="maxRange">最大搜索距离（小于等于 0 表示不限距离）。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <param name="anchorTarget">输出最密集簇的锚点敌方单位。</param>
        /// <param name="weightedCenter">输出该最密集簇的加权中心坐标。</param>
        /// <returns>存在符合条件的敌方单位时返回 true。</returns>
        public bool FindDensestEnemyPoint(
            CombatUnitBase requester,
            float clusterRadius,
            float maxRange,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            out CombatUnitBase anchorTarget,
            out Vector2 weightedCenter)
        {
            anchorTarget = null;
            weightedCenter = Vector2.zero;
            if (requester == null)
            {
                return false;
            }

            EBattleFaction enemyFaction = ResolveEnemyFaction(requester.Faction);
            List<CombatUnitBase> candidates = QueryFactionUnitsIntoBuffer(
                enemyFaction,
                requester.Position,
                maxRange,
                requiredTags,
                excludedTags,
                includeTargetRadius: true);

            int count = candidates.Count;
            if (count == 0)
            {
                return false;
            }

            if (count == 1)
            {
                anchorTarget = candidates[0];
                weightedCenter = anchorTarget.Position;
                return true;
            }

            float sampleRadius = Mathf.Max(0.5f, clusterRadius);
            float radiusSq = sampleRadius * sampleRadius;
            float bestDensityScore = -1f;
            float bestDistanceTieBreak = float.MaxValue;
            CombatUnitBase bestAnchor = candidates[0];
            Vector2 bestWeightedCenter = candidates[0].Position;

            // 以每个候选单位为采样核心，统计采样半径内的近邻加权密度，选出密度最高的怪堆中心。
            for (int outer = 0; outer < count; outer++)
            {
                CombatUnitBase core = candidates[outer];
                Vector2 corePos = core.Position;
                float densityScore = 0f;
                float totalWeight = 0f;
                Vector2 weightedPosSum = Vector2.zero;

                for (int inner = 0; inner < count; inner++)
                {
                    Vector2 otherPos = candidates[inner].Position;
                    float distSq = (otherPos - corePos).sqrMagnitude;
                    if (distSq > radiusSq)
                    {
                        continue;
                    }

                    // 距离越近权重越高（[1, 2]），兼顾簇内怪数量与紧凑度。
                    float weight = 2f - (distSq / radiusSq);
                    densityScore += weight;
                    totalWeight += weight;
                    weightedPosSum += otherPos * weight;
                }

                float distToRequesterSq = (corePos - requester.Position).sqrMagnitude;
                if (densityScore > bestDensityScore + 0.0001f ||
                    (Mathf.Abs(densityScore - bestDensityScore) <= 0.0001f &&
                     distToRequesterSq < bestDistanceTieBreak))
                {
                    bestDensityScore = densityScore;
                    bestDistanceTieBreak = distToRequesterSq;
                    bestAnchor = core;
                    bestWeightedCenter = totalWeight > 0f ? weightedPosSum / totalWeight : corePos;
                }
            }

            anchorTarget = bestAnchor;
            weightedCenter = bestWeightedCenter;
            return true;
        }

        /// <summary>
        /// 查询以指定坐标为中心、半径范围内的全部符合条件敌方存活单位，结果写入复用缓冲或外部缓冲（零 GC 分配）。
        /// </summary>
        /// <param name="requester">发起查询的单位（按其阵营确定敌对阵营）。</param>
        /// <param name="center">范围圆心坐标。</param>
        /// <param name="radius">范围半径。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <param name="results">外部传入的结果接收列表（调用前自动清空）。</param>
        public void QueryEnemiesInRadius(
            CombatUnitBase requester,
            Vector2 center,
            float radius,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            List<CombatUnitBase> results)
        {
            results.Clear();
            if (requester == null || radius <= 0f)
            {
                return;
            }

            EBattleFaction enemyFaction = ResolveEnemyFaction(requester.Faction);
            List<CombatUnitBase> bucket;
            if (!m_factionBuckets.TryGetValue(enemyFaction, out bucket))
            {
                return;
            }

            for (int index = 0; index < bucket.Count; index++)
            {
                CombatUnitBase candidate = bucket[index];
                if (!candidate.IsAlive || candidate.IsUntargetable)
                {
                    continue;
                }

                if (!UnitTagRegistry.Matches(candidate.Tags, requiredTags, excludedTags))
                {
                    continue;
                }

                float limit = radius + candidate.Radius;
                if ((candidate.Position - center).sqrMagnitude <= limit * limit)
                {
                    results.Add(candidate);
                }
            }
        }

        /// <summary>
        /// 按阵营、可选距离半径与 Tag 过滤条件圈选存活单位（与索敌共用过滤逻辑，供 apply_buff 圈人零分配复用）。
        /// </summary>
        /// <param name="targetFaction">目标阵营。</param>
        /// <param name="origin">范围圆心坐标。</param>
        /// <param name="maxRange">最大范围半径（小于等于 0 表示全场不限距离）。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <param name="includeUntargetable">是否包含不可被索敌的单位（友方 Buff 圈人时可按需包含）。</param>
        /// <param name="results">外部传入的结果接收列表（调用前自动清空）。</param>
        public void QueryUnitsByFaction(
            EBattleFaction targetFaction,
            Vector2 origin,
            float maxRange,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            bool includeUntargetable,
            List<CombatUnitBase> results)
        {
            results.Clear();
            List<CombatUnitBase> bucket;
            if (!m_factionBuckets.TryGetValue(targetFaction, out bucket))
            {
                return;
            }

            bool hasRangeLimit = maxRange > 0f;
            for (int index = 0; index < bucket.Count; index++)
            {
                CombatUnitBase candidate = bucket[index];
                if (!candidate.IsAlive)
                {
                    continue;
                }

                if (!includeUntargetable && candidate.IsUntargetable)
                {
                    continue;
                }

                if (!UnitTagRegistry.Matches(candidate.Tags, requiredTags, excludedTags))
                {
                    continue;
                }

                if (hasRangeLimit)
                {
                    float limit = maxRange + candidate.Radius;
                    if ((candidate.Position - origin).sqrMagnitude > limit * limit)
                    {
                        continue;
                    }
                }

                results.Add(candidate);
            }
        }

        /// <summary>
        /// 立即清扫全部已标记死亡/移除的单位并调用 OnDisable。
        /// </summary>
        public void SweepMarkedUnits()
        {
            if (m_isUpdating)
            {
                return;
            }

            for (int index = m_activeUnits.Count - 1; index >= 0; index--)
            {
                CombatUnitBase unit = m_activeUnits[index];
                if (!unit.IsMarkedForRemoval)
                {
                    continue;
                }

                m_activeUnits.RemoveAt(index);
                m_unitSet.Remove(unit);
                RemoveUnitFromFactionBucket(unit);
                unit.OnDisable();
                UnitUnregistered?.Invoke(unit);
            }
        }

        /// <summary>
        /// 停用并清空全部托管单位。
        /// </summary>
        /// <param name="destroyUnits">为 true 时调用 OnDestroy，否则仅调用 OnDisable。</param>
        public void ClearAll(bool destroyUnits = true)
        {
            FlushPendingAdds();

            for (int index = m_activeUnits.Count - 1; index >= 0; index--)
            {
                CombatUnitBase unit = m_activeUnits[index];
                if (destroyUnits)
                {
                    unit.OnDestroy();
                }
                else
                {
                    unit.OnDisable();
                }

                UnitUnregistered?.Invoke(unit);
            }

            m_activeUnits.Clear();
            m_pendingAdds.Clear();
            m_unitSet.Clear();
            m_queryBuffer.Clear();

            foreach (KeyValuePair<EBattleFaction, List<CombatUnitBase>> pair in m_factionBuckets)
            {
                pair.Value.Clear();
            }
        }

        private void AddUnitToIndices(CombatUnitBase unit)
        {
            m_activeUnits.Add(unit);
            List<CombatUnitBase> bucket;
            if (!m_factionBuckets.TryGetValue(unit.Faction, out bucket))
            {
                bucket = new List<CombatUnitBase>();
                m_factionBuckets.Add(unit.Faction, bucket);
            }

            bucket.Add(unit);
        }

        private void RemoveUnitFromFactionBucket(CombatUnitBase unit)
        {
            List<CombatUnitBase> bucket;
            if (m_factionBuckets.TryGetValue(unit.Faction, out bucket))
            {
                bucket.Remove(unit);
            }
        }

        private void FlushPendingAdds()
        {
            if (m_pendingAdds.Count == 0)
            {
                return;
            }

            for (int index = 0; index < m_pendingAdds.Count; index++)
            {
                CombatUnitBase unit = m_pendingAdds[index];
                if (unit.IsMarkedForRemoval)
                {
                    m_unitSet.Remove(unit);
                    unit.OnDisable();
                    UnitUnregistered?.Invoke(unit);
                    continue;
                }

                AddUnitToIndices(unit);
            }

            m_pendingAdds.Clear();
        }

        private List<CombatUnitBase> QueryFactionUnitsIntoBuffer(
            EBattleFaction targetFaction,
            Vector2 origin,
            float maxRange,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            bool includeTargetRadius)
        {
            m_queryBuffer.Clear();
            List<CombatUnitBase> bucket;
            if (!m_factionBuckets.TryGetValue(targetFaction, out bucket))
            {
                return m_queryBuffer;
            }

            bool hasRangeLimit = maxRange > 0f;
            for (int index = 0; index < bucket.Count; index++)
            {
                CombatUnitBase candidate = bucket[index];
                if (!candidate.IsAlive || candidate.IsUntargetable)
                {
                    continue;
                }

                if (!UnitTagRegistry.Matches(candidate.Tags, requiredTags, excludedTags))
                {
                    continue;
                }

                if (hasRangeLimit)
                {
                    float effectiveRange = includeTargetRadius ? maxRange + candidate.Radius : maxRange;
                    if ((candidate.Position - origin).sqrMagnitude > effectiveRange * effectiveRange)
                    {
                        continue;
                    }
                }

                m_queryBuffer.Add(candidate);
            }

            return m_queryBuffer;
        }

        private static EBattleFaction ResolveEnemyFaction(EBattleFaction faction)
        {
            return faction == EBattleFaction.Player ? EBattleFaction.Enemy : EBattleFaction.Player;
        }

        private static float EvaluateTargetScore(
            CombatUnitBase requester,
            CombatUnitBase candidate,
            ETargetStrategy strategy)
        {
            switch (strategy)
            {
                case ETargetStrategy.LowestHp:
                    return candidate.Attr.CurrentHp;
                case ETargetStrategy.Frontmost:
                    // 敌方从上往下逼近己方城墙，Y 越小越靠前；己方反之。
                    return requester.Faction == EBattleFaction.Player
                        ? candidate.Position.y
                        : -candidate.Position.y;
                default:
                    return (candidate.Position - requester.Position).sqrMagnitude;
            }
        }
    }
}
