using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 纯 C# 子弹逻辑对象：由 Mover + HitType + Effects 三类组件纯组合装配，无子弹子类，不进入 UnitRegistry。
    /// </summary>
    public sealed class Bullet : LifecycleEntity
    {
        private const float DEFAULTBOUNDLIMIT = 25f; // 默认战场边界绝对值上限（超出自动回收）。
        private const float EXTRAPIERCEDAMAGERETENTION = 0.85f; // 贯穿弹芯额外穿透后的伤害保留系数。
        private const int EXPLOSIONFXARTID = 3002; // 局内高爆弹头爆炸特效美术 ID。
        private const int LIGHTNINGFXARTID = 3005; // 局内连锁闪电电弧特效美术 ID。
        private const int FREEZEFXARTID = 3006; // 局内极寒冰冻特效美术 ID。
        private const int BURNFXARTID = 3007; // 局内烈焰燃烧特效美术 ID。
        private const int ARMORBREAKFXARTID = 3008; // 局内破甲酸液特效美术 ID。
        private const int SLOWFXARTID = 3009; // 局内粘液迟缓特效美术 ID。
        private const int VULNFXARTID = 3004; // 局内弱点易伤特效美术 ID。
        private const int BURNBUFFID = 301; // 灼烧 1 级目标 Buff ID（20% 攻/秒）。
        private const int BURNLV2BUFFID = 330; // 灼烧 2 级目标 Buff ID（30% 攻/秒）。
        private const int BURNLV3BUFFID = 331; // 灼烧 3 级目标 Buff ID（40% 攻/秒）。
        private const int ARMORBREAKLV1BUFFID = 302; // 破甲 1 级 Buff ID（-30% 防）。
        private const int ARMORBREAKLV2BUFFID = 303; // 破甲 2 级 Buff ID（-45% 防）。
        private const int ARMORBREAKLV3BUFFID = 304; // 破甲 3 级 Buff ID（-60% 防）。
        private const int VULNBUFFID = 305; // 弱点易伤 1 级目标 Buff ID（+20% 易伤）。
        private const int VULNLV2BUFFID = 332; // 弱点易伤 2 级目标 Buff ID（+30% 易伤）。
        private const int VULNLV3BUFFID = 333; // 弱点易伤 3 级目标 Buff ID（+40% 易伤）。
        private const int SLOWBUFFID = 306; // 粘液迟缓 1 级目标 Buff ID（-20% 移速）。
        private const int SLOWLV2BUFFID = 334; // 粘液迟缓 2 级目标 Buff ID（-30% 移速）。
        private const int SLOWLV3BUFFID = 335; // 粘液迟缓 3 级目标 Buff ID（-40% 移速）。
        private const int FREEZEBUFFID = 307; // 极寒冰冻 1 级目标 Buff ID（1.5 秒）。
        private const int FREEZELV2BUFFID = 336; // 极寒冰冻 2 级目标 Buff ID（1.8 秒）。
        private const int FREEZELV3BUFFID = 337; // 极寒冰冻 3 级目标 Buff ID（2.0 秒）。
        private const int BOSSFREEZESLOWBUFFID = 105; // Boss 免疫硬控时的强力减速回退 Buff ID。

        private readonly List<CombatUnitBase> m_extraPierceVisited =
            new List<CombatUnitBase>(4); // 局内额外穿透已命中目标缓存（复用防 GC）。
        private readonly List<CombatUnitBase> m_augmentTargetBuffer =
            new List<CombatUnitBase>(16); // 局内爆炸/闪电链附加效果查询缓存（复用防 GC）。
        private readonly List<CombatUnitBase> m_chainVisitedBuffer =
            new List<CombatUnitBase>(8); // 局内闪电链单次弹射去重缓存（复用防 GC）。

        private int m_bulletConfigID; // 来源子弹配置 ID（同时作为分池键）。
        private int m_artID; // 弹体自身美术配置 ID（不含命中/爆炸特效）。
        private float m_radius = 0.25f; // 子弹逻辑碰撞半径。
        private float m_primaryDamageRatio = 1f; // 本子弹主伤害倍率（供爆炸/闪电链折算，防多发武器超模）。
        private IBulletMover m_mover; // 飞行轨迹组件。
        private IBulletHitType m_hitType; // 命中与穿透判定组件。
        private IBulletEffect[] m_effects; // 命中后按配置顺序执行的效果数组。

        private BattleSimulation m_simulation; // 所属纯 C# 战斗世界。
        private BulletManager m_manager; // 所属子弹池与调度管理器。
        private CombatUnitBase m_owner; // 发射者单位引用。
        private CombatUnitBase m_target; // 可选锁定目标引用（供追踪弹使用）。
        private Vector2 m_prevPosition; // 上一逻辑步起点坐标（供扫掠线段防隧穿检测）。
        private Vector2 m_position; // 当前逻辑坐标。
        private Vector2 m_direction; // 当前归一化飞行方向。
        private Vector2 m_targetPoint; // 固定落点坐标（供抛物线弹使用）。
        private float m_visualHeight; // 抛物线视觉拱起高度（仅表现层读取）。
        private float m_procRate = 1f; // 本发子弹携带的武器特效触发系数（防止多发武器永冻超模）。
        private float m_damageScale = 1f; // 本发子弹伤害缩放系数（多重连射衰减与额外穿透衰减）。
        private int m_extraPierceRemaining; // 局内三选一赋予的剩余额外穿透次数。
        private bool m_allowPlayerAugments; // 是否触发玩家局内三选一子弹附加特效（主武器子弹为 true）。
        private EUnitTag m_requiredTags; // 命中过滤要求包含的标签掩码。
        private EUnitTag m_excludedTags; // 命中过滤要求排除的标签掩码。
        private int m_runtimeInstanceID; // 运行时唯一实例编号。

        /// <summary>获取运行时实例唯一编号。</summary>
        public int RuntimeInstanceID
        {
            get => m_runtimeInstanceID;
            internal set => m_runtimeInstanceID = value;
        }

        /// <summary>获取来源子弹配置 ID。</summary>
        public int BulletConfigID => m_bulletConfigID;

        /// <summary>获取弹体美术配置 ID。</summary>
        public int ArtID => m_artID;

        /// <summary>获取子弹碰撞半径。</summary>
        public float Radius => m_radius;

        /// <summary>获取所属战斗世界。</summary>
        public BattleSimulation Simulation => m_simulation;

        /// <summary>获取发射者单位。</summary>
        public CombatUnitBase Owner => m_owner;

        /// <summary>获取当前追踪目标单位（可能为空或已死亡）。</summary>
        public CombatUnitBase Target => m_target;

        /// <summary>获取上一逻辑步起点坐标。</summary>
        public Vector2 PrevPosition => m_prevPosition;

        /// <summary>获取或设置当前逻辑坐标。</summary>
        public Vector2 Position
        {
            get => m_position;
            set => m_position = value;
        }

        /// <summary>获取或设置当前归一化飞行方向。</summary>
        public Vector2 Direction
        {
            get => m_direction;
            set => m_direction = value.sqrMagnitude > 0.0001f ? value.normalized : Vector2.up;
        }

        /// <summary>获取发射时锁定的目标落点坐标。</summary>
        public Vector2 TargetPoint => m_targetPoint;

        /// <summary>获取或设置抛物线视觉拱起高度（供表现层叠加 Y 轴偏移）。</summary>
        public float VisualHeight
        {
            get => m_visualHeight;
            set => m_visualHeight = value;
        }

        /// <summary>获取命中过滤要求包含的标签掩码。</summary>
        public EUnitTag RequiredTags => m_requiredTags;

        /// <summary>获取命中过滤要求排除的标签掩码。</summary>
        public EUnitTag ExcludedTags => m_excludedTags;

        /// <summary>获取子弹主伤害倍率（供附属爆炸/闪电链折算，保证多发与单发武器特效 DPS 公平）。</summary>
        public float PrimaryDamageRatio => m_primaryDamageRatio;

        /// <summary>获取本发子弹携带的武器概率触发系数（如加特林 0.25 / 水枪 1.0 / 狙击 1.5）。</summary>
        public float ProcRate => m_procRate;

        /// <summary>获取本发子弹的伤害缩放系数（含多重连射衰减与穿透衰减）。</summary>
        public float DamageScale => m_damageScale;

        /// <summary>获取当前装配的轨迹组件。</summary>
        public IBulletMover Mover => m_mover;

        /// <summary>获取当前装配的命中类型组件。</summary>
        public IBulletHitType HitType => m_hitType;

        /// <summary>获取当前装配的效果组件只读数组。</summary>
        public IBulletEffect[] Effects => m_effects;

        /// <summary>
        /// 首次构造后由工厂执行一次组件装配（Init 阶段，只调用一次）。
        /// </summary>
        /// <param name="bulletConfigID">子弹配置 ID。</param>
        /// <param name="artID">弹体美术 ID。</param>
        /// <param name="radius">碰撞半径。</param>
        /// <param name="mover">飞行轨迹组件。</param>
        /// <param name="hitType">命中类型组件。</param>
        /// <param name="effects">命中效果数组。</param>
        /// <exception cref="ArgumentNullException">轨迹或命中组件为空时抛出。</exception>
        public void InitBlueprint(
            int bulletConfigID,
            int artID,
            float radius,
            IBulletMover mover,
            IBulletHitType hitType,
            IBulletEffect[] effects)
        {
            m_bulletConfigID = bulletConfigID;
            m_artID = artID;
            m_radius = radius > 0f ? radius : 0.25f;
            m_mover = mover ?? throw new ArgumentNullException(nameof(mover));
            m_hitType = hitType ?? throw new ArgumentNullException(nameof(hitType));
            m_effects = effects ?? Array.Empty<IBulletEffect>();
            m_primaryDamageRatio = ResolvePrimaryDamageRatio(m_effects);
            Init();
        }

        /// <summary>
        /// 每次从对象池发射前写入本次发射上下文（随后由调度器调用 OnEnable 完整重置）。
        /// </summary>
        /// <param name="simulation">战斗逻辑世界。</param>
        /// <param name="manager">所属子弹管理器。</param>
        /// <param name="owner">发射者单位。</param>
        /// <param name="target">锁定目标（可为空）。</param>
        /// <param name="origin">发射起点坐标。</param>
        /// <param name="direction">初始飞行方向。</param>
        /// <param name="targetPoint">固定目标落点。</param>
        /// <param name="requiredTags">命中过滤要求包含的标签。</param>
        /// <param name="excludedTags">命中过滤要求排除的标签。</param>
        /// <param name="procRate">武器概率触发系数（默认 1）。</param>
        /// <param name="damageScale">本发伤害缩放系数（默认 1）。</param>
        /// <param name="extraPierceCount">局内三选一赋予的额外穿透数（默认 0）。</param>
        /// <param name="allowPlayerAugments">是否允许结算玩家三选一子弹附加特效。</param>
        public void PrepareLaunch(
            BattleSimulation simulation,
            BulletManager manager,
            CombatUnitBase owner,
            CombatUnitBase target,
            Vector2 origin,
            Vector2 direction,
            Vector2 targetPoint,
            EUnitTag requiredTags,
            EUnitTag excludedTags,
            float procRate = 1f,
            float damageScale = 1f,
            int extraPierceCount = 0,
            bool allowPlayerAugments = false)
        {
            m_simulation = simulation;
            m_manager = manager;
            m_owner = owner;
            m_target = target;
            m_prevPosition = origin;
            m_position = origin;
            m_direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            m_targetPoint = targetPoint;
            m_visualHeight = 0f;
            m_procRate = Mathf.Max(0.05f, procRate);
            m_damageScale = Mathf.Max(0.1f, damageScale);
            m_extraPierceRemaining = Mathf.Max(0, extraPierceCount);
            m_allowPlayerAugments = allowPlayerAugments;
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
        }

        /// <summary>
        /// 统一判定本子弹是否允许命中指定候选目标（同时兼顾基础 HitType 与局内额外穿透去重）。
        /// </summary>
        /// <param name="target">待检测敌方单位。</param>
        /// <returns>允许命中返回 true。</returns>
        public bool CanHitTarget(CombatUnitBase target)
        {
            if (target == null)
            {
                return false;
            }

            if (m_extraPierceVisited.Contains(target))
            {
                return false;
            }

            if (m_hitType != null && !m_hitType.CanHit(target))
            {
                // 基础命中策略已耗尽但仍持有局内额外穿透次数时，允许继续命中未穿透目标。
                return m_extraPierceRemaining > 0;
            }

            return true;
        }

        /// <summary>获取子弹当前是否采用抛物线轨迹（供表现层在落点显示预警红圈）。</summary>
        public bool IsParabola => m_mover is ParabolaBulletMover;

        /// <summary>
        /// 通知管理器某个效果触发了视觉特效（命中/爆炸特效跟效果走，逻辑回收绝不等待表现）。
        /// </summary>
        /// <param name="effectArtID">效果绑定的美术配置 ID。</param>
        /// <param name="impactPoint">触发特效的世界逻辑坐标。</param>
        public void NotifyEffectTriggered(int effectArtID, Vector2 impactPoint)
        {
            if (effectArtID > 0 && m_manager != null)
            {
                m_manager.RaiseEffectTriggered(this, effectArtID, impactPoint);
            }
        }

        /// <summary>
        /// 通知表现层绘制两目标间的连锁闪电电弧。
        /// </summary>
        /// <param name="fromPoint">电弧起点逻辑坐标。</param>
        /// <param name="toPoint">电弧终点逻辑坐标。</param>
        public void NotifyChainLightningArc(Vector2 fromPoint, Vector2 toPoint)
        {
            m_manager?.RaiseChainLightningArc(fromPoint, toPoint);
        }

        /// <summary>
        /// 执行命中结算：按配置顺序触发全部 Effects，并交由 HitType 决定继续飞行或标记回收（与 OnDisable 分离）。
        /// </summary>
        /// <param name="target">命中的目标单位。</param>
        /// <param name="hitPoint">命中逻辑坐标。</param>
        public void OnHit(CombatUnitBase target, Vector2 hitPoint)
        {
            ExecuteEffects(target, hitPoint);
            if (target != null && !m_extraPierceVisited.Contains(target))
            {
                m_extraPierceVisited.Add(target);
            }

            bool baseShouldRecycle = m_hitType != null && m_hitType.RegisterHitAndShouldRecycle(target);
            if (baseShouldRecycle)
            {
                if (m_extraPierceRemaining > 0)
                {
                    m_extraPierceRemaining--;
                    m_damageScale *= EXTRAPIERCEDAMAGERETENTION;
                    return;
                }

                MarkForRemoval();
            }
        }

        /// <inheritdoc/>
        protected override void OnEnableInternal()
        {
            // 池化对称重置：确保每个组合件恢复全新发射态，杜绝脏状态残留。
            m_prevPosition = m_position;
            m_visualHeight = 0f;
            m_extraPierceVisited.Clear();
            m_hitType?.Reset();
            m_mover?.Reset(this);
        }

        /// <inheritdoc/>
        protected override void OnUpdateInternal(float deltaTime)
        {
            if (m_owner == null || m_simulation == null || m_manager == null || m_mover == null)
            {
                MarkForRemoval();
                return;
            }

            // 1. 记录本帧起点并由 Mover 推进新位置与朝向。
            m_prevPosition = m_position;
            bool finished = m_mover.Move(this, deltaTime);

            // 2. 直线/追踪类轨迹执行扫掠线段碰撞检测；穿透弹可在一帧内依次结算多个先后穿过的目标。
            if (m_mover.UsesCollisionSweep)
            {
                int maxStepHits = (m_hitType != null ? Mathf.Max(1, m_hitType.MaxHitsPerStep) : 1)
                    + m_extraPierceRemaining;
                for (int hitIndex = 0; hitIndex < maxStepHits && !IsMarkedForRemoval; hitIndex++)
                {
                    Vector2 hitPoint;
                    CombatUnitBase hitTarget = m_manager.FindFirstSweptHit(this, out hitPoint);
                    if (hitTarget == null)
                    {
                        break;
                    }

                    OnHit(hitTarget, hitPoint);
                }
            }

            if (IsMarkedForRemoval)
            {
                return;
            }

            // 3. 轨迹结束处理（如抛物线抵达落点触发落地效果，或超射程/失目标直接回收）。
            if (finished)
            {
                if (m_mover.TriggerImpactOnFinish)
                {
                    ExecuteEffects(null, m_position);
                }

                MarkForRemoval();
                return;
            }

            // 4. 兜底战场出界回收，防止异常子弹永久滞留。
            if (Mathf.Abs(m_position.x) > DEFAULTBOUNDLIMIT || Mathf.Abs(m_position.y) > DEFAULTBOUNDLIMIT)
            {
                MarkForRemoval();
            }
        }

        /// <inheritdoc/>
        protected override void OnDisableInternal()
        {
            // 池化对称清理：清空全部引用、标记与组合件状态，防止下次复用读到上次残留数据。
            m_hitType?.Reset();
            m_mover?.Clear();
            m_owner = null;
            m_target = null;
            m_simulation = null;
            m_manager = null;
            m_prevPosition = Vector2.zero;
            m_position = Vector2.zero;
            m_direction = Vector2.up;
            m_targetPoint = Vector2.zero;
            m_visualHeight = 0f;
            m_procRate = 1f;
            m_damageScale = 1f;
            m_extraPierceRemaining = 0;
            m_allowPlayerAugments = false;
            m_extraPierceVisited.Clear();
            m_augmentTargetBuffer.Clear();
            m_chainVisitedBuffer.Clear();
            m_requiredTags = EUnitTag.None;
            m_excludedTags = EUnitTag.None;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            m_mover = null;
            m_hitType = null;
            m_effects = Array.Empty<IBulletEffect>();
            m_extraPierceVisited.Clear();
            m_augmentTargetBuffer.Clear();
            m_chainVisitedBuffer.Clear();
        }

        private void ExecuteEffects(CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (m_effects != null && m_effects.Length > 0)
            {
                for (int index = 0; index < m_effects.Length; index++)
                {
                    m_effects[index].Apply(this, hitTarget, impactPoint);
                }
            }

            // 玩家主武器子弹命中时，自动叠加局内三选一获得的爆炸/闪电链/冰冻/灼烧/破甲/易伤/减速词条。
            if (m_allowPlayerAugments && m_owner != null && m_simulation != null)
            {
                ApplyRuntimePlayerAugments(hitTarget, impactPoint);
            }
        }

        private void ApplyRuntimePlayerAugments(CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            BuffContainer ownerBuffs = m_owner.Buffs;
            float baseHitDamage = m_owner.Attr.Get(EAttrType.Atk) * m_primaryDamageRatio * m_damageScale;

            // 1. 高爆弹头：半径 1.8/2.2/2.6，范围伤害 50%/70%/90% 本次主弹伤害。
            int expLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitExplosionLevel));
            if (expLevel > 0)
            {
                float radius = 1.4f + Mathf.Min(expLevel, 3) * 0.4f;
                float ratio = 0.3f + Mathf.Min(expLevel, 3) * 0.2f;
                ApplyAugmentExplosion(impactPoint, radius, baseHitDamage * ratio);
            }

            // 2. 连锁闪电：命中主目标后弹射周围 3/4/5 只敌人（叠加高压传导额外跳数与感电易伤）。
            int lightningLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitLightningLevel));
            if (lightningLevel > 0 && hitTarget != null)
            {
                int bonusJumps = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.LightningBonusJumps));
                int lightningVulnLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.LightningVulnLevel));
                int maxTargets = 2 + Mathf.Min(lightningLevel, 3) + Mathf.Max(0, bonusJumps);
                float chainRadius = bonusJumps > 0 ? 4.3f : 3.5f;
                float ratio = 0.35f + Mathf.Min(lightningLevel, 3) * 0.1f;
                ApplyAugmentChainLightning(
                    hitTarget,
                    maxTargets,
                    chainRadius,
                    baseHitDamage * ratio,
                    0.85f,
                    lightningVulnLevel);
            }

            if (hitTarget == null || !hitTarget.IsAlive)
            {
                return;
            }

            // 3. 极寒冰冻：(20%/30%/40% + 霜寒蔓延加成) * proc_rate 触发冰冻；触发时霜寒蔓延减速周围敌人。
            int freezeLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitFreezeLevel));
            if (freezeLevel > 0)
            {
                int frostSpreadLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.FrostSpreadLevel));
                float baseChance = 0.1f + Mathf.Min(freezeLevel, 3) * 0.1f + Mathf.Min(frostSpreadLevel, 2) * 0.08f;
                float effectiveChance = Mathf.Clamp01(baseChance * m_procRate);
                if (m_simulation.NextRandomFloat() < effectiveChance)
                {
                    if (hitTarget.HasTag(EUnitTag.StunImmune))
                    {
                        hitTarget.Buffs.AddBuff(BOSSFREEZESLOWBUFFID, m_owner, 1);
                    }
                    else
                    {
                        int freezeBuffID = ResolveTieredBuffID(
                            freezeLevel,
                            FREEZEBUFFID,
                            FREEZELV2BUFFID,
                            FREEZELV3BUFFID);
                        hitTarget.Buffs.AddBuff(freezeBuffID, m_owner, 1);
                    }

                    NotifyEffectTriggered(FREEZEFXARTID, hitTarget.Position);
                    if (frostSpreadLevel > 0)
                    {
                        ApplyFrostSpreadSlow(hitTarget, frostSpreadLevel);
                    }

                    if (m_owner is PlayerUnit freezePlayer)
                    {
                        m_simulation.AwakeningSystem.NotifyEnemyFrozen(freezePlayer);
                    }
                }
            }

            // 4. 烈焰燃烧：按等级挂 20%/30%/40% 攻击灼烧 DoT（最高 3 层，升级时替换低级避免重复叠加）。
            int burnLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitBurnLevel));
            if (burnLevel > 0)
            {
                int burnBuffID = ResolveTieredBuffID(burnLevel, BURNBUFFID, BURNLV2BUFFID, BURNLV3BUFFID);
                RemoveOtherTierBuffs(hitTarget, burnBuffID, BURNBUFFID, BURNLV2BUFFID, BURNLV3BUFFID);
                if (hitTarget.Buffs.AddBuff(burnBuffID, m_owner, 1))
                {
                    NotifyEffectTriggered(BURNFXARTID, hitTarget.Position);
                }
            }

            // 5. 破甲酸液：按等级挂 30%/45%/60% 护甲削减 Buff（替换低级破甲）。
            int armorBreakLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitArmorBreakLevel));
            if (armorBreakLevel > 0)
            {
                int armorBuffID = ResolveTieredBuffID(
                    armorBreakLevel,
                    ARMORBREAKLV1BUFFID,
                    ARMORBREAKLV2BUFFID,
                    ARMORBREAKLV3BUFFID);
                RemoveOtherTierBuffs(
                    hitTarget,
                    armorBuffID,
                    ARMORBREAKLV1BUFFID,
                    ARMORBREAKLV2BUFFID,
                    ARMORBREAKLV3BUFFID);
                if (hitTarget.Buffs.AddBuff(armorBuffID, m_owner, 1))
                {
                    NotifyEffectTriggered(ARMORBREAKFXARTID, hitTarget.Position);
                }
            }

            // 6. 弱点易伤：按等级挂 +20%/+30%/+40% 易伤（汇入乘区 4 合并加法池）。
            int vulnLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitVulnerableLevel));
            if (vulnLevel > 0)
            {
                int vulnBuffID = ResolveTieredBuffID(vulnLevel, VULNBUFFID, VULNLV2BUFFID, VULNLV3BUFFID);
                RemoveOtherTierBuffs(hitTarget, vulnBuffID, VULNBUFFID, VULNLV2BUFFID, VULNLV3BUFFID);
                if (hitTarget.Buffs.AddBuff(vulnBuffID, m_owner, 1))
                {
                    NotifyEffectTriggered(VULNFXARTID, hitTarget.Position);
                }
            }

            // 7. 粘液迟缓：按等级挂 -20%/-30%/-40% 减速延长怪物到墙行军时间。
            int slowLevel = Mathf.RoundToInt(ownerBuffs.GetAdditiveBonus(EBuffAttr.OnHitSlowLevel));
            if (slowLevel > 0)
            {
                int slowBuffID = ResolveTieredBuffID(slowLevel, SLOWBUFFID, SLOWLV2BUFFID, SLOWLV3BUFFID);
                RemoveOtherTierBuffs(hitTarget, slowBuffID, SLOWBUFFID, SLOWLV2BUFFID, SLOWLV3BUFFID);
                if (hitTarget.Buffs.AddBuff(slowBuffID, m_owner, 1))
                {
                    NotifyEffectTriggered(SLOWFXARTID, hitTarget.Position);
                }
            }
        }

        private void ApplyAugmentExplosion(Vector2 impactPoint, float radius, float splashDamage)
        {
            if (splashDamage <= 0f)
            {
                return;
            }

            NotifyEffectTriggered(EXPLOSIONFXARTID, impactPoint);
            m_augmentTargetBuffer.Clear();
            m_simulation.UnitManager.QueryEnemiesInRadius(
                m_owner,
                impactPoint,
                radius,
                EUnitTag.None,
                EUnitTag.None,
                m_augmentTargetBuffer);

            for (int index = 0; index < m_augmentTargetBuffer.Count; index++)
            {
                CombatUnitBase candidate = m_augmentTargetBuffer[index];
                if (candidate.IsAlive)
                {
                    candidate.TakeDamage(m_owner, splashDamage);
                }
            }

            m_augmentTargetBuffer.Clear();
        }

        private void ApplyAugmentChainLightning(
            CombatUnitBase primaryTarget,
            int maxTargets,
            float chainRadius,
            float firstJumpDamage,
            float decay,
            int lightningVulnLevel)
        {
            if (firstJumpDamage <= 0f || maxTargets <= 0)
            {
                return;
            }

            m_chainVisitedBuffer.Clear();
            m_chainVisitedBuffer.Add(primaryTarget);
            Vector2 currentOrigin = primaryTarget.Position;
            float currentDamage = firstJumpDamage;

            for (int jump = 0; jump < maxTargets; jump++)
            {
                m_augmentTargetBuffer.Clear();
                m_simulation.UnitManager.QueryEnemiesInRadius(
                    m_owner,
                    currentOrigin,
                    chainRadius,
                    EUnitTag.None,
                    EUnitTag.None,
                    m_augmentTargetBuffer);

                CombatUnitBase nearest = null;
                float bestDistSq = float.MaxValue;
                for (int index = 0; index < m_augmentTargetBuffer.Count; index++)
                {
                    CombatUnitBase candidate = m_augmentTargetBuffer[index];
                    if (!candidate.IsAlive || m_chainVisitedBuffer.Contains(candidate))
                    {
                        continue;
                    }

                    float distSq = (candidate.Position - currentOrigin).sqrMagnitude;
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        nearest = candidate;
                    }
                }

                if (nearest == null)
                {
                    break;
                }

                m_chainVisitedBuffer.Add(nearest);
                nearest.TakeDamage(m_owner, currentDamage);
                if (lightningVulnLevel > 0 && nearest.IsAlive)
                {
                    int vulnID = lightningVulnLevel >= 2 ? VULNLV2BUFFID : VULNBUFFID;
                    nearest.Buffs.AddBuff(vulnID, m_owner, 1);
                }

                NotifyChainLightningArc(currentOrigin, nearest.Position);
                NotifyEffectTriggered(LIGHTNINGFXARTID, nearest.Position);
                currentOrigin = nearest.Position;
                currentDamage *= decay;
            }

            m_augmentTargetBuffer.Clear();
            m_chainVisitedBuffer.Clear();
        }

        private void ApplyFrostSpreadSlow(CombatUnitBase centerTarget, int spreadLevel)
        {
            float spreadRadius = 2.2f + Mathf.Min(spreadLevel, 2) * 0.4f;
            int slowID = spreadLevel >= 2 ? SLOWLV2BUFFID : SLOWBUFFID;
            m_augmentTargetBuffer.Clear();
            m_simulation.UnitManager.QueryEnemiesInRadius(
                m_owner,
                centerTarget.Position,
                spreadRadius,
                EUnitTag.None,
                EUnitTag.None,
                m_augmentTargetBuffer);

            for (int index = 0; index < m_augmentTargetBuffer.Count; index++)
            {
                CombatUnitBase nearby = m_augmentTargetBuffer[index];
                if (nearby != null && nearby != centerTarget && nearby.IsAlive)
                {
                    nearby.Buffs.AddBuff(slowID, m_owner, 1);
                }
            }

            m_augmentTargetBuffer.Clear();
        }

        private static int ResolveTieredBuffID(int level, int lv1ID, int lv2ID, int lv3ID)
        {
            if (level >= 3)
            {
                return lv3ID;
            }

            return level == 2 ? lv2ID : lv1ID;
        }

        private static void RemoveOtherTierBuffs(
            CombatUnitBase target,
            int activeID,
            int lv1ID,
            int lv2ID,
            int lv3ID)
        {
            if (lv1ID != activeID)
            {
                target.Buffs.RemoveBuff(lv1ID);
            }

            if (lv2ID != activeID)
            {
                target.Buffs.RemoveBuff(lv2ID);
            }

            if (lv3ID != activeID)
            {
                target.Buffs.RemoveBuff(lv3ID);
            }
        }

        private static float ResolvePrimaryDamageRatio(IBulletEffect[] effects)
        {
            if (effects == null)
            {
                return 1f;
            }

            for (int index = 0; index < effects.Length; index++)
            {
                DamageBulletEffect damageEffect = effects[index] as DamageBulletEffect;
                if (damageEffect != null && damageEffect.AtkRatio > 0f)
                {
                    return damageEffect.AtkRatio;
                }

                AoeBulletEffect aoeEffect = effects[index] as AoeBulletEffect;
                if (aoeEffect != null && aoeEffect.AtkRatio > 0f)
                {
                    return aoeEffect.AtkRatio;
                }
            }

            return 1f;
        }
    }
}
