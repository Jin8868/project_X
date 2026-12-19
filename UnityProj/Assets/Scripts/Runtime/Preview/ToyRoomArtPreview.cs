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

            /// <summary>预览时停在围墙上方的距离，零沿用原有贴墙动作。</summary>
            public float WallDistance;

            /// <summary>依次展示普通攻击、两招技能和狂暴。</summary>
            public bool PreviewSkills;

            /// <summary>当前怪物的骨架节点。</summary>
            public SkeletonAnimation Actor => View.Spine;
        }

        [SerializeField] private Camera m_previewCamera; // 保持竖屏构图的相机。
        [SerializeField] private MonsterEntry[] m_lineup; // 按出场顺序配置的怪物。
        [SerializeField, Min(0)] private int m_firstMonsterIndex; // 从指定序号开始循环，便于单独检查新角色。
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
        private Bone m_aimPivot; // 双手转向时经过的肩部支点。
        private TrackEntry m_aimPose; // 单独采样上身朝向，让待机和攻击继续控制各自动作。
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
            m_muzzleBone = m_soldier.Skeleton.FindBone("muzzle");
            m_aimPivot = m_soldier.Skeleton.FindBone("shoulder");
            m_soldier.AnimationState.SetAnimation(0, "idle", true);
            // 朝向轨道从左到右排列，停在中间的正背面姿势起步。
            m_aimPose = m_soldier.AnimationState.SetAnimation(2, "aim", false);
            m_aimPose.TimeScale = 0f;
            m_aimPose.TrackTime = m_aimPose.Animation.Duration * 0.5f;
            if (m_lineup.Length == 0)
            {
                yield break;
            }

            // 从指定角色开始，走完尾部后继续展示原有怪物。
            int index = Mathf.Clamp(m_firstMonsterIndex, 0, m_lineup.Length - 1);
            while (true)
            {
                MonsterEntry entry = m_lineup[index];
                m_wall.RestoreHealth();
                yield return ApproachWall(entry);
                yield return Shoot(entry.View);
                if (entry.PreviewSkills)
                {
                    yield return ShowBossActions(entry.Actor);
                }
                else
                {
                    yield return StrikeWall(entry);
                }

                m_target = null;
                entry.View.gameObject.SetActive(false);
                index = (index + 1) % m_lineup.Length;
            }
        }

        private IEnumerator ShowBossActions(SkeletonAnimation actor)
        {
            // 动作在主轨播放，预览用的投射物和落点独立于正式战斗逻辑。
            yield return PlayBossAction(actor, "attack", "previewAttack");
            yield return PlayBossAction(actor, "skill1", "previewSkill1");
            yield return PlayBossAction(actor, "skill2", "previewSkill2");
            yield return PlayBossAction(actor, "roar", null);
        }

        private IEnumerator PlayBossAction(SkeletonAnimation actor, string actionName, string effectsName)
        {
            var state = actor.AnimationState;
            TrackEntry action = state.SetAnimation(0, actionName, false);
            TrackEntry effects = null;
            if (effectsName != null)
            {
                effects = state.SetAnimation(1, effectsName, false);
                effects.MixDuration = 0f;
                effects.Event += HandleBossImpact;
            }

            // 投射物有独立飞行时间，收招后等最后一次命中再切换。
            while (!action.IsComplete || (effects != null && !effects.IsComplete))
            {
                yield return null;
            }

            if (effects != null)
            {
                effects.Event -= HandleBossImpact;
                state.ClearTrack(1);
            }

            state.SetAnimation(0, "idle", true);
            yield return new WaitForSeconds(0.4f);
        }

        private void LateUpdate()
        {
            m_previewCamera.orthographicSize = Mathf.Max(9.6f, 5.4f / m_previewCamera.aspect);
            m_wall.FitWidth(2f * m_previewCamera.orthographicSize * m_previewCamera.aspect);
            if (m_target != null)
            {
                // 以随上身移动的肩部为基准采样左右各 40 度的姿势，双脚始终落在原位。
                Vector3 target = BonePosition(m_target, m_targetChest);
                Vector3 direction = target - BonePosition(m_soldier, m_aimPivot);
                float heading = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
                float duration = m_aimPose.Animation.Duration;
                float poseTime = Mathf.InverseLerp(-40f, 40f, heading) * duration;
                m_aimPose.TrackTime = Mathf.MoveTowards(m_aimPose.TrackTime, poseTime, 2f * duration * Time.deltaTime);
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
            float distanceToWall = entry.WallDistance > 0f ? entry.WallDistance : 0.12f;
            Vector3 end = m_contactPosition + Vector3.up * distanceToWall;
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

                // 柜内空间有限，按越过门槛的距离逐步恢复体型和房间光照。
                float light = Mathf.SmoothStep(0f, 1f, (start.y - actor.position.y) / 1.4f);
                float size = Mathf.Lerp(0.24f, 0.47f * entry.Scale, light);
                actor.localScale = Vector3.one * Mathf.Lerp(size, entry.Scale, progress);
                entry.Actor.Skeleton.SetColor(Color.Lerp(new Color(0.46f, 0.34f, 0.52f, 0.65f), Color.white, light));
                yield return null;
            }

            actor.position = end;
            actor.localScale = Vector3.one * entry.Scale;
            entry.Actor.Skeleton.SetColor(Color.white);
            if (heavy)
            {
                move.Event -= HandleFootfall;
            }

            if (entry.PreviewSkills)
            {
                entry.Actor.AnimationState.SetAnimation(0, "idle", true);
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
            // 仅在骨架提供受击轨道时播放，缺少该轨道时保留原有命中闪光。
            var hitAnimation = monster.Skeleton.Data.FindAnimation("hit");
            TrackEntry hit = hitAnimation == null ? null : monster.AnimationState.SetAnimation(0, hitAnimation, false);
            yield return ShowImpact(target);
            while (hit != null && !hit.IsComplete)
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

        private void HandleBossImpact(TrackEntry entry, Spine.Event animationEvent)
        {
            // 特效轨已在每发弹体的落点显示火花，避免在围墙中心重复播放。
            if (animationEvent.Data.Name == "wallHit")
            {
                m_wall.TakeDamage(1);
                StartCameraImpulse(0.08f);
            }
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
