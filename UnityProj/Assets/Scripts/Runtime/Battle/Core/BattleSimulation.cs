using System;
using System.Collections.Generic;
using Game.Config;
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
    /// 单局纯 C# 战斗逻辑世界：聚合 CombatUnitManager、BulletManager、表现总线与随机数源，可无渲染独立运行。
    /// </summary>
    public sealed class BattleSimulation
    {
        private const int WEAKENLV1BUFFID = 308; // 瘟疫弱化 1 级敌方降攻 Buff ID（-15%）。
        private const int WEAKENLV2BUFFID = 338; // 瘟疫弱化 2 级敌方降攻 Buff ID（-25%）。
        private const int WEAKENLV3BUFFID = 339; // 瘟疫弱化 3 级敌方降攻 Buff ID（-35%）。
        private const int EXPLOSIONFXARTID = 3002; // 范围爆炸特效美术 ID（供连环殉爆复用）。
        private const string BURNSTATUSTAG = "burn"; // 灼烧语义状态标签。
        private const float BURNDETONATERADIUS = 2.2f; // 连环殉爆基础爆炸半径。

        private readonly CombatUnitManager m_unitManager; // 战斗单位调度与索敌管理器。
        private readonly BulletManager m_bulletManager; // 子弹对象池与碰撞调度管理器。
        private readonly BattleAwakeningSystem m_awakeningSystem; // 紫装 3 阶觉醒与焦土区域调度系统。
        private readonly BattleDisplayBus m_displayBus = new BattleDisplayBus(); // 全局表现语义事件总线。
        private readonly List<CombatUnitBase> m_sharedQueryBuffer = new List<CombatUnitBase>(); // AOE 查询复用缓冲。
        private readonly List<CombatUnitBase> m_detonateQueryBuffer = new List<CombatUnitBase>(); // 连环殉爆查询复用缓冲。
        private readonly System.Random m_random; // 确定性随机数源（便于无渲染测试复现）。

        private IUnitSpawner m_unitSpawner; // 单位工厂召唤接口。
        private BattleConfigRepository m_configRepository; // 战斗配置仓库（供 BuffContainer 与 BulletFactory 查表）。
        private IDamageCalculator m_damageCalculator = DamageFormulaPipeline.Default; // 可插拔的统一伤害计算管线。
        private int m_lastAliveEnemyCount; // 上一帧存活敌方数量，用于检测全怪清空钩子。
        private int m_burnDetonateDepth; // 连环殉爆当前递归深度保护，避免同帧无限嵌套。

        /// <summary>
        /// 构造纯 C# 战斗逻辑世界。
        /// </summary>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        /// <param name="randomSeed">可选随机种子（用于确定性测试）。</param>
        public BattleSimulation(IBattleTimeSource timeSource = null, int randomSeed = 12345)
        {
            m_unitManager = new CombatUnitManager(timeSource);
            m_bulletManager = new BulletManager(this);
            m_awakeningSystem = new BattleAwakeningSystem(this);
            m_random = new System.Random(randomSeed);
        }

        /// <summary>当场上存活敌方单位从有变为全清空时触发（波次结束钩子）。</summary>
        public event Action AllEnemiesCleared;

        /// <summary>当任意敌方单位阵亡时触发（参数：阵亡敌人、击杀来源单位）。</summary>
        public event Action<CombatUnitBase, CombatUnitBase> EnemyDied;

        /// <summary>获取战斗单位调度与索敌管理器。</summary>
        public CombatUnitManager UnitManager => m_unitManager;

        /// <summary>获取子弹对象池与碰撞调度管理器。</summary>
        public BulletManager BulletManager => m_bulletManager;

        /// <summary>获取紫装 3 阶觉醒与焦土区域调度系统。</summary>
        public BattleAwakeningSystem AwakeningSystem => m_awakeningSystem;

        /// <summary>获取全局表现语义事件总线。</summary>
        public BattleDisplayBus DisplayBus => m_displayBus;

        /// <summary>获取绑定的战斗配置仓库。</summary>
        public BattleConfigRepository ConfigRepository => m_configRepository;

        /// <summary>获取当前活跃子弹总数。</summary>
        public int ActiveBulletCount => m_bulletManager.ActiveCount;

        /// <summary>获取当前累计战斗逻辑时长（若已绑定时间源）。</summary>
        public float ElapsedBattleTime =>
            m_unitManager.TimeSource != null ? m_unitManager.TimeSource.TotalBattleTime : 0f;

        /// <summary>获取当前生效的可插拔伤害计算管线。</summary>
        public IDamageCalculator DamageCalculator => m_damageCalculator;

        /// <summary>
        /// 替换本局战斗使用的伤害计算管线（便于切换特殊活动规则或单元测试自定义公式）。
        /// </summary>
        /// <param name="calculator">伤害计算管线实现；传 null 回退默认 5 乘区管线。</param>
        public void SetDamageCalculator(IDamageCalculator calculator)
        {
            m_damageCalculator = calculator ?? DamageFormulaPipeline.Default;
        }

        /// <summary>
        /// 绑定单位召唤工厂（供 spawn 动作使用）。
        /// </summary>
        /// <param name="spawner">单位召唤实现。</param>
        public void SetUnitSpawner(IUnitSpawner spawner)
        {
            m_unitSpawner = spawner;
        }

        /// <summary>
        /// 绑定战斗配置仓库（同时自动配置 BuffContainer 查表、BulletFactory 与全局平衡上限管线）。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        public void SetConfigRepository(BattleConfigRepository repository)
        {
            m_configRepository = repository;
            m_bulletManager.SetFactory(repository != null ? new BulletFactory(repository) : null);
            if (repository != null && repository.BalanceConfig != null)
            {
                m_damageCalculator = new DamageFormulaPipeline(
                    CombatBalanceCaps.FromConfig(repository.BalanceConfig));
            }
            else
            {
                m_damageCalculator = DamageFormulaPipeline.Default;
            }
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
            if (registered && unit.Faction == EBattleFaction.Enemy)
            {
                unit.OnDeath += HandleEnemyUnitDied;
                ApplyPlayerGlobalAurasToEnemy(unit);
                m_lastAliveEnemyCount = m_unitManager.CountAlive(EBattleFaction.Enemy);
            }

            return registered;
        }

        /// <summary>
        /// 将玩家已获得的全局敌方光环（如瘟疫弱化）同步施加到当前场上所有存活敌人。
        /// </summary>
        /// <param name="player">拥有全局光环的玩家单位。</param>
        public void SyncPlayerGlobalAurasToAllEnemies(PlayerUnit player)
        {
            if (player == null || !player.IsAlive)
            {
                return;
            }

            int weakenLevel = Mathf.RoundToInt(player.Buffs.GetAdditiveBonus(EBuffAttr.EnemyWeakenLevel));
            if (weakenLevel <= 0)
            {
                return;
            }

            IReadOnlyList<CombatUnitBase> enemies = m_unitManager.GetFactionBucket(EBattleFaction.Enemy);
            if (enemies == null || enemies.Count == 0)
            {
                return;
            }

            int targetBuffID = ResolveWeakenBuffID(weakenLevel);
            for (int index = 0; index < enemies.Count; index++)
            {
                CombatUnitBase enemy = enemies[index];
                if (enemy != null && enemy.IsAlive)
                {
                    ApplyWeakenBuffToEnemy(enemy, player, targetBuffID);
                }
            }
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
        /// 推进一帧纯逻辑战斗模拟：先推进已飞出的子弹再驱动单位开火与移动，确保新发射子弹首帧停留在枪口可见。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            // 1. 先推进已有活跃子弹、觉醒持续焦土区并清扫被击杀的单位，避免新发射的子弹在同帧立刻飞离枪口。
            m_bulletManager.Step(deltaTime);
            m_awakeningSystem.Step(deltaTime);
            m_unitManager.SweepMarkedUnits();

            // 2. 再驱动全部活跃单位行为（移动、开火）及帧末清扫，新发射的子弹首帧恰好位于枪口处。
            m_unitManager.Step(deltaTime);

            // 3. 波次结束钩子：检测敌方存活数由正数清零时广播 AllEnemiesCleared。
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
        /// 清理本局全部单位、子弹池与事件订阅。
        /// </summary>
        public void Clear()
        {
            m_unitManager.ClearAll(destroyUnits: true);
            m_bulletManager.ClearAll();
            m_awakeningSystem.Clear();
            m_sharedQueryBuffer.Clear();
            m_detonateQueryBuffer.Clear();
            m_displayBus.Clear();
            AllEnemiesCleared = null;
            EnemyDied = null;
            m_unitSpawner = null;
            m_configRepository = null;
            m_lastAliveEnemyCount = 0;
            m_burnDetonateDepth = 0;
        }

        private void HandleEnemyUnitDied(CombatUnitBase victim, CombatUnitBase killer)
        {
            if (victim == null)
            {
                return;
            }

            victim.OnDeath -= HandleEnemyUnitDied;
            TryTriggerBurnDeathExplosion(victim);
            EnemyDied?.Invoke(victim, killer);
        }

        private void TryTriggerBurnDeathExplosion(CombatUnitBase victim)
        {
            if (m_burnDetonateDepth >= 3 || !victim.Buffs.HasStatusTag(BURNSTATUSTAG))
            {
                return;
            }

            PlayerUnit player = FindAlivePlayerUnit();
            if (player == null)
            {
                return;
            }

            int detonateLevel = Mathf.RoundToInt(player.Buffs.GetAdditiveBonus(EBuffAttr.BurnDeathExplosionLevel));
            if (detonateLevel <= 0)
            {
                return;
            }

            // 连环殉爆：灼烧目标死亡时触发范围爆炸（60%/85%/110% 攻击伤害），与紫·烈焰榴弹炮焦土圈强联动。
            float ratio = 0.35f + Mathf.Min(detonateLevel, 3) * 0.25f;
            float explosionDamage = player.Attr.Get(EAttrType.Atk) * ratio;
            if (explosionDamage <= 0f)
            {
                return;
            }

            m_burnDetonateDepth++;
            try
            {
                m_bulletManager.RaiseEffectTriggered(null, EXPLOSIONFXARTID, victim.Position);
                m_detonateQueryBuffer.Clear();
                m_unitManager.QueryEnemiesInRadius(
                    player,
                    victim.Position,
                    BURNDETONATERADIUS,
                    EUnitTag.None,
                    EUnitTag.None,
                    m_detonateQueryBuffer);

                for (int index = 0; index < m_detonateQueryBuffer.Count; index++)
                {
                    CombatUnitBase nearby = m_detonateQueryBuffer[index];
                    if (nearby != null && nearby != victim && nearby.IsAlive)
                    {
                        nearby.TakeDamage(player, explosionDamage);
                    }
                }

                m_detonateQueryBuffer.Clear();
            }
            finally
            {
                m_burnDetonateDepth--;
            }
        }

        private PlayerUnit FindAlivePlayerUnit()
        {
            IReadOnlyList<CombatUnitBase> allies = m_unitManager.GetFactionBucket(EBattleFaction.Player);
            if (allies == null)
            {
                return null;
            }

            for (int index = 0; index < allies.Count; index++)
            {
                PlayerUnit player = allies[index] as PlayerUnit;
                if (player != null && player.IsAlive)
                {
                    return player;
                }
            }

            return null;
        }

        private void ApplyPlayerGlobalAurasToEnemy(CombatUnitBase enemy)
        {
            if (enemy == null || !enemy.IsAlive)
            {
                return;
            }

            IReadOnlyList<CombatUnitBase> allies = m_unitManager.GetFactionBucket(EBattleFaction.Player);
            if (allies == null || allies.Count == 0)
            {
                return;
            }

            for (int index = 0; index < allies.Count; index++)
            {
                PlayerUnit player = allies[index] as PlayerUnit;
                if (player == null || !player.IsAlive)
                {
                    continue;
                }

                int weakenLevel = Mathf.RoundToInt(player.Buffs.GetAdditiveBonus(EBuffAttr.EnemyWeakenLevel));
                if (weakenLevel > 0)
                {
                    int targetBuffID = ResolveWeakenBuffID(weakenLevel);
                    ApplyWeakenBuffToEnemy(enemy, player, targetBuffID);
                }

                break;
            }
        }

        private static int ResolveWeakenBuffID(int weakenLevel)
        {
            if (weakenLevel >= 3)
            {
                return WEAKENLV3BUFFID;
            }

            return weakenLevel == 2 ? WEAKENLV2BUFFID : WEAKENLV1BUFFID;
        }

        private static void ApplyWeakenBuffToEnemy(CombatUnitBase enemy, PlayerUnit source, int activeBuffID)
        {
            if (activeBuffID != WEAKENLV1BUFFID)
            {
                enemy.Buffs.RemoveBuff(WEAKENLV1BUFFID);
            }

            if (activeBuffID != WEAKENLV2BUFFID)
            {
                enemy.Buffs.RemoveBuff(WEAKENLV2BUFFID);
            }

            if (activeBuffID != WEAKENLV3BUFFID)
            {
                enemy.Buffs.RemoveBuff(WEAKENLV3BUFFID);
            }

            enemy.Buffs.AddBuff(activeBuffID, source, 1);
        }
    }
}
