using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 单体伤害效果（Damage）：取发射者合成后 Atk × atkRatio，走目标 TakeDamage 统一伤害流水线。
    /// </summary>
    public sealed class DamageBulletEffect : IBulletEffect
    {
        private readonly float m_atkRatio; // 攻击力倍率。
        private readonly int m_artID; // 命中特效美术配置 ID。

        /// <summary>
        /// 构造单体伤害效果。
        /// </summary>
        /// <param name="atkRatio">攻击力倍率。</param>
        /// <param name="artID">特效美术 ID。</param>
        public DamageBulletEffect(float atkRatio, int artID)
        {
            m_atkRatio = Mathf.Max(0f, atkRatio);
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <summary>获取单体攻击力倍率（供子弹计算主伤害倍率）。</summary>
        public float AtkRatio => m_atkRatio;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || bullet.Owner == null || hitTarget == null || !hitTarget.IsAlive)
            {
                return;
            }

            float damage = bullet.Owner.Attr.Get(EAttrType.Atk) * m_atkRatio * bullet.DamageScale;
            if (damage > 0f)
            {
                hitTarget.TakeDamage(bullet.Owner, damage);
            }

            bullet.NotifyEffectTriggered(m_artID, impactPoint);
        }
    }

    /// <summary>
    /// 范围结算效果（Aoe）：在命中或落点按半径与 tagFilter 圈选敌方单位，结算范围伤害并递归执行子效果列表。
    /// </summary>
    public sealed class AoeBulletEffect : IBulletEffect
    {
        private readonly float m_radius; // 爆炸范围半径。
        private readonly float m_atkRatio; // 范围伤害攻击倍率（可为 0 仅执行子效果）。
        private readonly bool m_scaleByBulletRatio; // 是否跟随子弹主伤害倍率折算，避免多发武器超模。
        private readonly IBulletEffect[] m_subEffects; // 递归子效果数组（深度限制 <= 1）。
        private readonly EUnitTag m_requiredTags; // 要求目标包含的标签掩码。
        private readonly EUnitTag m_excludedTags; // 要求目标排除的标签掩码（如 !boss）。
        private readonly int m_artID; // 爆炸特效美术配置 ID。
        private readonly List<CombatUnitBase> m_targetBuffer = new List<CombatUnitBase>(); // 零分配范围查询复用缓冲。

        /// <summary>
        /// 构造范围结算效果。
        /// </summary>
        /// <param name="radius">范围半径。</param>
        /// <param name="atkRatio">范围伤害倍率。</param>
        /// <param name="subEffects">对范围内每个目标递归执行的子效果列表。</param>
        /// <param name="requiredTags">要求包含的标签掩码。</param>
        /// <param name="excludedTags">要求排除的标签掩码。</param>
        /// <param name="artID">爆炸特效美术 ID。</param>
        /// <param name="scaleByBulletRatio">是否按子弹主倍率折算范围伤害。</param>
        public AoeBulletEffect(
            float radius,
            float atkRatio,
            IBulletEffect[] subEffects,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            int artID,
            bool scaleByBulletRatio = false)
        {
            m_radius = Mathf.Max(0.1f, radius);
            m_atkRatio = Mathf.Max(0f, atkRatio);
            m_scaleByBulletRatio = scaleByBulletRatio;
            m_subEffects = subEffects ?? Array.Empty<IBulletEffect>();
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <summary>获取范围伤害倍率。</summary>
        public float AtkRatio => m_atkRatio;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || bullet.Owner == null || bullet.Simulation == null)
            {
                return;
            }

            // 紫·烈焰榴弹炮(Weapon 6 / Bullet 106) 升阶机制强化：1阶爆炸半径+25%，2阶爆炸伤害+20%。
            float effectiveRadius = m_radius;
            float tierDamageMultiplier = 1f;
            PlayerUnit playerOwner = bullet.Owner as PlayerUnit;
            if (playerOwner != null && bullet.BulletConfigID == 106)
            {
                int flameTier = playerOwner.GetActiveWeaponAscendTier(6);
                if (flameTier >= 1)
                {
                    effectiveRadius *= 1.25f;
                }

                if (flameTier >= 2)
                {
                    tierDamageMultiplier = 1.20f;
                }
            }

            // 命中/爆炸特效跟效果走，在落点或命中点触发一次范围表现。
            bullet.NotifyEffectTriggered(m_artID, impactPoint);

            bullet.Simulation.UnitManager.QueryEnemiesInRadius(
                bullet.Owner,
                impactPoint,
                effectiveRadius,
                m_requiredTags,
                m_excludedTags,
                m_targetBuffer);

            float bulletFactor = m_scaleByBulletRatio ? bullet.PrimaryDamageRatio : 1f;
            float damage = m_atkRatio > 0f
                ? bullet.Owner.Attr.Get(EAttrType.Atk) * m_atkRatio * tierDamageMultiplier *
                    bulletFactor * bullet.DamageScale
                : 0f;
            int targetCount = m_targetBuffer.Count;
            for (int index = 0; index < targetCount; index++)
            {
                CombatUnitBase candidate = m_targetBuffer[index];
                if (!candidate.IsAlive)
                {
                    continue;
                }

                if (damage > 0f)
                {
                    candidate.TakeDamage(bullet.Owner, damage);
                }

                // 范围内每个存活目标依次执行递归子效果（如爆炸附带击退或挂 Buff）。
                for (int subIndex = 0; subIndex < m_subEffects.Length; subIndex++)
                {
                    if (!candidate.IsAlive)
                    {
                        break;
                    }

                    m_subEffects[subIndex].Apply(bullet, candidate, impactPoint);
                }
            }

            m_targetBuffer.Clear();

            // 紫·烈焰榴弹炮 3 阶觉醒：榴弹爆裂后在落点残留 3 秒持续灼烧焦土圈。
            if (playerOwner != null && bullet.BulletConfigID == 106)
            {
                bullet.Simulation.AwakeningSystem.NotifyFlameGrenadeExploded(playerOwner, impactPoint);
            }
        }
    }

    /// <summary>
    /// 击退效果（Knockback）：写入目标移动意图（AddKnockbackIntent），绝不直接篡改目标坐标。
    /// </summary>
    public sealed class KnockbackBulletEffect : IBulletEffect
    {
        private readonly float m_distance; // 击退位移距离（单位）。
        private readonly int m_artID; // 击退特效美术配置 ID。

        /// <summary>
        /// 构造击退效果。
        /// </summary>
        /// <param name="distance">击退距离。</param>
        /// <param name="artID">特效美术 ID。</param>
        public KnockbackBulletEffect(float distance, int artID)
        {
            m_distance = Mathf.Max(0f, distance);
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || hitTarget == null || !hitTarget.IsAlive || m_distance <= 0f)
            {
                return;
            }

            Vector2 pushDirection;
            if (bullet.Mover != null && !bullet.Mover.UsesCollisionSweep)
            {
                // 抛物线爆炸类击退按落点向外径向推开；与落点重合时回退飞行方向。
                Vector2 radial = hitTarget.Position - impactPoint;
                pushDirection = radial.sqrMagnitude > 0.0001f ? radial.normalized : bullet.Direction;
            }
            else
            {
                pushDirection = bullet.Direction;
            }

            // 紫·超导弹簧 3 阶觉醒：强化玩家子弹击退距离 +35%。
            float effectiveDistance = m_distance;
            PlayerUnit playerOwner = bullet.Owner as PlayerUnit;
            if (playerOwner != null && playerOwner.HasAwakening(EEquipmentAwakeningFlags.SpringWaveBoost))
            {
                effectiveDistance *= 1.35f;
            }

            hitTarget.AddKnockbackIntent(pushDirection * effectiveDistance);
            bullet.NotifyEffectTriggered(m_artID, hitTarget.Position);
        }
    }

    /// <summary>
    /// 命中挂 Buff 效果（ApplyBuff）：支持基础触发概率与武器 proc_rate 折算，走完整叠层与免疫校验。
    /// </summary>
    public sealed class ApplyBuffBulletEffect : IBulletEffect
    {
        private const int FREEZEBUFFID = 307; // 极寒冰冻 Buff ID（Boss 免疫时转强力减速）。
        private const int BOSSSLOWFALLBACKBUFFID = 105; // Boss 免疫硬控时的强力减速回退 Buff ID。
        private const int SLOWLV1BUFFID = 306; // 霜寒蔓延 1 级周围减速 Buff ID。
        private const int SLOWLV2BUFFID = 334; // 霜寒蔓延 2 级周围减速 Buff ID。

        private readonly int m_buffID; // 目标 Buff ID。
        private readonly int m_stackCount; // 施加层数。
        private readonly float m_chance; // 基础触发概率（0~1）。
        private readonly bool m_useProcRate; // 是否乘以武器触发系数 proc_rate。
        private readonly int m_artID; // 特效美术配置 ID。
        private readonly List<CombatUnitBase> m_spreadBuffer =
            new List<CombatUnitBase>(16); // 霜寒蔓延范围减速复用缓冲。

        /// <summary>
        /// 构造命中挂 Buff 效果。
        /// </summary>
        /// <param name="buffID">Buff 配置 ID。</param>
        /// <param name="stackCount">叠加层数。</param>
        /// <param name="artID">特效美术 ID。</param>
        /// <param name="chance">基础触发概率（0~1，默认 1）。</param>
        /// <param name="useProcRate">是否乘武器触发系数（默认 false）。</param>
        public ApplyBuffBulletEffect(
            int buffID,
            int stackCount,
            int artID,
            float chance = 1f,
            bool useProcRate = false)
        {
            m_buffID = buffID;
            m_stackCount = Mathf.Max(1, stackCount);
            m_chance = Mathf.Clamp01(chance);
            m_useProcRate = useProcRate;
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || hitTarget == null || !hitTarget.IsAlive)
            {
                return;
            }

            float effectiveChance = m_useProcRate ? Mathf.Clamp01(m_chance * bullet.ProcRate) : m_chance;
            int effectiveStacks = m_stackCount;
            PlayerUnit playerOwner = bullet.Owner as PlayerUnit;
            int frostSpreadLevel = 0;
            if (playerOwner != null)
            {
                // 紫·寒霜水晶炮(Weapon 7 / Bullet 107) 2阶+：冰冻触发概率提升 60%（20% → 32%）。
                if (bullet.BulletConfigID == 107 && m_buffID == FREEZEBUFFID &&
                    playerOwner.GetActiveWeaponAscendTier(7) >= 2)
                {
                    effectiveChance = Mathf.Clamp01(effectiveChance * 1.6f);
                }

                // 霜寒蔓延：同步放大紫·寒霜水晶炮与冰霜十字弩自身的冰冻触发率，加速 3 阶全屏冰环充能。
                if (m_buffID == FREEZEBUFFID)
                {
                    frostSpreadLevel = Mathf.RoundToInt(
                        playerOwner.Buffs.GetAdditiveBonus(EBuffAttr.FrostSpreadLevel));
                    if (frostSpreadLevel > 0)
                    {
                        effectiveChance = Mathf.Clamp01(
                            effectiveChance + Mathf.Min(frostSpreadLevel, 2) * 0.08f);
                    }
                }

                // 紫·烈焰榴弹炮(Weapon 6 / Bullet 106) 2阶+：灼烧层数 +1。
                if (bullet.BulletConfigID == 106 && m_buffID == 301 &&
                    playerOwner.GetActiveWeaponAscendTier(6) >= 2)
                {
                    effectiveStacks += 1;
                }
            }

            if (effectiveChance < 1f)
            {
                float roll = bullet.Simulation != null
                    ? bullet.Simulation.NextRandomFloat()
                    : UnityEngine.Random.value;
                if (roll >= effectiveChance)
                {
                    return;
                }
            }

            // 若目标免疫冰冻硬控（如 Boss），冰冻 Buff 自动降级为强力减速，保证寒冰流对 Boss 仍有收益。
            int targetBuffID = (m_buffID == FREEZEBUFFID && hitTarget.HasTag(EUnitTag.StunImmune))
                ? BOSSSLOWFALLBACKBUFFID
                : m_buffID;

            if (hitTarget.Buffs.AddBuff(targetBuffID, bullet.Owner, effectiveStacks))
            {
                bullet.NotifyEffectTriggered(m_artID, hitTarget.Position);
                if (m_buffID == FREEZEBUFFID && playerOwner != null && bullet.Simulation != null)
                {
                    if (frostSpreadLevel > 0)
                    {
                        ApplyFrostSpreadSlow(bullet, hitTarget, frostSpreadLevel);
                    }

                    bullet.Simulation.AwakeningSystem.NotifyEnemyFrozen(playerOwner);
                }
            }
        }

        private void ApplyFrostSpreadSlow(Bullet bullet, CombatUnitBase centerTarget, int spreadLevel)
        {
            float spreadRadius = 2.2f + Mathf.Min(spreadLevel, 2) * 0.4f;
            int slowID = spreadLevel >= 2 ? SLOWLV2BUFFID : SLOWLV1BUFFID;
            m_spreadBuffer.Clear();
            bullet.Simulation.UnitManager.QueryEnemiesInRadius(
                bullet.Owner,
                centerTarget.Position,
                spreadRadius,
                EUnitTag.None,
                EUnitTag.None,
                m_spreadBuffer);

            for (int index = 0; index < m_spreadBuffer.Count; index++)
            {
                CombatUnitBase nearby = m_spreadBuffer[index];
                if (nearby != null && nearby != centerTarget && nearby.IsAlive)
                {
                    nearby.Buffs.AddBuff(slowID, bullet.Owner, 1);
                }
            }

            m_spreadBuffer.Clear();
        }
    }

    /// <summary>
    /// 连锁闪电效果（ChainLightning）：命中目标后在半径内依次弹射最多 maxTargets 名未重复敌人，支持每跳衰减与主弹倍率折算。
    /// </summary>
    public sealed class ChainLightningBulletEffect : IBulletEffect
    {
        private const int VULNLV1BUFFID = 305; // 感电易伤 1 级 Buff ID。
        private const int VULNLV2BUFFID = 332; // 感电易伤 2 级 Buff ID。

        private readonly int m_maxTargets; // 命中后最大额外弹射目标数。
        private readonly float m_chainRadius; // 单次弹射搜索半径。
        private readonly float m_atkRatio; // 首跳伤害倍率。
        private readonly float m_damageDecay; // 每跳伤害衰减系数（0~1）。
        private readonly bool m_scaleByBulletRatio; // 是否乘主弹伤害倍率。
        private readonly EUnitTag m_requiredTags; // 要求包含的标签掩码。
        private readonly EUnitTag m_excludedTags; // 要求排除的标签掩码。
        private readonly int m_artID; // 闪电特效美术配置 ID。
        private readonly List<CombatUnitBase> m_queryBuffer =
            new List<CombatUnitBase>(16); // 范围查询复用缓冲。
        private readonly List<CombatUnitBase> m_visitedBuffer =
            new List<CombatUnitBase>(8); // 单次闪电链去重缓冲。

        /// <summary>
        /// 构造连锁闪电子弹效果。
        /// </summary>
        /// <param name="maxTargets">最大弹射目标数。</param>
        /// <param name="chainRadius">单跳搜索半径。</param>
        /// <param name="atkRatio">首跳伤害倍率。</param>
        /// <param name="damageDecay">每跳衰减系数。</param>
        /// <param name="scaleByBulletRatio">是否按子弹主倍率折算。</param>
        /// <param name="requiredTags">要求包含标签。</param>
        /// <param name="excludedTags">要求排除标签。</param>
        /// <param name="artID">特效美术 ID。</param>
        public ChainLightningBulletEffect(
            int maxTargets,
            float chainRadius,
            float atkRatio,
            float damageDecay,
            bool scaleByBulletRatio,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            int artID)
        {
            m_maxTargets = Mathf.Max(1, maxTargets);
            m_chainRadius = Mathf.Max(0.5f, chainRadius);
            m_atkRatio = Mathf.Max(0f, atkRatio);
            m_damageDecay = Mathf.Clamp(damageDecay, 0.1f, 1f);
            m_scaleByBulletRatio = scaleByBulletRatio;
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || bullet.Owner == null || bullet.Simulation == null || m_atkRatio <= 0f)
            {
                return;
            }

            m_visitedBuffer.Clear();
            if (hitTarget != null)
            {
                m_visitedBuffer.Add(hitTarget);
            }

            // 紫·电磁脉冲炮(Weapon 5 / Bullet 105) 升阶强化，并同步叠加高压传导跳数与感电易伤联动。
            int effectiveMaxTargets = m_maxTargets;
            float effectiveRadius = m_chainRadius;
            float tierArcScale = 1f;
            int lightningVulnLevel = 0;
            PlayerUnit playerOwner = bullet.Owner as PlayerUnit;
            if (playerOwner != null)
            {
                if (bullet.BulletConfigID == 105)
                {
                    int emTier = playerOwner.GetActiveWeaponAscendTier(5);
                    if (emTier >= 1)
                    {
                        effectiveMaxTargets += 1;
                    }

                    if (emTier >= 2)
                    {
                        tierArcScale = 1.20f;
                    }
                }

                int bonusJumps = Mathf.RoundToInt(
                    playerOwner.Buffs.GetAdditiveBonus(EBuffAttr.LightningBonusJumps));
                if (bonusJumps > 0)
                {
                    effectiveMaxTargets += bonusJumps;
                    effectiveRadius += 0.8f;
                }

                lightningVulnLevel = Mathf.RoundToInt(
                    playerOwner.Buffs.GetAdditiveBonus(EBuffAttr.LightningVulnLevel));
            }

            float bulletFactor = m_scaleByBulletRatio ? bullet.PrimaryDamageRatio : 1f;
            float currentDamage = bullet.Owner.Attr.Get(EAttrType.Atk) * m_atkRatio * tierArcScale *
                bulletFactor * bullet.DamageScale;
            Vector2 currentOrigin = hitTarget != null ? hitTarget.Position : impactPoint;

            for (int jump = 0; jump < effectiveMaxTargets; jump++)
            {
                m_queryBuffer.Clear();
                bullet.Simulation.UnitManager.QueryEnemiesInRadius(
                    bullet.Owner,
                    currentOrigin,
                    effectiveRadius,
                    m_requiredTags,
                    m_excludedTags,
                    m_queryBuffer);

                CombatUnitBase nextTarget = null;
                float bestDistSq = float.MaxValue;
                for (int index = 0; index < m_queryBuffer.Count; index++)
                {
                    CombatUnitBase candidate = m_queryBuffer[index];
                    if (!candidate.IsAlive || m_visitedBuffer.Contains(candidate))
                    {
                        continue;
                    }

                    float distSq = (candidate.Position - currentOrigin).sqrMagnitude;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        nextTarget = candidate;
                    }
                }

                if (nextTarget == null)
                {
                    break;
                }

                m_visitedBuffer.Add(nextTarget);
                nextTarget.TakeDamage(bullet.Owner, currentDamage);
                if (lightningVulnLevel > 0 && nextTarget.IsAlive)
                {
                    int vulnID = lightningVulnLevel >= 2 ? VULNLV2BUFFID : VULNLV1BUFFID;
                    nextTarget.Buffs.AddBuff(vulnID, bullet.Owner, 1);
                }

                bullet.NotifyChainLightningArc(currentOrigin, nextTarget.Position);
                bullet.NotifyEffectTriggered(m_artID, nextTarget.Position);
                currentOrigin = nextTarget.Position;
                currentDamage *= m_damageDecay;
            }

            m_queryBuffer.Clear();
            m_visitedBuffer.Clear();
        }
    }

    /// <summary>伤害效果强类型配置构建器（直接消费 Luban 多态 DamageBulletEffectConfig，零字符串解析）。</summary>
    public sealed class DamageEffectBuilder : IBulletEffectBuilder<DamageBulletEffectConfig>
    {
        /// <inheritdoc/>
        public IBulletEffect Build(DamageBulletEffectConfig config, BulletEffectBuildContext context)
        {
            if (config.AtkRatio < 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 atk_ratio 不能为负数。");
            }

            return new DamageBulletEffect(config.AtkRatio, config.ArtId);
        }
    }

    /// <summary>范围效果强类型配置构建器（直接消费 Luban 多态 AoeBulletEffectConfig，支持深度 &lt;= 1 递归）。</summary>
    public sealed class AoeEffectBuilder : IBulletEffectBuilder<AoeBulletEffectConfig>
    {
        private readonly BulletEffectFactory m_effectFactory; // 递归装配子效果用的效果工厂。

        /// <summary>
        /// 构造范围效果构建器。
        /// </summary>
        /// <param name="effectFactory">子弹效果工厂。</param>
        public AoeEffectBuilder(BulletEffectFactory effectFactory)
        {
            m_effectFactory = effectFactory ?? throw new ArgumentNullException(nameof(effectFactory));
        }

        /// <inheritdoc/>
        public IBulletEffect Build(AoeBulletEffectConfig config, BulletEffectBuildContext context)
        {
            if (context.Depth >= 1)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 禁止在 Aoe 子效果中再次嵌套 Aoe。");
            }

            if (config.Radius <= 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 radius 必须大于 0。");
            }

            if (config.AtkRatio < 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 atk_ratio 不能为负数。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            List<int> subEffectIDs = config.SubEffects;
            IBulletEffect[] subEffects = Array.Empty<IBulletEffect>();
            if (subEffectIDs != null && subEffectIDs.Count > 0)
            {
                subEffects = new IBulletEffect[subEffectIDs.Count];
                for (int index = 0; index < subEffectIDs.Count; index++)
                {
                    subEffects[index] = m_effectFactory.CreateByID(
                        subEffectIDs[index],
                        context.Repository,
                        context.Depth + 1,
                        context.SourceContext);
                }
            }

            return new AoeBulletEffect(
                config.Radius,
                config.AtkRatio,
                subEffects,
                requiredTags,
                excludedTags,
                config.ArtId,
                config.ScaleByBulletRatio);
        }
    }

    /// <summary>击退效果强类型配置构建器（直接消费 Luban 多态 KnockbackBulletEffectConfig）。</summary>
    public sealed class KnockbackEffectBuilder : IBulletEffectBuilder<KnockbackBulletEffectConfig>
    {
        /// <inheritdoc/>
        public IBulletEffect Build(KnockbackBulletEffectConfig config, BulletEffectBuildContext context)
        {
            if (config.Distance <= 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 distance 必须大于 0。");
            }

            return new KnockbackBulletEffect(config.Distance, config.ArtId);
        }
    }

    /// <summary>挂 Buff 效果强类型配置构建器（直接消费 Luban 多态 ApplyBuffBulletEffectConfig）。</summary>
    public sealed class ApplyBuffEffectBuilder : IBulletEffectBuilder<ApplyBuffBulletEffectConfig>
    {
        /// <inheritdoc/>
        public IBulletEffect Build(ApplyBuffBulletEffectConfig config, BulletEffectBuildContext context)
        {
            if (context.Repository != null && !context.Repository.TryGetBuffDefinition(config.BuffId, out _))
            {
                throw new KeyNotFoundException(
                    $"[BulletEffect] {context.SourceContext} 引用了不存在的 buff_id={config.BuffId}。");
            }

            if (config.StackCount <= 0)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 stack_count 必须大于 0。");
            }

            if (config.Chance < 0f || config.Chance > 1f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 chance 必须在 [0, 1] 内。");
            }

            return new ApplyBuffBulletEffect(
                config.BuffId,
                config.StackCount,
                config.ArtId,
                config.Chance,
                config.UseProcRate);
        }
    }

    /// <summary>连锁闪电效果强类型配置构建器（直接消费 Luban 多态 ChainLightningBulletEffectConfig）。</summary>
    public sealed class ChainLightningEffectBuilder : IBulletEffectBuilder<ChainLightningBulletEffectConfig>
    {
        /// <inheritdoc/>
        public IBulletEffect Build(ChainLightningBulletEffectConfig config, BulletEffectBuildContext context)
        {
            if (config.MaxTargets <= 0)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 max_targets 必须大于 0。");
            }

            if (config.ChainRadius <= 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 chain_radius 必须大于 0。");
            }

            if (config.AtkRatio < 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 atk_ratio 不能为负数。");
            }

            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(
                config.TagFilter,
                context.SourceContext,
                out requiredTags,
                out excludedTags);

            return new ChainLightningBulletEffect(
                config.MaxTargets,
                config.ChainRadius,
                config.AtkRatio,
                config.DamageDecay,
                config.ScaleByBulletRatio,
                requiredTags,
                excludedTags,
                config.ArtId);
        }
    }
}
