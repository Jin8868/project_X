using System;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 直线轨迹组件（Line）：沿固定方向匀速前进，超出最大射程由框架回收。
    /// </summary>
    public sealed class LineBulletMover : IBulletMover
    {
        private readonly float m_speed; // 飞行速度（单位/秒）。
        private readonly float m_maxRange; // 最大飞行距离（小于等于 0 表示仅靠战场边界回收）。
        private float m_traveledDistance; // 累计已飞行距离。

        /// <summary>
        /// 构造直线轨迹组件。
        /// </summary>
        /// <param name="speed">飞行速度。</param>
        /// <param name="maxRange">最大射程（单位）。</param>
        public LineBulletMover(float speed, float maxRange)
        {
            m_speed = Mathf.Max(0.1f, speed);
            m_maxRange = Mathf.Max(0f, maxRange);
        }

        /// <inheritdoc/>
        public bool UsesCollisionSweep => true;

        /// <inheritdoc/>
        public bool TriggerImpactOnFinish => false;

        /// <inheritdoc/>
        public void Reset(Bullet bullet)
        {
            m_traveledDistance = 0f;
        }

        /// <inheritdoc/>
        public bool Move(Bullet bullet, float deltaTime)
        {
            float step = m_speed * deltaTime;
            bullet.Position += bullet.Direction * step;
            m_traveledDistance += step;
            return m_maxRange > 0f && m_traveledDistance >= m_maxRange;
        }

        /// <inheritdoc/>
        public void Clear()
        {
            m_traveledDistance = 0f;
        }
    }

    /// <summary>
    /// 追踪轨迹组件（Homing）：按最大角速度转向目标；目标死亡时按配置降级为继续直飞或直接消失。
    /// </summary>
    public sealed class HomingBulletMover : IBulletMover
    {
        private readonly float m_speed; // 飞行速度（单位/秒）。
        private readonly float m_turnRateDeg; // 最大转向角速度（度/秒）。
        private readonly float m_maxRange; // 最大飞行距离（单位）。
        private readonly EHomingLostPolicy m_onLostPolicy; // 目标失效时的降级策略。
        private float m_traveledDistance; // 累计已飞行距离。

        /// <summary>
        /// 构造追踪轨迹组件。
        /// </summary>
        /// <param name="speed">飞行速度。</param>
        /// <param name="turnRateDeg">最大角速度（度/秒）。</param>
        /// <param name="maxRange">最大射程。</param>
        /// <param name="onLostPolicy">目标死亡或丢失时的降级行为。</param>
        public HomingBulletMover(
            float speed,
            float turnRateDeg,
            float maxRange,
            EHomingLostPolicy onLostPolicy)
        {
            m_speed = Mathf.Max(0.1f, speed);
            m_turnRateDeg = Mathf.Max(0f, turnRateDeg);
            m_maxRange = Mathf.Max(0f, maxRange);
            m_onLostPolicy = onLostPolicy;
        }

        /// <inheritdoc/>
        public bool UsesCollisionSweep => true;

        /// <inheritdoc/>
        public bool TriggerImpactOnFinish => false;

        /// <inheritdoc/>
        public void Reset(Bullet bullet)
        {
            m_traveledDistance = 0f;
        }

        /// <inheritdoc/>
        public bool Move(Bullet bullet, float deltaTime)
        {
            CombatUnitBase target = bullet.Target;
            if (target == null || !target.IsAlive)
            {
                // 目标死亡或消失时严格按配置降级：直接回收或保持末方向直飞。
                if (m_onLostPolicy == EHomingLostPolicy.Despawn)
                {
                    return true;
                }
            }
            else
            {
                Vector2 toTarget = target.Position - bullet.Position;
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    Vector2 desiredDir = toTarget.normalized;
                    float signedAngle = Vector2.SignedAngle(bullet.Direction, desiredDir);
                    float maxTurn = m_turnRateDeg * deltaTime;
                    float clampedTurn = Mathf.Clamp(signedAngle, -maxTurn, maxTurn);
                    bullet.Direction = RotateVector(bullet.Direction, clampedTurn);
                }
            }

            float step = m_speed * deltaTime;
            bullet.Position += bullet.Direction * step;
            m_traveledDistance += step;
            return m_maxRange > 0f && m_traveledDistance >= m_maxRange;
        }

        /// <inheritdoc/>
        public void Clear()
        {
            m_traveledDistance = 0f;
        }

        private static Vector2 RotateVector(Vector2 vector, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
        }
    }

    /// <summary>
    /// 抛物线轨迹组件（Parabola）：发射时锁定固定落点，飞行途中不碰撞，抵达落点时触发落地效果结算。
    /// </summary>
    public sealed class ParabolaBulletMover : IBulletMover
    {
        private readonly float m_speed; // 水平飞行速度（单位/秒）。
        private readonly float m_height; // 抛物线顶点拱起高度。
        private Vector2 m_startPoint; // 发射起点坐标。
        private Vector2 m_landingPoint; // 锁定的固定落点坐标。
        private float m_duration; // 总飞行时长（秒）。
        private float m_elapsed; // 已飞行时长（秒）。

        /// <summary>
        /// 构造抛物线轨迹组件。
        /// </summary>
        /// <param name="speed">水平飞行速度。</param>
        /// <param name="height">抛物线顶点视觉高度。</param>
        public ParabolaBulletMover(float speed, float height)
        {
            m_speed = Mathf.Max(0.1f, speed);
            m_height = Mathf.Max(0f, height);
        }

        /// <inheritdoc/>
        public bool UsesCollisionSweep => false;

        /// <inheritdoc/>
        public bool TriggerImpactOnFinish => true;

        /// <inheritdoc/>
        public void Reset(Bullet bullet)
        {
            m_startPoint = bullet.Position;
            m_landingPoint = bullet.TargetPoint;
            float distance = Vector2.Distance(m_startPoint, m_landingPoint);
            m_duration = Mathf.Max(0.05f, distance / m_speed);
            m_elapsed = 0f;
            bullet.VisualHeight = 0f;
        }

        /// <inheritdoc/>
        public bool Move(Bullet bullet, float deltaTime)
        {
            m_elapsed += deltaTime;
            float progress = Mathf.Clamp01(m_elapsed / m_duration);
            bullet.Position = Vector2.Lerp(m_startPoint, m_landingPoint, progress);
            // 标准二次抛物线：起落点高度为 0，中点达到配置顶点高度。
            bullet.VisualHeight = 4f * m_height * progress * (1f - progress);
            return progress >= 1f;
        }

        /// <inheritdoc/>
        public void Clear()
        {
            m_startPoint = Vector2.zero;
            m_landingPoint = Vector2.zero;
            m_duration = 0.05f;
            m_elapsed = 0f;
        }
    }

    /// <summary>直线轨迹强类型参数。</summary>
    public sealed class LineMoverArgs
    {
        /// <summary>飞行速度（单位/秒）。</summary>
        public float Speed { get; set; }

        /// <summary>最大射程（单位，默认 24）。</summary>
        public float MaxRange { get; set; }
    }

    /// <summary>直线轨迹构建器。</summary>
    public sealed class LineMoverBuilder : IBulletMoverBuilder<LineMoverArgs>
    {
        /// <inheritdoc/>
        public LineMoverArgs ParseArgs(BehaviorArgsMap args, string sourceContext)
        {
            float speed = args.GetRequiredFloat("speed");
            if (speed <= 0f)
            {
                throw new FormatException($"[BulletMover] {sourceContext} 的 speed 必须大于 0。");
            }

            float maxRange = args.GetOptionalFloat("maxRange", 24f);
            return new LineMoverArgs { Speed = speed, MaxRange = maxRange };
        }

        /// <inheritdoc/>
        public IBulletMover Build(LineMoverArgs args)
        {
            return new LineBulletMover(args.Speed, args.MaxRange);
        }
    }

    /// <summary>追踪轨迹强类型参数。</summary>
    public sealed class HomingMoverArgs
    {
        /// <summary>飞行速度（单位/秒）。</summary>
        public float Speed { get; set; }

        /// <summary>最大转向角速度（度/秒）。</summary>
        public float TurnRate { get; set; }

        /// <summary>最大射程（单位）。</summary>
        public float MaxRange { get; set; }

        /// <summary>目标失效时的降级行为。</summary>
        public EHomingLostPolicy OnLost { get; set; }
    }

    /// <summary>追踪轨迹构建器。</summary>
    public sealed class HomingMoverBuilder : IBulletMoverBuilder<HomingMoverArgs>
    {
        /// <inheritdoc/>
        public HomingMoverArgs ParseArgs(BehaviorArgsMap args, string sourceContext)
        {
            float speed = args.GetRequiredFloat("speed");
            if (speed <= 0f)
            {
                throw new FormatException($"[BulletMover] {sourceContext} 的 speed 必须大于 0。");
            }

            float turnRate = args.GetRequiredFloat("turnRate");
            if (turnRate < 0f)
            {
                throw new FormatException($"[BulletMover] {sourceContext} 的 turnRate 不能为负数。");
            }

            float maxRange = args.GetOptionalFloat("maxRange", 26f);
            string onLostRaw = args.GetOptionalString("onLost", "FlyStraight");
            EHomingLostPolicy onLost = args.ParseEnum<EHomingLostPolicy>(onLostRaw, "onLost");
            return new HomingMoverArgs
            {
                Speed = speed,
                TurnRate = turnRate,
                MaxRange = maxRange,
                OnLost = onLost,
            };
        }

        /// <inheritdoc/>
        public IBulletMover Build(HomingMoverArgs args)
        {
            return new HomingBulletMover(args.Speed, args.TurnRate, args.MaxRange, args.OnLost);
        }
    }

    /// <summary>抛物线轨迹强类型参数。</summary>
    public sealed class ParabolaMoverArgs
    {
        /// <summary>水平飞行速度（单位/秒）。</summary>
        public float Speed { get; set; }

        /// <summary>抛物线顶点拱起高度。</summary>
        public float Height { get; set; }
    }

    /// <summary>抛物线轨迹构建器。</summary>
    public sealed class ParabolaMoverBuilder : IBulletMoverBuilder<ParabolaMoverArgs>
    {
        /// <inheritdoc/>
        public ParabolaMoverArgs ParseArgs(BehaviorArgsMap args, string sourceContext)
        {
            float speed = args.GetRequiredFloat("speed");
            if (speed <= 0f)
            {
                throw new FormatException($"[BulletMover] {sourceContext} 的 speed 必须大于 0。");
            }

            float height = args.GetRequiredFloat("height");
            if (height < 0f)
            {
                throw new FormatException($"[BulletMover] {sourceContext} 的 height 不能为负数。");
            }

            return new ParabolaMoverArgs { Speed = speed, Height = height };
        }

        /// <inheritdoc/>
        public IBulletMover Build(ParabolaMoverArgs args)
        {
            return new ParabolaBulletMover(args.Speed, args.Height);
        }
    }
}
