using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 单个局外养成系统的战力贡献快照（按固定值与百分比分别汇入共享加法池，严禁私开独立乘区）。
    /// </summary>
    public readonly struct StatSystemContribution
    {
        /// <summary>
        /// 构造局外系统属性贡献快照。
        /// </summary>
        /// <param name="system">属性来源系统枚举。</param>
        /// <param name="flatAtk">固定攻击力贡献。</param>
        /// <param name="flatMaxHp">固定城墙生命贡献。</param>
        /// <param name="flatDefense">固定城墙防御贡献。</param>
        /// <param name="pctAtk">攻击百分比贡献（汇入全局共享加法池）。</param>
        /// <param name="pctMaxHp">生命百分比贡献（汇入全局共享加法池）。</param>
        /// <param name="critRate">暴击率加成（0~1）。</param>
        /// <param name="critDamage">暴击伤害倍率加成。</param>
        /// <param name="attackSpeedBonus">攻速百分比加成。</param>
        /// <param name="waveHealRatio">波间城墙回血比例。</param>
        public StatSystemContribution(
            EStatSourceSystem system,
            float flatAtk = 0f,
            float flatMaxHp = 0f,
            float flatDefense = 0f,
            float pctAtk = 0f,
            float pctMaxHp = 0f,
            float critRate = 0f,
            float critDamage = 0f,
            float attackSpeedBonus = 0f,
            float waveHealRatio = 0f)
        {
            System = system;
            FlatAtk = Mathf.Max(0f, flatAtk);
            FlatMaxHp = Mathf.Max(0f, flatMaxHp);
            FlatDefense = Mathf.Max(0f, flatDefense);
            PctAtk = Mathf.Max(0f, pctAtk);
            PctMaxHp = Mathf.Max(0f, pctMaxHp);
            CritRate = Mathf.Max(0f, critRate);
            CritDamage = Mathf.Max(0f, critDamage);
            AttackSpeedBonus = Mathf.Max(0f, attackSpeedBonus);
            WaveHealRatio = Mathf.Max(0f, waveHealRatio);
        }

        /// <summary>来源系统类型。</summary>
        public EStatSourceSystem System { get; }

        /// <summary>固定攻击贡献。</summary>
        public float FlatAtk { get; }

        /// <summary>固定最大生命贡献。</summary>
        public float FlatMaxHp { get; }

        /// <summary>固定防御贡献。</summary>
        public float FlatDefense { get; }

        /// <summary>共享池攻击百分比贡献。</summary>
        public float PctAtk { get; }

        /// <summary>共享池生命百分比贡献。</summary>
        public float PctMaxHp { get; }

        /// <summary>暴击率贡献。</summary>
        public float CritRate { get; }

        /// <summary>暴击伤害倍率贡献。</summary>
        public float CritDamage { get; }

        /// <summary>攻速百分比贡献。</summary>
        public float AttackSpeedBonus { get; }

        /// <summary>波间回血比例贡献。</summary>
        public float WaveHealRatio { get; }
    }

    /// <summary>
    /// 单个扩展系统的运行时预算与解锁约束（由装配边界从 SystemPowerBudgetConfig 翻译）。
    /// </summary>
    public readonly struct SystemBudgetRule
    {
        /// <summary>
        /// 构造单系统战力预算规则。
        /// </summary>
        /// <param name="system">来源系统枚举。</param>
        /// <param name="unlockLevelID">解锁所需已通关关卡 ID（0 表示无门槛）。</param>
        /// <param name="isEnabled">当前版本是否启用该系统。</param>
        /// <param name="maxPctAtkBudget">该系统允许贡献的攻击百分比预算上限。</param>
        /// <param name="maxPctHpBudget">该系统允许贡献的血量百分比预算上限。</param>
        public SystemBudgetRule(
            EStatSourceSystem system,
            int unlockLevelID,
            bool isEnabled,
            float maxPctAtkBudget,
            float maxPctHpBudget)
        {
            System = system;
            UnlockLevelID = unlockLevelID;
            IsEnabled = isEnabled;
            MaxPctAtkBudget = Mathf.Max(0f, maxPctAtkBudget);
            MaxPctHpBudget = Mathf.Max(0f, maxPctHpBudget);
        }

        /// <summary>系统类型。</summary>
        public EStatSourceSystem System { get; }

        /// <summary>解锁所需已通关关卡 ID。</summary>
        public int UnlockLevelID { get; }

        /// <summary>当前版本是否已开放。</summary>
        public bool IsEnabled { get; }

        /// <summary>攻击百分比贡献预算上限。</summary>
        public float MaxPctAtkBudget { get; }

        /// <summary>血量百分比贡献预算上限。</summary>
        public float MaxPctHpBudget { get; }
    }

    /// <summary>
    /// 局外全系统合成后的玩家最终进局属性快照与综合战力。
    /// </summary>
    public readonly struct ComposedPlayerStats
    {
        /// <summary>
        /// 构造合成后的玩家进局属性快照。
        /// </summary>
        /// <param name="maxHp">合成后城墙最大生命。</param>
        /// <param name="atk">合成后基础攻击力。</param>
        /// <param name="attackSpeed">合成后基础攻速倍率。</param>
        /// <param name="defense">合成后城墙基础防御。</param>
        /// <param name="critRate">合成后暴击率。</param>
        /// <param name="critDamage">合成后暴击伤害倍率。</param>
        /// <param name="waveHealRatio">波间城墙自动回复比例。</param>
        /// <param name="combatPower">用于关卡推荐战力对比的综合战力评分。</param>
        public ComposedPlayerStats(
            float maxHp,
            float atk,
            float attackSpeed,
            float defense,
            float critRate,
            float critDamage,
            float waveHealRatio,
            int combatPower)
        {
            MaxHp = maxHp;
            Atk = atk;
            AttackSpeed = attackSpeed;
            Defense = defense;
            CritRate = critRate;
            CritDamage = critDamage;
            WaveHealRatio = waveHealRatio;
            CombatPower = combatPower;
        }

        /// <summary>合成后城墙最大生命值。</summary>
        public float MaxHp { get; }

        /// <summary>合成后玩家攻击力。</summary>
        public float Atk { get; }

        /// <summary>合成后攻速倍率。</summary>
        public float AttackSpeed { get; }

        /// <summary>合成后城墙防御力。</summary>
        public float Defense { get; }

        /// <summary>合成后暴击率。</summary>
        public float CritRate { get; }

        /// <summary>合成后暴击伤害倍率。</summary>
        public float CritDamage { get; }

        /// <summary>波间城墙回血比例。</summary>
        public float WaveHealRatio { get; }

        /// <summary>综合战力评分。</summary>
        public int CombatPower { get; }
    }

    /// <summary>
    /// 装备实例进局计算用的轻量只读视图（解耦存档模型与战斗属性合成器）。
    /// </summary>
    public readonly struct EquippedItemSnapshot
    {
        /// <summary>
        /// 构造单件已穿戴装备快照。
        /// </summary>
        /// <param name="config">装备配置记录。</param>
        /// <param name="level">当前强化等级（从 1 开始）。</param>
        /// <param name="ascendTier">当前升阶阶数（0~3）。</param>
        public EquippedItemSnapshot(EquipmentConfig config, int level, int ascendTier)
        {
            Config = config;
            Level = Mathf.Max(1, level);
            AscendTier = Mathf.Clamp(ascendTier, 0, 3);
        }

        /// <summary>装备配置引用（仅用于属性计算，不驻留战斗实体）。</summary>
        public EquipmentConfig Config { get; }

        /// <summary>装备当前等级。</summary>
        public int Level { get; }

        /// <summary>装备当前升阶数。</summary>
        public int AscendTier { get; }
    }

    /// <summary>
    /// 面向未来多系统扩展的局外属性统一合成器：按系统预算与解锁门槛校验后汇入唯一共享加法池，杜绝新系统打穿旧关卡。
    /// </summary>
    public sealed class PlayerStatComposer
    {
        private readonly Dictionary<EStatSourceSystem, SystemBudgetRule> m_budgetRules =
            new Dictionary<EStatSourceSystem, SystemBudgetRule>(); // 各扩展系统的解锁门槛与战力预算表。
        private readonly CombatBalanceCaps m_caps; // 全局硬上限参数。

        /// <summary>
        /// 使用指定平衡上限与可选系统预算表构造玩家属性合成器。
        /// </summary>
        /// <param name="caps">全局 5 乘区硬上限。</param>
        /// <param name="budgetConfigs">系统预算配置列表（可为空）。</param>
        public PlayerStatComposer(
            CombatBalanceCaps caps,
            IReadOnlyList<SystemPowerBudgetConfig> budgetConfigs = null)
        {
            m_caps = caps;
            if (budgetConfigs != null)
            {
                for (int index = 0; index < budgetConfigs.Count; index++)
                {
                    SystemPowerBudgetConfig row = budgetConfigs[index];
                    if (row == null)
                    {
                        continue;
                    }

                    m_budgetRules[row.System] = new SystemBudgetRule(
                        row.System,
                        row.UnlockLevelId,
                        row.IsEnabled,
                        row.MaxPctAtkBudget,
                        row.MaxPctHpBudget);
                }
            }
        }

        /// <summary>
        /// 按同级压制与阶梯交错公式计算单件装备在指定等级与阶数下的主属性值。
        /// </summary>
        /// <param name="config">装备配置记录。</param>
        /// <param name="level">装备等级（>=1）。</param>
        /// <param name="ascendTier">装备升阶数（0~3）。</param>
        /// <returns>计算后的主属性值。</returns>
        public static float CalculateEquipmentPrimaryValue(EquipmentConfig config, int level, int ascendTier)
        {
            if (config == null)
            {
                return 0f;
            }

            int clampedLevel = Mathf.Max(1, level);
            int clampedTier = Mathf.Clamp(ascendTier, 0, 3);
            float value = config.BaseValue + (clampedLevel - 1) * config.PerLevelValue;

            // 累加已突破阶数对应的升阶跃升数值。
            if (clampedTier >= 1)
            {
                value += config.Ascend1Bonus;
            }

            if (clampedTier >= 2)
            {
                value += config.Ascend2Bonus;
            }

            if (clampedTier >= 3)
            {
                value += config.Ascend3Bonus;
            }

            return value;
        }

        /// <summary>
        /// 获取单件装备在指定升阶数下激活的副属性数值。
        /// </summary>
        /// <param name="config">装备配置记录。</param>
        /// <param name="ascendTier">装备当前升阶数（0~3）。</param>
        /// <returns>副属性有效值；0 阶返回 0。</returns>
        public static float CalculateEquipmentSubValue(EquipmentConfig config, int ascendTier)
        {
            if (config == null || ascendTier <= 0)
            {
                return 0f;
            }

            if (ascendTier >= 3 && config.Ascend3SubValue > 0f)
            {
                return config.Ascend3SubValue;
            }

            if (ascendTier >= 2 && config.Ascend2SubValue > 0f)
            {
                return config.Ascend2SubValue;
            }

            return config.Ascend1SubValue;
        }

        /// <summary>
        /// 将玩家已穿戴的全部 6 槽装备汇总为一条 Equipment 来源的属性贡献快照。
        /// </summary>
        /// <param name="equippedItems">当前穿戴的装备列表。</param>
        /// <returns>归属于 EStatSourceSystem.Equipment 的统一贡献快照。</returns>
        public static StatSystemContribution BuildEquipmentContribution(
            IReadOnlyList<EquippedItemSnapshot> equippedItems)
        {
            if (equippedItems == null || equippedItems.Count == 0)
            {
                return new StatSystemContribution(EStatSourceSystem.Equipment);
            }

            float flatAtk = 0f;
            float flatMaxHp = 0f;
            float flatDefense = 0f;
            float pctAtk = 0f;
            float critRate = 0f;
            float critDamage = 0f;
            float attackSpeedBonus = 0f;
            float waveHealRatio = 0f;

            for (int index = 0; index < equippedItems.Count; index++)
            {
                EquippedItemSnapshot item = equippedItems[index];
                if (item.Config == null)
                {
                    continue;
                }

                float primaryValue = CalculateEquipmentPrimaryValue(item.Config, item.Level, item.AscendTier);
                if (item.Config.PrimaryAttr == EEquipmentPrimaryAttr.Atk)
                {
                    flatAtk += primaryValue;
                }
                else
                {
                    flatMaxHp += primaryValue;
                }

                float subValue = CalculateEquipmentSubValue(item.Config, item.AscendTier);
                if (subValue <= 0f)
                {
                    continue;
                }

                switch (item.Config.AscendSubAttr)
                {
                    case EEquipmentAscendAttr.WeaponPassive:
                        pctAtk += subValue;
                        break;
                    case EEquipmentAscendAttr.CritRate:
                        critRate += subValue;
                        break;
                    case EEquipmentAscendAttr.AttackSpeed:
                        attackSpeedBonus += subValue;
                        break;
                    case EEquipmentAscendAttr.Defense:
                        flatDefense += subValue;
                        break;
                    case EEquipmentAscendAttr.CritDamage:
                        critDamage += subValue;
                        break;
                    case EEquipmentAscendAttr.WaveHealRatio:
                        waveHealRatio += subValue;
                        break;
                }
            }

            return new StatSystemContribution(
                EStatSourceSystem.Equipment,
                flatAtk: flatAtk,
                flatMaxHp: flatMaxHp,
                flatDefense: flatDefense,
                pctAtk: pctAtk,
                critRate: critRate,
                critDamage: critDamage,
                attackSpeedBonus: attackSpeedBonus,
                waveHealRatio: waveHealRatio);
        }

        /// <summary>
        /// 汇总基础底座与全部合法解锁的局外系统贡献，输出最终进局属性（未来系统共享同一加法稀释池）。
        /// </summary>
        /// <param name="baseMaxHp">角色基础最大生命。</param>
        /// <param name="baseAtk">角色基础攻击力。</param>
        /// <param name="baseAttackSpeed">角色基础攻速倍率。</param>
        /// <param name="baseDefense">角色基础防御力。</param>
        /// <param name="baseCritRate">角色基础暴击率。</param>
        /// <param name="baseCritDamage">角色基础暴击伤害倍率。</param>
        /// <param name="highestClearedLevelID">玩家已通关的最高关卡 ID（用于未来系统章节解锁门禁）。</param>
        /// <param name="contributions">各局外系统贡献列表。</param>
        /// <returns>受预算与硬上限保护的最终进局属性快照。</returns>
        public ComposedPlayerStats Compose(
            float baseMaxHp,
            float baseAtk,
            float baseAttackSpeed,
            float baseDefense,
            float baseCritRate,
            float baseCritDamage,
            int highestClearedLevelID,
            IReadOnlyList<StatSystemContribution> contributions)
        {
            float totalFlatAtk = Mathf.Max(0f, baseAtk);
            float totalFlatHp = Mathf.Max(1f, baseMaxHp);
            float totalFlatDef = Mathf.Max(0f, baseDefense);
            float totalPctAtk = 0f;
            float totalPctHp = 0f;
            float totalCritRate = Mathf.Max(0f, baseCritRate);
            float totalCritDmg = Mathf.Max(1f, baseCritDamage);
            float totalAtkSpeedBonus = 0f;
            float totalWaveHealRatio = 0f;

            if (contributions != null)
            {
                for (int index = 0; index < contributions.Count; index++)
                {
                    StatSystemContribution entry = contributions[index];
                    float allowedPctAtk = entry.PctAtk;
                    float allowedPctHp = entry.PctMaxHp;

                    // 校验系统启用态、解锁关卡门槛与预算上限，防止未来新系统越权打穿前期关卡。
                    SystemBudgetRule rule;
                    if (m_budgetRules.TryGetValue(entry.System, out rule))
                    {
                        if (!rule.IsEnabled)
                        {
                            continue;
                        }

                        if (rule.UnlockLevelID > 0 && highestClearedLevelID < rule.UnlockLevelID)
                        {
                            continue;
                        }

                        allowedPctAtk = Mathf.Min(allowedPctAtk, rule.MaxPctAtkBudget);
                        allowedPctHp = Mathf.Min(allowedPctHp, rule.MaxPctHpBudget);
                    }

                    totalFlatAtk += entry.FlatAtk;
                    totalFlatHp += entry.FlatMaxHp;
                    totalFlatDef += entry.FlatDefense;
                    totalPctAtk += allowedPctAtk;
                    totalPctHp += allowedPctHp;
                    totalCritRate += entry.CritRate;
                    totalCritDmg += entry.CritDamage;
                    totalAtkSpeedBonus += entry.AttackSpeedBonus;
                    totalWaveHealRatio += entry.WaveHealRatio;
                }
            }

            // 所有局外系统共享同一加法稀释池：(Base + ΣFlat) * (1 + ΣPct)。
            float finalAtk = totalFlatAtk * (1f + totalPctAtk);
            float finalMaxHp = totalFlatHp * (1f + totalPctHp);
            float finalAtkSpeed = Mathf.Max(0.05f, baseAttackSpeed) *
                (1f + Mathf.Min(totalAtkSpeedBonus, m_caps.AttackSpeedBonusCap));
            float finalCritRate = Mathf.Clamp(totalCritRate, 0f, m_caps.CritRateCap);
            float finalCritDmg = Mathf.Clamp(totalCritDmg, 1.1f, m_caps.CritDamageCap);
            float finalWaveHeal = Mathf.Clamp(totalWaveHealRatio, 0f, 0.35f);

            // 综合战力评分：用于关卡推荐战力展示，攻守兼顾。
            float critExpect = 1f + finalCritRate * (finalCritDmg - 1f);
            float offenseScore = finalAtk * finalAtkSpeed * critExpect * 1.45f;
            float defenseScore = (finalMaxHp * 0.045f) + (totalFlatDef * 1.2f);
            int combatPower = Mathf.RoundToInt(offenseScore + defenseScore);

            return new ComposedPlayerStats(
                finalMaxHp,
                finalAtk,
                finalAtkSpeed,
                totalFlatDef,
                finalCritRate,
                finalCritDmg,
                finalWaveHeal,
                combatPower);
        }

        /// <summary>
        /// 将合成后的局外属性一次性写入进局玩家单位基础属性容器。
        /// </summary>
        /// <param name="playerUnit">进局玩家单位。</param>
        /// <param name="stats">合成后的最终属性快照。</param>
        public static void ApplyToPlayerUnit(PlayerUnit playerUnit, ComposedPlayerStats stats)
        {
            if (playerUnit == null)
            {
                return;
            }

            playerUnit.Attr.InitializeBaseValues(
                stats.MaxHp,
                stats.Atk,
                stats.AttackSpeed,
                stats.Defense,
                moveSpeed: 0f,
                critRate: stats.CritRate,
                critDamage: stats.CritDamage);
            playerUnit.WaveHealRatio = stats.WaveHealRatio;
        }
    }
}
