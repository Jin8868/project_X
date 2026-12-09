using System.Collections;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace Game
{
    /// <summary>在玩具房逐只演示怪物接近围墙、被士兵击中和攻击围墙的动作。</summary>
    public sealed class ToyRoomArtPreview : MonoBehaviour
    {
        private enum EWeaponMotion
        {
            Dart,
            Water,
            Rocket,
            Rotary
        }

        private enum EApproachMotion
        {
            Straight,
            Clockwork,
            Glide,
            Stomp
        }

        [System.Serializable]
        private struct MonsterEntry
        {
            /// <summary>本轮出场的怪物。</summary>
            public ToyMonsterView View;

            /// <summary>怪物最终接触墙面时的横向偏移。</summary>
            public float LaneOffset;

            /// <summary>从柜门走到墙前所用的秒数。</summary>
            public float TravelSeconds;

            /// <summary>怪物到达墙前时的显示比例。</summary>
            public float Scale;

            /// <summary>场景位移与移动动画的配合方式。</summary>
            public EApproachMotion Motion;

            /// <summary>当前怪物的骨架节点。</summary>
            public SkeletonAnimation Actor => View.Spine;
        }

        [SerializeField] private Camera m_previewCamera; // 保持竖屏构图的相机。
        [SerializeField] private MonsterEntry[] m_lineup; // 按出场顺序配置的怪物。
        [SerializeField] private SkeletonAnimation m_soldier; // 朝向围墙射击的士兵。
        [SerializeField] private Transform m_entrance; // 柜门处的出场点。
        [SerializeField] private ToyBrickWall m_wall; // 接收攻击事件并显示血量的围墙。
        [SerializeField] private SpriteRenderer m_dart; // 泡沫弹。
        [SerializeField] private SpriteRenderer m_flash; // 枪口火光。
        [SerializeField] private SpriteRenderer m_impact; // 命中位置的闪光。
        [SerializeField] private EWeaponMotion m_weaponMotion; // 预览时采用的持枪发射动作。
        [SerializeField, Min(0.1f)] private float m_attackSpeed = 1f; // 发射动作的播放倍率。
        private Bone m_muzzleBone; // 士兵枪口的发射点。
        private bool m_shotFired; // 在射击动画的发射帧置位。

        private LineRenderer m_tracer; // 子弹飞行时短暂可见的渐细拖尾。
        private Vector3 m_cameraRest; // 镜头震动的静止位置。
        private float m_impactStrength; // 当前落地或重击产生的震幅。
        private float m_impactAge; // 从震动开始经过的秒数。

        private SkeletonAnimation m_target; // 当前守墙角色追踪的怪物。
        private Bone m_targetChest; // 瞄准位置随怪物动作移动。
        private float m_barrelAngle; // 枪管在准备姿势下相对于横轴的角度。
        private float m_barrelOffset; // 枪管中心线到角色旋转中心的有符号垂距。
        private Vector3 m_contactPosition; // 当前怪物在城墙上的实际落点。

        private IEnumerator Start()
        {
            m_cameraRest = m_previewCamera.transform.localPosition;
            PrepareTracer();
            // 先收起整组演员，保证同一时间只有当前怪物出现在柜门前。
            foreach (MonsterEntry entry in m_lineup)
            {
                entry.View.gameObject.SetActive(false);
            }

            m_soldier.Initialize(false);
            m_soldier.Skeleton.UpdateWorldTransform(Spine.Physics.None);
            m_muzzleBone = m_soldier.Skeleton.FindBone("muzzle");
            Bone barrelBase = m_soldier.Skeleton.FindBone("barrelBase");
            Vector2 grip = new Vector2(barrelBase.AppliedPose.WorldX, barrelBase.AppliedPose.WorldY);
            Vector2 muzzle = new Vector2(m_muzzleBone.AppliedPose.WorldX, m_muzzleBone.AppliedPose.WorldY);
            Vector2 bore = (muzzle - grip).normalized;
            m_barrelAngle = Mathf.Atan2(bore.y, bore.x) * Mathf.Rad2Deg;
            m_barrelOffset = (bore.x * muzzle.y - bore.y * muzzle.x) * m_soldier.transform.lossyScale.x;
            m_soldier.AnimationState.SetAnimation(0, "idle", true);
            while (m_lineup.Length > 0)
            {
                foreach (MonsterEntry entry in m_lineup)
                {
                    m_wall.RestoreHealth();
                    yield return ApproachWall(entry);
                    yield return Shoot(entry.View);
                    yield return StrikeWall(entry);
                    m_target = null;
                    entry.View.gameObject.SetActive(false);
                }
            }
        }

        private void LateUpdate()
        {
            m_previewCamera.orthographicSize = Mathf.Max(9.6f, 5.4f / m_previewCamera.aspect);
            m_wall.FitWidth(2f * m_previewCamera.orthographicSize * m_previewCamera.aspect);
            if (m_target != null)
            {
                // 枪口位于右肩外侧，近距离瞄准时补偿它相对旋转中心的偏移。
                Vector2 direction = BonePosition(m_target, m_targetChest) - m_soldier.transform.position;
                float distance = Mathf.Max(direction.magnitude, 0.001f);
                float parallax = Mathf.Asin(Mathf.Clamp(m_barrelOffset / distance, -1f, 1f)) * Mathf.Rad2Deg;
                float heading = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - m_barrelAngle - parallax;
                Transform soldier = m_soldier.transform;
                float turn = Mathf.MoveTowardsAngle(soldier.eulerAngles.z, heading, 280f * Time.deltaTime);
                soldier.rotation = Quaternion.Euler(0f, 0f, turn);
            }

            m_impactAge += Time.deltaTime;
            float envelope = Mathf.Clamp01(1f - m_impactAge / 0.19f);
            float offset = m_impactStrength * envelope * envelope * Mathf.Sin(m_impactAge * 65f);
            m_previewCamera.transform.localPosition = m_cameraRest + Vector3.up * offset;
        }

        private void PrepareTracer()
        {
            // 拖尾在世界坐标中连接弹体与刚走过的一小段路径。
            GameObject trail = new GameObject("ShotTrail");
            trail.transform.SetParent(transform, false);
            m_tracer = trail.AddComponent<LineRenderer>();
            m_tracer.sharedMaterial = m_dart.sharedMaterial;
            m_tracer.useWorldSpace = true;
            m_tracer.positionCount = 2;
            m_tracer.startWidth = 0.012f;
            m_tracer.endWidth = 0.085f;
            m_tracer.sortingLayerID = m_dart.sortingLayerID;
            m_tracer.sortingOrder = m_dart.sortingOrder - 1;
            m_tracer.enabled = false;
        }

        private IEnumerator ApproachWall(MonsterEntry entry)
        {
            // 先放到入口，再启用渲染。不同怪物的移动周期由各自的 Spine 资源决定。
            Transform actor = entry.View.transform;
            Vector3 start = m_entrance.position;
            m_contactPosition = m_wall.ContactPosition + Vector3.right * entry.LaneOffset;
            Vector3 end = m_contactPosition + Vector3.up * 0.12f;
            actor.position = start;
            actor.gameObject.SetActive(true);
            entry.Actor.Initialize(false);
            entry.Actor.AnimationState.ClearTracks();
            entry.Actor.Skeleton.SetupPose();
            entry.View.RestoreHealth();
            m_target = entry.Actor;
            m_targetChest = entry.Actor.Skeleton.FindBone("torso");
            TrackEntry move = entry.Actor.AnimationState.SetAnimation(0, "move", true);
            bool heavy = entry.Motion == EApproachMotion.Stomp;
            if (heavy)
            {
                move.Event += HandleFootfall;
            }

            // 在最后一帧明确落到接触点，避免受击和攻击的位置受帧率影响。
            for (float elapsed = 0f; elapsed < entry.TravelSeconds; elapsed += Time.deltaTime)
            {
                float progress = elapsed / entry.TravelSeconds;
                float cycles = elapsed / move.Animation.Duration;
                float distance = progress;
                float lateral = 0f;
                if (entry.Motion == EApproachMotion.Glide)
                {
                    float envelope = Mathf.Sin(progress * Mathf.PI);
                    lateral = 1.2f * Mathf.Sin(2f * Mathf.PI * cycles) * envelope * envelope;
                }
                else if (heavy || entry.Motion == EApproachMotion.Clockwork)
                {
                    // 落脚时略停，换重心时向前，整步累计位移仍与路线长度一致。
                    float wave = Mathf.Sin(4f * Mathf.PI * cycles);
                    distance -= wave * move.Animation.Duration * 0.067f / entry.TravelSeconds;
                }

                actor.position = Vector3.Lerp(start, end, distance) + Vector3.right * lateral;
                // 角色先从柜内的暗处显现，再随接近镜头逐渐放大。
                float emergence = Mathf.SmoothStep(0.12f, 0.58f, Mathf.Clamp01(progress / 0.12f));
                float perspective = Mathf.Lerp(emergence, 1f, progress);
                actor.localScale = Vector3.one * (perspective * entry.Scale);
                yield return null;
            }

            actor.position = end;
            actor.localScale = Vector3.one * entry.Scale;
            if (heavy)
            {
                move.Event -= HandleFootfall;
            }
        }

        private void HandleFootfall(TrackEntry entry, Spine.Event animationEvent)
        {
            if (animationEvent.Data.Name == "footfall")
            {
                StartCameraImpulse(0.048f);
            }
        }

        private void StartCameraImpulse(float strength)
        {
            m_impactStrength = strength;
            m_impactAge = 0f;
        }

        private IEnumerator Shoot(ToyMonsterView view)
        {
            SkeletonAnimation monster = view.Spine;
            // 枪口关键帧决定出弹时刻，枪身和士兵可以在子弹飞行期间继续回稳。
            m_shotFired = false;
            TrackEntry shot = m_soldier.AnimationState.SetAnimation(1, GetShotAnimation(), false);
            shot.TimeScale = Mathf.Max(0.1f, m_attackSpeed);
            shot.MixDuration = 0f;
            shot.Event += HandleFire;
            while (!m_shotFired && !shot.IsComplete)
            {
                yield return null;
            }

            shot.Event -= HandleFire;
            // 发射层随自己的节奏回稳，底层待机保持连续。一次释放可供弹道层派生多枚子弹。
            m_soldier.AnimationState.AddEmptyAnimation(1, 0.06f / shot.TimeScale, 0f);
            Bone chest = monster.Skeleton.FindBone("torso");
            Vector3 origin = BonePosition(m_soldier, m_muzzleBone);
            Vector3 target = BonePosition(monster, chest);
            float duration = Mathf.Max(0.12f, Vector3.Distance(origin, target) / 22f);
            Vector3 direction = (target - origin).normalized;
            Color trailColor = m_weaponMotion == EWeaponMotion.Water
                ? new Color(0.33f, 0.89f, 1f)
                : new Color(1f, 0.79f, 0.36f);
            m_tracer.startColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
            m_tracer.endColor = trailColor;
            m_tracer.enabled = true;
            m_flash.transform.up = direction;
            m_dart.enabled = true;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                target = BonePosition(monster, chest);
                m_dart.transform.up = target - origin;
                m_dart.transform.position = Vector3.Lerp(origin, target, elapsed / duration);
                float travel = Vector3.Distance(origin, m_dart.transform.position);
                m_tracer.SetPosition(0, m_dart.transform.position - direction * Mathf.Min(travel, 0.76f));
                m_tracer.SetPosition(1, m_dart.transform.position);
                float flare = Mathf.Clamp01(1f - elapsed / 0.085f);
                m_flash.transform.position = BonePosition(m_soldier, m_muzzleBone) + direction * 0.15f;
                m_flash.transform.localScale = new Vector3(0.78f, 1.45f, 1f) * flare;
                m_flash.enabled = flare > 0f;
                yield return null;
            }

            // 受击完整播放后，才允许当前怪物起手反击。
            m_flash.enabled = false;
            m_dart.enabled = false;
            m_tracer.enabled = false;
            view.TakeDamage(1);
            TrackEntry hit = monster.AnimationState.SetAnimation(0, "hit", false);
            yield return ShowImpact(target);
            while (!hit.IsComplete)
            {
                yield return null;
            }
        }

        private string GetShotAnimation()
        {
            switch (m_weaponMotion)
            {
                case EWeaponMotion.Water:
                    return "waterShot";
                case EWeaponMotion.Rocket:
                    return "heavyShot";
                case EWeaponMotion.Rotary:
                    return "rapidShot";
                default:
                    return "shoot";
            }
        }

        private void HandleFire(TrackEntry entry, Spine.Event animationEvent)
        {
            if (animationEvent.Data.Name == "fire")
            {
                m_shotFired = true;
            }
        }

        private IEnumerator StrikeWall(MonsterEntry entry)
        {
            // 各怪物在自己的咬合、扑击或挥爪帧触发围墙反馈。
            TrackEntry attack = entry.Actor.AnimationState.SetAnimation(0, "attack", false);
            attack.Event += HandleWallHit;
            if (entry.Motion == EApproachMotion.Stomp)
            {
                attack.Event += HandleHeavyImpact;
            }
            while (!attack.IsComplete)
            {
                yield return null;
            }

            attack.Event -= HandleWallHit;
            if (entry.Motion == EApproachMotion.Stomp)
            {
                attack.Event -= HandleHeavyImpact;
            }
            yield return new WaitForSeconds(0.25f);
        }

        private void HandleHeavyImpact(TrackEntry entry, Spine.Event animationEvent)
        {
            if (animationEvent.Data.Name == "wallHit")
            {
                StartCameraImpulse(0.15f);
            }
        }

        private void HandleWallHit(TrackEntry entry, Spine.Event animationEvent)
        {
            if (animationEvent.Data.Name == "wallHit")
            {
                m_wall.TakeDamage(1);
                StartCoroutine(ShowImpact(m_contactPosition));
            }
        }

        private IEnumerator ShowImpact(Vector3 position)
        {
            m_impact.transform.position = position;
            m_impact.enabled = true;
            yield return new WaitForSeconds(0.12f);
            m_impact.enabled = false;
        }

        private static Vector3 BonePosition(SkeletonAnimation actor, Bone bone)
        {
            return actor.transform.TransformPoint(bone.AppliedPose.WorldX, bone.AppliedPose.WorldY, 0f);
        }
    }
}
