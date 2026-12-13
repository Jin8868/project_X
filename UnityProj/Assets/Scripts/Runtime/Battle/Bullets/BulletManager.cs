using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 自定义子弹蓝图接口（供无配置表单元测试或代码硬编码验证创建池化子弹，零闭包）。
    /// </summary>
    public interface IBulletBlueprint
    {
        /// <summary>
        /// 构造一枚已完成 InitBlueprint 装配的新子弹实例。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <returns>装配完成的子弹实例。</returns>
        Bullet CreateBullet(int bulletID);
    }

    /// <summary>
    /// 子弹统一管理器与对象池：按 bulletId 分池、帧末 mark &amp; sweep 归还、扫掠线段防隧穿碰撞与武器扇形多发。
    /// </summary>
    public sealed class BulletManager
    {
        private const float DENSESTCLUSTERRADIUS = 2.5f; // Densest 索敌策略默认怪堆密度采样半径。

        private readonly BattleSimulation m_simulation; // 所属战斗逻辑世界。
        private readonly List<Bullet> m_activeBullets = new List<Bullet>(); // 当前活跃子弹列表。
        private readonly List<Bullet> m_pendingAdds = new List<Bullet>(); // 遍历期间延迟入列的子弹列表。
        private readonly Dictionary<int, Stack<Bullet>> m_idlePools =
            new Dictionary<int, Stack<Bullet>>(); // 按 bulletId 分隔的闲置对象池。
        private readonly Dictionary<int, IBulletBlueprint> m_customBlueprints =
            new Dictionary<int, IBulletBlueprint>(); // 可选代码蓝图注册表（便于纯逻辑单测）。
        private readonly Dictionary<int, int> m_createdCounts =
            new Dictionary<int, int>(); // 各 bulletId 累计新建实例数（用于验收池化复用指标）。

        private BulletFactory m_factory; // 配置驱动子弹工厂。
        private bool m_isUpdating; // 是否正处于活跃子弹 OnUpdate 遍历期间。
        private int m_nextInstanceID = 1; // 递增运行时子弹实例编号。
        private int m_totalCreatedCount; // 全局累计新建子弹数。

        /// <summary>
        /// 构造子弹对象池与调度管理器。
        /// </summary>
        /// <param name="simulation">所属战斗逻辑世界。</param>
        /// <exception cref="ArgumentNullException">战斗世界为空时抛出。</exception>
        public BulletManager(BattleSimulation simulation)
        {
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        /// <summary>当子弹从对象池激活发射时触发（供表现层生成/复用子弹视图与枪口闪光）。</summary>
        public event Action<Bullet> BulletSpawned;

        /// <summary>当子弹在帧末清扫并归还逻辑池时触发（表现层回收子弹视图，不等爆炸动画）。</summary>
        public event Action<Bullet> BulletRecycled;

        /// <summary>当子弹效果结算携带特效美术 ID 时触发（命中/爆炸特效跟效果走，独立生命周期）。</summary>
        public event Action<Bullet, int, Vector2> EffectTriggered;

        /// <summary>当连锁闪电在两个目标之间弹射时触发（起点与终点逻辑坐标，供闪电链 LineRenderer 绘制电弧）。</summary>
        public event Action<Vector2, Vector2> ChainLightningArcTriggered;

        /// <summary>获取当前活跃子弹总数（含本帧待并入的子弹）。</summary>
        public int ActiveCount => m_activeBullets.Count + m_pendingAdds.Count;

        /// <summary>获取只读活跃子弹列表。</summary>
        public IReadOnlyList<Bullet> ActiveBullets => m_activeBullets;

        /// <summary>获取历史累计新建子弹实例总数（验证池复用不持续扩容）。</summary>
        public int TotalCreatedCount => m_totalCreatedCount;

        /// <summary>
        /// 绑定配置驱动子弹工厂。
        /// </summary>
        /// <param name="factory">子弹工厂实例。</param>
        public void SetFactory(BulletFactory factory)
        {
            m_factory = factory;
        }

        /// <summary>
        /// 注册自定义子弹蓝图（用于无配置表时的硬编码验证场景）。
        /// </summary>
        /// <param name="bulletID">子弹 ID。</param>
        /// <param name="blueprint">自定义子弹蓝图。</param>
        public void RegisterCustomBlueprint(int bulletID, IBulletBlueprint blueprint)
        {
            if (blueprint == null)
            {
                throw new ArgumentNullException(nameof(blueprint));
            }

            m_customBlueprints[bulletID] = blueprint;
        }

        /// <summary>
        /// 查询指定 bulletId 当前闲置池中的可复用子弹数。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <returns>闲置池数量。</returns>
        public int GetIdleCount(int bulletID)
        {
            Stack<Bullet> pool;
            return m_idlePools.TryGetValue(bulletID, out pool) ? pool.Count : 0;
        }

        /// <summary>
        /// 查询指定 bulletId 累计新建的子弹对象总数。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <returns>累计新建实例数。</returns>
        public int GetCreatedCount(int bulletID)
        {
            int count;
            return m_createdCounts.TryGetValue(bulletID, out count) ? count : 0;
        }

        /// <summary>
        /// 按 bulletId 从对应对象池取出或创建并激活发射一枚子弹。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <param name="owner">发射者单位。</param>
        /// <param name="target">锁定目标单位（可为空）。</param>
        /// <param name="overrideDirection">可选覆盖方向（非零时优先采用，供扇形散布使用）。</param>
        /// <param name="overrideTargetPoint">可选覆盖落点坐标（供 Densest 抛物线投掷使用）。</param>
        /// <param name="requiredTags">命中过滤要求包含的标签。</param>
        /// <param name="excludedTags">命中过滤要求排除的标签。</param>
        /// <param name="procRate">本发子弹携带的武器触发系数（默认 1）。</param>
        /// <param name="damageScale">本发子弹伤害缩放系数（默认 1）。</param>
        /// <param name="extraPierceCount">本发子弹额外穿透目标数（默认 0）。</param>
        /// <param name="allowPlayerAugments">是否启用玩家局内三选一附加特效。</param>
        /// <param name="overrideOrigin">可选覆盖发射起点坐标（供平行多发齐射错开横向出膛位）。</param>
        /// <returns>成功发射的活跃子弹；发射者为空时返回 null。</returns>
        public Bullet Fire(
            int bulletID,
            CombatUnitBase owner,
            CombatUnitBase target = null,
            Vector2? overrideDirection = null,
            Vector2? overrideTargetPoint = null,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None,
            float procRate = 1f,
            float damageScale = 1f,
            int extraPierceCount = 0,
            bool allowPlayerAugments = false,
            Vector2? overrideOrigin = null)
        {
            if (owner == null)
            {
                return null;
            }

            Vector2 origin = overrideOrigin ?? owner.LaunchOrigin;
            Vector2 targetPoint;
            if (overrideTargetPoint.HasValue)
            {
                targetPoint = overrideTargetPoint.Value;
            }
            else if (target != null)
            {
                targetPoint = target.Position;
            }
            else if (overrideDirection.HasValue && overrideDirection.Value.sqrMagnitude > 0.0001f)
            {
                targetPoint = origin + overrideDirection.Value.normalized * 8f;
            }
            else
            {
                targetPoint = origin + owner.ForwardDirection * 8f;
            }

            Vector2 direction;
            if (overrideDirection.HasValue && overrideDirection.Value.sqrMagnitude > 0.0001f)
            {
                direction = overrideDirection.Value.normalized;
            }
            else if ((targetPoint - origin).sqrMagnitude > 0.0001f)
            {
                direction = (targetPoint - origin).normalized;
            }
            else
            {
                direction = owner.ForwardDirection.sqrMagnitude > 0.0001f
                    ? owner.ForwardDirection.normalized
                    : Vector2.up;
            }

            Bullet bullet = AcquireBullet(bulletID);
            bullet.RuntimeInstanceID = m_nextInstanceID++;
            bullet.PrepareLaunch(
                m_simulation,
                this,
                owner,
                target,
                origin,
                direction,
                targetPoint,
                requiredTags,
                excludedTags,
                procRate,
                damageScale,
                extraPierceCount,
                allowPlayerAugments);
            bullet.OnEnable();

            if (m_isUpdating)
            {
                m_pendingAdds.Add(bullet);
            }
            else
            {
                m_activeBullets.Add(bullet);
            }

            BulletSpawned?.Invoke(bullet);
            return bullet;
        }

        /// <summary>
        /// 按武器配置表参数发射一轮子弹（支持 targeting、tagFilter、bulletCount 扇形 spread 多发）。
        /// </summary>
        /// <param name="weapon">武器配置记录。</param>
        /// <param name="owner">发射者单位。</param>
        /// <param name="maxRange">可选最大射程限制（0 表示不限距离）。</param>
        /// <returns>本次实际发射的子弹数量（无合法目标时返回 0）。</returns>
        public int FireWeapon(WeaponConfig weapon, CombatUnitBase owner, float maxRange = 0f)
        {
            if (weapon == null || owner == null)
            {
                return 0;
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                weapon.TagFilter,
                $"weapons#{weapon.Id}.tag_filter",
                out requiredTags,
                out excludedTags);

            CombatUnitBase target;
            Vector2 aimPoint;
            EUnitTag bulletRequiredTags = requiredTags;
            if (!TryResolveTargetAndAimPoint(
                owner,
                weapon.Targeting,
                maxRange,
                requiredTags,
                excludedTags,
                out target,
                out aimPoint))
            {
                // 玩家武器配置了优先标签过滤（如狙击步枪优先 elite）但场上暂无匹配目标时，
                // 自动回退到常规敌方索敌并放宽子弹命中标签，避免无精英怪波次完全停火。
                if (owner.Faction != EBattleFaction.Player ||
                    requiredTags == EUnitTag.None ||
                    !TryResolveTargetAndAimPoint(
                        owner,
                        weapon.Targeting,
                        maxRange,
                        EUnitTag.None,
                        excludedTags,
                        out target,
                        out aimPoint))
                {
                    return 0;
                }

                bulletRequiredTags = EUnitTag.None;
            }
            else if (owner.Faction == EBattleFaction.Player && requiredTags != EUnitTag.None)
            {
                // 锁定优先目标发射的穿透弹同样允许击中路径上的普通敌怪。
                bulletRequiredTags = EUnitTag.None;
            }

            Vector2 launchOrigin = owner.LaunchOrigin;
            Vector2 baseDirection = (aimPoint - launchOrigin).sqrMagnitude > 0.0001f
                ? (aimPoint - launchOrigin).normalized
                : owner.ForwardDirection;

            int extraBullets = Mathf.Max(0, Mathf.RoundToInt(owner.Buffs.GetAdditiveBonus(EBuffAttr.ExtraBulletCount)));
            int extraPierce = Mathf.Max(0, Mathf.RoundToInt(owner.Buffs.GetAdditiveBonus(EBuffAttr.ExtraPierceCount)));
            int weaponAscendExtraBullets = 0;

            // 紫武 1/2 阶专属武器机制强化（不触发三选一多发惩罚）：
            // - 电磁脉冲炮(5) 2阶+：穿透 +1；
            // - 寒霜水晶炮(7) 1阶+：弹数 +1；2阶+：穿透 +1。
            PlayerUnit playerOwner = owner as PlayerUnit;
            if (playerOwner != null)
            {
                if (weapon.Id == 5 && playerOwner.GetActiveWeaponAscendTier(5) >= 2)
                {
                    extraPierce += 1;
                }
                else if (weapon.Id == 7)
                {
                    int frostTier = playerOwner.GetActiveWeaponAscendTier(7);
                    if (frostTier >= 1)
                    {
                        weaponAscendExtraBullets += 1;
                    }

                    if (frostTier >= 2)
                    {
                        extraPierce += 1;
                    }
                }
            }

            float multiPenalty = m_simulation.DamageCalculator.Caps.MultiShotDamagePenalty;
            float damageScale = extraBullets > 0
                ? Mathf.Max(0.55f, 1f - extraBullets * multiPenalty)
                : 1f;
            float procRate = weapon.ProcRate > 0f ? weapon.ProcRate : 1f;
            int count = Mathf.Max(1, weapon.BulletCount + extraBullets + weaponAscendExtraBullets);
            float spread = Mathf.Max(0f, weapon.Spread);

            bool allowAugments = owner.Faction == EBattleFaction.Player;
            if (count == 1)
            {
                Fire(
                    weapon.BulletId,
                    owner,
                    target,
                    baseDirection,
                    aimPoint,
                    bulletRequiredTags,
                    excludedTags,
                    procRate,
                    damageScale,
                    extraPierce,
                    allowAugments);
                if (playerOwner != null)
                {
                    m_simulation.AwakeningSystem.NotifyWeaponFired(playerOwner, weapon, launchOrigin, baseDirection);
                }

                return 1;
            }

            float aimDistance = Mathf.Max(1f, Vector2.Distance(launchOrigin, aimPoint));

            // 直线武器获得多重连射，或任意双发齐射（count == 2）：采用紧凑平行弹道沿主瞄准线齐发，
            // 彻底避免偶数扇形在正前方出现 V 字空隙导致怪物从两颗子弹中间穿过。
            if (spread <= 0.01f || count == 2)
            {
                Vector2 lateralAxis = new Vector2(-baseDirection.y, baseDirection.x);
                float totalWidth = Mathf.Min(1.05f, (count - 1) * 0.34f);
                float startOffset = -totalWidth * 0.5f;
                float offsetStep = totalWidth / (count - 1);
                for (int index = 0; index < count; index++)
                {
                    float offset = startOffset + offsetStep * index;
                    Vector2 shotOrigin = launchOrigin + lateralAxis * offset;
                    Vector2 targetPoint = shotOrigin + baseDirection * aimDistance;
                    Fire(
                        weapon.BulletId,
                        owner,
                        target,
                        baseDirection,
                        targetPoint,
                        bulletRequiredTags,
                        excludedTags,
                        procRate,
                        damageScale,
                        extraPierce,
                        allowAugments,
                        shotOrigin);
                }

                if (playerOwner != null)
                {
                    m_simulation.AwakeningSystem.NotifyWeaponFired(playerOwner, weapon, launchOrigin, baseDirection);
                }

                return count;
            }

            // 扇形多发武器（count >= 3 且 weapon.Spread > 0）：奇数保持均匀扇形，偶数收紧内侧双发夹角防中路漏怪。
            float startAngle = -spread * 0.5f;
            float angleStep = spread / (count - 1);
            int midLeft = (count / 2) - 1;
            int midRight = count / 2;
            for (int index = 0; index < count; index++)
            {
                float angleDeg = startAngle + angleStep * index;
                if (count % 2 == 0)
                {
                    if (index == midLeft)
                    {
                        angleDeg = Mathf.Max(angleDeg, -1.8f);
                    }
                    else if (index == midRight)
                    {
                        angleDeg = Mathf.Min(angleDeg, 1.8f);
                    }
                }

                Vector2 dir = RotateVector(baseDirection, angleDeg);
                Vector2 targetPoint = launchOrigin + dir * aimDistance;
                Fire(
                    weapon.BulletId,
                    owner,
                    target,
                    dir,
                    targetPoint,
                    bulletRequiredTags,
                    excludedTags,
                    procRate,
                    damageScale,
                    extraPierce,
                    allowAugments);
            }

            if (playerOwner != null)
            {
                m_simulation.AwakeningSystem.NotifyWeaponFired(playerOwner, weapon, launchOrigin, baseDirection);
            }

            return count;
        }

        /// <summary>
        /// 按给定策略与标签过滤解析目标单位与瞄准坐标（含 Densest 怪堆加权中心策略）。
        /// </summary>
        /// <param name="owner">发射者单位。</param>
        /// <param name="strategy">索敌策略。</param>
        /// <param name="maxRange">最大射程（0 不限）。</param>
        /// <param name="requiredTags">要求包含标签。</param>
        /// <param name="excludedTags">要求排除标签。</param>
        /// <param name="target">输出锚点目标单位。</param>
        /// <param name="aimPoint">输出瞄准逻辑坐标。</param>
        /// <returns>找到合法目标返回 true。</returns>
        public bool TryResolveTargetAndAimPoint(
            CombatUnitBase owner,
            ETargetStrategy strategy,
            float maxRange,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            out CombatUnitBase target,
            out Vector2 aimPoint)
        {
            if (strategy == ETargetStrategy.Densest)
            {
                return m_simulation.UnitManager.FindDensestEnemyPoint(
                    owner,
                    DENSESTCLUSTERRADIUS,
                    maxRange,
                    requiredTags,
                    excludedTags,
                    out target,
                    out aimPoint);
            }

            target = m_simulation.UnitManager.FindEnemyTarget(
                owner,
                strategy,
                maxRange,
                requiredTags,
                excludedTags);
            if (target == null)
            {
                aimPoint = Vector2.zero;
                return false;
            }

            aimPoint = target.Position;
            return true;
        }

        /// <summary>
        /// 推进全部活跃子弹一帧，并在帧末统一执行延迟入列与 mark &amp; sweep 归还对象池。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            // 1. Mark 阶段：只打回收标记，绝不在遍历中直接删列表。
            m_isUpdating = true;
            try
            {
                int count = m_activeBullets.Count;
                for (int index = 0; index < count; index++)
                {
                    Bullet bullet = m_activeBullets[index];
                    if (bullet.IsMarkedForRemoval || !bullet.IsEnabled)
                    {
                        continue;
                    }

                    bullet.OnUpdate(deltaTime);
                }
            }
            finally
            {
                m_isUpdating = false;
            }

            // 2. 并入本帧更新期间派生的新子弹。
            if (m_pendingAdds.Count > 0)
            {
                for (int index = 0; index < m_pendingAdds.Count; index++)
                {
                    m_activeBullets.Add(m_pendingAdds[index]);
                }

                m_pendingAdds.Clear();
            }

            // 3. Sweep 阶段：帧末统一清扫标记回收的子弹，调 OnDisable 并归还对应 bulletId 池。
            for (int index = m_activeBullets.Count - 1; index >= 0; index--)
            {
                Bullet bullet = m_activeBullets[index];
                if (!bullet.IsMarkedForRemoval)
                {
                    continue;
                }

                m_activeBullets.RemoveAt(index);
                RecycleBulletToPool(bullet);
            }
        }

        /// <summary>
        /// 扫掠线段防隧穿碰撞检测：先用 |dx|/|dy| 包围盒零开方粗筛，再计算点到移动线段平方距离，返回沿轨迹最早命中的敌方单位。
        /// </summary>
        /// <param name="bullet">待检测子弹。</param>
        /// <param name="hitPoint">输出命中点坐标。</param>
        /// <returns>最早命中的敌方单位；未命中返回 null。</returns>
        public CombatUnitBase FindFirstSweptHit(Bullet bullet, out Vector2 hitPoint)
        {
            hitPoint = bullet.Position;
            CombatUnitBase owner = bullet.Owner;
            if (owner == null)
            {
                return null;
            }

            EBattleFaction enemyFaction = owner.Faction == EBattleFaction.Player
                ? EBattleFaction.Enemy
                : EBattleFaction.Player;
            IReadOnlyList<CombatUnitBase> bucket = m_simulation.UnitManager.GetFactionBucket(enemyFaction);
            if (bucket == null || bucket.Count == 0)
            {
                return null;
            }

            Vector2 segStart = bullet.PrevPosition;
            Vector2 segEnd = bullet.Position;
            float bulletRadius = bullet.Radius;

            // 线段包围盒（|dx| / |dy| 粗筛，全程零开方）。
            float midX = (segStart.x + segEnd.x) * 0.5f;
            float midY = (segStart.y + segEnd.y) * 0.5f;
            float halfSpanX = Mathf.Abs(segEnd.x - segStart.x) * 0.5f + bulletRadius;
            float halfSpanY = Mathf.Abs(segEnd.y - segStart.y) * 0.5f + bulletRadius;

            EUnitTag requiredTags = bullet.RequiredTags;
            EUnitTag excludedTags = bullet.ExcludedTags;

            CombatUnitBase bestTarget = null;
            float bestT = float.MaxValue;
            Vector2 bestPoint = segEnd;

            for (int index = 0; index < bucket.Count; index++)
            {
                CombatUnitBase candidate = bucket[index];
                if (!candidate.IsAlive || candidate.IsUntargetable)
                {
                    continue;
                }

                if (!bullet.CanHitTarget(candidate))
                {
                    continue;
                }

                if (!UnitTagRegistry.Matches(candidate.Tags, requiredTags, excludedTags))
                {
                    continue;
                }

                // 粗筛：用 |dx| 与 |dy| 对比半宽 + 目标半径，快速剔除绝大部分无关怪物。
                float targetRadius = candidate.Radius;
                Vector2 targetPos = candidate.Position;
                if (Mathf.Abs(targetPos.x - midX) > halfSpanX + targetRadius ||
                    Mathf.Abs(targetPos.y - midY) > halfSpanY + targetRadius)
                {
                    continue;
                }

                // 精筛：点到移动线段的最短平方距离 <= (弹半径 + 目标半径)^2。
                float t;
                Vector2 closestPoint;
                float distSq = ComputePointToSegmentDistanceSq(targetPos, segStart, segEnd, out t, out closestPoint);
                float combinedRadius = bulletRadius + targetRadius;
                if (distSq <= combinedRadius * combinedRadius && t < bestT)
                {
                    bestT = t;
                    bestTarget = candidate;
                    bestPoint = closestPoint;
                }
            }

            if (bestTarget != null)
            {
                hitPoint = bestPoint;
            }

            return bestTarget;
        }

        /// <summary>
        /// 内部转发效果视觉事件给订阅表现层。
        /// </summary>
        /// <param name="bullet">触发效果的子弹。</param>
        /// <param name="effectArtID">效果美术 ID。</param>
        /// <param name="impactPoint">触发点逻辑坐标。</param>
        internal void RaiseEffectTriggered(Bullet bullet, int effectArtID, Vector2 impactPoint)
        {
            EffectTriggered?.Invoke(bullet, effectArtID, impactPoint);
        }

        internal void RaiseChainLightningArc(Vector2 fromPoint, Vector2 toPoint)
        {
            ChainLightningArcTriggered?.Invoke(fromPoint, toPoint);
        }

        /// <summary>
        /// 立即回收全部在途活跃子弹归还对象池并通知表现层隐藏视图（保留对象池与事件订阅，供波次清空使用）。
        /// </summary>
        public void RecycleAllActiveBullets()
        {
            // 先回收遍历期间延迟入列的子弹，确保没有任何漏网在途弹体。
            for (int index = 0; index < m_pendingAdds.Count; index++)
            {
                RecycleBulletToPool(m_pendingAdds[index]);
            }

            m_pendingAdds.Clear();

            for (int index = m_activeBullets.Count - 1; index >= 0; index--)
            {
                Bullet bullet = m_activeBullets[index];
                m_activeBullets.RemoveAt(index);
                RecycleBulletToPool(bullet);
            }
        }

        /// <summary>
        /// 彻底清空全部活跃子弹、闲置对象池与事件订阅。
        /// </summary>
        public void ClearAll()
        {
            for (int index = 0; index < m_pendingAdds.Count; index++)
            {
                m_pendingAdds[index].OnDestroy();
            }

            m_pendingAdds.Clear();

            for (int index = 0; index < m_activeBullets.Count; index++)
            {
                Bullet bullet = m_activeBullets[index];
                bullet.OnDestroy();
                BulletRecycled?.Invoke(bullet);
            }

            m_activeBullets.Clear();

            foreach (KeyValuePair<int, Stack<Bullet>> pair in m_idlePools)
            {
                Stack<Bullet> pool = pair.Value;
                while (pool.Count > 0)
                {
                    pool.Pop().OnDestroy();
                }
            }

            m_idlePools.Clear();
            m_customBlueprints.Clear();
            m_createdCounts.Clear();
            m_totalCreatedCount = 0;
            m_factory = null;
            BulletSpawned = null;
            BulletRecycled = null;
            EffectTriggered = null;
            ChainLightningArcTriggered = null;
        }

        private Bullet AcquireBullet(int bulletID)
        {
            Stack<Bullet> pool;
            if (m_idlePools.TryGetValue(bulletID, out pool) && pool.Count > 0)
            {
                return pool.Pop();
            }

            Bullet bullet;
            IBulletBlueprint customBlueprint;
            if (m_customBlueprints.TryGetValue(bulletID, out customBlueprint))
            {
                bullet = customBlueprint.CreateBullet(bulletID);
            }
            else if (m_factory != null && m_factory.CanCreate(bulletID))
            {
                bullet = m_factory.CreateBullet(bulletID);
            }
            else
            {
                // 无配置表纯代码测试时的兜底直线单体伤害子弹。
                bullet = CreateFallbackLineBullet(bulletID);
            }

            m_totalCreatedCount++;
            int createdForID;
            m_createdCounts.TryGetValue(bulletID, out createdForID);
            m_createdCounts[bulletID] = createdForID + 1;
            return bullet;
        }

        private void RecycleBulletToPool(Bullet bullet)
        {
            int bulletID = bullet.BulletConfigID;
            bullet.OnDisable();
            BulletRecycled?.Invoke(bullet);

            Stack<Bullet> pool;
            if (!m_idlePools.TryGetValue(bulletID, out pool))
            {
                pool = new Stack<Bullet>();
                m_idlePools.Add(bulletID, pool);
            }

            pool.Push(bullet);
        }

        private static Bullet CreateFallbackLineBullet(int bulletID)
        {
            Bullet bullet = new Bullet();
            bullet.InitBlueprint(
                bulletID,
                artID: 0,
                radius: 0.25f,
                mover: new LineBulletMover(speed: 18f, maxRange: 24f),
                hitType: new SingleBulletHitType(),
                effects: new IBulletEffect[] { new DamageBulletEffect(atkRatio: 1f, artID: 0) });
            return bullet;
        }

        private static Vector2 RotateVector(Vector2 vector, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
        }

        private static float ComputePointToSegmentDistanceSq(
            Vector2 point,
            Vector2 segStart,
            Vector2 segEnd,
            out float t,
            out Vector2 closestPoint)
        {
            Vector2 segment = segEnd - segStart;
            float segLenSq = segment.sqrMagnitude;
            if (segLenSq <= 0.000001f)
            {
                t = 0f;
                closestPoint = segStart;
                return (point - segStart).sqrMagnitude;
            }

            t = Mathf.Clamp01(Vector2.Dot(point - segStart, segment) / segLenSq);
            closestPoint = segStart + segment * t;
            return (point - closestPoint).sqrMagnitude;
        }
    }
}
