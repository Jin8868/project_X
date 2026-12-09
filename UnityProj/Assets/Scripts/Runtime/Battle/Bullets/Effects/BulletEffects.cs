using System;
using System.Collections.Generic;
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

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || bullet.Owner == null || hitTarget == null || !hitTarget.IsAlive)
            {
                return;
            }

            float damage = bullet.Owner.Attr.Get(EAttrType.Atk) * m_atkRatio;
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
        public AoeBulletEffect(
            float radius,
            float atkRatio,
            IBulletEffect[] subEffects,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            int artID)
        {
            m_radius = Mathf.Max(0.1f, radius);
            m_atkRatio = Mathf.Max(0f, atkRatio);
            m_subEffects = subEffects ?? Array.Empty<IBulletEffect>();
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
            m_artID = artID;
        }

        /// <inheritdoc/>
        public int ArtID => m_artID;

        /// <inheritdoc/>
        public void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (bullet == null || bullet.Owner == null || bullet.Simulation == null)
            {
                return;
            }

            // 命中/爆炸特效跟效果走，在落点或命中点触发一次范围表现。
            bullet.NotifyEffectTriggered(m_artID, impactPoint);

            bullet.Simulation.UnitManager.QueryEnemiesInRadius(
                bullet.Owner,
                impactPoint,
                m_radius,
                m_requiredTags,
                m_excludedTags,
                m_targetBuffer);

            float damage = m_atkRatio > 0f ? bullet.Owner.Attr.Get(EAttrType.Atk) * m_atkRatio : 0f;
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

            hitTarget.AddKnockbackIntent(pushDirection * m_distance);
            bullet.NotifyEffectTriggered(m_artID, hitTarget.Position);
        }
    }

    /// <summary>
    /// 命中挂 Buff 效果（ApplyBuff）：直接接通 BuffContainer.AddBuff，走完整叠层与免疫校验。
    /// </summary>
    public sealed class ApplyBuffBulletEffect : IBulletEffect
    {
        private readonly int m_buffID; // 目标 Buff ID。
        private readonly int m_stackCount; // 施加层数。
        private readonly int m_artID; // 特效美术配置 ID。

        /// <summary>
        /// 构造命中挂 Buff 效果。
        /// </summary>
        /// <param name="buffID">Buff 配置 ID。</param>
        /// <param name="stackCount">叠加层数。</param>
        /// <param name="artID">特效美术 ID。</param>
        public ApplyBuffBulletEffect(int buffID, int stackCount, int artID)
        {
            m_buffID = buffID;
            m_stackCount = Mathf.Max(1, stackCount);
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

            if (hitTarget.Buffs.AddBuff(m_buffID, bullet.Owner, m_stackCount))
            {
                bullet.NotifyEffectTriggered(m_artID, hitTarget.Position);
            }
        }
    }

    /// <summary>伤害效果强类型参数。</summary>
    public sealed class DamageEffectArgs
    {
        /// <summary>攻击力倍率。</summary>
        public float AtkRatio { get; set; }

        /// <summary>特效美术 ID。</summary>
        public int ArtID { get; set; }
    }

    /// <summary>伤害效果构建器。</summary>
    public sealed class DamageEffectBuilder : IBulletEffectBuilder<DamageEffectArgs>
    {
        /// <inheritdoc/>
        public DamageEffectArgs ParseArgs(BulletEffectBuildContext context)
        {
            float atkRatio = context.Args.GetOptionalFloat("atkRatio", 1f);
            if (atkRatio < 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 atkRatio 不能为负数。");
            }

            return new DamageEffectArgs { AtkRatio = atkRatio, ArtID = context.ArtID };
        }

        /// <inheritdoc/>
        public IBulletEffect Build(DamageEffectArgs args)
        {
            return new DamageBulletEffect(args.AtkRatio, args.ArtID);
        }
    }

    /// <summary>范围效果强类型参数。</summary>
    public sealed class AoeEffectArgs
    {
        /// <summary>范围半径。</summary>
        public float Radius { get; set; }

        /// <summary>攻击力倍率。</summary>
        public float AtkRatio { get; set; }

        /// <summary>递归子效果数组。</summary>
        public IBulletEffect[] SubEffects { get; set; }

        /// <summary>要求包含的标签掩码。</summary>
        public EUnitTag RequiredTags { get; set; }

        /// <summary>要求排除的标签掩码。</summary>
        public EUnitTag ExcludedTags { get; set; }

        /// <summary>爆炸特效美术 ID。</summary>
        public int ArtID { get; set; }
    }

    /// <summary>范围效果构建器（支持递归装配子效果，限制 AOE 嵌套深度不超过 1 层）。</summary>
    public sealed class AoeEffectBuilder : IBulletEffectBuilder<AoeEffectArgs>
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
        public AoeEffectArgs ParseArgs(BulletEffectBuildContext context)
        {
            if (context.Depth >= 1)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 禁止在 Aoe 子效果中再次嵌套 Aoe。");
            }

            float radius = context.Args.GetRequiredFloat("radius");
            if (radius <= 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 radius 必须大于 0。");
            }

            float atkRatio = context.Args.GetOptionalFloat("atkRatio", 0f);
            if (atkRatio < 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 atkRatio 不能为负数。");
            }

            string tagFilter = context.Args.GetOptionalString("tagFilter", string.Empty);
            EUnitTag requiredTags;
            EUnitTag excludedTags;
            UnitTagRegistry.ParseTagFilter(tagFilter, context.SourceContext, out requiredTags, out excludedTags);

            List<int> subEffectIDs = context.Args.GetOptionalIntList("effects");
            IBulletEffect[] subEffects = Array.Empty<IBulletEffect>();
            if (subEffectIDs.Count > 0)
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

            return new AoeEffectArgs
            {
                Radius = radius,
                AtkRatio = atkRatio,
                SubEffects = subEffects,
                RequiredTags = requiredTags,
                ExcludedTags = excludedTags,
                ArtID = context.ArtID,
            };
        }

        /// <inheritdoc/>
        public IBulletEffect Build(AoeEffectArgs args)
        {
            return new AoeBulletEffect(
                args.Radius,
                args.AtkRatio,
                args.SubEffects,
                args.RequiredTags,
                args.ExcludedTags,
                args.ArtID);
        }
    }

    /// <summary>击退效果强类型参数。</summary>
    public sealed class KnockbackEffectArgs
    {
        /// <summary>击退距离（单位）。</summary>
        public float Distance { get; set; }

        /// <summary>特效美术 ID。</summary>
        public int ArtID { get; set; }
    }

    /// <summary>击退效果构建器。</summary>
    public sealed class KnockbackEffectBuilder : IBulletEffectBuilder<KnockbackEffectArgs>
    {
        /// <inheritdoc/>
        public KnockbackEffectArgs ParseArgs(BulletEffectBuildContext context)
        {
            float distance = context.Args.GetRequiredFloat("distance");
            if (distance <= 0f)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 distance 必须大于 0。");
            }

            return new KnockbackEffectArgs { Distance = distance, ArtID = context.ArtID };
        }

        /// <inheritdoc/>
        public IBulletEffect Build(KnockbackEffectArgs args)
        {
            return new KnockbackBulletEffect(args.Distance, args.ArtID);
        }
    }

    /// <summary>挂 Buff 效果强类型参数。</summary>
    public sealed class ApplyBuffEffectArgs
    {
        /// <summary>Buff 配置 ID。</summary>
        public int BuffID { get; set; }

        /// <summary>施加层数。</summary>
        public int StackCount { get; set; }

        /// <summary>特效美术 ID。</summary>
        public int ArtID { get; set; }
    }

    /// <summary>挂 Buff 效果构建器。</summary>
    public sealed class ApplyBuffEffectBuilder : IBulletEffectBuilder<ApplyBuffEffectArgs>
    {
        /// <inheritdoc/>
        public ApplyBuffEffectArgs ParseArgs(BulletEffectBuildContext context)
        {
            int buffID = context.Args.GetRequiredInt("buffId");
            if (context.Repository != null && !context.Repository.TryGetBuffDefinition(buffID, out _))
            {
                throw new KeyNotFoundException(
                    $"[BulletEffect] {context.SourceContext} 引用了不存在的 buffId={buffID}。");
            }

            int stackCount = context.Args.GetOptionalInt("stackCount", 1);
            if (stackCount <= 0)
            {
                throw new FormatException($"[BulletEffect] {context.SourceContext} 的 stackCount 必须大于 0。");
            }

            return new ApplyBuffEffectArgs
            {
                BuffID = buffID,
                StackCount = stackCount,
                ArtID = context.ArtID,
            };
        }

        /// <inheritdoc/>
        public IBulletEffect Build(ApplyBuffEffectArgs args)
        {
            return new ApplyBuffBulletEffect(args.BuffID, args.StackCount, args.ArtID);
        }
    }
}
