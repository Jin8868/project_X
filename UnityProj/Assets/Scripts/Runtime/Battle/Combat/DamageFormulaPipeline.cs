using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗 5 大乘区与方案 A 攻防公式的纯运行时平衡上限参数（由工厂从 GameBalanceConfig 翻译，不持有 Config 引用）。
    /// </summary>
    public readonly struct CombatBalanceCaps
    {
        /// <summary>
        /// 获取默认平衡上限配置（与 GameBalanceConfig.xlsx 默认值一致）。
        /// </summary>
        public static CombatBalanceCaps Default => new CombatBalanceCaps(
            defenseRatioCoeff: 1f,
            damageBonusCap: 1.5f,
            critRateCap: 0.75f,
            critDamageCap: 3.0f,
            attackSpeedBonusCap: 1.2f,
            armorBreakCap: 0.85f,
            multiShotDamagePenalty: 0.15f);

        /// <summary>
        /// 构造纯运行时平衡上限快照。
        /// </summary>
        /// <param name="defenseRatioCoeff">方案 A 攻防比值系数 c（EffAtk / (EffAtk + c * EffDef)）。</param>
        /// <param name="damageBonusCap">乘区 4（增伤+易伤+状态特攻）总加成上限（1.5 表示最高 2.5 倍）。</param>
        /// <param name="critRateCap">乘区 5 暴击率硬上限（0~1）。</param>
        /// <param name="critDamageCap">乘区 5 暴击伤害倍率硬上限。</param>
        /// <param name="attackSpeedBonusCap">局内攻速百分比增幅硬上限。</param>
        /// <param name="armorBreakCap">目标护甲削减比例硬上限（0~1）。</param>
        /// <param name="multiShotDamagePenalty">多重连射每层对单发伤害的衰减系数。</param>
        public CombatBalanceCaps(
            float defenseRatioCoeff,
            float damageBonusCap,
            float critRateCap,
            float critDamageCap,
            float attackSpeedBonusCap,
            float armorBreakCap,
            float multiShotDamagePenalty)
        {
            DefenseRatioCoeff = Mathf.Max(0.1f, defenseRatioCoeff);
            DamageBonusCap = Mathf.Max(0f, damageBonusCap);
            CritRateCap = Mathf.Clamp01(critRateCap);
            CritDamageCap = Mathf.Max(1.1f, critDamageCap);
            AttackSpeedBonusCap = Mathf.Max(0f, attackSpeedBonusCap);
            ArmorBreakCap = Mathf.Clamp01(armorBreakCap);
            MultiShotDamagePenalty = Mathf.Clamp(multiShotDamagePenalty, 0f, 0.5f);
        }

        /// <summary>方案 A 攻防比值防御系数 c。</summary>
        public float DefenseRatioCoeff { get; }

        /// <summary>增伤+易伤+状态特攻合并区总加成上限（默认 1.5 即 2.5 倍）。</summary>
        public float DamageBonusCap { get; }

        /// <summary>暴击率硬上限（默认 0.75）。</summary>
        public float CritRateCap { get; }

        /// <summary>暴击伤害倍率硬上限（默认 3.0）。</summary>
        public float CritDamageCap { get; }

        /// <summary>攻速百分比增益硬上限（默认 1.2 即 2.2 倍）。</summary>
        public float AttackSpeedBonusCap { get; }

        /// <summary>破甲削减比例硬上限（默认 0.85）。</summary>
        public float ArmorBreakCap { get; }

        /// <summary>多重连射单发衰减系数（默认 0.15）。</summary>
        public float MultiShotDamagePenalty { get; }

        /// <summary>
        /// 从 Luban GameBalanceConfig 翻译为纯运行时平衡上限快照（仅在装配边界调用）。
        /// </summary>
        /// <param name="config">全局平衡配置表记录。</param>
        /// <returns>纯运行时平衡上限快照。</returns>
        public static CombatBalanceCaps FromConfig(GameBalanceConfig config)
        {
            if (config == null)
            {
                return Default;
            }

            return new CombatBalanceCaps(
                config.DefenseRatioCoeff,
                config.DamageBonusCap,
                config.CritRateCap,
                config.CritDamageCap,
                config.AttackSpeedBonusCap,
                config.ArmorBreakCap,
                config.MultiShotDamagePenalty);
        }
    }

    /// <summary>
    /// 统一伤害结算请求上下文，封装单次伤害的来源、目标、原始伤害与行为标记。
    /// </summary>
    public readonly struct DamageRequest
    {
        /// <summary>
        /// 构造单次伤害结算请求。
        /// </summary>
        /// <param name="attacker">攻击来源单位（环境伤害可为空）。</param>
        /// <param name="target">受击目标单位。</param>
        /// <param name="rawDamage">乘区 1 与 2 合成后的基础原始伤害（EffAtk * HitRatio）。</param>
        /// <param name="forceCrit">是否强制暴击。</param>
        /// <param name="ignoreDefense">是否无视防御（真实伤害）。</param>
        /// <param name="ignoreCrit">是否禁止暴击判定（例如灼烧周期跳伤）。</param>
        /// <param name="isDot">是否为周期持续伤害。</param>
        public DamageRequest(
            CombatUnitBase attacker,
            CombatUnitBase target,
            float rawDamage,
            bool forceCrit = false,
            bool ignoreDefense = false,
            bool ignoreCrit = false,
            bool isDot = false)
        {
            Attacker = attacker;
            Target = target;
            RawDamage = rawDamage;
            ForceCrit = forceCrit;
            IgnoreDefense = ignoreDefense;
            IgnoreCrit = ignoreCrit;
            IsDot = isDot;
        }

        /// <summary>攻击来源单位。</summary>
        public CombatUnitBase Attacker { get; }

        /// <summary>受击目标单位。</summary>
        public CombatUnitBase Target { get; }

        /// <summary>基础原始伤害值。</summary>
        public float RawDamage { get; }

        /// <summary>是否强制暴击。</summary>
        public bool ForceCrit { get; }

        /// <summary>是否无视防御力。</summary>
        public bool IgnoreDefense { get; }

        /// <summary>是否跳过暴击判定。</summary>
        public bool IgnoreCrit { get; }

        /// <summary>是否为持续周期伤害。</summary>
        public bool IsDot { get; }
    }

    /// <summary>
    /// 统一伤害流水线的结算输出快照（含最终伤害与各乘区调试结果）。
    /// </summary>
    public readonly struct DamageResult
    {
        /// <summary>
        /// 构造伤害结算结果。
        /// </summary>
        /// <param name="finalDamage">实际扣除的最终伤害值。</param>
        /// <param name="isCrit">本次是否发生暴击。</param>
        /// <param name="defenseFactor">乘区 3 攻防破甲系数。</param>
        /// <param name="damageBonusMultiplier">乘区 4 增伤与易伤合并倍率。</param>
        public DamageResult(
            float finalDamage,
            bool isCrit,
            float defenseFactor,
            float damageBonusMultiplier)
        {
            FinalDamage = finalDamage;
            IsCrit = isCrit;
            DefenseFactor = defenseFactor;
            DamageBonusMultiplier = damageBonusMultiplier;
        }

        /// <summary>实际扣除的最终伤害值。</summary>
        public float FinalDamage { get; }

        /// <summary>本次伤害是否暴击。</summary>
        public bool IsCrit { get; }

        /// <summary>攻防破甲乘区系数（0~1）。</summary>
        public float DefenseFactor { get; }

        /// <summary>增伤与易伤合并乘区倍率。</summary>
        public float DamageBonusMultiplier { get; }
    }

    /// <summary>
    /// 可插拔的战斗伤害计算抽象接口（解耦 CombatUnitBase 与具体数值公式，便于扩展护盾/元素抗性/活动规则）。
    /// </summary>
    public interface IDamageCalculator
    {
        /// <summary>获取当前生效的平衡硬上限快照。</summary>
        CombatBalanceCaps Caps { get; }

        /// <summary>
        /// 执行完整的统一伤害结算流水线。
        /// </summary>
        /// <param name="request">本次伤害请求上下文。</param>
        /// <returns>包含最终伤害、暴击状态与乘区系数的结算结果。</returns>
        DamageResult Calculate(DamageRequest request);
    }

    /// <summary>
    /// 5 大受控乘区 + 方案 A 攻防动态比值（EffAtk / (EffAtk + c * EffDef)）标准伤害计算管线。
    /// </summary>
    public sealed class DamageFormulaPipeline : IDamageCalculator
    {
        private const string BURNSTATUSTAG = "burn"; // 灼烧语义状态标签，用于燃油助燃等状态特攻。
        private const string FREEZESTATUSTAG = "freeze"; // 冰冻语义状态标签，用于寒冰碎裂状态特攻。
        private const string SLOWSTATUSTAG = "slow"; // 减速语义状态标签，用于寒冰碎裂状态特攻。
        private const float MINDEALTDAMAGE = 1f; // 非零有效攻击的保底最小伤害。

        private static readonly DamageFormulaPipeline m_default =
            new DamageFormulaPipeline(CombatBalanceCaps.Default); // 默认无表兜底伤害管线实例。

        private readonly CombatBalanceCaps m_caps; // 5 乘区与方案 A 平衡硬上限配置。

        /// <summary>
        /// 获取默认伤害计算管线实例（未注入配置表时兜底使用）。
        /// </summary>
        public static DamageFormulaPipeline Default => m_default;

        /// <summary>
        /// 使用指定平衡上限构造标准伤害计算管线。
        /// </summary>
        /// <param name="caps">5 大乘区与方案 A 平衡上限。</param>
        public DamageFormulaPipeline(CombatBalanceCaps caps)
        {
            m_caps = caps;
        }

        /// <inheritdoc/>
        public CombatBalanceCaps Caps => m_caps;

        /// <inheritdoc/>
        public DamageResult Calculate(DamageRequest request)
        {
            if (request.Target == null || request.RawDamage <= 0f)
            {
                return new DamageResult(0f, false, 1f, 1f);
            }

            CombatUnitBase attacker = request.Attacker;
            CombatUnitBase target = request.Target;

            // 乘区 3：方案 A 攻防动态比值 = EffAtk / (EffAtk + c * EffDef)，多发与单发武器共享面板总攻破防率。
            float defenseFactor = ComputeDefenseFactor(attacker, target, request.RawDamage, request.IgnoreDefense);

            // 乘区 4：玩家增伤 + 怪物易伤 + 状态特攻合并进同一加法池，并受 DamageBonusCap 硬封顶。
            float flatIncomingAdd = target.Buffs.GetAdditiveBonus(EBuffAttr.IncomingDamage);
            float damageBonusMultiplier = ComputeMergedDamageBonusMultiplier(attacker, target);

            // 乘区 5：暴击率与暴击倍率均受硬上限钳制（周期跳伤默认不暴击）。
            PlayerUnit playerAttacker = attacker as PlayerUnit;
            bool hasElitePierce = playerAttacker != null &&
                playerAttacker.HasAwakening(EEquipmentAwakeningFlags.HelmetElitePierce) &&
                (target.HasTag(EUnitTag.Elite) || target.HasTag(EUnitTag.Boss));

            bool isCrit = request.ForceCrit;
            float critMultiplier = 1f;
            if (!request.IgnoreCrit && attacker != null)
            {
                if (!isCrit)
                {
                    float bonusCritRate = hasElitePierce ? 0.12f : 0f;
                    float critRate = Mathf.Clamp(
                        attacker.Attr.Get(EAttrType.CritRate) + bonusCritRate,
                        0f,
                        m_caps.CritRateCap);
                    if (critRate > 0f)
                    {
                        float roll = target.Simulation != null
                            ? target.Simulation.NextRandomFloat()
                            : UnityEngine.Random.value;
                        if (roll < critRate)
                        {
                            isCrit = true;
                        }
                    }
                }

                if (isCrit)
                {
                    float bonusCritDamage = hasElitePierce ? 0.30f : 0f;
                    if (playerAttacker != null && playerAttacker.Simulation != null)
                    {
                        bonusCritDamage +=
                            playerAttacker.Simulation.AwakeningSystem.GetTemporaryCritDamageBonus(playerAttacker);
                    }

                    critMultiplier = Mathf.Clamp(
                        attacker.Attr.Get(EAttrType.CritDamage) + bonusCritDamage,
                        1.1f,
                        m_caps.CritDamageCap + 0.65f);
                }
            }
            else if (isCrit)
            {
                critMultiplier = Mathf.Clamp(
                    attacker != null ? attacker.Attr.Get(EAttrType.CritDamage) : 1.5f,
                    1.1f,
                    m_caps.CritDamageCap);
            }

            // 汇总 5 乘区结算最终伤害，保证非零攻击至少造成 1 点保底伤害。
            float baseWithFlat = Mathf.Max(0f, request.RawDamage + flatIncomingAdd);
            float finalDamage = Mathf.Max(
                MINDEALTDAMAGE,
                baseWithFlat * defenseFactor * damageBonusMultiplier * critMultiplier);
            return new DamageResult(finalDamage, isCrit, defenseFactor, damageBonusMultiplier);
        }

        private float ComputeDefenseFactor(
            CombatUnitBase attacker,
            CombatUnitBase target,
            float rawDamage,
            bool ignoreDefense)
        {
            if (ignoreDefense)
            {
                return 1f;
            }

            float targetDefense = target.Attr.Get(EAttrType.Defense);
            if (targetDefense <= 0f)
            {
                return 1f;
            }

            // 破甲酸液等减防效果在攻防比值区结算，最高削减至 ArmorBreakCap。
            float armorBreakRatio = Mathf.Clamp(
                target.Buffs.GetAdditiveBonus(EBuffAttr.ArmorBreak),
                0f,
                m_caps.ArmorBreakCap);
            float effectiveDefense = Mathf.Max(0f, targetDefense * (1f - armorBreakRatio));

            // 紫·星际头盔 3 阶觉醒：对精英与首领目标额外无视 25% 有效防御。
            if (attacker is PlayerUnit helmetPlayer &&
                helmetPlayer.HasAwakening(EEquipmentAwakeningFlags.HelmetElitePierce) &&
                (target.HasTag(EUnitTag.Elite) || target.HasTag(EUnitTag.Boss)))
            {
                effectiveDefense *= 0.75f;
            }

            if (effectiveDefense <= 0f)
            {
                return 1f;
            }

            // 攻防比值以攻击者合成面板总攻为基准（无攻击者环境伤害时退回本次原始伤害）。
            float referenceAttack = attacker != null
                ? Mathf.Max(1f, attacker.Attr.Get(EAttrType.Atk))
                : Mathf.Max(1f, rawDamage);
            return referenceAttack / (referenceAttack + m_caps.DefenseRatioCoeff * effectiveDefense);
        }

        private float ComputeMergedDamageBonusMultiplier(CombatUnitBase attacker, CombatUnitBase target)
        {
            float attackerBonus = attacker != null
                ? attacker.Buffs.GetAdditiveBonus(EBuffAttr.DamageBonus)
                : 0f;

            // 状态联动特攻（燃油助燃、寒冰碎裂）与易伤一同汇入合并加法池，防止多乘区累乘失控。
            float stateBonus = 0f;
            if (attacker != null)
            {
                if (target.Buffs.HasStatusTag(BURNSTATUSTAG))
                {
                    stateBonus += attacker.Buffs.GetAdditiveBonus(EBuffAttr.BurnDamageBonus);
                }

                if (target.Buffs.HasStatusTag(FREEZESTATUSTAG) || target.Buffs.HasStatusTag(SLOWSTATUSTAG))
                {
                    stateBonus += attacker.Buffs.GetAdditiveBonus(EBuffAttr.FrozenDamageBonus);
                }
            }

            float targetVulnerability = target.Buffs.GetIncomingDamageAdditiveRatio();
            float totalBonus = Mathf.Clamp(
                attackerBonus + stateBonus + targetVulnerability,
                -0.8f,
                m_caps.DamageBonusCap);
            return Mathf.Max(0.1f, 1f + totalBonus);
        }
    }
}
