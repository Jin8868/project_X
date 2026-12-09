using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 临时直线弹占位对象（弹丸系统单独出清单前，供 shoot 动作跑通最小战斗闭环）。
    /// </summary>
    public sealed class SimpleProjectile : LifecycleEntity
    {
        private const float DEFAULTSPEED = 18f; // 临时直线弹默认飞行速度（单位/秒）。
        private const float DEFAULTLIFETIME = 3f; // 超出射程未命中时的最大存活秒数。
        private const float HITRADIUS = 0.25f; // 临时弹丸自身碰撞半径。

        private CombatUnitBase m_owner; // 发射者单位。
        private Vector2 m_position; // 当前逻辑坐标。
        private Vector2 m_direction; // 归一化飞行方向。
        private float m_speed; // 飞行速度。
        private float m_damage; // 命中伤害值。
        private float m_remainingLifetime; // 剩余存活秒数。
        private int m_bulletID; // 弹丸配置 ID 占位记录。
        private int m_onHitBuffID; // 命中时附加的 Buff ID（0 表示不附加）。
        private int m_onHitBuffStacks; // 命中附加 Buff 的层数。
        private float m_aoeRadius; // 命中爆炸范围半径（0 表示单体命中）。
        private EUnitTag m_requiredTags; // 命中过滤要求包含的标签。
        private EUnitTag m_excludedTags; // 命中过滤要求排除的标签。

        /// <summary>获取弹丸当前逻辑坐标。</summary>
        public Vector2 Position => m_position;

        /// <summary>获取关联的弹丸配置 ID。</summary>
        public int BulletID => m_bulletID;

        /// <summary>
        /// 初始化临时直线弹参数。
        /// </summary>
        /// <param name="owner">发射者单位。</param>
        /// <param name="bulletID">弹丸配置 ID。</param>
        /// <param name="origin">发射起点坐标。</param>
        /// <param name="direction">飞行方向向量。</param>
        /// <param name="damage">命中伤害值。</param>
        /// <param name="requiredTags">要求命中的标签掩码。</param>
        /// <param name="excludedTags">排除命中的标签掩码。</param>
        /// <param name="speed">飞行速度。</param>
        /// <param name="onHitBuffID">命中目标时附加的 Buff ID（0 表示无）。</param>
        /// <param name="onHitBuffStacks">命中附加 Buff 层数。</param>
        /// <param name="aoeRadius">命中范围爆炸半径（0 表示单体）。</param>
        public void Setup(
            CombatUnitBase owner,
            int bulletID,
            Vector2 origin,
            Vector2 direction,
            float damage,
            EUnitTag requiredTags = EUnitTag.None,
            EUnitTag excludedTags = EUnitTag.None,
            float speed = DEFAULTSPEED,
            int onHitBuffID = 0,
            int onHitBuffStacks = 1,
            float aoeRadius = 0f)
        {
            m_owner = owner;
            m_bulletID = bulletID;
            m_position = origin;
            m_direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            m_damage = damage;
            m_requiredTags = requiredTags;
            m_excludedTags = excludedTags;
            m_speed = speed > 0f ? speed : DEFAULTSPEED;
            m_onHitBuffID = onHitBuffID;
            m_onHitBuffStacks = onHitBuffStacks > 0 ? onHitBuffStacks : 1;
            m_aoeRadius = aoeRadius > 0f ? aoeRadius : 0f;
            m_remainingLifetime = DEFAULTLIFETIME;
        }

        /// <inheritdoc/>
        protected override void OnUpdateInternal(float deltaTime)
        {
            if (m_owner == null || m_owner.Simulation == null)
            {
                MarkForRemoval();
                return;
            }

            // 按直线推进位置并检测与最近敌方单位的圆碰撞。
            m_position += m_direction * (m_speed * deltaTime);
            m_remainingLifetime -= deltaTime;

            CombatUnitBase hitTarget = m_owner.Simulation.FindFirstHitEnemy(
                m_owner,
                m_position,
                HITRADIUS,
                m_requiredTags,
                m_excludedTags);

            if (hitTarget != null)
            {
                if (m_aoeRadius > 0f)
                {
                    m_owner.Simulation.DealAreaDamageAndBuff(
                        m_owner,
                        m_position,
                        m_aoeRadius,
                        m_damage,
                        m_onHitBuffID,
                        m_onHitBuffStacks,
                        m_requiredTags,
                        m_excludedTags);
                }
                else
                {
                    hitTarget.TakeDamage(m_owner, m_damage);
                    if (m_onHitBuffID > 0 && hitTarget.IsAlive)
                    {
                        hitTarget.Buffs.AddBuff(m_onHitBuffID, m_owner, m_onHitBuffStacks);
                    }
                }

                MarkForRemoval();
                return;
            }

            if (m_remainingLifetime <= 0f)
            {
                MarkForRemoval();
            }
        }

        /// <inheritdoc/>
        protected override void OnDisableInternal()
        {
            m_owner = null;
        }
    }
}
