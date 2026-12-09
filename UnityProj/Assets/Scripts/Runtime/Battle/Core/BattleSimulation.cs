using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 运行时单位召唤入口接口（解耦 SpawnAction 与具体 UnitFactory）。
    /// </summary>
    public interface IUnitSpawner
    {
        /// <summary>
        /// 按单位配置 ID 在指定坐标生成并注册新单位。
        /// </summary>
        /// <param name="unitConfigID">单位配置 ID。</param>
        /// <param name="position">生成逻辑坐标。</param>
        /// <returns>成功生成的战斗单位。</returns>
        CombatUnitBase SpawnUnit(int unitConfigID, Vector2 position);
    }

    /// <summary>
    /// 单局纯 C# 战斗逻辑世界：聚合 CombatUnitManager、临时直线弹列表、表现总线与随机数源，可无渲染独立运行。
    /// </summary>
    public sealed class BattleSimulation
    {
        private readonly CombatUnitManager m_unitManager; // 战斗单位调度与索敌管理器。
        private readonly BattleDisplayBus m_displayBus = new BattleDisplayBus(); // 全局表现语义事件总线。
        private readonly List<SimpleProjectile> m_projectiles = new List<SimpleProjectile>(); // 活跃临时弹丸列表。
        private readonly List<SimpleProjectile> m_pendingProjectiles = new List<SimpleProjectile>(); // 延迟入列弹丸。
        private readonly List<CombatUnitBase> m_sharedQueryBuffer = new List<CombatUnitBase>(); // AOE/碰撞复用缓冲。
        private readonly System.Random m_random; // 确定性随机数源（便于无渲染测试复现）。

        private IUnitSpawner m_unitSpawner; // 单位工厂召唤接口。
        private BattleConfigRepository m_configRepository; // 战斗配置仓库（供 BuffContainer 查 BuffDefinition）。
        private bool m_isSteppingProjectiles; // 是否正处于弹丸更新遍历期间。
        private int m_lastAliveEnemyCount; // 上一帧存活敌方数量，用于检测全怪清空钩子。

        /// <summary>
        /// 构造纯 C# 战斗逻辑世界。
        /// </summary>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        /// <param name="randomSeed">可选随机种子（用于确定性测试）。</param>
        public BattleSimulation(IBattleTimeSource timeSource = null, int randomSeed = 12345)
        {
            m_unitManager = new CombatUnitManager(timeSource);
            m_random = new System.Random(randomSeed);
        }

        /// <summary>当临时直线弹发射时发出（可供表现层绘制子弹视觉占位）。</summary>
        public event Action<CombatUnitBase, SimpleProjectile> ProjectileSpawned;

        /// <summary>当场上存活敌方单位从有变为全清空时触发（阶段 10.1 波次结束钩子）。</summary>
        public event Action AllEnemiesCleared;

        /// <summary>获取战斗单位调度与索敌管理器。</summary>
        public CombatUnitManager UnitManager => m_unitManager;

        /// <summary>获取全局表现语义事件总线。</summary>
        public BattleDisplayBus DisplayBus => m_displayBus;

        /// <summary>获取绑定的战斗配置仓库。</summary>
        public BattleConfigRepository ConfigRepository => m_configRepository;

        /// <summary>获取当前活跃临时直线弹数量。</summary>
        public int ActiveProjectileCount => m_projectiles.Count + m_pendingProjectiles.Count;

        /// <summary>获取当前累计战斗逻辑时长（若已绑定时间源）。</summary>
        public float ElapsedBattleTime =>
            m_unitManager.TimeSource != null ? m_unitManager.TimeSource.TotalBattleTime : 0f;

        /// <summary>
        /// 绑定单位召唤工厂（供 spawn 动作使用）。
        /// </summary>
        /// <param name="spawner">单位召唤实现。</param>
        public void SetUnitSpawner(IUnitSpawner spawner)
        {
            m_unitSpawner = spawner;
        }

        /// <summary>
        /// 绑定战斗配置仓库（供单位 BuffContainer 查表挂载 Buff）。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        public void SetConfigRepository(BattleConfigRepository repository)
        {
            m_configRepository = repository;
        }

        /// <summary>
        /// 注册并启用一个战斗单位到当前逻辑世界。
        /// </summary>
        /// <param name="unit">战斗单位实例。</param>
        /// <returns>首次注册成功返回 true。</returns>
        public bool RegisterUnit(CombatUnitBase unit)
        {
            if (unit == null)
            {
                return false;
            }

            unit.Simulation = this;
            if (m_configRepository != null)
            {
                unit.Buffs.SetConfigRepository(m_configRepository);
            }

            bool registered = m_unitManager.Register(unit);
            if (registered && unit.Faction == Game.Config.EBattleFaction.Enemy)
            {
                m_lastAliveEnemyCount = m_unitManager.CountAlive(Game.Config.EBattleFaction.Enemy);
            }

            return registered;
        }

        /// <summary>
        /// 通过已绑定的 UnitFactory 按配置 ID 生成并注册新单位。
        /// </summary>
        /// <param name="unitConfigID">单位配置 ID。</param>
        /// <param name="position">生成逻辑坐标。</param>
        /// <returns>生成的战斗单位；未绑定工厂时返回 null。</returns>
        public CombatUnitBase SpawnConfiguredUnit(int unitConfigID, Vector2 position)
        {
            if (m_unitSpawner == null)
            {
                return null;
            }

            return m_unitSpawner.SpawnUnit(unitConfigID, position);
        }

        /// <summary>
        /// 发射一枚临时直线弹（弹丸系统接入前的占位实现）。
        /// </summary>
        /// <param name="owner">发射者单位。</param>
        /// <param name="bulletID">弹丸配置 ID。</param>
        /// <param name="direction">飞行方向。</param>
        /// <param name="damage">命中伤害值。</param>
        /// <param name="requiredTags">要求命中的标签掩码。</param>
        /// <param name="excludedTags">排除命中的标签掩码。</param>
        /// <param name="onHitBuffID">命中附加 Buff ID（0 表示无）。</param>
        /// <param name="onHitBuffStacks">命中附加 Buff 层数。</param>
        /// <param name="aoeRadius">命中爆炸半径（0 表示单体）。</param>
        /// <returns>创建并入列的临时弹丸对象。</returns>
        public SimpleProjectile SpawnSimpleProjectile(
            CombatUnitBase owner,
            int bulletID,
            Vector2 direction,
            float damage,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None,
            int onHitBuffID = 0,
            int onHitBuffStacks = 1,
            float aoeRadius = 0f)
        {
            SimpleProjectile projectile = new SimpleProjectile();
            projectile.Setup(
                owner,
                bulletID,
                owner.Position,
                direction,
                damage,
                requiredTags,
                excludedTags,
                onHitBuffID: onHitBuffID,
                onHitBuffStacks: onHitBuffStacks,
                aoeRadius: aoeRadius);
            projectile.OnEnable();

            if (m_isSteppingProjectiles)
            {
                m_pendingProjectiles.Add(projectile);
            }
            else
            {
                m_projectiles.Add(projectile);
            }

            ProjectileSpawned?.Invoke(owner, projectile);
            return projectile;
        }

        /// <summary>
        /// 查找以指定坐标为中心与弹丸圆碰撞的首个敌方存活单位（零分配）。
        /// </summary>
        /// <param name="attacker">攻击者单位。</param>
        /// <param name="center">检测圆心。</param>
        /// <param name="radius">检测半径。</param>
        /// <param name="requiredTags">要求包含的标签。</param>
        /// <param name="excludedTags">要求排除的标签。</param>
        /// <returns>首个命中的敌方单位；无命中返回 null。</returns>
        public CombatUnitBase FindFirstHitEnemy(
            CombatUnitBase attacker,
            Vector2 center,
            float radius,
            EUnitTag requiredTags,
            EUnitTag excludedTags)
        {
            m_unitManager.QueryEnemiesInRadius(
                attacker,
                center,
                radius,
                requiredTags,
                excludedTags,
                m_sharedQueryBuffer);

            return m_sharedQueryBuffer.Count > 0 ? m_sharedQueryBuffer[0] : null;
        }

        /// <summary>
        /// 对指定圆心和半径内的全部符合条件敌方存活单位造成一次范围伤害。
        /// </summary>
        /// <param name="attacker">施放 AOE 的单位。</param>
        /// <param name="center">AOE 圆心坐标。</param>
        /// <param name="radius">AOE 半径。</param>
        /// <param name="damage">单目标原始伤害值。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <returns>实际命中的目标数量。</returns>
        public int DealAreaDamage(
            CombatUnitBase attacker,
            Vector2 center,
            float radius,
            float damage,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None)
        {
            m_unitManager.QueryEnemiesInRadius(
                attacker,
                center,
                radius,
                requiredTags,
                excludedTags,
                m_sharedQueryBuffer);

            int hitCount = m_sharedQueryBuffer.Count;
            for (int index = 0; index < hitCount; index++)
            {
                m_sharedQueryBuffer[index].TakeDamage(attacker, damage);
            }

            m_sharedQueryBuffer.Clear();
            return hitCount;
        }

        /// <summary>
        /// 对指定圆心和半径内的全部符合条件敌方存活单位造成一次范围伤害，并可选附加 Buff。
        /// </summary>
        /// <param name="attacker">施放 AOE 的单位。</param>
        /// <param name="center">AOE 圆心坐标。</param>
        /// <param name="radius">AOE 半径。</param>
        /// <param name="damage">单目标原始伤害值。</param>
        /// <param name="buffID">可选附加 Buff ID（0 表示不附加）。</param>
        /// <param name="buffStacks">附加 Buff 层数。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <returns>实际命中的目标数量。</returns>
        public int DealAreaDamageAndBuff(
            CombatUnitBase attacker,
            Vector2 center,
            float radius,
            float damage,
            int buffID,
            int buffStacks = 1,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None)
        {
            m_unitManager.QueryEnemiesInRadius(
                attacker,
                center,
                radius,
                requiredTags,
                excludedTags,
                m_sharedQueryBuffer);

            int hitCount = m_sharedQueryBuffer.Count;
            for (int index = 0; index < hitCount; index++)
            {
                CombatUnitBase target = m_sharedQueryBuffer[index];
                if (damage > 0f)
                {
                    target.TakeDamage(attacker, damage);
                }

                if (buffID > 0 && target.IsAlive)
                {
                    target.Buffs.AddBuff(buffID, attacker, buffStacks);
                }
            }

            m_sharedQueryBuffer.Clear();
            return hitCount;
        }

        /// <summary>
        /// 生成 [0, 1) 区间内的随机浮点数（用于行为概率与 random_one 权重抽签）。
        /// </summary>
        /// <returns>0 到 1 之间的随机值。</returns>
        public float NextRandomFloat()
        {
            return (float)m_random.NextDouble();
        }

        /// <summary>
        /// 推进一帧纯逻辑战斗模拟（先驱动全部战斗单位，再驱动临时弹丸，均走 mark &amp; sweep）。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            // 1. 驱动全部活跃单位及帧末清扫。
            m_unitManager.Step(deltaTime);

            // 2. 驱动临时直线弹及帧末清扫（命中可能造成单位死亡，清扫后再补一次单位清扫）。
            StepProjectiles(deltaTime);
            m_unitManager.SweepMarkedUnits();

            // 3. 阶段 10.1 波次结束钩子：检测敌方存活数由正数清零时广播 AllEnemiesCleared。
            int aliveEnemies = m_unitManager.CountAlive(Game.Config.EBattleFaction.Enemy);
            if (m_lastAliveEnemyCount > 0 && aliveEnemies == 0)
            {
                m_lastAliveEnemyCount = 0;
                AllEnemiesCleared?.Invoke();
            }
            else
            {
                m_lastAliveEnemyCount = aliveEnemies;
            }
        }

        /// <summary>
        /// 清理本局全部单位、弹丸与事件订阅。
        /// </summary>
        public void Clear()
        {
            m_unitManager.ClearAll(destroyUnits: true);
            ClearProjectiles();
            m_sharedQueryBuffer.Clear();
            m_displayBus.Clear();
            ProjectileSpawned = null;
            AllEnemiesCleared = null;
            m_unitSpawner = null;
            m_configRepository = null;
            m_lastAliveEnemyCount = 0;
        }

        private void StepProjectiles(float deltaTime)
        {
            m_isSteppingProjectiles = true;
            try
            {
                int count = m_projectiles.Count;
                for (int index = 0; index < count; index++)
                {
                    SimpleProjectile projectile = m_projectiles[index];
                    if (projectile.IsMarkedForRemoval || !projectile.IsEnabled)
                    {
                        continue;
                    }

                    projectile.OnUpdate(deltaTime);
                }
            }
            finally
            {
                m_isSteppingProjectiles = false;
            }

            // 并入本帧新发射的弹丸。
            if (m_pendingProjectiles.Count > 0)
            {
                for (int index = 0; index < m_pendingProjectiles.Count; index++)
                {
                    m_projectiles.Add(m_pendingProjectiles[index]);
                }

                m_pendingProjectiles.Clear();
            }

            // 清扫已命中或超时的弹丸。
            for (int index = m_projectiles.Count - 1; index >= 0; index--)
            {
                SimpleProjectile projectile = m_projectiles[index];
                if (!projectile.IsMarkedForRemoval)
                {
                    continue;
                }

                m_projectiles.RemoveAt(index);
                projectile.OnDisable();
            }
        }

        private void ClearProjectiles()
        {
            for (int index = 0; index < m_pendingProjectiles.Count; index++)
            {
                m_pendingProjectiles[index].OnDestroy();
            }

            m_pendingProjectiles.Clear();

            for (int index = 0; index < m_projectiles.Count; index++)
            {
                m_projectiles[index].OnDestroy();
            }

            m_projectiles.Clear();
        }
    }
}
