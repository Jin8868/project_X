using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位纯 C# 基类：组合属性容器、标签、行为列表与事件桶，不依赖任何 MonoBehaviour。
    /// </summary>
    public abstract class CombatUnitBase : LifecycleEntity
    {
        private readonly AttrContainer m_attr = new AttrContainer(); // 属性与血量容器。
        private readonly BuffContainer m_buffs; // 单位 Buff 容器（同时承担属性与受击修正）。
        private readonly List<BehaviorEntry> m_allBehaviors = new List<BehaviorEntry>(); // 全部行为（严格保持配置顺序）。
        private readonly List<BehaviorEntry> m_pollingBehaviors = new List<BehaviorEntry>(); // 轮询更新行为列表。
        private readonly Dictionary<EGameEvent, List<BehaviorEntry>> m_eventBuckets =
            new Dictionary<EGameEvent, List<BehaviorEntry>>(); // 事件驱动行为分桶字典。

        private IDamageModifier m_damageModifier; // 预留的 Buff 受击伤害修正接口。
        private BehaviorEntry m_activeCastBehavior; // 当前正在占用施法态的行为条目。
        private bool m_isDead; // 是否已判定死亡（等待帧末清扫）。
        private float m_remainingLifetime; // 生成物剩余存活时长（秒）。
        private bool m_isDashing; // 是否正处于冲锋位移覆盖期。
        private Vector2 m_dashDirection; // 冲锋单位方向向量。
        private float m_dashSpeed; // 冲锋速度。
        private float m_dashRemainingTime; // 冲锋剩余持续秒数。
        private Vector2 m_moveIntent; // 本帧普通移动意图向量（每帧结束清零）。
        private Vector2 m_knockbackIntent; // 外部击退位移意图（由子弹击退效果写入，统一在位移阶段结算并清零）。
        private bool m_isMovementStopped; // 本帧是否被 stop 动作显式禁止普通移动。
        private bool m_isAdvancing; // 本帧是否实际处于推进移动中（供表现层切换移动/待机动画）。
        private Vector2 m_launchOrigin; // 可选外部同步的发射口世界坐标（如英雄枪口骨骼位置）。
        private bool m_hasLaunchOrigin; // 是否已写入自定义发射口坐标。
        private bool m_isReflectingDamage; // 反伤递归保护标记（防止紫甲反伤重入）。

        /// <summary>
        /// 构造指定阵营的战斗单位。
        /// </summary>
        /// <param name="faction">单位所属阵营。</param>
        protected CombatUnitBase(EBattleFaction faction)
        {
            Faction = faction;
            ForwardDirection = faction == EBattleFaction.Enemy ? Vector2.down : Vector2.up;
            m_buffs = new BuffContainer(this);
            m_attr.SetModifierProvider(m_buffs);
            m_damageModifier = m_buffs;
        }

        /// <summary>单位出生启用时发出的表现事件。</summary>
        public event Action<CombatUnitBase> OnSpawn;

        /// <summary>单位受击掉血时发出的表现事件（参数：受击单位、攻击者、最终伤害）。</summary>
        public event Action<CombatUnitBase, CombatUnitBase, float> OnHurt;

        /// <summary>单位受击掉血时的完整表现事件（参数：受击单位、攻击者、最终伤害、是否暴击）。</summary>
        public event Action<CombatUnitBase, CombatUnitBase, float, bool> OnHurtDetailed;

        /// <summary>单位获得治疗回血时发出的表现事件（参数：受治疗单位、实际恢复量）。</summary>
        public event Action<CombatUnitBase, float> OnHealed;

        /// <summary>单位死亡时发出的表现事件（参数：死亡单位、击杀者）。</summary>
        public event Action<CombatUnitBase, CombatUnitBase> OnDeath;

        /// <summary>单位开始施法时发出的语义动画事件（参数：施法单位、语义动画键如 skill1）。</summary>
        public event Action<CombatUnitBase, string> OnCastStart;

        /// <summary>单位发出的通用语义表现事件（参数：来源单位、表现语义名如 camera_shake / roar）。</summary>
        public event Action<CombatUnitBase, string> OnDisplayEvent;

        /// <summary>获取或设置实例级唯一运行时 ID。</summary>
        public int InstanceID { get; internal set; }

        /// <summary>获取或设置来源单位配置 ID。</summary>
        public int UnitConfigID { get; set; }

        /// <summary>获取或设置来源美术配置 ID。</summary>
        public int ArtID { get; set; }

        /// <summary>获取单位所属阵营。</summary>
        public EBattleFaction Faction { get; }

        /// <summary>获取或设置单位语义标签位掩码。</summary>
        public EUnitTag Tags { get; set; }

        /// <summary>获取或设置单位逻辑世界坐标（2D 平面）。</summary>
        public Vector2 Position { get; set; }

        /// <summary>获取单位发射子弹的起点世界坐标（未设置外部枪口挂点时默认回退到单位坐标）。</summary>
        public Vector2 LaunchOrigin => m_hasLaunchOrigin ? m_launchOrigin : Position;

        /// <summary>获取或设置单位前进默认朝向。</summary>
        public Vector2 ForwardDirection { get; set; }

        /// <summary>获取或设置单位逻辑碰撞半径。</summary>
        public float Radius { get; set; } = 0.5f;

        /// <summary>获取或设置单位存活时限（秒，小于等于 0 或 -1 表示永久存活）。</summary>
        public float Lifetime { get; set; } = -1f;

        /// <summary>获取或设置是否不可被敌方索敌（如减速光环场等纯场效生成物）。</summary>
        public bool IsUntargetable { get; set; }

        /// <summary>获取属性容器。</summary>
        public AttrContainer Attr => m_attr;

        /// <summary>获取单位 Buff 容器。</summary>
        public BuffContainer Buffs => m_buffs;

        /// <summary>获取当前是否处于有效眩晕控制状态（受 immuneTags 免疫保护）。</summary>
        public bool IsStunned => m_buffs.HasEffectiveAttr(EBuffAttr.Stun);

        /// <summary>获取所属战斗世界模拟上下文。</summary>
        public BattleSimulation Simulation { get; internal set; }

        /// <summary>获取当前单位是否存活（已启用、未死亡且未打移除标记）。</summary>
        public bool IsAlive => IsEnabled && !m_isDead && !IsMarkedForRemoval;

        /// <summary>获取当前单位是否正处于施法时间轴独占期。</summary>
        public bool IsCasting => m_activeCastBehavior != null;

        /// <summary>获取当前正在施法的行为条目（未施法时为 null）。</summary>
        public BehaviorEntry ActiveCastBehavior => m_activeCastBehavior;

        /// <summary>获取当前单位是否处于冲锋状态。</summary>
        public bool IsDashing => m_isDashing;

        /// <summary>获取按配置先后顺序排列的全部行为只读列表。</summary>
        public IReadOnlyList<BehaviorEntry> AllBehaviors => m_allBehaviors;

        /// <summary>
        /// 同步外部表现层的武器发射口世界坐标（例如 Spine 枪口骨骼位置），让子弹准确从枪口飞出。
        /// </summary>
        /// <param name="worldOrigin">发射口 2D 世界坐标。</param>
        public void SetLaunchOrigin(Vector2 worldOrigin)
        {
            m_launchOrigin = worldOrigin;
            m_hasLaunchOrigin = true;
        }

        /// <summary>
        /// 清除外部发射口覆盖，恢复默认从单位自身坐标发射。
        /// </summary>
        public void ClearLaunchOrigin()
        {
            m_hasLaunchOrigin = false;
            m_launchOrigin = Vector2.zero;
        }

        /// <summary>
        /// 绑定外部伤害修正器（预留 Buff 系统挂点）。
        /// </summary>
        /// <param name="modifier">伤害修正器；传 null 解除绑定。</param>
        public void SetDamageModifier(IDamageModifier modifier)
        {
            m_damageModifier = modifier;
        }

        /// <summary>
        /// 判断当前单位是否拥有指定语义标签。
        /// </summary>
        /// <param name="tag">要检查的标签。</param>
        /// <returns>包含该标签时返回 true。</returns>
        public bool HasTag(EUnitTag tag)
        {
            return tag != EUnitTag.None && (Tags & tag) == tag;
        }

        /// <summary>
        /// 装配一条行为：保留总列表顺序，并按是否实现 IEventTrigger 自动分拣到事件桶或轮询列表。
        /// </summary>
        /// <param name="entry">已装配的行为条目。</param>
        /// <exception cref="ArgumentNullException">行为条目为空时抛出。</exception>
        public void AddBehavior(BehaviorEntry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            m_allBehaviors.Add(entry);
            if (entry.IsEventDriven)
            {
                IReadOnlyList<EGameEvent> events = entry.SubscribedEvents;
                for (int index = 0; index < events.Count; index++)
                {
                    EGameEvent gameEvent = events[index];
                    List<BehaviorEntry> bucket;
                    if (!m_eventBuckets.TryGetValue(gameEvent, out bucket))
                    {
                        bucket = new List<BehaviorEntry>();
                        m_eventBuckets.Add(gameEvent, bucket);
                    }

                    if (!bucket.Contains(entry))
                    {
                        bucket.Add(entry);
                    }
                }
            }
            else
            {
                m_pollingBehaviors.Add(entry);
            }
        }

        /// <summary>
        /// 运行时摘除一条行为：打断可能进行中的施法、清零状态槽并从总列表、轮询列表与事件桶同步移除。
        /// </summary>
        /// <param name="entry">要摘除的行为条目。</param>
        /// <returns>找到并成功摘除返回 true，否则返回 false。</returns>
        public bool RemoveBehavior(BehaviorEntry entry)
        {
            if (entry == null || !m_allBehaviors.Remove(entry))
            {
                return false;
            }

            if (ReferenceEquals(m_activeCastBehavior, entry))
            {
                entry.InterruptCast(this);
            }

            entry.Reset();
            m_pollingBehaviors.Remove(entry);

            if (entry.IsEventDriven)
            {
                IReadOnlyList<EGameEvent> events = entry.SubscribedEvents;
                for (int index = 0; index < events.Count; index++)
                {
                    List<BehaviorEntry> bucket;
                    if (m_eventBuckets.TryGetValue(events[index], out bucket))
                    {
                        bucket.Remove(entry);
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// 清空已装配的全部行为条目（重新装配或彻底销毁前调用）。
        /// </summary>
        public void ClearBehaviors()
        {
            if (m_activeCastBehavior != null)
            {
                m_activeCastBehavior.InterruptCast(this);
            }

            m_allBehaviors.Clear();
            m_pollingBehaviors.Clear();
            m_eventBuckets.Clear();
        }

        /// <summary>
        /// 统一受击伤害流水线（简化重载）：委托给战斗世界可插拔的 IDamageCalculator（5 乘区 + 方案 A 攻防比值）。
        /// </summary>
        /// <param name="attacker">伤害来源单位（环境伤害可为空）。</param>
        /// <param name="rawDamage">原始伤害值（EffAtk * HitRatio）。</param>
        /// <param name="isCrit">是否由调用方强制指定暴击（默认 false 时按攻击者 CritRate 判定）。</param>
        /// <returns>实际扣除的伤害值。</returns>
        public float TakeDamage(CombatUnitBase attacker, float rawDamage, bool isCrit = false)
        {
            DamageRequest request = new DamageRequest(attacker, this, rawDamage, forceCrit: isCrit);
            return TakeDamage(request).FinalDamage;
        }

        /// <summary>
        /// 统一受击伤害完整流水线：经抽象 IDamageCalculator 结算 5 乘区 → 扣血 → 受击事件 → 死亡标记。
        /// </summary>
        /// <param name="request">完整伤害结算请求。</param>
        /// <returns>包含最终伤害与各乘区系数的结算快照。</returns>
        public DamageResult TakeDamage(DamageRequest request)
        {
            if (!IsAlive || request.RawDamage <= 0f)
            {
                return new DamageResult(0f, false, 1f, 1f);
            }

            // 1. 通过可插拔的伤害计算管线统一结算 5 乘区与方案 A 攻防破甲公式。
            IDamageCalculator calculator = Simulation != null
                ? Simulation.DamageCalculator
                : DamageFormulaPipeline.Default;
            DamageRequest targetRequest = ReferenceEquals(request.Target, this)
                ? request
                : new DamageRequest(
                    request.Attacker,
                    this,
                    request.RawDamage,
                    request.ForceCrit,
                    request.IgnoreDefense,
                    request.IgnoreCrit,
                    request.IsDot);
            DamageResult result = calculator.Calculate(targetRequest);
            float finalDamage = result.FinalDamage;
            if (finalDamage <= 0f)
            {
                return result;
            }

            // 紫·合金战甲 3 阶觉醒：城墙受击时释放反伤护盾，减免 20% 伤害并向攻击者反弹 1.2 倍攻击伤害。
            PlayerUnit defenderPlayer = this as PlayerUnit;
            bool triggerThorns = defenderPlayer != null &&
                defenderPlayer.HasAwakening(EEquipmentAwakeningFlags.VestThornsShield);
            if (triggerThorns)
            {
                finalDamage = Mathf.Max(1f, finalDamage * 0.80f);
            }

            // 2. 扣除生命值并广播表现受击事件及逻辑 OnHurt 事件（开启城墙无敌调试时跳过扣血但保留全部受击特效与飘字）。
            bool isWallInvincible = defenderPlayer != null && BattleFlowManager.Instance.IsWallInvincible;
            if (!isWallInvincible)
            {
                m_attr.ChangeHp(-finalDamage);
            }

            OnHurt?.Invoke(this, targetRequest.Attacker, finalDamage);
            OnHurtDetailed?.Invoke(this, targetRequest.Attacker, finalDamage, result.IsCrit);
            DispatchEvent(EGameEvent.OnHurt);

            // 紫·雷霆手套 3 阶觉醒：玩家打出暴击命中后触发/刷新短时暴伤增幅。
            if (result.IsCrit &&
                targetRequest.Attacker is PlayerUnit critPlayer &&
                !ReferenceEquals(this, critPlayer) &&
                Simulation != null)
            {
                Simulation.AwakeningSystem.NotifyPlayerCritLanded(critPlayer);
            }

            // 紫·合金战甲反伤结算（带递归锁，避免双向反伤死循环）。
            if (triggerThorns &&
                !m_isReflectingDamage &&
                targetRequest.Attacker != null &&
                targetRequest.Attacker.IsAlive &&
                !ReferenceEquals(targetRequest.Attacker, this))
            {
                m_isReflectingDamage = true;
                try
                {
                    float thornsDamage = defenderPlayer.Attr.Get(EAttrType.Atk) * 1.2f;
                    targetRequest.Attacker.TakeDamage(defenderPlayer, thornsDamage);
                }
                finally
                {
                    m_isReflectingDamage = false;
                }
            }

            // 3. 生命归零时判定死亡：发事件、触发 OnDeath / 击杀者 OnKill、打移除标记等待帧末清扫。
            if (m_attr.CurrentHp <= 0f)
            {
                m_isDead = true;
                if (m_activeCastBehavior != null)
                {
                    m_activeCastBehavior.InterruptCast(this);
                }

                OnDeath?.Invoke(this, targetRequest.Attacker);
                DispatchEvent(EGameEvent.OnDeath);
                if (targetRequest.Attacker != null && targetRequest.Attacker.IsAlive)
                {
                    targetRequest.Attacker.DispatchEvent(EGameEvent.OnKill);
                }

                MarkForRemoval();
            }

            return result;
        }

        /// <summary>
        /// 统一治疗流水线（供周期型回复 Buff 等调用，受最大血量上限钳制）。
        /// </summary>
        /// <param name="amount">正数治疗量。</param>
        /// <returns>实际恢复的生命值。</returns>
        public float Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return 0f;
            }

            float actualHealed = m_attr.ChangeHp(amount);
            if (actualHealed > 0f)
            {
                OnHealed?.Invoke(this, actualHealed);
            }

            return actualHealed;
        }

        /// <summary>
        /// 按事件类型直达分发给对应的事件触发器桶。
        /// </summary>
        /// <param name="gameEvent">发生的战斗事件。</param>
        public void DispatchEvent(EGameEvent gameEvent)
        {
            List<BehaviorEntry> bucket;
            if (!m_eventBuckets.TryGetValue(gameEvent, out bucket))
            {
                return;
            }

            for (int index = 0; index < bucket.Count; index++)
            {
                bucket[index].NotifyEvent(gameEvent, this);
            }
        }

        /// <summary>
        /// 设置本帧普通移动意图（会被 stop 与 dash 覆盖）。
        /// </summary>
        /// <param name="velocity">本帧期望的逻辑速度向量。</param>
        public void SetMoveIntent(Vector2 velocity)
        {
            m_moveIntent = velocity;
        }

        /// <summary>
        /// 写入击退位移意图（由子弹击退等外部效果调用，统一在单位位移管线结算，不直接篡改坐标）。
        /// </summary>
        /// <param name="displacement">本次击退位移向量。</param>
        public void AddKnockbackIntent(Vector2 displacement)
        {
            if (IsAlive && displacement.sqrMagnitude > 0f)
            {
                m_knockbackIntent += displacement;
            }
        }

        /// <summary>获取当前是否正处于移动推进状态（进入攻击距离停步、施法或撞墙阻挡时为 false）。</summary>
        public bool IsAdvancing => m_isAdvancing;

        /// <summary>
        /// 声明本帧停止普通移动（如进入攻击距离后由 stop 动作调用）。
        /// </summary>
        public void StopMovement()
        {
            m_isMovementStopped = true;
            m_isAdvancing = false;
            m_moveIntent = Vector2.zero;
        }

        /// <summary>
        /// 标记本帧被城墙等边界阻挡，无法继续向前推进（供表现层停止播放走路动画）。
        /// </summary>
        public void MarkMovementBlocked()
        {
            m_isMovementStopped = true;
            m_isAdvancing = false;
        }

        /// <summary>
        /// 启动冲锋状态，在持续时间内覆盖普通移动意图并高速朝目标方向位移。
        /// </summary>
        /// <param name="direction">冲锋方向向量。</param>
        /// <param name="speed">冲锋速度（单位/秒）。</param>
        /// <param name="duration">冲锋持续时长（秒）。</param>
        public void StartDash(Vector2 direction, float speed, float duration)
        {
            if (speed <= 0f || duration <= 0f)
            {
                return;
            }

            m_dashDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : ForwardDirection;
            m_dashSpeed = speed;
            m_dashRemainingTime = duration;
            m_isDashing = true;
        }

        /// <summary>
        /// 发出施法动画语义事件（供 cast_display 动作调用，表现层经 art 表 animMap 映射真实 Spine 动画）。
        /// </summary>
        /// <param name="animKey">语义动画名（如 skill1）。</param>
        public void RaiseCastStart(string animKey)
        {
            OnCastStart?.Invoke(this, animKey);
        }

        /// <summary>
        /// 发出通用语义表现事件（供 notify_display 动作调用，同时广播到单位事件与全局表现总线）。
        /// </summary>
        /// <param name="eventName">表现语义名（如 camera_shake、roar）。</param>
        public void RaiseDisplayEvent(string eventName)
        {
            OnDisplayEvent?.Invoke(this, eventName);
            Simulation?.DisplayBus.Publish(this, eventName);
        }

        /// <summary>
        /// 进入施法独占期（由 BehaviorEntry 时间轴内部调用）。
        /// </summary>
        /// <param name="behavior">当前占用的施法行为。</param>
        internal void BeginCasting(BehaviorEntry behavior)
        {
            m_activeCastBehavior = behavior;
            StopMovement();
        }

        /// <summary>
        /// 退出施法独占期（由 BehaviorEntry 时间轴内部调用）。
        /// </summary>
        /// <param name="behavior">结束占用的施法行为。</param>
        internal void EndCasting(BehaviorEntry behavior)
        {
            if (ReferenceEquals(m_activeCastBehavior, behavior))
            {
                m_activeCastBehavior = null;
            }
        }

        /// <inheritdoc/>
        protected override void OnEnableInternal()
        {
            // 池化复用与首次出生均完整重置血量、Buff、存活计时与全部行为状态槽。
            m_isDead = false;
            m_activeCastBehavior = null;
            m_remainingLifetime = Lifetime;
            m_isDashing = false;
            m_dashRemainingTime = 0f;
            m_moveIntent = Vector2.zero;
            m_knockbackIntent = Vector2.zero;
            m_isMovementStopped = false;
            m_isAdvancing = false;
            m_buffs.Clear();
            m_attr.Reset();

            for (int index = 0; index < m_allBehaviors.Count; index++)
            {
                m_allBehaviors[index].Reset();
            }

            OnSpawn?.Invoke(this);
            DispatchEvent(EGameEvent.OnSpawn);
        }

        /// <inheritdoc/>
        protected override void OnUpdateInternal(float deltaTime)
        {
            if (m_isDead)
            {
                return;
            }

            // 1. 生成物存活时限判定（如炮台、减速场到期自动打移除标记交由帧末回收）。
            if (Lifetime > 0f)
            {
                m_remainingLifetime -= deltaTime;
                if (m_remainingLifetime <= 0f)
                {
                    MarkForRemoval();
                    return;
                }
            }

            // 2. 推进 Buff 计时与周期型 DoT/HoT 结算；若周期伤害致死则立刻终止本帧后续行为。
            m_buffs.Update(deltaTime);
            if (m_isDead || IsMarkedForRemoval)
            {
                return;
            }

            m_moveIntent = Vector2.zero;
            m_knockbackIntent = Vector2.zero;
            m_isMovementStopped = false;

            // 3. 眩晕控制期间仅走技能冷却与外部击退结算，不执行自主行为与移动。
            if (IsStunned)
            {
                m_isAdvancing = false;
                for (int index = 0; index < m_allBehaviors.Count; index++)
                {
                    m_allBehaviors[index].TickCooldownOnly(deltaTime);
                }

                ApplyKnockbackIntent();
                return;
            }

            // 4. 施法态优先独占：仅推进正在施法的行为时间轴，其余行为只走冷却不抢占执行。
            if (m_activeCastBehavior != null)
            {
                BehaviorEntry castingBehavior = m_activeCastBehavior;
                for (int index = 0; index < m_allBehaviors.Count; index++)
                {
                    BehaviorEntry entry = m_allBehaviors[index];
                    if (!ReferenceEquals(entry, castingBehavior))
                    {
                        entry.TickCooldownOnly(deltaTime);
                    }
                }

                castingBehavior.Tick(this, deltaTime);
            }
            else
            {
                // 5. 非施法态：事件行为推进冷却，轮询行为按配置先后顺序执行。
                for (int index = 0; index < m_allBehaviors.Count; index++)
                {
                    BehaviorEntry entry = m_allBehaviors[index];
                    if (entry.IsEventDriven)
                    {
                        entry.TickCooldownOnly(deltaTime);
                    }
                    else
                    {
                        entry.Tick(this, deltaTime);
                        if (m_isDead || m_activeCastBehavior != null)
                        {
                            break;
                        }
                    }
                }
            }

            // 6. 统一结算本帧位移：冲锋覆盖普通移动意图；施法与 stop 禁止普通位移。
            ApplyMovement(deltaTime);
        }

        /// <inheritdoc/>
        protected override void OnDisableInternal()
        {
            if (m_activeCastBehavior != null)
            {
                m_activeCastBehavior.InterruptCast(this);
            }

            // 生命周期对称：OnDisable 全清 Buff，防止脏 Buff 带入对象池下次复用。
            m_buffs.Clear();
            m_isDashing = false;
            m_dashRemainingTime = 0f;
            m_moveIntent = Vector2.zero;
            m_knockbackIntent = Vector2.zero;
            m_isMovementStopped = false;
            m_isAdvancing = false;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            ClearBehaviors();
            m_buffs.Clear();
            m_buffs.DisposeEvents();
            OnSpawn = null;
            OnHurt = null;
            OnHurtDetailed = null;
            OnHealed = null;
            OnDeath = null;
            OnCastStart = null;
            OnDisplayEvent = null;
            m_damageModifier = null;
            m_attr.SetModifierProvider(null);
            Simulation = null;
        }

        private void ApplyMovement(float deltaTime)
        {
            if (m_isDashing)
            {
                m_isAdvancing = true;
                float step = Mathf.Min(deltaTime, m_dashRemainingTime);
                Position += m_dashDirection * (m_dashSpeed * step);
                m_dashRemainingTime -= deltaTime;
                if (m_dashRemainingTime <= 0f)
                {
                    m_isDashing = false;
                    m_dashRemainingTime = 0f;
                }

                ApplyKnockbackIntent();
                return;
            }

            if (!m_isMovementStopped && m_activeCastBehavior == null && m_moveIntent.sqrMagnitude > 0f)
            {
                m_isAdvancing = true;
                Position += m_moveIntent * deltaTime;
            }
            else
            {
                m_isAdvancing = false;
            }

            ApplyKnockbackIntent();
        }

        private void ApplyKnockbackIntent()
        {
            if (m_knockbackIntent.sqrMagnitude > 0f)
            {
                Position += m_knockbackIntent;
                m_knockbackIntent = Vector2.zero;
            }
        }
    }
}
