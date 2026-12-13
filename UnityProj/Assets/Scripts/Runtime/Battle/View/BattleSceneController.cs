using Spine;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 玩具房战斗场景控制器：维护相机竖屏适配、城墙血条同步、士兵瞄准与开火表现及表现层绑定器刷新。
    /// </summary>
    public sealed class BattleSceneController : MonoBehaviour
    {
        private const float DEFAULTORTHOGRAPHICSIZE = 9.6f; // 默认竖屏正交相机半高。
        private const float DEFAULTASPECTHALFWIDTH = 5.4f; // 保证最小水平可见半宽的参考值。

        [SerializeField] private Camera m_battleCamera; // 战斗场景主相机。
        [SerializeField] private SpriteRenderer m_backgroundRenderer; // 玩具房背景精灵渲染器。
        [SerializeField] private Transform m_spawnAnchor; // 怪物出场的衣柜入口锚点。
        [SerializeField] private ToyBrickWall m_brickWall; // 底部防御城墙视图。
        [SerializeField] private SkeletonAnimation m_soldierSpine; // 守墙玩具士兵骨架动画。
        [SerializeField] private Transform m_unitRoot; // 运行时怪物视图挂载根节点。
        [SerializeField] private Transform m_bulletRoot; // 运行时子弹与特效视图挂载根节点。

        private BattleContext m_context; // 当前绑定的单局战斗上下文。
        private BattleUnitViewBinder m_unitViewBinder; // 战斗单位表现层绑定器。
        private BattleBulletViewBinder m_bulletViewBinder; // 子弹与特效表现层绑定器。
        private BattleDamageTextPlayer m_damageTextPlayer; // 玩具画风伤害飘字对象池播放器。
        private PlayerUnit m_boundPlayer; // 当前绑定的己方主控单位。
        private Vector3 m_cameraRestPosition; // 相机未震动时的静止局部坐标。
        private float m_cameraImpulseStrength; // 当前镜头震动幅度。
        private float m_cameraImpulseAge; // 当前震动已持续秒数。
        private Bone m_aimPivotBone; // 士兵瞄准旋转的肩部参考骨骼。
        private Bone m_muzzleBone; // 士兵发射武器子弹的枪口骨骼。
        private TrackEntry m_aimPoseTrack; // 士兵上身朝向混合轨道。
        private bool m_isBound; // 是否已完成单局战斗上下文绑定。

        /// <summary>获取怪物入口出生世界坐标。</summary>
        public Vector2 SpawnPosition => m_spawnAnchor != null
            ? new Vector2(m_spawnAnchor.position.x, m_spawnAnchor.position.y)
            : new Vector2(0f, 6.45f);

        /// <summary>获取城墙前沿与怪物接触的世界坐标。</summary>
        public Vector2 WallContactPosition => m_brickWall != null
            ? new Vector2(m_brickWall.ContactPosition.x, m_brickWall.ContactPosition.y)
            : new Vector2(0f, -5.95f);

        /// <summary>获取士兵站立位置的世界坐标。</summary>
        public Vector2 SoldierPosition => m_soldierSpine != null
            ? new Vector2(m_soldierSpine.transform.position.x, m_soldierSpine.transform.position.y)
            : new Vector2(0f, -8.77f);

        /// <summary>获取运行时怪物视图父节点。</summary>
        public Transform UnitRoot => m_unitRoot != null ? m_unitRoot : transform;

        /// <summary>获取运行时子弹与特效父节点。</summary>
        public Transform BulletRoot => m_bulletRoot != null ? m_bulletRoot : transform;

        /// <summary>
        /// 将当前战斗场景与单局战斗上下文、模拟世界及表现绑定器关联。
        /// </summary>
        /// <param name="context">单局战斗共享上下文。</param>
        /// <param name="unitViewBinder">单位表现层绑定器。</param>
        /// <param name="bulletViewBinder">子弹表现层绑定器。</param>
        public void BindSession(
            BattleContext context,
            BattleUnitViewBinder unitViewBinder,
            BattleBulletViewBinder bulletViewBinder)
        {
            UnbindSession();
            if (context == null)
            {
                return;
            }

            m_context = context;
            m_unitViewBinder = unitViewBinder;
            m_bulletViewBinder = bulletViewBinder;
            m_isBound = true;

            if (m_battleCamera != null)
            {
                m_cameraRestPosition = m_battleCamera.transform.localPosition;
            }

            // 应用关卡表预加载的背景贴图，未配置或未加载时沿用场景默认背景。
            if (m_backgroundRenderer != null && context.ResourceCache.BackgroundSprite != null)
            {
                m_backgroundRenderer.sprite = context.ResourceCache.BackgroundSprite;
            }

            InitializeSoldierAnimation();
            BindPlayerUnit(context.PlayerUnit);
            SyncSoldierMuzzleOrigin();

            m_damageTextPlayer = new BattleDamageTextPlayer(BulletRoot);
            if (m_unitViewBinder != null)
            {
                m_unitViewBinder.UnitDamaged += HandleUnitDamaged;
                m_unitViewBinder.UnitHealed += HandleUnitHealed;
            }

            if (context.Simulation != null)
            {
                context.Simulation.BulletManager.BulletSpawned += HandleBulletSpawned;
                context.Simulation.DisplayBus.DisplayEventRaised += HandleDisplayEvent;
            }

            context.Clock.EffectiveTimeScaleChanged += HandleEffectiveTimeScaleChanged;
            HandleEffectiveTimeScaleChanged(context.Clock.EffectiveTimeScale);
            FitCameraAndWall();
        }

        /// <summary>
        /// 重新同步城墙血条显示（供原地复活恢复满血时调用）。
        /// </summary>
        public void RefreshWallHealth()
        {
            if (m_brickWall != null && m_boundPlayer != null)
            {
                m_brickWall.SyncHealth(
                    m_boundPlayer.Attr.CurrentHp,
                    m_boundPlayer.Attr.Get(EAttrType.MaxHp),
                    flashOnDamage: false);
            }
        }

        /// <summary>
        /// 解除场景与当前战斗会话的全部事件订阅。
        /// </summary>
        public void UnbindSession()
        {
            if (!m_isBound)
            {
                return;
            }

            m_isBound = false;
            if (m_boundPlayer != null)
            {
                m_boundPlayer.ClearLaunchOrigin();
                m_boundPlayer.OnHurt -= HandlePlayerHurt;
                m_boundPlayer.OnHealed -= HandlePlayerHealed;
                m_boundPlayer = null;
            }

            if (m_context != null)
            {
                if (m_context.Simulation != null)
                {
                    m_context.Simulation.BulletManager.BulletSpawned -= HandleBulletSpawned;
                    m_context.Simulation.DisplayBus.DisplayEventRaised -= HandleDisplayEvent;
                }

                m_context.Clock.EffectiveTimeScaleChanged -= HandleEffectiveTimeScaleChanged;
                m_context = null;
            }

            if (m_unitViewBinder != null)
            {
                m_unitViewBinder.UnitDamaged -= HandleUnitDamaged;
                m_unitViewBinder.UnitHealed -= HandleUnitHealed;
            }

            m_damageTextPlayer?.Dispose();
            m_damageTextPlayer = null;
            m_unitViewBinder = null;
            m_bulletViewBinder = null;
            m_aimPoseTrack = null;
            m_aimPivotBone = null;
            m_muzzleBone = null;
            m_cameraImpulseStrength = 0f;
            if (m_battleCamera != null)
            {
                m_battleCamera.transform.localPosition = m_cameraRestPosition;
            }
        }

        /// <summary>
        /// 立即清场波次残留的伤害飘字与命中/枪口视觉特效（供波次清空或新一波倒计时开始时调用）。
        /// </summary>
        public void ClearWaveVisualResidue()
        {
            m_damageTextPlayer?.ClearActivePopups();
            m_bulletViewBinder?.ClearActiveFx();
        }

        private void Awake()
        {
            if (m_battleCamera != null)
            {
                m_cameraRestPosition = m_battleCamera.transform.localPosition;
            }

            FitCameraAndWall();
        }

        private void LateUpdate()
        {
            FitCameraAndWall();
            if (!m_isBound || m_context == null)
            {
                return;
            }

            // 同步战斗逻辑层单位与子弹坐标到 Unity 表现节点。
            float scaledDeltaTime = Time.deltaTime * m_context.Clock.EffectiveTimeScale;
            m_unitViewBinder?.SyncTransforms();
            m_unitViewBinder?.TickFeedback(scaledDeltaTime);
            m_bulletViewBinder?.SyncTransforms();
            m_damageTextPlayer?.Tick(scaledDeltaTime);

            // 士兵上身朝向自动追踪最近存活敌人，并同步最新枪口世界坐标供下一发子弹从枪口出膛。
            UpdateSoldierAim(scaledDeltaTime);
            SyncSoldierMuzzleOrigin();
            UpdateCameraShake(Time.deltaTime);
        }

        private void OnDestroy()
        {
            UnbindSession();
        }

        private void BindPlayerUnit(PlayerUnit playerUnit)
        {
            if (m_boundPlayer != null)
            {
                m_boundPlayer.OnHurt -= HandlePlayerHurt;
                m_boundPlayer.OnHealed -= HandlePlayerHealed;
            }

            m_boundPlayer = playerUnit;
            if (m_boundPlayer != null)
            {
                m_boundPlayer.OnHurt += HandlePlayerHurt;
                m_boundPlayer.OnHealed += HandlePlayerHealed;
                RefreshWallHealth();
            }
        }

        private void InitializeSoldierAnimation()
        {
            if (m_soldierSpine == null)
            {
                return;
            }

            m_soldierSpine.Initialize(false);
            if (m_soldierSpine.Skeleton != null)
            {
                m_aimPivotBone = m_soldierSpine.Skeleton.FindBone("shoulder");
                m_muzzleBone = m_soldierSpine.Skeleton.FindBone("muzzle");
            }

            if (m_soldierSpine.AnimationState != null)
            {
                m_soldierSpine.AnimationState.SetAnimation(0, "idle", true);
                m_aimPoseTrack = m_soldierSpine.AnimationState.SetAnimation(2, "aim", false);
                if (m_aimPoseTrack != null && m_aimPoseTrack.Animation != null)
                {
                    m_aimPoseTrack.TimeScale = 0f;
                    m_aimPoseTrack.TrackTime = m_aimPoseTrack.Animation.Duration * 0.5f;
                }
            }
        }

        private void FitCameraAndWall()
        {
            if (m_battleCamera == null)
            {
                return;
            }

            m_battleCamera.orthographicSize = Mathf.Max(
                DEFAULTORTHOGRAPHICSIZE,
                DEFAULTASPECTHALFWIDTH / Mathf.Max(0.1f, m_battleCamera.aspect));

            if (m_brickWall != null)
            {
                float visibleWidth = 2f * m_battleCamera.orthographicSize * m_battleCamera.aspect;
                m_brickWall.FitWidth(visibleWidth);
            }
        }

        private void UpdateSoldierAim(float deltaTime)
        {
            if (m_soldierSpine == null || m_aimPoseTrack == null || m_aimPoseTrack.Animation == null)
            {
                return;
            }

            if (m_context.Simulation == null || m_boundPlayer == null || deltaTime <= 0f)
            {
                return;
            }

            CombatUnitBase nearestEnemy = m_context.Simulation.UnitManager.FindEnemyTarget(
                m_boundPlayer,
                Game.Config.ETargetStrategy.Nearest,
                0f);
            if (nearestEnemy == null)
            {
                return;
            }

            Vector3 pivot = m_aimPivotBone != null
                ? m_soldierSpine.transform.TransformPoint(
                    m_aimPivotBone.AppliedPose.WorldX,
                    m_aimPivotBone.AppliedPose.WorldY,
                    0f)
                : m_soldierSpine.transform.position;
            Vector3 direction = new Vector3(nearestEnemy.Position.x, nearestEnemy.Position.y, 0f) - pivot;
            float heading = Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
            float duration = m_aimPoseTrack.Animation.Duration;
            float targetTime = Mathf.InverseLerp(-40f, 40f, heading) * duration;
            m_aimPoseTrack.TrackTime = Mathf.MoveTowards(
                m_aimPoseTrack.TrackTime,
                targetTime,
                2.5f * duration * deltaTime);
        }

        private void SyncSoldierMuzzleOrigin()
        {
            if (m_boundPlayer == null || m_soldierSpine == null)
            {
                return;
            }

            if (m_muzzleBone != null)
            {
                Vector3 muzzleWorld = m_soldierSpine.transform.TransformPoint(
                    m_muzzleBone.AppliedPose.WorldX,
                    m_muzzleBone.AppliedPose.WorldY,
                    0f);
                m_boundPlayer.SetLaunchOrigin(new Vector2(muzzleWorld.x, muzzleWorld.y));
                return;
            }

            Vector3 fallbackPos = m_soldierSpine.transform.position;
            m_boundPlayer.SetLaunchOrigin(new Vector2(fallbackPos.x, fallbackPos.y + 1.55f));
        }

        private void UpdateCameraShake(float deltaTime)
        {
            if (m_battleCamera == null || m_cameraImpulseStrength <= 0f)
            {
                return;
            }

            m_cameraImpulseAge += deltaTime;
            float envelope = Mathf.Clamp01(1f - m_cameraImpulseAge / 0.19f);
            if (envelope <= 0f)
            {
                m_cameraImpulseStrength = 0f;
                m_battleCamera.transform.localPosition = m_cameraRestPosition;
                return;
            }

            float offset = m_cameraImpulseStrength * envelope * envelope * Mathf.Sin(m_cameraImpulseAge * 65f);
            m_battleCamera.transform.localPosition = m_cameraRestPosition + Vector3.up * offset;
        }

        private void HandlePlayerHurt(CombatUnitBase unit, CombatUnitBase attacker, float damage)
        {
            if (m_brickWall != null)
            {
                m_brickWall.SyncHealth(
                    unit.Attr.CurrentHp,
                    unit.Attr.Get(EAttrType.MaxHp),
                    flashOnDamage: true);
            }

            Vector3 wallPopupPos = new Vector3(WallContactPosition.x, WallContactPosition.y + 0.65f, 0f);
            m_damageTextPlayer?.ShowPopup(wallPopupPos, damage, EDamagePopupType.PlayerHurt);
            TriggerCameraImpulse(0.08f);
        }

        private void HandlePlayerHealed(CombatUnitBase unit, float healAmount)
        {
            RefreshWallHealth();
            Vector3 wallPopupPos = new Vector3(WallContactPosition.x, WallContactPosition.y + 0.85f, 0f);
            m_damageTextPlayer?.ShowPopup(wallPopupPos, healAmount, EDamagePopupType.Heal);
        }

        private void HandleUnitDamaged(
            CombatUnitBase unit,
            CombatUnitBase attacker,
            float damage,
            bool isCrit)
        {
            if (unit == null || unit is PlayerUnit || m_damageTextPlayer == null)
            {
                return;
            }

            EDamagePopupType popupType = ResolveDamagePopupType(attacker, damage, isCrit);
            float heightOffset = unit.HasTag(EUnitTag.Boss) ? 2.2f : 1.35f;
            Vector3 popupPos = new Vector3(unit.Position.x, unit.Position.y + heightOffset, 0f);
            m_damageTextPlayer.ShowPopup(popupPos, damage, popupType);
        }

        private void HandleUnitHealed(CombatUnitBase unit, float healAmount)
        {
            if (unit == null || unit is PlayerUnit || m_damageTextPlayer == null)
            {
                return;
            }

            float heightOffset = unit.HasTag(EUnitTag.Boss) ? 2.2f : 1.35f;
            Vector3 popupPos = new Vector3(unit.Position.x, unit.Position.y + heightOffset, 0f);
            m_damageTextPlayer.ShowPopup(popupPos, healAmount, EDamagePopupType.Heal);
        }

        private static EDamagePopupType ResolveDamagePopupType(
            CombatUnitBase attacker,
            float damage,
            bool isCrit)
        {
            if (isCrit)
            {
                return EDamagePopupType.Crit;
            }

            // 相对攻击者基础攻击达到 1.25 倍以上（如狙击/增伤/易伤）或超过 22 点视为中等黄字伤害。
            float mediumThreshold = attacker != null
                ? Mathf.Max(22f, attacker.Attr.Get(EAttrType.Atk) * 1.25f)
                : 22f;
            if (damage >= mediumThreshold)
            {
                return EDamagePopupType.Medium;
            }

            return EDamagePopupType.Normal;
        }

        private void HandleBulletSpawned(Bullet bullet)
        {
            if (bullet == null || bullet.Owner != m_boundPlayer || m_soldierSpine == null)
            {
                return;
            }

            if (m_soldierSpine.AnimationState != null)
            {
                TrackEntry shotTrack = m_soldierSpine.AnimationState.SetAnimation(1, "shoot", false);
                if (shotTrack != null)
                {
                    shotTrack.MixDuration = 0f;
                    m_soldierSpine.AnimationState.AddEmptyAnimation(1, 0.06f, 0f);
                }
            }
        }

        private void HandleDisplayEvent(CombatUnitBase source, string eventName)
        {
            if (string.Equals(eventName, "camera_shake", System.StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.12f);
            }
        }

        private void HandleEffectiveTimeScaleChanged(float effectiveTimeScale)
        {
            if (m_soldierSpine != null)
            {
                m_soldierSpine.timeScale = effectiveTimeScale;
            }
        }

        private void TriggerCameraImpulse(float strength)
        {
            m_cameraImpulseStrength = Mathf.Max(m_cameraImpulseStrength, strength);
            m_cameraImpulseAge = 0f;
        }
    }
}
