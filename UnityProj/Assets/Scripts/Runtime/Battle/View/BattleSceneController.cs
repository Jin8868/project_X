using System;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Spine;
using Spine.Unity;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 玩具房战斗场景控制器：负责运行时动态加载关卡背景、防线城墙与主角预制体，并维护相机竖屏适配、城墙血条同步、士兵瞄准与开火表现。
    /// </summary>
    public sealed class BattleSceneController : MonoBehaviour
    {
        private const float DEFAULTORTHOGRAPHICSIZE = 9.6f; // 默认竖屏正交相机半高。
        private const float DEFAULTASPECTHALFWIDTH = 5.4f; // 保证最小水平可见半宽的参考值。
        private const int BACKGROUNDSORTINGORDER = -20; // 战场背景默认渲染层级。
        private const string DEFAULTBACKGROUNDSPRITELOCATION = "Textures/Battle/ToyRoom/ToyBedroom"; // 兜底战场背景贴图地址。
        private const string DEFAULTWALLPREFABLOCATION = "Prefabs/Battle/ToyBrickWall"; // 默认防线城墙预制体地址。
        private const string DEFAULTHEROPREFABLOCATION = "Prefabs/Battle/Heroes/Hero_DartTrooper"; // 默认守墙主角预制体地址。

        [SerializeField] private Camera m_battleCamera; // 战斗场景主相机。
        [SerializeField] private Transform m_backgroundAnchor; // 关卡背景动态挂载锚点。
        [SerializeField] private Transform m_spawnAnchor; // 怪物出场的衣柜入口锚点。
        [SerializeField] private Transform m_wallAnchor; // 防线城墙动态挂载锚点。
        [SerializeField] private Transform m_heroAnchor; // 守墙主角动态挂载锚点。
        [SerializeField] private SpriteRenderer m_backgroundRenderer; // 可选静态兜底或运行时创建的背景渲染器。
        [SerializeField] private ToyBrickWall m_brickWall; // 当前激活的防御城墙视图（默认运行时动态加载）。
        [SerializeField] private SkeletonAnimation m_soldierSpine; // 当前激活的守墙主角骨架（默认运行时动态加载）。
        [SerializeField] private Transform m_unitRoot; // 运行时怪物视图挂载根节点。
        [SerializeField] private Transform m_bulletRoot; // 运行时子弹与特效视图挂载根节点。

        private BattleContext m_context; // 当前绑定的单局战斗上下文。
        private BattleUnitViewBinder m_unitViewBinder; // 战斗单位表现层绑定器。
        private BattleBulletViewBinder m_bulletViewBinder; // 子弹与特效表现层绑定器。
        private BattleDamageTextPlayer m_damageTextPlayer; // 玩具画风伤害飘字对象池播放器。
        private HeroWeaponVisualController m_weaponVisualController; // 守墙主角局内武器换装与紫武充能光晕控制器。
        private PlayerUnit m_boundPlayer; // 当前绑定的己方主控单位。
        private IInstanceHandle m_backgroundInstanceHandle; // 动态加载的关卡场景预制体句柄（预留多场景预制体）。
        private IAssetHandle<Sprite> m_fallbackBackgroundHandle; // 兜底动态加载的背景贴图句柄。
        private GameObject m_runtimeBackgroundObject; // 动态创建的纯贴图背景节点（退出时销毁）。
        private IInstanceHandle m_wallInstanceHandle; // 动态加载的防线城墙预制体句柄。
        private IInstanceHandle m_heroInstanceHandle; // 动态加载的主角人物预制体句柄。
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
        public Vector2 WallContactPosition
        {
            get
            {
                if (m_brickWall != null)
                {
                    return new Vector2(m_brickWall.ContactPosition.x, m_brickWall.ContactPosition.y);
                }

                if (m_wallAnchor != null)
                {
                    return new Vector2(m_wallAnchor.position.x, m_wallAnchor.position.y + 0.54f);
                }

                return new Vector2(0f, -5.95f);
            }
        }

        /// <summary>获取士兵站立位置的世界坐标。</summary>
        public Vector2 SoldierPosition
        {
            get
            {
                if (m_soldierSpine != null)
                {
                    return new Vector2(m_soldierSpine.transform.position.x, m_soldierSpine.transform.position.y);
                }

                if (m_heroAnchor != null)
                {
                    return new Vector2(m_heroAnchor.position.x, m_heroAnchor.position.y);
                }

                return new Vector2(0f, -7.45f);
            }
        }

        /// <summary>获取运行时怪物视图父节点。</summary>
        public Transform UnitRoot => m_unitRoot != null ? m_unitRoot : transform;

        /// <summary>获取运行时子弹与特效父节点。</summary>
        public Transform BulletRoot => m_bulletRoot != null ? m_bulletRoot : transform;

        /// <summary>
        /// 按关卡配置与外观路径运行时动态加载战场背景、防线城墙与主角人物（彻底解耦场景写死资源，支持多场景、防线升级与角色/武器换装）。
        /// </summary>
        /// <param name="context">单局战斗上下文。</param>
        /// <param name="cancellationToken">取消令牌。</param>
        /// <param name="wallPrefabLocation">可选防线城墙预制体逻辑地址（为空时使用默认防线）。</param>
        /// <param name="heroPrefabLocation">可选守墙主角预制体逻辑地址（为空时使用默认主角）。</param>
        /// <returns>三类动态场景实体全部加载挂载完成的异步任务。</returns>
        public async UniTask LoadStageEntitiesAsync(
            BattleContext context,
            CancellationToken cancellationToken,
            string wallPrefabLocation = null,
            string heroPrefabLocation = null)
        {
            ReleaseDynamicStageEntities();

            if (!ResourceManager.Instance.IsReady)
            {
                return;
            }

            // 1. 动态加载关卡背景（支持未来多场景预制体路径 Prefabs/... 以及 Sprite 贴图路径两种配置）。
            await LoadDynamicBackgroundAsync(context, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            // 2. 动态加载防线城墙（按防线配置/升级外观实例化到 WallAnchor）。
            if (m_brickWall == null)
            {
                string wallLocation = !string.IsNullOrWhiteSpace(wallPrefabLocation)
                    ? wallPrefabLocation
                    : DEFAULTWALLPREFABLOCATION;
                Transform wallParent = m_wallAnchor != null ? m_wallAnchor : transform;
                m_wallInstanceHandle = await ResourceManager.Instance.InstantiateAsync(
                    wallLocation,
                    wallParent,
                    cancellationToken: cancellationToken);
                if (m_wallInstanceHandle != null && m_wallInstanceHandle.Instance != null)
                {
                    Transform wallTf = m_wallInstanceHandle.Instance.transform;
                    wallTf.localPosition = Vector3.zero;
                    wallTf.localRotation = Quaternion.identity;
                    m_brickWall = m_wallInstanceHandle.Instance.GetComponentInChildren<ToyBrickWall>(true);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            // 3. 动态加载守墙主角人物（按角色皮肤/武器配置实例化到 HeroAnchor）。
            if (m_soldierSpine == null)
            {
                string heroLocation = !string.IsNullOrWhiteSpace(heroPrefabLocation)
                    ? heroPrefabLocation
                    : DEFAULTHEROPREFABLOCATION;
                Transform heroParent = m_heroAnchor != null ? m_heroAnchor : transform;
                m_heroInstanceHandle = await ResourceManager.Instance.InstantiateAsync(
                    heroLocation,
                    heroParent,
                    cancellationToken: cancellationToken);
                if (m_heroInstanceHandle != null && m_heroInstanceHandle.Instance != null)
                {
                    Transform heroTf = m_heroInstanceHandle.Instance.transform;
                    heroTf.localPosition = Vector3.zero;
                    heroTf.localRotation = Quaternion.identity;
                    m_soldierSpine = m_heroInstanceHandle.Instance.GetComponentInChildren<SkeletonAnimation>(true);
                }
            }

            FitCameraAndWall();
        }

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
            UnbindSession(releaseStageEntities: false);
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
            m_weaponVisualController = new HeroWeaponVisualController(m_soldierSpine, context.PlayerUnit);
            SyncSoldierMuzzleOrigin();
            m_weaponVisualController.TickAndSync(0f);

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
        /// <param name="releaseStageEntities">是否同步释放动态加载的背景、防线与主角实例。</param>
        public void UnbindSession(bool releaseStageEntities = true)
        {
            if (!m_isBound)
            {
                if (releaseStageEntities)
                {
                    ReleaseDynamicStageEntities();
                }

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

            m_weaponVisualController?.Dispose();
            m_weaponVisualController = null;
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

            if (releaseStageEntities)
            {
                ReleaseDynamicStageEntities();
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

            // 士兵上身朝向自动追踪最近存活敌人，并同步最新枪口世界坐标与手持武器/紫武充能光晕姿态。
            UpdateSoldierAim(scaledDeltaTime);
            SyncSoldierMuzzleOrigin();
            m_weaponVisualController?.TickAndSync(scaledDeltaTime);
            UpdateCameraShake(Time.deltaTime);
        }

        private void OnDestroy()
        {
            UnbindSession(releaseStageEntities: true);
        }

        private async UniTask LoadDynamicBackgroundAsync(
            BattleContext context,
            CancellationToken cancellationToken)
        {
            Transform bgParent = m_backgroundAnchor != null ? m_backgroundAnchor : transform;
            string bgPath = context != null && context.LevelConfig != null
                ? context.LevelConfig.BackgroundPath
                : string.Empty;

            // 支持配置表直接填 Prefabs/... 指向多图层动态场景预制体。
            if (!string.IsNullOrWhiteSpace(bgPath) &&
                bgPath.StartsWith("Prefabs/", StringComparison.OrdinalIgnoreCase))
            {
                m_backgroundInstanceHandle = await ResourceManager.Instance.InstantiateAsync(
                    bgPath,
                    bgParent,
                    cancellationToken: cancellationToken);
                if (m_backgroundInstanceHandle != null && m_backgroundInstanceHandle.Instance != null)
                {
                    Transform bgTf = m_backgroundInstanceHandle.Instance.transform;
                    bgTf.localPosition = Vector3.zero;
                    bgTf.localRotation = Quaternion.identity;
                    m_backgroundRenderer =
                        m_backgroundInstanceHandle.Instance.GetComponentInChildren<SpriteRenderer>(true);
                }

                return;
            }

            // 否则按关卡预加载的背景 Sprite（或默认卧室贴图）在锚点下动态创建背景渲染节点。
            Sprite bgSprite = context != null && context.ResourceCache != null
                ? context.ResourceCache.BackgroundSprite
                : null;
            if (bgSprite == null)
            {
                string spritePath = !string.IsNullOrWhiteSpace(bgPath)
                    ? bgPath
                    : DEFAULTBACKGROUNDSPRITELOCATION;
                m_fallbackBackgroundHandle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                    spritePath,
                    cancellationToken: cancellationToken);
                bgSprite = m_fallbackBackgroundHandle != null ? m_fallbackBackgroundHandle.Asset : null;
            }

            if (m_backgroundRenderer == null)
            {
                m_runtimeBackgroundObject = new GameObject("StageBackground");
                Transform bgTf = m_runtimeBackgroundObject.transform;
                bgTf.SetParent(bgParent, false);
                bgTf.localPosition = Vector3.zero;
                bgTf.localRotation = Quaternion.identity;
                bgTf.localScale = Vector3.one;
                m_backgroundRenderer = m_runtimeBackgroundObject.AddComponent<SpriteRenderer>();
                m_backgroundRenderer.sortingOrder = BACKGROUNDSORTINGORDER;
            }

            if (m_backgroundRenderer != null && bgSprite != null)
            {
                m_backgroundRenderer.sprite = bgSprite;
            }
        }

        private void ReleaseDynamicStageEntities()
        {
            if (m_heroInstanceHandle != null)
            {
                m_heroInstanceHandle.Dispose();
                m_heroInstanceHandle = null;
                m_soldierSpine = null;
            }

            if (m_wallInstanceHandle != null)
            {
                m_wallInstanceHandle.Dispose();
                m_wallInstanceHandle = null;
                m_brickWall = null;
            }

            if (m_backgroundInstanceHandle != null)
            {
                m_backgroundInstanceHandle.Dispose();
                m_backgroundInstanceHandle = null;
                m_backgroundRenderer = null;
            }

            if (m_runtimeBackgroundObject != null)
            {
                Destroy(m_runtimeBackgroundObject);
                m_runtimeBackgroundObject = null;
                m_backgroundRenderer = null;
            }

            if (m_fallbackBackgroundHandle != null)
            {
                m_fallbackBackgroundHandle.Dispose();
                m_fallbackBackgroundHandle = null;
            }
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
            if (string.Equals(eventName, "camera_shake", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.12f);
            }
            else if (string.Equals(eventName, "boss_ranged_fire", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.10f);
            }
            else if (string.Equals(eventName, "boss_melee_impact", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.20f);
            }
            else if (string.Equals(eventName, "boss_dash_warn", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.10f);
            }
            else if (string.Equals(eventName, "boss_dash_start", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.18f);
            }
            else if (string.Equals(eventName, "boss_roar", StringComparison.Ordinal) ||
                string.Equals(eventName, "rage_burst", StringComparison.Ordinal))
            {
                TriggerCameraImpulse(0.24f);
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
