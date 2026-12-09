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

        /// <summary>弹丸命中时附加的 Buff ID（0 表示无，回填弹丸篇 2.8 apply_buff 效果）。</summary>
        public int OnHitBuffID { get; set; }

        /// <summary>弹丸命中附加 Buff 的层数。</summary>
        public int OnHitBuffStacks { get; set; }

        /// <summary>弹丸命中范围爆炸半径（0 表示单体，用于炸弹类投掷技能）。</summary>
        public float AoeRadius { get; set; }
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
        /// <summary>弹丸配置 ID（接入弹丸系统前作为占位参数传递）。</summary>
        public int BulletID { get; set; }

        /// <summary>索敌策略（默认 nearest）。</summary>
        public ETargetStrategy Strategy { get; set; }

        /// <summary>最大射程（0 表示全场索敌）。</summary>
        public float Range { get; set; }

        /// <summary>伤害倍率（默认 1）。</summary>
        public float AtkRatio { get; set; }

        /// <summary>是否忽略攻速内部冷却（用于技能时间轴中的定点击发步骤）。</summary>
        public bool IgnoreAttackSpeedCooldown { get; set; }

        /// <summary>要求目标包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求目标排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }

        /// <summary>弹丸命中时附加的 Buff ID（0 表示无，回填弹丸篇 2.8 apply_buff 效果）。</summary>
        public int OnHitBuffID { get; set; }

        /// <summary>弹丸命中附加 Buff 的层数。</summary>
        public int OnHitBuffStacks { get; set; }

        /// <summary>弹丸命中范围爆炸半径（0 表示单体，用于炸弹类投掷技能）。</summary>
        public float AoeRadius { get; set; }
    }

    /// <summary>射击动作（shoot）：内部冷却取 attackSpeed 属性，按索敌策略发射临时直线弹。</summary>
    public sealed class ShootAction : IAction
    {
        private readonly int m_bulletID; // 弹丸配置 ID。
        private readonly ETargetStrategy m_strategy; // 索敌策略。
        private readonly float m_range; // 最大射程。
        private readonly float m_atkRatio; // 伤害倍率。
        private readonly bool m_ignoreAttackSpeedCooldown; // 技能时间轴中是否跳过普攻攻速冷却。
        private readonly EUnitTag m_requiredTags; // 要求包含标签。
        private readonly EUnitTag m_excludedTags; // 要求排除标签。
        private readonly int m_onHitBuffID; // 命中附加 Buff ID。
        private readonly int m_onHitBuffStacks; // 命中附加 Buff 层数。
        private readonly float m_aoeRadius; // 命中爆炸范围半径。

        /// <summary>构造射击动作。</summary>
        /// <param name="args">强类型参数。</param>
        public ShootAction(ShootActionArgs args)
        {
            m_bulletID = args.BulletID;
            m_strategy = args.Strategy;
            m_range = Mathf.Max(0f, args.Range);
            m_atkRatio = Mathf.Max(0f, args.AtkRatio);
            m_ignoreAttackSpeedCooldown = args.IgnoreAttackSpeedCooldown;
            m_requiredTags = args.RequiredTags;
            m_excludedTags = args.ExcludedTags;
            m_onHitBuffID = args.OnHitBuffID;
            m_onHitBuffStacks = args.OnHitBuffStacks > 0 ? args.OnHitBuffStacks : 1;
            m_aoeRadius = Mathf.Max(0f, args.AoeRadius);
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

            CombatUnitBase target = unit.Simulation.UnitManager.FindEnemyTarget(
                unit,
                m_strategy,
                m_range,
                m_requiredTags,
                m_excludedTags);
            if (target == null)
            {
                return;
            }

            if (!m_ignoreAttackSpeedCooldown)
            {
                float attackSpeed = unit.Attr.Get(EAttrType.AttackSpeed);
                state.ActionCooldown = 1f / Mathf.Max(0.05f, attackSpeed);
            }

            // 若单位为携带武器的玩家单位，应用武器倍率与默认弹丸覆盖。
            int bulletID = m_bulletID;
            float weaponMultiplier = 1f;
            PlayerUnit player = unit as PlayerUnit;
            if (player != null && player.Weapon != null)
            {
                if (bulletID <= 0)
                {
                    bulletID = player.Weapon.DefaultBulletID;
                }

                weaponMultiplier = player.Weapon.DamageMultiplier;
            }

            Vector2 direction = target.Position - unit.Position;
            float damage = unit.Attr.Get(EAttrType.Atk) * m_atkRatio * weaponMultiplier;
            unit.Simulation.SpawnSimpleProjectile(
                unit,
                bulletID,
                direction,
                damage,
                m_requiredTags,
                m_excludedTags,
                m_onHitBuffID,
                m_onHitBuffStacks,
                m_aoeRadius);
        }
    }

    /// <summary>shoot 动作构建器。</summary>
    public sealed class ShootActionBuilder : IActionBuilder<ShootActionArgs>
    {
        /// <inheritdoc/>
        public ShootActionArgs ParseArgs(ActionBuildContext context)
        {
            int bulletID = context.Args.GetRequiredInt("bulletId");
            string strategyRaw = context.Args.GetOptionalString("strategy", "nearest");
            ETargetStrategy strategy = context.Args.ParseEnum<ETargetStrategy>(strategyRaw, "strategy");
            float range = context.Args.GetOptionalFloat("range", 0f);
            float atkRatio = context.Args.GetOptionalFloat("atkRatio", 1f);
            bool ignoreCooldown = context.Args.GetOptionalBool("ignoreAtkSpeed", context.Depth > 0);
            int onHitBuffID = context.Args.GetOptionalInt("onHitBuffId", 0);
            int onHitBuffStacks = context.Args.GetOptionalInt("onHitBuffStacks", 1);
            float aoeRadius = context.Args.GetOptionalFloat("aoeRadius", 0f);
            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            return new ShootActionArgs
            {
                BulletID = bulletID,
                Strategy = strategy,
                Range = range,
                AtkRatio = atkRatio,
                IgnoreAttackSpeedCooldown = ignoreCooldown,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
                OnHitBuffID = onHitBuffID,
                OnHitBuffStacks = onHitBuffStacks,
                AoeRadius = aoeRadius,
            };
        }

        /// <inheritdoc/>
        public IAction Build(ShootActionArgs args)
        {
            return new ShootAction(args);
        }
    }
}
