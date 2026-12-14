using System;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>aoe 动作强类型参数。</summary>
    public sealed class AoeActionArgs
    {
        /// <summary>以自身为圆心的范围半径。</summary>
        public float Radius { get; set; }

        /// <summary>攻击力倍率。</summary>
        public float AtkRatio { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码（如 !boss 不伤 Boss）。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>范围结算动作（aoe）：以自身为中心对符合标签过滤条件的敌方单位结算范围伤害。</summary>
    public sealed class AoeAction : IAction
    {
        private readonly float m_radius; // 范围半径。
        private readonly float m_atkRatio; // 攻击力倍率。
        private readonly EUnitTag m_requiredTags; // 要求包含的标签。
        private readonly EUnitTag m_excludedTags; // 要求排除的标签。

        /// <summary>构造范围伤害动作。</summary>
        /// <param name="args">强类型参数。</param>
        public AoeAction(AoeActionArgs args)
        {
            m_radius = Mathf.Max(0.1f, args.Radius);
            m_atkRatio = Mathf.Max(0f, args.AtkRatio);
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (unit.Simulation == null)
            {
                return;
            }

            float damage = unit.Attr.Get(EAttrType.Atk) * m_atkRatio;
            unit.Simulation.DealAreaDamage(
                unit,
                unit.Position,
                m_radius,
                damage,
                m_requiredTags,
                m_excludedTags);
        }
    }

    /// <summary>Aoe 动作工厂构建器（仅在工厂边界读取 AoeStepConfig）。</summary>
    public sealed class AoeActionBuilder : IActionBuilder<AoeStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(AoeStepConfig config, ActionBuildContext context)
        {
            if (config.Radius <= 0f)
            {
                throw new FormatException($"[AoeAction] {context.SourceContext} 的 radius 必须大于 0。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            return new AoeAction(new AoeActionArgs
            {
                Radius = config.Radius,
                AtkRatio = config.AtkRatio,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            });
        }
    }

    /// <summary>notify_display 动作强类型参数。</summary>
    public sealed class NotifyDisplayActionArgs
    {
        /// <summary>表现事件语义名称（如 camera_shake、roar、warn_circle）。</summary>
        public string EventName { get; set; }
    }

    /// <summary>表现事件通知动作（notify_display）：只发语义表现事件，无逻辑副作用。</summary>
    public sealed class NotifyDisplayAction : IAction
    {
        private readonly string m_eventName; // 语义表现事件名。

        /// <summary>构造表现通知动作。</summary>
        /// <param name="args">强类型参数。</param>
        public NotifyDisplayAction(NotifyDisplayActionArgs args)
        {
            m_eventName = args.EventName;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            unit.RaiseDisplayEvent(m_eventName);
        }
    }

    /// <summary>NotifyDisplay 动作工厂构建器（仅在工厂边界读取 NotifyDisplayStepConfig）。</summary>
    public sealed class NotifyDisplayActionBuilder : IActionBuilder<NotifyDisplayStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(NotifyDisplayStepConfig config, ActionBuildContext context)
        {
            if (string.IsNullOrWhiteSpace(config.EventName))
            {
                throw new FormatException($"[NotifyDisplayAction] {context.SourceContext} 的 event_name 不能为空。");
            }

            return new NotifyDisplayAction(new NotifyDisplayActionArgs { EventName = config.EventName });
        }
    }

    /// <summary>cast_display 动作强类型参数。</summary>
    public sealed class CastDisplayActionArgs
    {
        /// <summary>语义动画名（如 skill1，由表现层经 art 表 animMap 映射真实 Spine 动画名）。</summary>
        public string AnimKey { get; set; }
    }

    /// <summary>施法表现动作（cast_display）：仅发 OnCastStart 语义事件，逻辑侧无操作。</summary>
    public sealed class CastDisplayAction : IAction
    {
        private readonly string m_animKey; // 语义动画名。

        /// <summary>构造施法表现动作。</summary>
        /// <param name="args">强类型参数。</param>
        public CastDisplayAction(CastDisplayActionArgs args)
        {
            m_animKey = args.AnimKey;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            unit.RaiseCastStart(m_animKey);
        }
    }

    /// <summary>CastDisplay 动作工厂构建器（仅在工厂边界读取 CastDisplayStepConfig）。</summary>
    public sealed class CastDisplayActionBuilder : IActionBuilder<CastDisplayStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(CastDisplayStepConfig config, ActionBuildContext context)
        {
            if (string.IsNullOrWhiteSpace(config.AnimKey))
            {
                throw new FormatException($"[CastDisplayAction] {context.SourceContext} 的 anim_key 不能为空。");
            }

            return new CastDisplayAction(new CastDisplayActionArgs { AnimKey = config.AnimKey });
        }
    }

    /// <summary>dash 动作强类型参数。</summary>
    public sealed class DashActionArgs
    {
        /// <summary>冲锋速度（单位/秒）。</summary>
        public float Speed { get; set; }

        /// <summary>冲锋持续时长（秒）。</summary>
        public float Duration { get; set; }

        /// <summary>冲锋目标选择策略。</summary>
        public ETargetStrategy Strategy { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>冲锋动作（dash）：朝目标方向高速位移，期间覆盖普通移动意图。</summary>
    public sealed class DashAction : IAction
    {
        private readonly float m_speed; // 冲锋速度。
        private readonly float m_duration; // 冲锋持续时长。
        private readonly ETargetStrategy m_strategy; // 目标选择策略。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。

        /// <summary>构造冲锋动作。</summary>
        /// <param name="args">强类型参数。</param>
        public DashAction(DashActionArgs args)
        {
            m_speed = Mathf.Max(0.1f, args.Speed);
            m_duration = Mathf.Max(0.05f, args.Duration);
            m_strategy = args.Strategy;
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            Vector2 direction = unit.ForwardDirection;
            if (unit.Simulation != null)
            {
                CombatUnitBase target = unit.Simulation.UnitManager.FindEnemyTarget(
                    unit,
                    m_strategy,
                    0f,
                    m_requiredTags,
                    m_excludedTags);
                if (target != null && (target.Position - unit.Position).sqrMagnitude > 0.0001f)
                {
                    direction = (target.Position - unit.Position).normalized;
                }
            }

            unit.StartDash(direction, m_speed, m_duration);
        }
    }

    /// <summary>Dash 动作工厂构建器（仅在工厂边界读取 DashStepConfig）。</summary>
    public sealed class DashActionBuilder : IActionBuilder<DashStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(DashStepConfig config, ActionBuildContext context)
        {
            if (config.Speed <= 0f || config.Duration <= 0f)
            {
                throw new FormatException($"[DashAction] {context.SourceContext} 的 speed 与 duration 必须大于 0。");
            }

            if (!Enum.IsDefined(typeof(ETargetStrategy), config.Strategy))
            {
                throw new FormatException($"[DashAction] {context.SourceContext} 的 strategy 非法。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            return new DashAction(new DashActionArgs
            {
                Speed = config.Speed,
                Duration = config.Duration,
                Strategy = config.Strategy,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            });
        }
    }

    /// <summary>spawn 动作强类型参数。</summary>
    public sealed class SpawnActionArgs
    {
        /// <summary>要召唤的单位配置 ID。</summary>
        public int MonsterID { get; set; }

        /// <summary>单次召唤数量。</summary>
        public int Count { get; set; }

        /// <summary>多只召唤时的横向散开间距。</summary>
        public float Spread { get; set; }
    }

    /// <summary>召唤动作（spawn）：通过 UnitFactory 生成新单位，由 mark &amp; sweep 延迟入列保证遍历安全。</summary>
    public sealed class SpawnAction : IAction
    {
        private readonly int m_monsterID; // 被召唤单位的配置 ID。
        private readonly int m_count; // 召唤数量。
        private readonly float m_spread; // 横向散开间距。

        /// <summary>构造召唤动作。</summary>
        /// <param name="args">强类型参数。</param>
        public SpawnAction(SpawnActionArgs args)
        {
            m_monsterID = args.MonsterID;
            m_count = Mathf.Max(1, args.Count);
            m_spread = Mathf.Max(0f, args.Spread);
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (unit.Simulation == null)
            {
                return;
            }

            float halfOffset = (m_count - 1) * 0.5f;
            for (int index = 0; index < m_count; index++)
            {
                float offsetX = (index - halfOffset) * m_spread;
                Vector2 spawnPosition = unit.Position + new Vector2(offsetX, 0f);
                CombatUnitBase spawned = unit.Simulation.SpawnConfiguredUnit(m_monsterID, spawnPosition);
                ScalePlayerSummonAtkIfNeeded(unit, spawned);
            }
        }

        private static void ScalePlayerSummonAtkIfNeeded(CombatUnitBase summoner, CombatUnitBase spawned)
        {
            // 玩家召唤的攻击型生成物（如自动玩具炮台）随玩家面板攻击动态成长，确保中后期 200 关不贬值。
            if (spawned == null || !(summoner is PlayerUnit) || spawned.Faction != EBattleFaction.Player)
            {
                return;
            }

            float baseAtk = spawned.Attr.GetBase(EAttrType.Atk);
            if (baseAtk <= 0f)
            {
                return;
            }

            float scaledAtk = Mathf.Max(baseAtk, summoner.Attr.Get(EAttrType.Atk) * 0.36f);
            spawned.Attr.SetBaseValue(EAttrType.Atk, scaledAtk);
        }
    }

    /// <summary>Spawn 动作工厂构建器（仅在工厂边界读取 SpawnStepConfig）。</summary>
    public sealed class SpawnActionBuilder : IActionBuilder<SpawnStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(SpawnStepConfig config, ActionBuildContext context)
        {
            if (config.Count <= 0)
            {
                throw new FormatException($"[SpawnAction] {context.SourceContext} 的 count 必须大于 0。");
            }

            return new SpawnAction(new SpawnActionArgs
            {
                MonsterID = config.MonsterId,
                Count = config.Count,
                Spread = config.Spread,
            });
        }
    }

    /// <summary>切换本局体验武器动作（EquipTempWeapon）：仅替换战斗内运行时武器引用，不写入局外存档。</summary>
    public sealed class EquipTempWeaponAction : IAction
    {
        private readonly int m_weaponID; // 本局临时体验的目标武器 ID。

        /// <summary>
        /// 构造本局体验武器动作。
        /// </summary>
        /// <param name="weaponID">目标 WeaponConfig ID。</param>
        public EquipTempWeaponAction(int weaponID)
        {
            m_weaponID = weaponID;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            PlayerUnit player = unit as PlayerUnit;
            if (player == null)
            {
                return;
            }

            player.EquipWeaponByID(m_weaponID);
        }
    }

    /// <summary>EquipTempWeapon 动作工厂构建器（仅在工厂边界读取 EquipTempWeaponStepConfig）。</summary>
    public sealed class EquipTempWeaponActionBuilder : IActionBuilder<EquipTempWeaponStepConfig>
    {
        /// <inheritdoc/>
        public IAction Build(EquipTempWeaponStepConfig config, ActionBuildContext context)
        {
            if (config.WeaponId <= 0)
            {
                throw new FormatException($"[EquipTempWeaponAction] {context.SourceContext} 的 weapon_id 必须大于 0。");
            }

            if (context.Repository != null && !context.Repository.TryGetWeapon(config.WeaponId, out _))
            {
                throw new System.Collections.Generic.KeyNotFoundException(
                    $"[EquipTempWeaponAction] {context.SourceContext} 引用了不存在的武器 ID={config.WeaponId}。");
            }

            return new EquipTempWeaponAction(config.WeaponId);
        }
    }
}
