using System;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 纯 C# 子弹逻辑对象：由 Mover + HitType + Effects 三类组件纯组合装配，无子弹子类，不进入 UnitRegistry。
    /// </summary>
    public sealed class Bullet : LifecycleEntity
    {
        private const float DEFAULTBOUNDLIMIT = 25f; // 默认战场边界绝对值上限（超出自动回收）。

        private int m_bulletConfigID; // 来源子弹配置 ID（同时作为分池键）。
        private int m_artID; // 弹体自身美术配置 ID（不含命中/爆炸特效）。
        private float m_radius = 0.25f; // 子弹逻辑碰撞半径。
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
        public void PrepareLaunch(
            BattleSimulation simulation,
            BulletManager manager,
            CombatUnitBase owner,
            CombatUnitBase target,
            Vector2 origin,
            Vector2 direction,
            Vector2 targetPoint,
            EUnitTag requiredTags,
            EUnitTag excludedTags)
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
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
        }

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
        /// 执行命中结算：按配置顺序触发全部 Effects，并交由 HitType 决定继续飞行或标记回收（与 OnDisable 分离）。
        /// </summary>
        /// <param name="target">命中的目标单位。</param>
        /// <param name="hitPoint">命中逻辑坐标。</param>
        public void OnHit(CombatUnitBase target, Vector2 hitPoint)
        {
            ExecuteEffects(target, hitPoint);
            if (m_hitType != null && m_hitType.RegisterHitAndShouldRecycle(target))
            {
                MarkForRemoval();
            }
        }

        /// <inheritdoc/>
        protected override void OnEnableInternal()
        {
            // 池化对称重置：确保每个组合件恢复全新发射态，杜绝脏状态残留。
            m_prevPosition = m_position;
            m_visualHeight = 0f;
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
                int maxStepHits = m_hitType != null ? Mathf.Max(1, m_hitType.MaxHitsPerStep) : 1;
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
            m_requiredTags = EUnitTag.None;
            m_excludedTags = EUnitTag.None;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            m_mover = null;
            m_hitType = null;
            m_effects = Array.Empty<IBulletEffect>();
        }

        private void ExecuteEffects(CombatUnitBase hitTarget, Vector2 impactPoint)
        {
            if (m_effects == null || m_effects.Length == 0)
            {
                return;
            }

            for (int index = 0; index < m_effects.Length; index++)
            {
                m_effects[index].Apply(this, hitTarget, impactPoint);
            }
        }
    }
}
