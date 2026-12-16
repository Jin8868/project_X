using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 霸王龙 Boss 技能多层程序化 2D 卡通特效渲染器：
    /// 提供动态逐帧劈斩的三连火焰爪痕、口部向内聚能涡流、喷火口焰爆裂与纯能量冲击波环，
    /// 全程对象池复用并同步战斗时间源（倍速与暂停），彻底替代静态贴图叠放。
    /// </summary>
    public sealed class BattleBossSkillVfxRenderer : IDisposable
    {
        private const int CLAWARCCOUNT = 3; // 近战单次劈斩的三道并行利爪弧光数量。
        private const int CLAWARCSEGMENTS = 14; // 单道利爪弧光的采样分段数。
        private const int CLAWSPARKCOUNT = 14; // 近战爪击命中城墙时四溅的火星数量。
        private const float CLAWDURATION = 0.42f; // 单次三连爪击特效总时长（秒）。
        private const int CHARGEEMBERCOUNT = 10; // 远程口部聚能向内螺旋吸入的余烬粒子数。
        private const int MUZZLESPARKCOUNT = 10; // 喷火瞬间沿方向喷射的火星数量。
        private const int MUZZLEPUFFCOUNT = 4; // 喷火瞬间口部翻滚的小火球云团数量。
        private const float MUZZLEDURATION = 0.28f; // 喷火口焰爆发总时长（秒）。
        private const int SHOCKWAVESPARKCOUNT = 12; // 冲击波外扩伴随的径向火花数量。

        private const int GROUNDGLOWORDER = -4; // 地面热浪余辉层级（低于怪物与城墙）。
        private const int SHOCKWAVEORDER = 6; // 能量冲击波环层级。
        private const int CHARGEORDER = 14; // 霸王龙口部聚能涡流层级。
        private const int CLAWBACKINGORDER = 15; // 爪痕深色卡通描边底衬层级（在明黄城墙上拉满对比度）。
        private const int CLAWOUTERORDER = 16; // 爪痕中层炽红烈焰刀光层级。
        private const int CLAWCOREORDER = 17; // 爪痕内层白热锋刃层级。
        private const int SPARKORDER = 18; // 飞溅火星与爆闪层级。

        private static readonly Color m_clawBackingStart = new Color(0.15f, 0.02f, 0.01f, 0.96f); // 爪痕卡通重描边深褐黑。
        private static readonly Color m_clawBackingEnd = new Color(0.15f, 0.02f, 0.01f, 0f); // 爪痕描边尾段淡出。
        private static readonly Color m_clawOuterStart = new Color(1f, 0.22f, 0.02f, 1f); // 爪痕外焰高饱和炽红橙。
        private static readonly Color m_clawOuterEnd = new Color(0.95f, 0.36f, 0.04f, 0f); // 爪痕外焰消散烈橙。
        private static readonly Color m_clawCoreStart = new Color(1f, 0.99f, 0.86f, 1f); // 爪痕核心高光白金色。
        private static readonly Color m_clawCoreEnd = new Color(1f, 0.78f, 0.24f, 0f); // 爪痕核心尾段金黄消散。
        private static readonly Color m_sparkStart = new Color(1f, 0.96f, 0.72f, 1f); // 飞溅火星初段亮黄白。
        private static readonly Color m_sparkEnd = new Color(1f, 0.32f, 0.06f, 0f); // 飞溅火星尾段橙红消散。
        private static readonly Color m_chargeCoreColor = new Color(1f, 0.78f, 0.28f, 0.92f); // 聚能核心熔岩金色。
        private static readonly Color m_chargeRingColor = new Color(1f, 0.44f, 0.12f, 0.88f); // 聚能收缩光环烈焰橙。

        private readonly Transform m_parent; // 特效父节点。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源。
        private readonly List<ClawSlashInstance> m_activeClaws =
            new List<ClawSlashInstance>(4); // 当前活跃的动态三连爪击实例列表。
        private readonly Stack<ClawSlashInstance> m_idleClaws =
            new Stack<ClawSlashInstance>(4); // 可复用的动态三连爪击实例池。
        private readonly List<MouthChargeInstance> m_activeCharges =
            new List<MouthChargeInstance>(4); // 当前活跃的口部聚能涡流实例列表。
        private readonly Stack<MouthChargeInstance> m_idleCharges =
            new Stack<MouthChargeInstance>(4); // 可复用的口部聚能涡流实例池。
        private readonly List<MouthBurstInstance> m_activeBursts =
            new List<MouthBurstInstance>(4); // 当前活跃的喷火口焰爆发实例列表。
        private readonly Stack<MouthBurstInstance> m_idleBursts =
            new Stack<MouthBurstInstance>(4); // 可复用的喷火口焰爆发实例池。
        private readonly List<ShockwaveInstance> m_activeShockwaves =
            new List<ShockwaveInstance>(4); // 当前活跃的纯能量冲击波实例列表。
        private readonly Stack<ShockwaveInstance> m_idleShockwaves =
            new Stack<ShockwaveInstance>(4); // 可复用的纯能量冲击波实例池。
        private readonly Vector3[] m_arcPointBuffer =
            new Vector3[CLAWARCSEGMENTS + 1]; // 单道利爪弧光顶点复用缓冲。

        private Material m_lineMaterial; // 利爪弧光 LineRenderer 共享材质。
        private Texture2D m_glowTexture; // 柔和径向光晕纹理。
        private Texture2D m_ringTexture; // 锐利能量冲击波环纹理。
        private Texture2D m_sparkTexture; // 速度拉伸火星纹理。
        private Texture2D m_puffTexture; // 柔和火球云团纹理。
        private Sprite m_glowSprite; // 径向光晕精灵。
        private Sprite m_ringSprite; // 能量环精灵。
        private Sprite m_sparkSprite; // 火星精灵。
        private Sprite m_puffSprite; // 火球云团精灵。
        private int m_sequence; // 递增伪随机序号。
        private bool m_isDisposed; // 是否已销毁全部资源。

        /// <summary>
        /// 构造霸王龙 Boss 技能程序化特效渲染器。
        /// </summary>
        /// <param name="parent">特效挂点父节点。</param>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        public BattleBossSkillVfxRenderer(Transform parent, IBattleTimeSource timeSource)
        {
            m_parent = parent;
            m_timeSource = timeSource;
            BuildProceduralAssets();
        }

        /// <summary>
        /// 在城墙受击沿线播放一次动态三连火焰利爪劈斩（三道弧光错峰划过 + 墙缘爆闪 + 飞溅火星）。
        /// </summary>
        /// <param name="impactCenter">城墙受击中心世界坐标。</param>
        /// <param name="swipeDir">劈斩方向（+1 为左向右挥斩，-1 为右向左挥斩）。</param>
        /// <param name="scale">整体缩放倍率。</param>
        public void SpawnClawSlash(Vector2 impactCenter, float swipeDir, float scale = 1f)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            ClawSlashInstance instance = AcquireClawInstance();
            float dir = swipeDir >= 0f ? 1f : -1f;
            float clampedScale = Mathf.Clamp(scale, 0.7f, 1.8f);
            int seed = m_sequence++;

            instance.Elapsed = 0f;
            instance.Center = impactCenter;
            instance.SwipeDir = dir;
            instance.Scale = clampedScale;
            instance.TiltAngleDeg = dir * (10f + (seed % 3) * 4f);

            // 初始化 12 颗沿挥斩方向斜飞迸溅的火星与城墙碎屑。
            for (int index = 0; index < CLAWSPARKCOUNT; index++)
            {
                float fanRatio = (index / (float)(CLAWSPARKCOUNT - 1)) - 0.5f;
                float angleDeg = (dir > 0f ? -18f : 198f) + fanRatio * 115f + (((seed + index) % 5) - 2) * 5f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                float speed = (3.6f + ((seed + index * 3) % 4) * 1.25f) * clampedScale;
                instance.Sparks[index] = new SparkParticle
                {
                    Renderer = instance.Sparks[index].Renderer,
                    OriginOffset = new Vector2(fanRatio * 1.15f * clampedScale, 0.08f * clampedScale),
                    Velocity = new Vector2(Mathf.Cos(angleRad) * speed, Mathf.Sin(angleRad) * speed + 1.15f),
                    BaseScale = (0.36f + (index % 3) * 0.11f) * clampedScale,
                    Duration = 0.26f + (index % 4) * 0.042f,
                };
            }

            instance.Root.SetActive(true);
            EvaluateClawSlash(instance, 0f);
            m_activeClaws.Add(instance);
        }

        /// <summary>
        /// 在霸王龙口部播放一次向内吸入余烬的蓄力聚能涡流（可每帧通过 UpdateMouthChargeAnchor 跟随口部骨骼）。
        /// </summary>
        /// <param name="owner">施法 Boss 单位引用（用于跟随更新与中止清理）。</param>
        /// <param name="mouthPos">当前口部世界坐标。</param>
        /// <param name="duration">蓄力聚能持续时长（秒）。</param>
        public void SpawnMouthCharge(CombatUnitBase owner, Vector2 mouthPos, float duration)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            // 同一 Boss 仅保留一个最新口部聚能涡流，避免叠加杂乱。
            CancelMouthCharge(owner);

            MouthChargeInstance instance = AcquireChargeInstance();
            int seed = m_sequence++;
            instance.Owner = owner;
            instance.Anchor = mouthPos;
            instance.Elapsed = 0f;
            instance.Duration = Mathf.Max(0.20f, duration);

            for (int index = 0; index < CHARGEEMBERCOUNT; index++)
            {
                float startAngle = (seed * 31f + index * (360f / CHARGEEMBERCOUNT)) * Mathf.Deg2Rad;
                instance.Embers[index] = new ChargeEmber
                {
                    Renderer = instance.Embers[index].Renderer,
                    StartAngleRad = startAngle,
                    StartRadius = 0.95f + (index % 3) * 0.28f,
                    PhaseOffset = (index % 4) * 0.14f,
                    BaseScale = 0.22f + (index % 3) * 0.06f,
                };
            }

            instance.Root.SetActive(true);
            EvaluateMouthCharge(instance, 0f);
            m_activeCharges.Add(instance);
        }

        /// <summary>
        /// 实时同步指定 Boss 活跃口部聚能涡流的世界坐标，使其紧贴张开的龙口骨骼。
        /// </summary>
        /// <param name="owner">施法 Boss 单位引用。</param>
        /// <param name="mouthPos">最新口部世界坐标。</param>
        public void UpdateMouthChargeAnchor(CombatUnitBase owner, Vector2 mouthPos)
        {
            if (m_isDisposed || owner == null || m_activeCharges.Count == 0)
            {
                return;
            }

            for (int index = 0; index < m_activeCharges.Count; index++)
            {
                if (ReferenceEquals(m_activeCharges[index].Owner, owner))
                {
                    m_activeCharges[index].Anchor = mouthPos;
                }
            }
        }

        /// <summary>
        /// 立即中止并回收指定 Boss 的口部聚能涡流（如喷火发射或 Boss 死亡时调用）。
        /// </summary>
        /// <param name="owner">目标 Boss 单位引用。</param>
        public void CancelMouthCharge(CombatUnitBase owner)
        {
            if (owner == null || m_activeCharges.Count == 0)
            {
                return;
            }

            for (int index = m_activeCharges.Count - 1; index >= 0; index--)
            {
                if (ReferenceEquals(m_activeCharges[index].Owner, owner))
                {
                    RecycleChargeAt(index);
                }
            }
        }

        /// <summary>
        /// 在霸王龙喷出火球瞬间播放沿方向喷射的口焰火星与小火球爆发（无静态大星爆贴图）。
        /// </summary>
        /// <param name="mouthPos">龙口世界坐标。</param>
        /// <param name="aimDir">火球射出方向（自动归一化）。</param>
        public void SpawnMouthFireBurst(Vector2 mouthPos, Vector2 aimDir)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            MouthBurstInstance instance = AcquireBurstInstance();
            Vector2 dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : Vector2.down;
            float baseAngleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            int seed = m_sequence++;

            instance.Elapsed = 0f;
            instance.Origin = mouthPos;
            instance.Direction = dir;

            for (int index = 0; index < MUZZLEPUFFCOUNT; index++)
            {
                float spread = ((index / (float)(MUZZLEPUFFCOUNT - 1)) - 0.5f) * 44f;
                float rad = (baseAngleDeg + spread) * Mathf.Deg2Rad;
                instance.Puffs[index] = new MuzzlePuff
                {
                    Renderer = instance.Puffs[index].Renderer,
                    Direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)),
                    Distance = 0.55f + (index % 2) * 0.28f,
                    BaseScale = 0.34f + (index % 2) * 0.12f,
                    RotationDeg = baseAngleDeg + spread,
                };
            }

            for (int index = 0; index < MUZZLESPARKCOUNT; index++)
            {
                float spread = ((index / (float)(MUZZLESPARKCOUNT - 1)) - 0.5f) * 68f +
                    (((seed + index) % 3) - 1) * 5f;
                float rad = (baseAngleDeg + spread) * Mathf.Deg2Rad;
                float speed = 4.2f + ((seed + index * 3) % 4) * 1.15f;
                instance.Sparks[index] = new SparkParticle
                {
                    Renderer = instance.Sparks[index].Renderer,
                    OriginOffset = Vector2.zero,
                    Velocity = new Vector2(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed),
                    BaseScale = 0.22f + (index % 3) * 0.07f,
                    Duration = 0.18f + (index % 3) * 0.04f,
                };
            }

            instance.Root.SetActive(true);
            EvaluateMouthBurst(instance, 0f);
            m_activeBursts.Add(instance);
        }

        /// <summary>
        /// 在目标位置播放纯程序化能量冲击波脉冲（用于红圈预警与狂暴吼叫，绝不使用静态齿轮贴图）。
        /// </summary>
        /// <param name="center">冲击波中心世界坐标。</param>
        /// <param name="maxRadius">扩散最大世界半径。</param>
        /// <param name="duration">持续时长（秒）。</param>
        /// <param name="ringColor">冲击波主色调。</param>
        /// <param name="doubleRing">是否为双环嵌套扩散（狂暴/吼叫使用）。</param>
        public void SpawnShockwavePulse(
            Vector2 center,
            float maxRadius,
            float duration,
            Color ringColor,
            bool doubleRing)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            ShockwaveInstance instance = AcquireShockwaveInstance();
            int seed = m_sequence++;

            instance.Elapsed = 0f;
            instance.Duration = Mathf.Max(0.22f, duration);
            instance.Center = center;
            instance.MaxRadius = Mathf.Clamp(maxRadius, 0.8f, 3.2f);
            instance.RingColor = ringColor;
            instance.DoubleRing = doubleRing;

            for (int index = 0; index < SHOCKWAVESPARKCOUNT; index++)
            {
                float angleDeg = seed * 23f + index * (360f / SHOCKWAVESPARKCOUNT);
                float rad = angleDeg * Mathf.Deg2Rad;
                float speed = (2.6f + (index % 3) * 0.9f) * (instance.MaxRadius * 0.65f);
                instance.Sparks[index] = new SparkParticle
                {
                    Renderer = instance.Sparks[index].Renderer,
                    OriginOffset = Vector2.zero,
                    Velocity = new Vector2(Mathf.Cos(rad) * speed, Mathf.Sin(rad) * speed * 0.62f),
                    BaseScale = 0.22f + (index % 3) * 0.06f,
                    Duration = instance.Duration * (0.62f + (index % 3) * 0.12f),
                };
            }

            instance.Root.SetActive(true);
            EvaluateShockwave(instance, 0f);
            m_activeShockwaves.Add(instance);
        }

        /// <summary>
        /// 每帧按战斗时间源推进全部活跃 Boss 技能程序化特效。
        /// </summary>
        /// <param name="scaledDeltaTime">受战斗时间源缩放后的帧间隔（秒）。</param>
        public void Tick(float scaledDeltaTime)
        {
            if (m_isDisposed || scaledDeltaTime <= 0f)
            {
                return;
            }

            for (int index = m_activeClaws.Count - 1; index >= 0; index--)
            {
                ClawSlashInstance item = m_activeClaws[index];
                item.Elapsed += scaledDeltaTime;
                if (item.Elapsed >= CLAWDURATION)
                {
                    RecycleClawAt(index);
                    continue;
                }

                EvaluateClawSlash(item, item.Elapsed);
            }

            for (int index = m_activeCharges.Count - 1; index >= 0; index--)
            {
                MouthChargeInstance item = m_activeCharges[index];
                item.Elapsed += scaledDeltaTime;
                if (item.Elapsed >= item.Duration)
                {
                    RecycleChargeAt(index);
                    continue;
                }

                EvaluateMouthCharge(item, item.Elapsed);
            }

            for (int index = m_activeBursts.Count - 1; index >= 0; index--)
            {
                MouthBurstInstance item = m_activeBursts[index];
                item.Elapsed += scaledDeltaTime;
                if (item.Elapsed >= MUZZLEDURATION)
                {
                    RecycleBurstAt(index);
                    continue;
                }

                EvaluateMouthBurst(item, item.Elapsed);
            }

            for (int index = m_activeShockwaves.Count - 1; index >= 0; index--)
            {
                ShockwaveInstance item = m_activeShockwaves[index];
                item.Elapsed += scaledDeltaTime;
                if (item.Elapsed >= item.Duration)
                {
                    RecycleShockwaveAt(index);
                    continue;
                }

                EvaluateShockwave(item, item.Elapsed);
            }
        }

        /// <summary>
        /// 释放全部池化特效对象与程序化材质纹理。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            DestroyClawList(m_activeClaws);
            DestroyClawStack(m_idleClaws);
            DestroyChargeList(m_activeCharges);
            DestroyChargeStack(m_idleCharges);
            DestroyBurstList(m_activeBursts);
            DestroyBurstStack(m_idleBursts);
            DestroyShockwaveList(m_activeShockwaves);
            DestroyShockwaveStack(m_idleShockwaves);

            if (m_lineMaterial != null)
            {
                UnityEngine.Object.Destroy(m_lineMaterial);
                m_lineMaterial = null;
            }

            DestroySpriteAndTexture(ref m_glowSprite, ref m_glowTexture);
            DestroySpriteAndTexture(ref m_ringSprite, ref m_ringTexture);
            DestroySpriteAndTexture(ref m_sparkSprite, ref m_sparkTexture);
            DestroySpriteAndTexture(ref m_puffSprite, ref m_puffTexture);
        }

        private void EvaluateClawSlash(ClawSlashInstance instance, float elapsed)
        {
            float scale = instance.Scale;
            float dir = instance.SwipeDir;
            float tiltRad = instance.TiltAngleDeg * Mathf.Deg2Rad;
            float cosTilt = Mathf.Cos(tiltRad);
            float sinTilt = Mathf.Sin(tiltRad);

            // 1. 墙缘受击瞬间横向白热闪光条，强调爪锋切入城墙的打击点。
            float flashT = Mathf.Clamp01(elapsed / 0.14f);
            if (flashT < 1f)
            {
                float flashAlpha = (1f - flashT) * (1f - flashT);
                Transform flashTf = instance.ImpactFlash.transform;
                flashTf.position = new Vector3(instance.Center.x, instance.Center.y, -0.06f);
                flashTf.rotation = Quaternion.Euler(0f, 0f, instance.TiltAngleDeg * 0.4f);
                flashTf.localScale = new Vector3(
                    Mathf.Lerp(0.95f, 2.35f, flashT) * scale,
                    Mathf.Lerp(0.55f, 0.16f, flashT) * scale,
                    1f);
                instance.ImpactFlash.color = new Color(1f, 0.92f, 0.56f, flashAlpha * 0.92f);
                instance.ImpactFlash.enabled = true;
            }
            else
            {
                instance.ImpactFlash.enabled = false;
            }

            // 2. 三道并行弯曲利爪弧光（深褐描边 + 饱和炽红 + 白热锋刃三层叠加，在明亮城墙上清晰醒目）。
            for (int arcIndex = 0; arcIndex < CLAWARCCOUNT; arcIndex++)
            {
                float delay = arcIndex * 0.028f;
                float localTime = elapsed - delay;
                float arcDuration = CLAWDURATION - delay;
                LineRenderer backingLine = instance.BackingArcs[arcIndex];
                LineRenderer outerLine = instance.OuterArcs[arcIndex];
                LineRenderer coreLine = instance.CoreArcs[arcIndex];
                if (localTime < 0f || localTime >= arcDuration)
                {
                    backingLine.enabled = false;
                    outerLine.enabled = false;
                    coreLine.enabled = false;
                    continue;
                }

                float t = Mathf.Clamp01(localTime / arcDuration);
                float headProgress = Mathf.Clamp01(t / 0.28f);
                headProgress = 1f - (1f - headProgress) * (1f - headProgress);
                float tailProgress = Mathf.Clamp01((t - 0.34f) / 0.66f);
                tailProgress = tailProgress * tailProgress;
                if (headProgress - tailProgress <= 0.02f)
                {
                    backingLine.enabled = false;
                    outerLine.enabled = false;
                    coreLine.enabled = false;
                    continue;
                }

                float laneOffset = (arcIndex - 1) * 0.38f * scale;
                float arcWidth = (1.88f - Mathf.Abs(arcIndex - 1) * 0.16f) * scale;
                float arcBend = (0.52f - Mathf.Abs(arcIndex - 1) * 0.06f) * scale;
                float startTheta = dir > 0f ? -0.95f : 0.95f;
                float endTheta = -startTheta;

                int pointCount = CLAWARCSEGMENTS + 1;
                for (int seg = 0; seg < pointCount; seg++)
                {
                    float u = seg / (float)CLAWARCSEGMENTS;
                    float arcU = Mathf.Lerp(tailProgress, headProgress, u);
                    float theta = Mathf.Lerp(startTheta, endTheta, arcU);
                    float localX = Mathf.Sin(theta) * arcWidth;
                    float localY = -Mathf.Cos(theta) * arcBend + arcBend * 0.50f + laneOffset * 0.78f;
                    float rotX = localX * cosTilt - localY * sinTilt;
                    float rotY = localX * sinTilt + localY * cosTilt;
                    m_arcPointBuffer[seg] = new Vector3(
                        instance.Center.x + rotX,
                        instance.Center.y + rotY + 0.12f * scale,
                        -0.07f - arcIndex * 0.002f);
                }

                // 0~0.50 保持饱满高亮度，后半段平滑消散，避免一闪而过发淡看不清。
                float fadeT = t < 0.50f ? 0f : (t - 0.50f) / 0.50f;
                float widthFade = Mathf.Lerp(1f, 0.32f, fadeT);

                backingLine.positionCount = pointCount;
                backingLine.SetPositions(m_arcPointBuffer);
                backingLine.widthMultiplier = 0.44f * scale * widthFade;
                Color backingColor = Color.Lerp(m_clawBackingStart, m_clawBackingEnd, fadeT * fadeT);
                backingLine.startColor = new Color(
                    backingColor.r,
                    backingColor.g,
                    backingColor.b,
                    backingColor.a * 0.65f);
                backingLine.endColor = backingColor;
                backingLine.enabled = true;

                outerLine.positionCount = pointCount;
                outerLine.SetPositions(m_arcPointBuffer);
                outerLine.widthMultiplier = 0.30f * scale * widthFade;
                Color outerColor = Color.Lerp(m_clawOuterStart, m_clawOuterEnd, fadeT * fadeT);
                outerLine.startColor = new Color(outerColor.r, outerColor.g, outerColor.b, outerColor.a * 0.72f);
                outerLine.endColor = outerColor;
                outerLine.enabled = true;

                coreLine.positionCount = pointCount;
                coreLine.SetPositions(m_arcPointBuffer);
                coreLine.widthMultiplier = 0.13f * scale * widthFade;
                Color coreColor = Color.Lerp(m_clawCoreStart, m_clawCoreEnd, fadeT);
                coreLine.startColor = new Color(coreColor.r, coreColor.g, coreColor.b, coreColor.a * 0.78f);
                coreLine.endColor = coreColor;
                coreLine.enabled = true;
            }

            // 3. 墙缘迸溅的炽热火星。
            EvaluateSparks(instance.Sparks, instance.Center, elapsed, gravity: 2.8f, drag: 4.0f);
        }

        private static void EvaluateMouthCharge(MouthChargeInstance instance, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / instance.Duration);
            float pulse = 0.85f + 0.22f * Mathf.Sin(elapsed * 26f);
            float buildup = Mathf.Sin(t * Mathf.PI * 0.88f);

            // 1. 口部熔岩核心光晕：随蓄力逐步聚拢增强。
            Transform coreTf = instance.CoreGlow.transform;
            coreTf.position = new Vector3(instance.Anchor.x, instance.Anchor.y, -0.06f);
            float coreScale = Mathf.Lerp(0.26f, 0.96f, buildup) * pulse;
            coreTf.localScale = new Vector3(coreScale, coreScale, 1f);
            instance.CoreGlow.color = new Color(
                m_chargeCoreColor.r,
                m_chargeCoreColor.g,
                m_chargeCoreColor.b,
                Mathf.Clamp01(buildup * 1.1f) * 0.92f);
            instance.CoreGlow.enabled = true;

            // 2. 双重反向旋转收缩光环，把玩家视线牢牢吸引到霸王龙张开的嘴部。
            float ring1Cycle = (elapsed * 2.1f) % 1f;
            float ring1Scale = Mathf.Lerp(1.38f, 0.22f, ring1Cycle);
            Transform r1Tf = instance.RingOuter.transform;
            r1Tf.position = new Vector3(instance.Anchor.x, instance.Anchor.y, -0.055f);
            r1Tf.rotation = Quaternion.Euler(0f, 0f, elapsed * 180f);
            r1Tf.localScale = new Vector3(ring1Scale, ring1Scale, 1f);
            instance.RingOuter.color = new Color(
                m_chargeRingColor.r,
                m_chargeRingColor.g,
                m_chargeRingColor.b,
                Mathf.Sin(ring1Cycle * Mathf.PI) * 0.82f);
            instance.RingOuter.enabled = true;

            float ring2Cycle = ((elapsed * 2.1f) + 0.5f) % 1f;
            float ring2Scale = Mathf.Lerp(1.15f, 0.16f, ring2Cycle);
            Transform r2Tf = instance.RingInner.transform;
            r2Tf.position = new Vector3(instance.Anchor.x, instance.Anchor.y, -0.058f);
            r2Tf.rotation = Quaternion.Euler(0f, 0f, -elapsed * 230f);
            r2Tf.localScale = new Vector3(ring2Scale, ring2Scale, 1f);
            instance.RingInner.color = new Color(1f, 0.88f, 0.46f, Mathf.Sin(ring2Cycle * Mathf.PI) * 0.88f);
            instance.RingInner.enabled = true;

            // 3. 10 颗向内螺旋吸入的余烬流光。
            for (int index = 0; index < instance.Embers.Length; index++)
            {
                ChargeEmber ember = instance.Embers[index];
                float cycle = ((elapsed * 2.4f) + ember.PhaseOffset) % 1f;
                float radius = Mathf.Lerp(ember.StartRadius, 0.06f, cycle * cycle);
                float angle = ember.StartAngleRad + cycle * 2.2f;
                float px = instance.Anchor.x + Mathf.Cos(angle) * radius;
                float py = instance.Anchor.y + Mathf.Sin(angle) * radius;
                float inwardAngleDeg = Mathf.Atan2(instance.Anchor.y - py, instance.Anchor.x - px) * Mathf.Rad2Deg;

                Transform tf = ember.Renderer.transform;
                tf.position = new Vector3(px, py, -0.062f);
                tf.rotation = Quaternion.Euler(0f, 0f, inwardAngleDeg);
                float streakLen = ember.BaseScale * Mathf.Lerp(1.55f, 0.45f, cycle);
                float streakThick = ember.BaseScale * 0.55f;
                tf.localScale = new Vector3(streakLen, streakThick, 1f);
                ember.Renderer.color = new Color(1f, 0.82f, 0.34f, Mathf.Sin(cycle * Mathf.PI) * 0.95f);
                ember.Renderer.enabled = true;
            }
        }

        private static void EvaluateMouthBurst(MouthBurstInstance instance, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / MUZZLEDURATION);

            // 1. 紧凑干净的口部热光爆闪（0.13 秒快速收束，绝不遮挡霸王龙主体）。
            float flashT = Mathf.Clamp01(elapsed / 0.13f);
            if (flashT < 1f)
            {
                float flashScale = Mathf.Lerp(0.42f, 1.05f, 1f - (1f - flashT) * (1f - flashT));
                Transform flashTf = instance.FlashGlow.transform;
                flashTf.position = new Vector3(instance.Origin.x, instance.Origin.y, -0.06f);
                flashTf.localScale = new Vector3(flashScale, flashScale, 1f);
                instance.FlashGlow.color = new Color(1f, 0.94f, 0.62f, (1f - flashT) * 0.95f);
                instance.FlashGlow.enabled = true;
            }
            else
            {
                instance.FlashGlow.enabled = false;
            }

            // 2. 沿发射方向喷出的 4 朵小火球云团。
            float moveEase = 1f - (1f - t) * (1f - t) * (1f - t);
            for (int index = 0; index < instance.Puffs.Length; index++)
            {
                MuzzlePuff puff = instance.Puffs[index];
                Transform tf = puff.Renderer.transform;
                tf.position = new Vector3(
                    instance.Origin.x + puff.Direction.x * puff.Distance * moveEase,
                    instance.Origin.y + puff.Direction.y * puff.Distance * moveEase,
                    -0.055f);
                tf.rotation = Quaternion.Euler(0f, 0f, puff.RotationDeg + t * 40f);
                float pScale = puff.BaseScale * Mathf.Lerp(0.45f, 1.25f, moveEase);
                tf.localScale = new Vector3(pScale, pScale, 1f);
                puff.Renderer.color = Color.Lerp(
                    new Color(1f, 0.72f, 0.24f, 0.92f),
                    new Color(0.85f, 0.22f, 0.08f, 0f),
                    t);
                puff.Renderer.enabled = true;
            }

            // 3. 沿喷火锥面高速射出的火星。
            EvaluateSparks(instance.Sparks, instance.Origin, elapsed, gravity: 0.6f, drag: 5.2f);
        }

        private static void EvaluateShockwave(ShockwaveInstance instance, float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / instance.Duration);
            float ease = 1f - (1f - t) * (1f - t);

            // 1. 地面柔和热浪光晕。
            Transform glowTf = instance.GroundGlow.transform;
            glowTf.position = new Vector3(instance.Center.x, instance.Center.y, 0.02f);
            float glowScale = instance.MaxRadius * Mathf.Lerp(0.45f, 1.35f, ease);
            glowTf.localScale = new Vector3(glowScale, glowScale * 0.62f, 1f);
            instance.GroundGlow.color = new Color(
                instance.RingColor.r,
                instance.RingColor.g,
                instance.RingColor.b,
                (1f - t) * (1f - t) * 0.36f);
            instance.GroundGlow.enabled = true;

            // 2. 主能量冲击波环。
            Transform r1Tf = instance.PrimaryRing.transform;
            r1Tf.position = new Vector3(instance.Center.x, instance.Center.y, -0.02f);
            float r1Scale = instance.MaxRadius * 2f * Mathf.Lerp(0.22f, 1.0f, ease);
            r1Tf.localScale = new Vector3(r1Scale, r1Scale * 0.62f, 1f);
            instance.PrimaryRing.color = new Color(
                instance.RingColor.r,
                instance.RingColor.g,
                instance.RingColor.b,
                (1f - t) * 0.92f);
            instance.PrimaryRing.enabled = true;

            // 3. 可选第二道延迟内环（狂暴/怒吼使用）。
            if (instance.DoubleRing && t > 0.16f)
            {
                float t2 = Mathf.Clamp01((t - 0.16f) / 0.84f);
                float ease2 = 1f - (1f - t2) * (1f - t2);
                Transform r2Tf = instance.SecondaryRing.transform;
                r2Tf.position = new Vector3(instance.Center.x, instance.Center.y, -0.022f);
                float r2Scale = instance.MaxRadius * 1.75f * Mathf.Lerp(0.18f, 1.0f, ease2);
                r2Tf.localScale = new Vector3(r2Scale, r2Scale * 0.62f, 1f);
                instance.SecondaryRing.color = new Color(1f, 0.90f, 0.52f, (1f - t2) * 0.85f);
                instance.SecondaryRing.enabled = true;
            }
            else
            {
                instance.SecondaryRing.enabled = false;
            }

            // 4. 径向扩散火花流。
            EvaluateSparks(instance.Sparks, instance.Center, elapsed, gravity: 0.4f, drag: 3.4f);
        }

        private static void EvaluateSparks(
            SparkParticle[] sparks,
            Vector2 center,
            float elapsed,
            float gravity,
            float drag)
        {
            for (int index = 0; index < sparks.Length; index++)
            {
                SparkParticle spark = sparks[index];
                if (spark.Renderer == null)
                {
                    continue;
                }

                if (elapsed >= spark.Duration)
                {
                    spark.Renderer.enabled = false;
                    continue;
                }

                float t = Mathf.Clamp01(elapsed / spark.Duration);
                float dragFactor = (1f - Mathf.Exp(-drag * elapsed)) / drag;
                float posX = center.x + spark.OriginOffset.x + spark.Velocity.x * dragFactor;
                float posY = center.y + spark.OriginOffset.y + spark.Velocity.y * dragFactor -
                    0.5f * gravity * elapsed * elapsed;

                float curVx = spark.Velocity.x * Mathf.Exp(-drag * elapsed);
                float curVy = spark.Velocity.y * Mathf.Exp(-drag * elapsed) - gravity * elapsed;
                float angleDeg = Mathf.Atan2(curVy, curVx) * Mathf.Rad2Deg;

                Transform tf = spark.Renderer.transform;
                tf.position = new Vector3(posX, posY, -0.08f);
                tf.rotation = Quaternion.Euler(0f, 0f, angleDeg);
                tf.localScale = new Vector3(
                    spark.BaseScale * Mathf.Lerp(1.75f, 0.45f, t),
                    spark.BaseScale * Mathf.Lerp(0.95f, 0.22f, t),
                    1f);
                spark.Renderer.color = Color.Lerp(m_sparkStart, m_sparkEnd, t * t);
                spark.Renderer.enabled = true;
            }
        }

        private ClawSlashInstance AcquireClawInstance()
        {
            while (m_idleClaws.Count > 0)
            {
                ClawSlashInstance pooled = m_idleClaws.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject root = new GameObject("BossClawSlashVfx");
            root.transform.SetParent(m_parent, false);
            ClawSlashInstance created = new ClawSlashInstance
            {
                Root = root,
                ImpactFlash = CreateSpriteLayer(root.transform, "ImpactFlash", m_glowSprite, SPARKORDER),
                BackingArcs = new LineRenderer[CLAWARCCOUNT],
                OuterArcs = new LineRenderer[CLAWARCCOUNT],
                CoreArcs = new LineRenderer[CLAWARCCOUNT],
                Sparks = new SparkParticle[CLAWSPARKCOUNT],
            };

            AnimationCurve widthCurve = BuildSlashWidthCurve();
            for (int index = 0; index < CLAWARCCOUNT; index++)
            {
                created.BackingArcs[index] = CreateSlashLine(
                    root.transform,
                    $"ClawBacking_{index}",
                    CLAWBACKINGORDER,
                    widthCurve);
                created.OuterArcs[index] = CreateSlashLine(
                    root.transform,
                    $"ClawOuter_{index}",
                    CLAWOUTERORDER,
                    widthCurve);
                created.CoreArcs[index] = CreateSlashLine(
                    root.transform,
                    $"ClawCore_{index}",
                    CLAWCOREORDER,
                    widthCurve);
            }

            for (int index = 0; index < CLAWSPARKCOUNT; index++)
            {
                created.Sparks[index].Renderer = CreateSpriteLayer(
                    root.transform,
                    $"ClawSpark_{index}",
                    m_sparkSprite,
                    SPARKORDER);
            }

            return created;
        }

        private MouthChargeInstance AcquireChargeInstance()
        {
            while (m_idleCharges.Count > 0)
            {
                MouthChargeInstance pooled = m_idleCharges.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject root = new GameObject("BossMouthChargeVfx");
            root.transform.SetParent(m_parent, false);
            MouthChargeInstance created = new MouthChargeInstance
            {
                Root = root,
                CoreGlow = CreateSpriteLayer(root.transform, "CoreGlow", m_glowSprite, CHARGEORDER + 1),
                RingOuter = CreateSpriteLayer(root.transform, "RingOuter", m_ringSprite, CHARGEORDER),
                RingInner = CreateSpriteLayer(root.transform, "RingInner", m_ringSprite, CHARGEORDER + 1),
                Embers = new ChargeEmber[CHARGEEMBERCOUNT],
            };

            for (int index = 0; index < CHARGEEMBERCOUNT; index++)
            {
                created.Embers[index].Renderer = CreateSpriteLayer(
                    root.transform,
                    $"ChargeEmber_{index}",
                    m_sparkSprite,
                    CHARGEORDER + 2);
            }

            return created;
        }

        private MouthBurstInstance AcquireBurstInstance()
        {
            while (m_idleBursts.Count > 0)
            {
                MouthBurstInstance pooled = m_idleBursts.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject root = new GameObject("BossMouthBurstVfx");
            root.transform.SetParent(m_parent, false);
            MouthBurstInstance created = new MouthBurstInstance
            {
                Root = root,
                FlashGlow = CreateSpriteLayer(root.transform, "FlashGlow", m_glowSprite, SPARKORDER),
                Puffs = new MuzzlePuff[MUZZLEPUFFCOUNT],
                Sparks = new SparkParticle[MUZZLESPARKCOUNT],
            };

            for (int index = 0; index < MUZZLEPUFFCOUNT; index++)
            {
                created.Puffs[index].Renderer = CreateSpriteLayer(
                    root.transform,
                    $"MuzzlePuff_{index}",
                    m_puffSprite,
                    CHARGEORDER + 1);
            }

            for (int index = 0; index < MUZZLESPARKCOUNT; index++)
            {
                created.Sparks[index].Renderer = CreateSpriteLayer(
                    root.transform,
                    $"MuzzleSpark_{index}",
                    m_sparkSprite,
                    SPARKORDER);
            }

            return created;
        }

        private ShockwaveInstance AcquireShockwaveInstance()
        {
            while (m_idleShockwaves.Count > 0)
            {
                ShockwaveInstance pooled = m_idleShockwaves.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject root = new GameObject("BossShockwaveVfx");
            root.transform.SetParent(m_parent, false);
            ShockwaveInstance created = new ShockwaveInstance
            {
                Root = root,
                GroundGlow = CreateSpriteLayer(root.transform, "GroundGlow", m_glowSprite, GROUNDGLOWORDER),
                PrimaryRing = CreateSpriteLayer(root.transform, "PrimaryRing", m_ringSprite, SHOCKWAVEORDER),
                SecondaryRing = CreateSpriteLayer(root.transform, "SecondaryRing", m_ringSprite, SHOCKWAVEORDER + 1),
                Sparks = new SparkParticle[SHOCKWAVESPARKCOUNT],
            };

            for (int index = 0; index < SHOCKWAVESPARKCOUNT; index++)
            {
                created.Sparks[index].Renderer = CreateSpriteLayer(
                    root.transform,
                    $"WaveSpark_{index}",
                    m_sparkSprite,
                    SHOCKWAVEORDER + 2);
            }

            return created;
        }

        private void RecycleClawAt(int index)
        {
            ClawSlashInstance item = m_activeClaws[index];
            m_activeClaws.RemoveAt(index);
            if (item != null && item.Root != null)
            {
                item.Root.SetActive(false);
                m_idleClaws.Push(item);
            }
        }

        private void RecycleChargeAt(int index)
        {
            MouthChargeInstance item = m_activeCharges[index];
            m_activeCharges.RemoveAt(index);
            if (item != null && item.Root != null)
            {
                item.Owner = null;
                item.Root.SetActive(false);
                m_idleCharges.Push(item);
            }
        }

        private void RecycleBurstAt(int index)
        {
            MouthBurstInstance item = m_activeBursts[index];
            m_activeBursts.RemoveAt(index);
            if (item != null && item.Root != null)
            {
                item.Root.SetActive(false);
                m_idleBursts.Push(item);
            }
        }

        private void RecycleShockwaveAt(int index)
        {
            ShockwaveInstance item = m_activeShockwaves[index];
            m_activeShockwaves.RemoveAt(index);
            if (item != null && item.Root != null)
            {
                item.Root.SetActive(false);
                m_idleShockwaves.Push(item);
            }
        }

        private LineRenderer CreateSlashLine(
            Transform parent,
            string name,
            int sortingOrder,
            AnimationCurve widthCurve)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.widthCurve = widthCurve;
            line.sortingOrder = sortingOrder;
            line.sharedMaterial = m_lineMaterial;
            line.enabled = false;
            return line;
        }

        private static SpriteRenderer CreateSpriteLayer(
            Transform parent,
            string name,
            Sprite sprite,
            int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private static AnimationCurve BuildSlashWidthCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.05f),
                new Keyframe(0.55f, 1.0f),
                new Keyframe(0.86f, 0.72f),
                new Keyframe(1f, 0.04f));
        }

        private void BuildProceduralAssets()
        {
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null)
            {
                m_lineMaterial = new Material(spriteShader);
            }

            m_glowTexture = CreateRadialGlowTexture(64);
            m_glowSprite = CreateSprite(m_glowTexture, 64f);

            m_ringTexture = CreateThinRingTexture(96);
            m_ringSprite = CreateSprite(m_ringTexture, 96f);

            m_sparkTexture = CreateSparkTexture(32, 14);
            m_sparkSprite = CreateSprite(m_sparkTexture, 32f);

            m_puffTexture = CreatePuffTexture(64);
            m_puffSprite = CreateSprite(m_puffTexture, 64f);
        }

        private static Sprite CreateSprite(Texture2D texture, float ppu)
        {
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                ppu);
        }

        private static Texture2D CreateRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float invHalf = 2f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateThinRingTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float invHalf = 2f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float band = 1f - Mathf.Abs(r - 0.86f) / 0.11f;
                    float a = Mathf.Clamp01(band);
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSparkTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[width * height];
            float invW = 2f / (width - 1);
            float invH = 2f / (height - 1);

            for (int y = 0; y < height; y++)
            {
                float ny = y * invH - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = x * invW - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, a * a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreatePuffTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            float invHalf = 2f / (size - 1);

            for (int y = 0; y < size; y++)
            {
                float ny = y * invHalf - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = x * invHalf - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01((0.92f - r) / 0.34f);
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static void DestroyClawList(List<ClawSlashInstance> list)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index]?.Root != null)
                {
                    UnityEngine.Object.Destroy(list[index].Root);
                }
            }

            list.Clear();
        }

        private static void DestroyClawStack(Stack<ClawSlashInstance> stack)
        {
            while (stack.Count > 0)
            {
                ClawSlashInstance item = stack.Pop();
                if (item?.Root != null)
                {
                    UnityEngine.Object.Destroy(item.Root);
                }
            }
        }

        private static void DestroyChargeList(List<MouthChargeInstance> list)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index]?.Root != null)
                {
                    UnityEngine.Object.Destroy(list[index].Root);
                }
            }

            list.Clear();
        }

        private static void DestroyChargeStack(Stack<MouthChargeInstance> stack)
        {
            while (stack.Count > 0)
            {
                MouthChargeInstance item = stack.Pop();
                if (item?.Root != null)
                {
                    UnityEngine.Object.Destroy(item.Root);
                }
            }
        }

        private static void DestroyBurstList(List<MouthBurstInstance> list)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index]?.Root != null)
                {
                    UnityEngine.Object.Destroy(list[index].Root);
                }
            }

            list.Clear();
        }

        private static void DestroyBurstStack(Stack<MouthBurstInstance> stack)
        {
            while (stack.Count > 0)
            {
                MouthBurstInstance item = stack.Pop();
                if (item?.Root != null)
                {
                    UnityEngine.Object.Destroy(item.Root);
                }
            }
        }

        private static void DestroyShockwaveList(List<ShockwaveInstance> list)
        {
            for (int index = 0; index < list.Count; index++)
            {
                if (list[index]?.Root != null)
                {
                    UnityEngine.Object.Destroy(list[index].Root);
                }
            }

            list.Clear();
        }

        private static void DestroyShockwaveStack(Stack<ShockwaveInstance> stack)
        {
            while (stack.Count > 0)
            {
                ShockwaveInstance item = stack.Pop();
                if (item?.Root != null)
                {
                    UnityEngine.Object.Destroy(item.Root);
                }
            }
        }

        private static void DestroySpriteAndTexture(ref Sprite sprite, ref Texture2D texture)
        {
            if (sprite != null)
            {
                UnityEngine.Object.Destroy(sprite);
                sprite = null;
            }

            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
                texture = null;
            }
        }

        private struct SparkParticle
        {
            public SpriteRenderer Renderer;
            public Vector2 OriginOffset;
            public Vector2 Velocity;
            public float BaseScale;
            public float Duration;
        }

        private struct ChargeEmber
        {
            public SpriteRenderer Renderer;
            public float StartAngleRad;
            public float StartRadius;
            public float PhaseOffset;
            public float BaseScale;
        }

        private struct MuzzlePuff
        {
            public SpriteRenderer Renderer;
            public Vector2 Direction;
            public float Distance;
            public float BaseScale;
            public float RotationDeg;
        }

        private sealed class ClawSlashInstance
        {
            public GameObject Root;
            public SpriteRenderer ImpactFlash;
            public LineRenderer[] BackingArcs;
            public LineRenderer[] OuterArcs;
            public LineRenderer[] CoreArcs;
            public SparkParticle[] Sparks;
            public Vector2 Center;
            public float SwipeDir;
            public float Scale;
            public float TiltAngleDeg;
            public float Elapsed;
        }

        private sealed class MouthChargeInstance
        {
            public GameObject Root;
            public CombatUnitBase Owner;
            public SpriteRenderer CoreGlow;
            public SpriteRenderer RingOuter;
            public SpriteRenderer RingInner;
            public ChargeEmber[] Embers;
            public Vector2 Anchor;
            public float Elapsed;
            public float Duration;
        }

        private sealed class MouthBurstInstance
        {
            public GameObject Root;
            public SpriteRenderer FlashGlow;
            public MuzzlePuff[] Puffs;
            public SparkParticle[] Sparks;
            public Vector2 Origin;
            public Vector2 Direction;
            public float Elapsed;
        }

        private sealed class ShockwaveInstance
        {
            public GameObject Root;
            public SpriteRenderer GroundGlow;
            public SpriteRenderer PrimaryRing;
            public SpriteRenderer SecondaryRing;
            public SparkParticle[] Sparks;
            public Vector2 Center;
            public float MaxRadius;
            public float Duration;
            public float Elapsed;
            public Color RingColor;
            public bool DoubleRing;
        }
    }
}
