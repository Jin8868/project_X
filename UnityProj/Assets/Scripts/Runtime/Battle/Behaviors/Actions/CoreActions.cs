using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>前进动作（move_forward）：按单位合成后的 MoveSpeed 属性沿前进方向移动。</summary>
    public sealed class MoveForwardAction : IAction
    {
        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            float moveSpeed = unit.Attr.Get(EAttrType.MoveSpeed);
            unit.SetMoveIntent(unit.ForwardDirection * moveSpeed);
        }
    }

    /// <summary>move_forward 动作构建器。</summary>
    public sealed class MoveForwardActionBuilder : IActionBuilder<EmptyBehaviorArgs>
    {
        /// <inheritdoc/>
        public EmptyBehaviorArgs ParseArgs(ActionBuildContext context)
        {
            return default;
        }

        /// <inheritdoc/>
        public IAction Build(EmptyBehaviorArgs args)
        {
            return new MoveForwardAction();
        }
    }

    /// <summary>停止移动动作（stop）：清除本帧普通移动意图。</summary>
    public sealed class StopAction : IAction
    {
        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            unit.StopMovement();
        }
    }

    /// <summary>stop 动作构建器。</summary>
    public sealed class StopActionBuilder : IActionBuilder<EmptyBehaviorArgs>
    {
        /// <inheritdoc/>
        public EmptyBehaviorArgs ParseArgs(ActionBuildContext context)
        {
            return default;
        }

        /// <inheritdoc/>
        public IAction Build(EmptyBehaviorArgs args)
        {
            return new StopAction();
        }
    }

    /// <summary>melee_attack 动作强类型参数。</summary>
    public sealed class MeleeAttackActionArgs
    {
        /// <summary>攻击伤害倍率（默认 1）。</summary>
        public float AtkRatio { get; set; }

        /// <summary>未锁定目标时的补充索敌范围（小于等于 0 表示不限制距离）。</summary>
        public float Range { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>近战攻击动作（melee_attack）：按 attackSpeed 节流并对目标造成近战伤害。</summary>
    public sealed class MeleeAttackAction : IAction
    {
        private readonly float m_atkRatio; // 攻击倍率。
        private readonly float m_range; // 补充索敌范围。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。

        /// <summary>构造近战攻击动作。</summary>
        /// <param name="args">强类型参数。</param>
        public MeleeAttackAction(MeleeAttackActionArgs args)
        {
            m_atkRatio = Mathf.Max(0f, args.AtkRatio);
            m_range = Mathf.Max(0f, args.Range);
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
        }

        /// <inheritdoc/>
        public void Execute(CombatUnitBase unit, BehaviorState state)
        {
            if (state.ActionCooldown > 0f || unit.Simulation == null)
            {
                return;
            }

            CombatUnitBase target = state.LockedTarget;
            if (target == null || !target.IsAlive)
            {
                target = unit.Simulation.UnitManager.FindEnemyTarget(
                    unit,
                    ETargetStrategy.Nearest,
                    m_range,
                    m_requiredTags,
                    m_excludedTags);
            }

            if (target == null)
            {
                return;
            }

            float attackSpeed = unit.Attr.Get(EAttrType.AttackSpeed);
            state.ActionCooldown = 1f / Mathf.Max(0.05f, attackSpeed);
            float damage = unit.Attr.Get(EAttrType.Atk) * m_atkRatio;
            target.TakeDamage(unit, damage);
        }
    }

    /// <summary>melee_attack 动作构建器。</summary>
    public sealed class MeleeAttackActionBuilder : IActionBuilder<MeleeAttackActionArgs>
    {
        /// <inheritdoc/>
        public MeleeAttackActionArgs ParseArgs(ActionBuildContext context)
        {
            float atkRatio = context.Args.GetOptionalFloat("atkRatio", 1f);
            float range = context.Args.GetOptionalFloat("range", 0f);
            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            return new MeleeAttackActionArgs
            {
                AtkRatio = atkRatio,
                Range = range,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            };
        }

        /// <inheritdoc/>
        public IAction Build(MeleeAttackActionArgs args)
        {
            return new MeleeAttackAction(args);
        }
    }

    /// <summary>shoot 动作强类型参数。</summary>
    public sealed class ShootActionArgs
    {
        /// <summary>子弹配置 ID（装备武器时优先由武器表提供）。</summary>
        public int BulletID { get; set; }

        /// <summary>索敌策略（默认 Nearest，支持 Densest 怪堆密度中心）。</summary>
        public ETargetStrategy Strategy { get; set; }

        /// <summary>最大射程（0 表示全场索敌）。</summary>
        public float Range { get; set; }

        /// <summary>是否忽略攻速内部冷却（用于技能时间轴中的定点击发步骤）。</summary>
        public bool IgnoreAttackSpeedCooldown { get; set; }

        /// <summary>玩家单位执行普攻射击时是否优先采用当前装备的 WeaponConfig（技能独立发弹时为 false）。</summary>
        public bool UseEquippedWeapon { get; set; } = true;

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }
    }

    /// <summary>射击动作（shoot）：接入 BulletManager；装备武器时按武器 fireInterval / attackSpeed 冷却并全参数跟随武器表。</summary>
    public sealed class ShootAction : IAction
    {
        private readonly int m_bulletID; // 子弹配置 ID。
        private readonly ETargetStrategy m_strategy; // 索敌策略。
        private readonly float m_range; // 最大射程。
        private readonly bool m_ignoreAttackSpeedCooldown; // 技能时间轴中是否跳过攻速冷却。
        private readonly bool m_useEquippedWeapon; // 是否采用玩家当前装备的武器配置。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。

        /// <summary>构造射击动作。</summary>
        /// <param name="args">强类型参数。</param>
        public ShootAction(ShootActionArgs args)
        {
            m_bulletID = args.BulletID;
            m_strategy = args.Strategy;
            m_range = Mathf.Max(0f, args.Range);
            m_ignoreAttackSpeedCooldown = args.IgnoreAttackSpeedCooldown;
            m_useEquippedWeapon = args.UseEquippedWeapon;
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

            if (!m_ignoreAttackSpeedCooldown && state.ActionCooldown > 0f)
            {
                return;
            }

            BulletManager bulletManager = unit.Simulation.BulletManager;
            float attackSpeed = Mathf.Max(0.05f, unit.Attr.Get(EAttrType.AttackSpeed));

            // 1. 玩家主射击且已装备配置表武器：射速、子弹、散布与索敌全由武器配置决定，attackSpeed 作为全局乘算修正。
            PlayerUnit player = unit as PlayerUnit;
            if (m_useEquippedWeapon && player != null && player.EquippedWeapon != null)
            {
                WeaponConfig weapon = player.EquippedWeapon;
                int firedCount = bulletManager.FireWeapon(weapon, player, m_range);
                if (firedCount > 0 && !m_ignoreAttackSpeedCooldown)
                {
                    state.ActionCooldown = Mathf.Max(0.02f, weapon.FireInterval) / attackSpeed;
                }

                return;
            }

            // 2. 怪物、炮台、技能独立投掷或未装备武器时：按行为配置的 bulletId 与索敌策略发弹。
            CombatUnitBase target;
            Vector2 aimPoint;
            if (!bulletManager.TryResolveTargetAndAimPoint(
                unit,
                m_strategy,
                m_range,
                m_requiredTags,
                m_excludedTags,
                out target,
                out aimPoint))
            {
                return;
            }

            if (!m_ignoreAttackSpeedCooldown)
            {
                state.ActionCooldown = 1f / attackSpeed;
            }

            int bulletID = m_bulletID;
            if (bulletID <= 0 && player != null && player.Weapon != null)
            {
                bulletID = player.Weapon.DefaultBulletID;
            }

            Vector2 direction = aimPoint - unit.Position;
            bulletManager.Fire(
                bulletID,
                unit,
                target,
                direction,
                aimPoint,
                m_requiredTags,
                m_excludedTags);
        }
    }

    /// <summary>shoot 动作构建器。</summary>
    public sealed class ShootActionBuilder : IActionBuilder<ShootActionArgs>
    {
        /// <inheritdoc/>
        public ShootActionArgs ParseArgs(ActionBuildContext context)
        {
            int bulletID = context.Args.GetRequiredInt("bulletId");
            string strategyRaw = context.Args.GetOptionalString("strategy", "Nearest");
            ETargetStrategy strategy = context.Args.ParseEnum<ETargetStrategy>(strategyRaw, "strategy");
            float range = context.Args.GetOptionalFloat("range", 0f);
            bool ignoreCooldown = context.Args.GetOptionalBool("ignoreAtkSpeed", context.Depth > 0);
            bool useWeapon = context.Args.GetOptionalBool("useWeapon", !ignoreCooldown);
            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            return new ShootActionArgs
            {
                BulletID = bulletID,
                Strategy = strategy,
                Range = range,
                IgnoreAttackSpeedCooldown = ignoreCooldown,
                UseEquippedWeapon = useWeapon,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
            };
        }

        /// <inheritdoc/>
        public IAction Build(ShootActionArgs args)
        {
            return new ShootAction(args);
        }
    }
}
