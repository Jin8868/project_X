using System;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using Spine;
using Spine.Unity;
using UnityEngine;
using UnityEngine.U2D;

namespace Game.Battle
{
    /// <summary>
    /// 守墙主角局内武器换装与紫武枪口充能光晕控制器：监听 PlayerUnit.OnWeaponChanged，
    /// 将武器贴图精确对齐至 weaponGrip → muzzle 骨骼轴线，并为紫武叠加枪口呼吸旋转光晕。
    /// </summary>
    public sealed class HeroWeaponVisualController : IDisposable
    {
        private readonly struct WeaponVisualSpec
        {
            public readonly string AtlasSpriteName; // EquipmentUI 图集内回退精灵名。
            public readonly float SpriteBarrelAngleDeg; // 精灵原图枪口朝向角（相对 +X 轴逆时针度数）。
            public readonly float VisualSize; // 在骨架局部坐标系下的目标视觉尺寸。
            public readonly float ForwardOffset; // 沿 weaponGrip → muzzle 方向的前移偏移量。
            public readonly float SideOffset; // 垂直枪管右侧的微调偏移量。

            public WeaponVisualSpec(
                string atlasSpriteName,
                float spriteBarrelAngleDeg,
                float visualSize,
                float forwardOffset,
                float sideOffset)
            {
                AtlasSpriteName = atlasSpriteName;
                SpriteBarrelAngleDeg = spriteBarrelAngleDeg;
                VisualSize = visualSize;
                ForwardOffset = forwardOffset;
                SideOffset = sideOffset;
            }
        }

        private const int DEFAULTDARTWEAPONID = 9; // 默认海绵飞镖枪 ID（保留 Spine 原生 Blaster）。
        private const string LAUNCHERSLOTNAME = "launcher"; // 主角 Spine 武器槽位名称。
        private const string WEAPONGRIPBONENAME = "weaponGrip"; // 主角握枪骨骼名称。
        private const string MUZZLEBONENAME = "muzzle"; // 主角枪口骨骼名称。
        private const string EQUIPMENTATLASLOCATION = "Atlas/UI/EquipmentUI"; // 武器回退精灵所属图集地址。
        private const string PURPLEMUZZLEGLOWLOCATION = "Textures/Battle/Fx/Fx_PurpleMuzzleGlow"; // 紫武枪口充能光晕贴图。
        private const float GLOWBASESCALE = 0.56f; // 紫武枪口光晕基础缩放。
        private const float GLOWBREATHEAMPLITUDE = 0.11f; // 紫武枪口光晕呼吸缩放振幅。
        private const float GLOWBREATHESPEED = 5.2f; // 紫武枪口光晕呼吸频率。
        private const float GLOWROTATESPEEDDEG = 46f; // 紫武枪口光晕旋转角速度（度/秒）。

        private static readonly Color m_emGlowColor = new Color(0.78f, 0.58f, 1f, 0.92f); // 电磁脉冲炮紫青光晕色。
        private static readonly Color m_flameGlowColor = new Color(1f, 0.62f, 0.32f, 0.94f); // 烈焰榴弹炮紫金暖焰色。
        private static readonly Color m_frostGlowColor = new Color(0.55f, 0.90f, 1f, 0.92f); // 寒霜水晶炮冰蓝紫光色。
        private static readonly Color m_defaultPurpleGlowColor = new Color(0.86f, 0.55f, 1f, 0.90f); // 紫武默认光晕色。

        private readonly SkeletonAnimation m_soldierSpine; // 守墙主角 Spine 组件。
        private readonly PlayerUnit m_playerUnit; // 绑定的玩家逻辑单位。
        private readonly CancellationTokenSource m_disposeCancellation =
            new CancellationTokenSource(); // 异步贴图加载取消源。

        private Slot m_launcherSlot; // 主角 Spine 默认武器槽位。
        private Attachment m_defaultLauncherAttachment; // 默认海绵飞镖枪原生 Blaster 附件。
        private Bone m_weaponGripBone; // 主角握枪骨骼。
        private Bone m_muzzleBone; // 主角枪口骨骼。
        private GameObject m_weaponOverlayObject; // 自定义武器精灵挂点节点。
        private SpriteRenderer m_weaponOverlayRenderer; // 自定义武器精灵渲染器。
        private GameObject m_muzzleGlowObject; // 紫武枪口充能光晕节点。
        private SpriteRenderer m_muzzleGlowRenderer; // 紫武枪口充能光晕渲染器。
        private IAssetHandle<SpriteAtlas> m_equipmentAtlasHandle; // EquipmentUI 图集资源句柄。
        private IAssetHandle<Sprite> m_dedicatedWeaponHandle; // 可选专用背身武器图句柄。
        private IAssetHandle<Sprite> m_muzzleGlowHandle; // 紫武枪口光晕贴图句柄。
        private SpriteAtlas m_equipmentAtlas; // 缓存的 EquipmentUI 图集。
        private Sprite m_muzzleGlowSprite; // 缓存的紫武枪口光晕精灵。
        private WeaponConfig m_currentWeapon; // 当前激活武器配置引用。
        private WeaponVisualSpec m_currentSpec; // 当前武器的视觉校准参数。
        private bool m_usingDedicatedSprite; // 当前是否命中专用背身手持贴图。
        private bool m_isPurpleGlowActive; // 当前是否需要展示紫武枪口常驻充能光晕。
        private float m_glowClock; // 紫武枪口光晕呼吸与旋转累计时钟。
        private int m_applyVersion; // 武器切换异步加载版本号（防乱序覆盖）。
        private bool m_isDisposed; // 是否已彻底释放。

        /// <summary>
        /// 构造并绑定守墙主角的局内武器换装与紫武充能光晕表现控制器。
        /// </summary>
        /// <param name="soldierSpine">守墙主角 Spine 骨架动画组件。</param>
        /// <param name="playerUnit">绑定的玩家战斗逻辑单位。</param>
        public HeroWeaponVisualController(SkeletonAnimation soldierSpine, PlayerUnit playerUnit)
        {
            m_soldierSpine = soldierSpine;
            m_playerUnit = playerUnit;
            InitializeSpineRefsAndRenderers();

            if (m_playerUnit != null)
            {
                m_playerUnit.OnWeaponChanged += HandleWeaponChanged;
                ApplyWeapon(m_playerUnit.EquippedWeapon);
            }
        }

        /// <summary>
        /// 每渲染帧将自定义武器贴图与紫武枪口充能光晕同步到最新 Spine 骨骼姿态。
        /// </summary>
        /// <param name="scaledDeltaTime">受战斗倍速与暂停缩放的帧增量时间。</param>
        public void TickAndSync(float scaledDeltaTime)
        {
            if (m_isDisposed || m_soldierSpine == null)
            {
                return;
            }

            SyncWeaponTransform();
            SyncMuzzleGlow(scaledDeltaTime);
        }

        /// <summary>
        /// 解除事件监听、恢复原生槽位附件并销毁运行时挂点与资源句柄。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_applyVersion++;

            if (m_playerUnit != null)
            {
                m_playerUnit.OnWeaponChanged -= HandleWeaponChanged;
            }

            RestoreDefaultLauncherAttachment();

            if (!m_disposeCancellation.IsCancellationRequested)
            {
                m_disposeCancellation.Cancel();
            }

            m_disposeCancellation.Dispose();

            if (m_weaponOverlayObject != null)
            {
                UnityEngine.Object.Destroy(m_weaponOverlayObject);
                m_weaponOverlayObject = null;
                m_weaponOverlayRenderer = null;
            }

            if (m_muzzleGlowObject != null)
            {
                UnityEngine.Object.Destroy(m_muzzleGlowObject);
                m_muzzleGlowObject = null;
                m_muzzleGlowRenderer = null;
            }

            ReleaseDedicatedWeaponHandle();

            if (m_equipmentAtlasHandle != null)
            {
                m_equipmentAtlasHandle.Dispose();
                m_equipmentAtlasHandle = null;
                m_equipmentAtlas = null;
            }

            if (m_muzzleGlowHandle != null)
            {
                m_muzzleGlowHandle.Dispose();
                m_muzzleGlowHandle = null;
                m_muzzleGlowSprite = null;
            }
        }

        private void InitializeSpineRefsAndRenderers()
        {
            if (m_soldierSpine == null)
            {
                return;
            }

            m_soldierSpine.Initialize(false);
            Skeleton skeleton = m_soldierSpine.Skeleton;
            if (skeleton != null)
            {
                m_launcherSlot = skeleton.FindSlot(LAUNCHERSLOTNAME);
                m_defaultLauncherAttachment = m_launcherSlot != null ? m_launcherSlot.Pose.Attachment : null;
                m_weaponGripBone = skeleton.FindBone(WEAPONGRIPBONENAME);
                m_muzzleBone = skeleton.FindBone(MUZZLEBONENAME);
            }

            MeshRenderer spineRenderer = m_soldierSpine.GetComponent<MeshRenderer>();
            int baseSortingOrder = spineRenderer != null ? spineRenderer.sortingOrder : 6;

            // 1. 创建自定义武器贴图挂点（层级低于主角 Armor 1 层，保持手指握枪的自然遮挡关系）。
            m_weaponOverlayObject = new GameObject("HeroWeaponOverlay");
            m_weaponOverlayObject.transform.SetParent(m_soldierSpine.transform, false);
            m_weaponOverlayRenderer = m_weaponOverlayObject.AddComponent<SpriteRenderer>();
            m_weaponOverlayRenderer.sortingOrder = baseSortingOrder - 1;
            m_weaponOverlayObject.SetActive(false);

            // 2. 创建紫武枪口常驻充能光晕挂点（层级高于主角 1 层，持续于枪口呼吸旋转）。
            m_muzzleGlowObject = new GameObject("PurpleWeaponMuzzleGlow");
            m_muzzleGlowObject.transform.SetParent(m_soldierSpine.transform, false);
            m_muzzleGlowRenderer = m_muzzleGlowObject.AddComponent<SpriteRenderer>();
            m_muzzleGlowRenderer.sortingOrder = baseSortingOrder + 1;
            m_muzzleGlowObject.SetActive(false);
        }

        private void HandleWeaponChanged(PlayerUnit player, WeaponConfig weaponConfig)
        {
            ApplyWeapon(weaponConfig);
        }

        private void ApplyWeapon(WeaponConfig weaponConfig)
        {
            if (m_isDisposed)
            {
                return;
            }

            m_currentWeapon = weaponConfig;
            m_applyVersion++;
            int requestVersion = m_applyVersion;

            // 1. 紫武枪口常驻充能光晕开关（穿戴紫武或局内三选一体验紫武均立即激活）。
            m_isPurpleGlowActive = weaponConfig != null && weaponConfig.Quality == EEquipmentQuality.Purple;
            if (m_isPurpleGlowActive)
            {
                ApplyPurpleGlowTint(weaponConfig.Id);
                EnsureMuzzleGlowLoadedAsync().Forget();
            }
            else if (m_muzzleGlowObject != null)
            {
                m_muzzleGlowObject.SetActive(false);
            }

            // 2. 默认海绵飞镖枪或空武器：直接恢复 Spine 原生 Blaster 附件并隐藏自定义覆盖图。
            if (weaponConfig == null || weaponConfig.Id == DEFAULTDARTWEAPONID)
            {
                ReleaseDedicatedWeaponHandle();
                m_usingDedicatedSprite = false;
                if (m_weaponOverlayObject != null)
                {
                    m_weaponOverlayObject.SetActive(false);
                }

                RestoreDefaultLauncherAttachment();
                return;
            }

            m_currentSpec = ResolveWeaponVisualSpec(weaponConfig);
            LoadAndApplyWeaponSpriteAsync(weaponConfig, requestVersion, m_disposeCancellation.Token).Forget();
        }

        private async UniTaskVoid LoadAndApplyWeaponSpriteAsync(
            WeaponConfig weaponConfig,
            int requestVersion,
            CancellationToken cancellationToken)
        {
            if (!ResourceManager.Instance.IsReady)
            {
                return;
            }

            // 1. 仅当配置显式填写完整资源路径（Textures/...）时才加载专用背身手持贴图，避免探测不存在地址触发 YooAsset 报错。
            Sprite resolvedSprite = null;
            bool isDedicated = false;
            if (!string.IsNullOrWhiteSpace(weaponConfig.SpineAttachment) &&
                weaponConfig.SpineAttachment.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    IAssetHandle<Sprite> dedicatedHandle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                        weaponConfig.SpineAttachment,
                        cancellationToken: cancellationToken);
                    if (dedicatedHandle != null && dedicatedHandle.Asset != null)
                    {
                        if (m_isDisposed || requestVersion != m_applyVersion)
                        {
                            dedicatedHandle.Dispose();
                            return;
                        }

                        ReleaseDedicatedWeaponHandle();
                        m_dedicatedWeaponHandle = dedicatedHandle;
                        resolvedSprite = dedicatedHandle.Asset;
                        isDedicated = true;
                    }
                    else
                    {
                        dedicatedHandle?.Dispose();
                    }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception exception)
                {
                    AlloyDebug.Warning($"[HeroWeaponVisual] 加载专用武器贴图失败：{exception.Message}");
                }
            }

            // 2. 回退加载 EquipmentUI 图集中的高清玩具风武器精灵。
            if (resolvedSprite == null && !string.IsNullOrEmpty(m_currentSpec.AtlasSpriteName))
            {
                if (m_equipmentAtlas == null)
                {
                    try
                    {
                        m_equipmentAtlasHandle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                            EQUIPMENTATLASLOCATION,
                            cancellationToken: cancellationToken);
                        m_equipmentAtlas = m_equipmentAtlasHandle != null ? m_equipmentAtlasHandle.Asset : null;
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch (Exception exception)
                    {
                        AlloyDebug.Warning($"[HeroWeaponVisual] 加载武器图集失败：{exception.Message}");
                    }
                }

                if (m_isDisposed || requestVersion != m_applyVersion)
                {
                    return;
                }

                if (m_equipmentAtlas != null)
                {
                    resolvedSprite = m_equipmentAtlas.GetSprite(m_currentSpec.AtlasSpriteName);
                }
            }

            if (m_isDisposed || requestVersion != m_applyVersion || m_weaponOverlayRenderer == null)
            {
                return;
            }

            if (resolvedSprite == null)
            {
                RestoreDefaultLauncherAttachment();
                m_weaponOverlayObject.SetActive(false);
                return;
            }

            m_usingDedicatedSprite = isDedicated;
            m_weaponOverlayRenderer.sprite = resolvedSprite;
            m_weaponOverlayObject.SetActive(true);
            HideDefaultLauncherAttachment();
            SyncWeaponTransform();
        }

        private async UniTaskVoid EnsureMuzzleGlowLoadedAsync()
        {
            if (m_muzzleGlowSprite != null)
            {
                if (m_muzzleGlowRenderer != null)
                {
                    m_muzzleGlowRenderer.sprite = m_muzzleGlowSprite;
                    m_muzzleGlowObject.SetActive(m_isPurpleGlowActive);
                }

                return;
            }

            if (!ResourceManager.Instance.IsReady)
            {
                return;
            }

            try
            {
                m_muzzleGlowHandle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                    PURPLEMUZZLEGLOWLOCATION,
                    cancellationToken: m_disposeCancellation.Token);
                if (m_isDisposed || m_muzzleGlowHandle == null || m_muzzleGlowHandle.Asset == null)
                {
                    return;
                }

                m_muzzleGlowSprite = m_muzzleGlowHandle.Asset;
                if (m_muzzleGlowRenderer != null)
                {
                    m_muzzleGlowRenderer.sprite = m_muzzleGlowSprite;
                    m_muzzleGlowObject.SetActive(m_isPurpleGlowActive);
                }
            }
            catch (OperationCanceledException)
            {
                // 释放取消时静默退出。
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[HeroWeaponVisual] 加载紫武枪口充能光晕贴图失败：{exception.Message}");
            }
        }

        private void SyncWeaponTransform()
        {
            if (m_weaponOverlayObject == null ||
                !m_weaponOverlayObject.activeSelf ||
                m_weaponOverlayRenderer == null ||
                m_weaponOverlayRenderer.sprite == null ||
                m_weaponGripBone == null)
            {
                return;
            }

            // 沿 weaponGrip → muzzle 骨骼轴线精确对齐枪管方向与握点偏移，确保不同武器在瞄准与后坐力下均严格贴合。
            Vector2 gripPos = new Vector2(m_weaponGripBone.AppliedPose.WorldX, m_weaponGripBone.AppliedPose.WorldY);
            Vector2 muzzlePos = m_muzzleBone != null
                ? new Vector2(m_muzzleBone.AppliedPose.WorldX, m_muzzleBone.AppliedPose.WorldY)
                : gripPos + new Vector2(0.30f, 0.83f);
            Vector2 barrelAxis = muzzlePos - gripPos;
            Vector2 forwardDir = barrelAxis.sqrMagnitude > 0.0001f
                ? barrelAxis.normalized
                : new Vector2(0.34f, 0.94f);
            Vector2 rightDir = new Vector2(forwardDir.y, -forwardDir.x);

            float forwardOffset = m_usingDedicatedSprite ? 0.20f : m_currentSpec.ForwardOffset;
            float sideOffset = m_usingDedicatedSprite ? 0f : m_currentSpec.SideOffset;
            Vector2 localPos = gripPos + forwardDir * forwardOffset + rightDir * sideOffset;
            Transform tf = m_weaponOverlayObject.transform;
            tf.localPosition = new Vector3(localPos.x, localPos.y, 0f);

            float barrelAngleDeg = Mathf.Atan2(forwardDir.y, forwardDir.x) * Mathf.Rad2Deg;
            float spriteRefAngle = m_usingDedicatedSprite ? 70f : m_currentSpec.SpriteBarrelAngleDeg;
            tf.localRotation = Quaternion.Euler(0f, 0f, barrelAngleDeg - spriteRefAngle);

            // 按精灵边界尺寸归一化缩放，避免不同分辨率贴图在角色手中大小不一。
            Vector3 boundsSize = m_weaponOverlayRenderer.sprite.bounds.size;
            float maxExtent = Mathf.Max(0.1f, Mathf.Max(boundsSize.x, boundsSize.y));
            float targetSize = m_usingDedicatedSprite ? 2.15f : m_currentSpec.VisualSize;
            float uniformScale = targetSize / maxExtent;
            tf.localScale = new Vector3(uniformScale, uniformScale, 1f);
        }

        private void SyncMuzzleGlow(float scaledDeltaTime)
        {
            if (m_muzzleGlowObject == null || !m_isPurpleGlowActive || m_muzzleGlowSprite == null)
            {
                return;
            }

            if (!m_muzzleGlowObject.activeSelf)
            {
                m_muzzleGlowObject.SetActive(true);
            }

            if (m_muzzleBone != null)
            {
                m_muzzleGlowObject.transform.localPosition = new Vector3(
                    m_muzzleBone.AppliedPose.WorldX,
                    m_muzzleBone.AppliedPose.WorldY,
                    0f);
            }

            if (scaledDeltaTime > 0f)
            {
                m_glowClock += scaledDeltaTime;
            }

            float breathe = GLOWBASESCALE + GLOWBREATHEAMPLITUDE * Mathf.Sin(m_glowClock * GLOWBREATHESPEED);
            Vector3 boundsSize = m_muzzleGlowSprite.bounds.size;
            float maxExtent = Mathf.Max(0.1f, Mathf.Max(boundsSize.x, boundsSize.y));
            float normalizedScale = breathe / maxExtent;
            m_muzzleGlowObject.transform.localScale = new Vector3(normalizedScale, normalizedScale, 1f);
            m_muzzleGlowObject.transform.localRotation = Quaternion.Euler(0f, 0f, m_glowClock * GLOWROTATESPEEDDEG);
        }

        private void ApplyPurpleGlowTint(int weaponID)
        {
            if (m_muzzleGlowRenderer == null)
            {
                return;
            }

            switch (weaponID)
            {
                case 5:
                    m_muzzleGlowRenderer.color = m_emGlowColor;
                    break;
                case 6:
                    m_muzzleGlowRenderer.color = m_flameGlowColor;
                    break;
                case 7:
                    m_muzzleGlowRenderer.color = m_frostGlowColor;
                    break;
                default:
                    m_muzzleGlowRenderer.color = m_defaultPurpleGlowColor;
                    break;
            }
        }

        private void HideDefaultLauncherAttachment()
        {
            if (m_launcherSlot != null)
            {
                m_launcherSlot.Pose.Attachment = null;
                m_launcherSlot.AppliedPose.Attachment = null;
            }
        }

        private void RestoreDefaultLauncherAttachment()
        {
            if (m_launcherSlot != null && m_defaultLauncherAttachment != null)
            {
                m_launcherSlot.Pose.Attachment = m_defaultLauncherAttachment;
                m_launcherSlot.AppliedPose.Attachment = m_defaultLauncherAttachment;
            }
        }

        private void ReleaseDedicatedWeaponHandle()
        {
            if (m_dedicatedWeaponHandle != null)
            {
                m_dedicatedWeaponHandle.Dispose();
                m_dedicatedWeaponHandle = null;
            }
        }

        private static WeaponVisualSpec ResolveWeaponVisualSpec(WeaponConfig weaponConfig)
        {
            switch (weaponConfig.Id)
            {
                case 1:
                    return new WeaponVisualSpec("WaterPistol", 36f, 1.32f, 0.36f, 0.04f);
                case 2:
                    return new WeaponVisualSpec("Weapon_Gatling", 24f, 1.48f, 0.36f, 0.06f);
                case 3:
                    return new WeaponVisualSpec("Weapon_Sniper", 42f, 1.72f, 0.42f, 0.02f);
                case 4:
                    return new WeaponVisualSpec("Weapon_Slingshot", 44f, 1.24f, 0.32f, 0.03f);
                case 5:
                    return new WeaponVisualSpec("Weapon_EM", 48f, 1.56f, 0.38f, 0.04f);
                case 6:
                    return new WeaponVisualSpec("Weapon_Flame", 36f, 1.56f, 0.38f, 0.04f);
                case 7:
                    return new WeaponVisualSpec("Weapon_FrostCannon", 40f, 1.58f, 0.40f, 0.04f);
                case 8:
                    return new WeaponVisualSpec("Weapon_FrostCrossbow", 42f, 1.52f, 0.36f, 0.02f);
                default:
                    return new WeaponVisualSpec("WaterPistol", 40f, 1.36f, 0.36f, 0.04f);
            }
        }
    }
}
