using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位装配工厂：unitId -> 查配置 -> new 对应阵营子类 -> 递归装配行为 -> OnEnable -> 注册到战斗世界。
    /// </summary>
    public sealed class UnitFactory : IUnitSpawner
    {
        private readonly BattleConfigRepository m_repository; // 战斗配置仓库。
        private readonly TriggerFactory m_triggerFactory; // 触发器工厂。
        private readonly ActionFactory m_actionFactory; // 动作工厂。
        private readonly BattleSimulation m_simulation; // 目标战斗世界。
        private readonly bool m_logBehaviorOrder; // 是否在单位装配后打印行为顺序日志。

        /// <summary>
        /// 构造单位装配工厂。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="triggerFactory">已注册内置触发器的工厂。</param>
        /// <param name="actionFactory">已注册内置动作的工厂。</param>
        /// <param name="simulation">单位注册归属的战斗世界。</param>
        /// <param name="logBehaviorOrder">是否打印装配后的行为顺序日志。</param>
        public UnitFactory(
            BattleConfigRepository repository,
            TriggerFactory triggerFactory,
            ActionFactory actionFactory,
            BattleSimulation simulation,
            bool logBehaviorOrder = true)
        {
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_triggerFactory = triggerFactory ?? throw new ArgumentNullException(nameof(triggerFactory));
            m_actionFactory = actionFactory ?? throw new ArgumentNullException(nameof(actionFactory));
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            m_logBehaviorOrder = logBehaviorOrder;
            if (m_simulation.ConfigRepository == null)
            {
                m_simulation.SetConfigRepository(m_repository);
            }
        }

        /// <summary>
        /// 按单位配置 ID 完整装配、启用并注册一个战斗单位到战斗世界（使用 1.0 默认属性倍率）。
        /// </summary>
        /// <param name="unitConfigID">units 表中的单位 ID。</param>
        /// <param name="position">初始逻辑坐标。</param>
        /// <returns>已完成装配并注册的战斗单位。</returns>
        /// <exception cref="KeyNotFoundException">单位 ID 或其引用的配置不存在时抛出。</exception>
        public CombatUnitBase SpawnUnit(int unitConfigID, Vector2 position)
        {
            return SpawnUnit(unitConfigID, position, 1f, 1f, 1f, 1f);
        }

        /// <summary>
        /// 按单位配置 ID 与关卡三倍率缩放（血量/攻击/防御 + 受控移速）完整装配并注册一个战斗单位。
        /// </summary>
        /// <param name="unitConfigID">units 表中的单位 ID。</param>
        /// <param name="position">初始逻辑坐标。</param>
        /// <param name="hpScale">血量缩放倍率（来自 LevelConfig.monster_hp_scale）。</param>
        /// <param name="atkScale">攻击缩放倍率（来自 LevelConfig.monster_atk_scale）。</param>
        /// <param name="defScale">防御缩放倍率（来自 LevelConfig.monster_def_scale）。</param>
        /// <param name="moveSpeedScale">移速缩放倍率（安全钳制在 0.5~1.15 保护行军时间窗）。</param>
        /// <returns>已完成装配并注册的战斗单位。</returns>
        /// <exception cref="KeyNotFoundException">单位 ID 或其引用的配置不存在时抛出。</exception>
        public CombatUnitBase SpawnUnit(
            int unitConfigID,
            Vector2 position,
            float hpScale,
            float atkScale,
            float defScale,
            float moveSpeedScale = 1f)
        {
            UnitConfig config;
            if (!m_repository.TryGetUnit(unitConfigID, out config) || config == null)
            {
                throw new KeyNotFoundException($"[UnitFactory] 未找到 units 配置 ID={unitConfigID}。");
            }

            float safeHpScale = hpScale > 0f ? hpScale : 1f;
            float safeAtkScale = atkScale > 0f ? atkScale : 1f;
            float safeDefScale = defScale >= 0f ? defScale : 1f;
            float safeMoveScale = moveSpeedScale > 0f ? Mathf.Clamp(moveSpeedScale, 0.5f, 1.15f) : 1f;

            // 1. 按阵营实例化薄子类，并写入缩放后的基础属性、半径、存活时限、不可索敌标记、美术 ID 与语义标签。
            CombatUnitBase unit = CreateUnitInstance(config.Faction);
            unit.UnitConfigID = config.Id;
            unit.ArtID = config.ArtId;
            unit.Position = position;
            unit.Radius = config.Radius > 0f ? config.Radius : 0.5f;
            unit.Lifetime = config.Lifetime;
            unit.IsUntargetable = config.Untargetable;
            unit.Tags = ParseUnitTags(config);
            unit.Buffs.SetConfigRepository(m_repository);
            unit.Attr.InitializeBaseValues(
                config.MaxHp * safeHpScale,
                config.Atk * safeAtkScale,
                config.AttackSpeed,
                config.Defense * safeDefScale,
                config.MoveSpeed * safeMoveScale);

            // 2. 严格按配置表 behaviors 逗号顺序递归装配行为（含组合器与子表）。
            if (config.Behaviors != null)
            {
                for (int index = 0; index < config.Behaviors.Count; index++)
                {
                    int behaviorID = config.Behaviors[index];
                    BehaviorEntry entry = AssembleBehavior(behaviorID, $"units#{config.Id}");
                    unit.AddBehavior(entry);
                }

                if (m_logBehaviorOrder)
                {
                    AlloyDebug.Log($"[UnitFactory] {config.Id}: [{string.Join(", ", config.Behaviors)}]");
                }
            }

            // 3. 初始化、注册并触发 OnEnable（同时向事件桶分发 OnSpawn）。
            unit.Init();
            m_simulation.RegisterUnit(unit);
            return unit;
        }

        /// <summary>
        /// 按 behaviorId 从配置仓库递归装配单条行为条目（供单元测试或外部按需复用）。
        /// </summary>
        /// <param name="behaviorID">behaviors 表中的行为 ID。</param>
        /// <param name="callerContext">报错来源上下文。</param>
        /// <returns>装配好的 BehaviorEntry。</returns>
        public BehaviorEntry AssembleBehavior(int behaviorID, string callerContext)
        {
            BehaviorConfig config;
            if (!m_repository.TryGetBehavior(behaviorID, out config) || config == null)
            {
                throw new KeyNotFoundException(
                    $"[UnitFactory] {callerContext} 引用了不存在的 behaviors ID={behaviorID}。");
            }

            string source = $"behaviors#{config.Id}";
            ITrigger trigger = m_triggerFactory.CreateByID(config.TriggerId, m_repository, 0, source);
            IAction action = m_actionFactory.CreateByID(config.ActionId, m_repository, 0, source);

            return new BehaviorEntry(
                config.Id,
                trigger,
                action,
                config.Cooldown,
                config.Limit,
                config.Chance);
        }

        private static CombatUnitBase CreateUnitInstance(EBattleFaction faction)
        {
            if (faction == EBattleFaction.Player)
            {
                return new PlayerUnit();
            }

            return new MonsterUnit();
        }

        private static EUnitTag ParseUnitTags(UnitConfig config)
        {
            if (config.Tags == null || config.Tags.Count == 0)
            {
                return EUnitTag.None;
            }

            EUnitTag result = EUnitTag.None;
            string source = $"units#{config.Id}.tags";
            for (int index = 0; index < config.Tags.Count; index++)
            {
                string tagName = config.Tags[index];
                if (string.IsNullOrWhiteSpace(tagName))
                {
                    continue;
                }

                EUnitTag parsed;
                if (!UnitTagRegistry.TryParseTag(tagName, out parsed))
                {
                    throw new FormatException($"[UnitFactory] {source} 包含非法 tag '{tagName}'。");
                }

                result |= parsed;
            }

            return result;
        }
    }
}
