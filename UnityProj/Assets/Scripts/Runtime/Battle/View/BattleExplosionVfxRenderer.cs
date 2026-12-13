using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 范围爆炸多层程序化 2D 卡通特效渲染器：组合核心爆闪、2.5D 地面冲击波环、火球转烟雾云团与飞溅火星四层动效，
    /// 全程对象池复用并同步战斗时间源（倍速与暂停），替代单张静态爆炸贴图。
    /// </summary>
    public sealed class BattleExplosionVfxRenderer : IDisposable
    {
        private const int PUFFCOUNT = 6; // 单次爆炸的火球/烟雾云团数量。
        private const int SPARKCOUNT = 10; // 单次爆炸的飞溅火星数量。
        private const float TOTALDURATION = 0.48f; // 单次完整爆炸动画持续秒数。
        private const float COREFLASHDURATION = 0.13f; // 核心白金爆闪持续秒数。
        private const float SHOCKWAVEDURATION = 0.34f; // 扩散冲击波环持续秒数。
        private const float GROUNDGLOWDURATION = 0.38f; // 地面热浪余辉持续秒数。
        private const int GROUNDGLOWORDER = -6; // 地面热浪余辉渲染层级（高于背景 -20，严格低于怪物 2）。
        private const int SHOCKWAVEORDER = 15; // 扩散冲击波环渲染层级。
        private const int PUFFORDER = 16; // 翻滚火球与烟雾渲染层级。
        private const int SPARKORDER = 17; // 飞溅火星渲染层级。
        private const int COREFLASHORDER = 18; // 核心高光爆闪渲染层级。

        private static readonly Color m_coreFlashColor = new Color(1f, 0.98f, 0.86f, 0.98f); // 核心爆闪白金色。
        private static readonly Color m_shockwaveStartColor = new Color(1f, 0.82f, 0.36f, 0.95f); // 冲击波起始亮金色。
        private static readonly Color m_shockwaveEndColor = new Color(1f, 0.36f, 0.12f, 0f); // 冲击波消散烈焰橙。
        private static readonly Color m_groundGlowColor = new Color(1f, 0.48f, 0.14f, 0.48f); // 地面热浪暖橙光晕。
        private static readonly Color m_puffHotColor = new Color(1f, 0.94f, 0.56f, 0.96f); // 云团初爆白黄色。
        private static readonly Color m_puffFireColor = new Color(1f, 0.48f, 0.14f, 0.92f); // 云团中段烈焰橙。
        private static readonly Color m_puffEmberColor = new Color(0.84f, 0.22f, 0.10f, 0.78f); // 云团后段余烬红。
        private static readonly Color m_puffSmokeColor = new Color(0.28f, 0.22f, 0.20f, 0f); // 云团收尾散逸暖灰烟。
        private static readonly Color m_sparkStartColor = new Color(1f, 0.96f, 0.68f, 1f); // 火星初段亮金白。
        private static readonly Color m_sparkEndColor = new Color(1f, 0.40f, 0.10f, 0f); // 火星尾段暗橙消散。

        private readonly Transform m_parent; // 特效父节点。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步暂停与倍速）。
        private readonly List<ExplosionInstance> m_activeInstances =
            new List<ExplosionInstance>(8); // 当前正在播放的爆炸特效实例列表。
        private readonly Stack<ExplosionInstance> m_idlePool =
            new Stack<ExplosionInstance>(8); // 闲置可复用的爆炸特效实例池。

        private Texture2D m_glowTexture; // 柔和径向光球程序化纹理。
        private Texture2D m_ringTexture; // 锐利冲击波环程序化纹理。
        private Texture2D m_puffTexture; // 卡通圆润云团程序化纹理。
        private Texture2D m_sparkTexture; // 速度拉伸火星程序化纹理。
        private Sprite m_glowSprite; // 光球精灵。
        private Sprite m_ringSprite; // 冲击波环精灵。
        private Sprite m_puffSprite; // 云团精灵。
        private Sprite m_sparkSprite; // 火星精灵。
        private int m_sequence; // 爆炸递增序号（用于错开角度与随机散布）。
        private bool m_isDisposed; // 是否已释放所有资源。

        /// <summary>
        /// 构造多层程序化卡通爆炸特效渲染器。
        /// </summary>
        /// <param name="parent">特效挂点父节点。</param>
        /// <param name="timeSource">战斗单一时间源（可为空）。</param>
        public BattleExplosionVfxRenderer(Transform parent, IBattleTimeSource timeSource)
        {
            m_parent = parent;
            m_timeSource = timeSource;
            BuildProceduralSprites();
        }

        /// <summary>
        /// 在指定世界坐标播放一次多层卡通范围爆炸特效。
        /// </summary>
        /// <param name="groundCenter">爆炸落点地面逻辑坐标。</param>
        /// <param name="bodyOffsetY">爆炸火球抬升至受击躯干中心的纵向偏移。</param>
        /// <param name="scale">爆炸整体缩放倍率（默认 1.0）。</param>
        public void SpawnExplosion(Vector2 groundCenter, float bodyOffsetY, float scale = 1f)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            ExplosionInstance instance = AcquireInstance();
            float clampedScale = Mathf.Clamp(scale, 0.55f, 1.85f);
            int seed = m_sequence++;

            instance.Elapsed = 0f;
            instance.Scale = clampedScale;
            instance.GroundCenter = groundCenter;
            instance.BlastCenter = new Vector2(groundCenter.x, groundCenter.y + bodyOffsetY * 0.65f);

            // 初始化 6 朵径向翻滚的火球云团（角度均分加微扰，错峰弹出）。
            float baseAngleOffset = (seed * 37) % 360;
            for (int index = 0; index < PUFFCOUNT; index++)
            {
                float angleDeg = baseAngleOffset + index * (360f / PUFFCOUNT) + (((seed + index * 3) % 5) - 2) * 8f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                float radialDist = (0.48f + ((seed + index) % 3) * 0.22f) * clampedScale;
                float puffScale = (0.62f + ((seed + index * 2) % 3) * 0.16f) * clampedScale;
                instance.Puffs[index] = new PuffMotion
                {
                    Renderer = instance.Puffs[index].Renderer,
                    Direction = new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad) * 0.72f),
                    TravelDistance = radialDist,
                    UpwardDrift = (0.36f + (index % 2) * 0.18f) * clampedScale,
                    BaseScale = puffScale,
                    Delay = (index % 3) * 0.018f,
                    Duration = TOTALDURATION - (index % 3) * 0.03f,
                    RotationDeg = angleDeg,
                };
            }

            // 初始化 10 颗沿速度方向拉伸的飞溅火星。
            for (int index = 0; index < SPARKCOUNT; index++)
            {
                float angleDeg = baseAngleOffset * 1.3f + index * (360f / SPARKCOUNT) + (((seed + index) % 7) - 3) * 6f;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                float speed = (3.4f + ((seed + index * 5) % 4) * 1.15f) * clampedScale;
                instance.Sparks[index] = new SparkMotion
                {
                    Renderer = instance.Sparks[index].Renderer,
                    Velocity = new Vector2(Mathf.Cos(angleRad) * speed, Mathf.Sin(angleRad) * speed * 0.82f + 0.85f),
                    BaseScale = (0.28f + (index % 3) * 0.09f) * clampedScale,
                    Duration = 0.26f + (index % 4) * 0.045f,
                };
            }

            instance.Root.SetActive(true);
            EvaluateInstance(instance, 0f);
            m_activeInstances.Add(instance);
        }

        /// <summary>
        /// 按渲染帧推进所有活跃爆炸特效（内部自动按战斗时间源缩放，暂停时冻结）。
        /// </summary>
        /// <param name="rawDeltaTime">引擎原始帧间隔。</param>
        public void Tick(float rawDeltaTime)
        {
            if (m_isDisposed || m_activeInstances.Count == 0 || rawDeltaTime <= 0f)
            {
                return;
            }

            float timeScale = m_timeSource != null ? m_timeSource.EffectiveTimeScale : 1f;
            if (timeScale <= 0f)
            {
                return;
            }

            float deltaTime = rawDeltaTime * timeScale;
            for (int index = m_activeInstances.Count - 1; index >= 0; index--)
            {
                ExplosionInstance instance = m_activeInstances[index];
                instance.Elapsed += deltaTime;
                if (instance.Elapsed >= TOTALDURATION)
                {
                    RecycleInstanceAt(index);
                    continue;
                }

                EvaluateInstance(instance, instance.Elapsed);
            }
        }

        /// <summary>
        /// 立即中止并回收全部正在播放的爆炸特效回对象池（供波次清场使用）。
        /// </summary>
        public void ClearActive()
        {
            for (int index = m_activeInstances.Count - 1; index >= 0; index--)
            {
                RecycleInstanceAt(index);
            }
        }

        /// <summary>
        /// 销毁所有池化特效节点及运行时生成的程序化纹理与精灵。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            for (int index = 0; index < m_activeInstances.Count; index++)
            {
                DestroyInstance(m_activeInstances[index]);
            }

            m_activeInstances.Clear();

            while (m_idlePool.Count > 0)
            {
                DestroyInstance(m_idlePool.Pop());
            }

            DestroySpriteAndTexture(ref m_glowSprite, ref m_glowTexture);
            DestroySpriteAndTexture(ref m_ringSprite, ref m_ringTexture);
            DestroySpriteAndTexture(ref m_puffSprite, ref m_puffTexture);
            DestroySpriteAndTexture(ref m_sparkSprite, ref m_sparkTexture);
        }

        private ExplosionInstance AcquireInstance()
        {
            while (m_idlePool.Count > 0)
            {
                ExplosionInstance pooled = m_idlePool.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject root = new GameObject("BattleExplosionVfx");
            root.transform.SetParent(m_parent, false);

            ExplosionInstance created = new ExplosionInstance
            {
                Root = root,
                GroundGlow = CreateLayerRenderer(root.transform, "GroundGlow", m_glowSprite, GROUNDGLOWORDER),
                Shockwave = CreateLayerRenderer(root.transform, "Shockwave", m_ringSprite, SHOCKWAVEORDER),
                CoreFlash = CreateLayerRenderer(root.transform, "CoreFlash", m_glowSprite, COREFLASHORDER),
                Puffs = new PuffMotion[PUFFCOUNT],
                Sparks = new SparkMotion[SPARKCOUNT],
            };

            for (int index = 0; index < PUFFCOUNT; index++)
            {
                created.Puffs[index].Renderer = CreateLayerRenderer(
                    root.transform,
                    $"Puff_{index}",
                    m_puffSprite,
                    PUFFORDER + (index % 2));
            }

            for (int index = 0; index < SPARKCOUNT; index++)
            {
                created.Sparks[index].Renderer = CreateLayerRenderer(
                    root.transform,
                    $"Spark_{index}",
                    m_sparkSprite,
                    SPARKORDER);
            }

            return created;
        }

        private void RecycleInstanceAt(int activeIndex)
        {
            ExplosionInstance instance = m_activeInstances[activeIndex];
            m_activeInstances.RemoveAt(activeIndex);
            if (instance == null || instance.Root == null)
            {
                return;
            }

            instance.Root.SetActive(false);
            m_idlePool.Push(instance);
        }

        private static void EvaluateInstance(ExplosionInstance instance, float elapsed)
        {
            float scale = instance.Scale;

            // 1. 地面暖橙热浪光晕（贴合 2.5D 透视地面，快速点亮后平滑散去）。
            if (instance.GroundGlow != null)
            {
                float t = Mathf.Clamp01(elapsed / GROUNDGLOWDURATION);
                float eased = 1f - (1f - t) * (1f - t);
                float s = Mathf.Lerp(0.85f, 2.55f, eased) * scale;
                instance.GroundGlow.transform.position =
                    new Vector3(instance.GroundCenter.x, instance.GroundCenter.y, 0.01f);
                instance.GroundGlow.transform.localScale = new Vector3(s, s * 0.60f, 1f);
                Color glowColor = m_groundGlowColor;
                glowColor.a = m_groundGlowColor.a * (1f - t);
                instance.GroundGlow.color = glowColor;
                instance.GroundGlow.enabled = t < 1f;
            }

            // 2. 2.5D 扩散冲击波环（清晰传递范围杀伤半径与爆裂冲击感）。
            if (instance.Shockwave != null)
            {
                float t = Mathf.Clamp01(elapsed / SHOCKWAVEDURATION);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                float s = Mathf.Lerp(0.35f, 2.70f, eased) * scale;
                instance.Shockwave.transform.position =
                    new Vector3(instance.GroundCenter.x, instance.GroundCenter.y + 0.14f, -0.02f);
                instance.Shockwave.transform.localScale = new Vector3(s, s * 0.64f, 1f);
                instance.Shockwave.color = Color.Lerp(m_shockwaveStartColor, m_shockwaveEndColor, t * t);
                instance.Shockwave.enabled = t < 1f;
            }

            // 3. 瞬时核心白金爆闪（极短促高亮，强化爆破一帧冲击力）。
            if (instance.CoreFlash != null)
            {
                float t = Mathf.Clamp01(elapsed / COREFLASHDURATION);
                float pop = t < 0.3f ? t / 0.3f : 1f - (t - 0.3f) / 0.7f;
                float s = Mathf.Lerp(0.45f, 2.05f, 1f - (1f - t) * (1f - t)) * scale;
                instance.CoreFlash.transform.position =
                    new Vector3(instance.BlastCenter.x, instance.BlastCenter.y, -0.06f);
                instance.CoreFlash.transform.localScale = new Vector3(s, s, 1f);
                Color flashCol = m_coreFlashColor;
                flashCol.a = m_coreFlashColor.a * Mathf.Clamp01(pop);
                instance.CoreFlash.color = flashCol;
                instance.CoreFlash.enabled = t < 1f;
            }

            // 4. 翻滚扩张的火球 -> 暖烟云团（从白黄过渡至烈焰橙、暗红与淡出暖烟）。
            for (int index = 0; index < instance.Puffs.Length; index++)
            {
                PuffMotion puff = instance.Puffs[index];
                if (puff.Renderer == null)
                {
                    continue;
                }

                float localTime = elapsed - puff.Delay;
                if (localTime < 0f || localTime >= puff.Duration)
                {
                    puff.Renderer.enabled = false;
                    continue;
                }

                float t = Mathf.Clamp01(localTime / puff.Duration);
                float moveEase = 1f - (1f - t) * (1f - t) * (1f - t);
                float posX = instance.BlastCenter.x + puff.Direction.x * puff.TravelDistance * moveEase;
                float posY = instance.BlastCenter.y + puff.Direction.y * puff.TravelDistance * moveEase +
                    puff.UpwardDrift * t;
                float puffScale = puff.BaseScale * Mathf.Lerp(0.35f, 1.38f, 1f - (1f - t) * (1f - t));

                Transform tf = puff.Renderer.transform;
                tf.position = new Vector3(posX, posY, -0.04f - index * 0.001f);
                tf.rotation = Quaternion.Euler(0f, 0f, puff.RotationDeg + t * 28f);
                tf.localScale = new Vector3(puffScale, puffScale, 1f);
                puff.Renderer.color = EvaluateFireballColor(t);
                puff.Renderer.enabled = true;
            }

            // 5. 速度拉伸飞溅火星（带空气阻力减速与轻微重力下坠）。
            for (int index = 0; index < instance.Sparks.Length; index++)
            {
                SparkMotion spark = instance.Sparks[index];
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
                float dragFactor = (1f - Mathf.Exp(-4.2f * elapsed)) / 4.2f;
                float posX = instance.BlastCenter.x + spark.Velocity.x * dragFactor;
                float posY = instance.BlastCenter.y + spark.Velocity.y * dragFactor - 1.9f * elapsed * elapsed;

                float curVelX = spark.Velocity.x * Mathf.Exp(-4.2f * elapsed);
                float curVelY = spark.Velocity.y * Mathf.Exp(-4.2f * elapsed) - 3.8f * elapsed;
                float angle = Mathf.Atan2(curVelY, curVelX) * Mathf.Rad2Deg;
                float stretch = Mathf.Lerp(1.65f, 0.45f, t);
                float thickness = Mathf.Lerp(1.0f, 0.25f, t);

                Transform tf = spark.Renderer.transform;
                tf.position = new Vector3(posX, posY, -0.05f);
                tf.rotation = Quaternion.Euler(0f, 0f, angle);
                tf.localScale = new Vector3(spark.BaseScale * stretch, spark.BaseScale * thickness, 1f);
                spark.Renderer.color = Color.Lerp(m_sparkStartColor, m_sparkEndColor, t * t);
                spark.Renderer.enabled = true;
            }
        }

        private static Color EvaluateFireballColor(float t)
        {
            if (t < 0.22f)
            {
                return Color.Lerp(m_puffHotColor, m_puffFireColor, t / 0.22f);
            }

            if (t < 0.56f)
            {
                return Color.Lerp(m_puffFireColor, m_puffEmberColor, (t - 0.22f) / 0.34f);
            }

            return Color.Lerp(m_puffEmberColor, m_puffSmokeColor, (t - 0.56f) / 0.44f);
        }

        private static SpriteRenderer CreateLayerRenderer(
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

        private void BuildProceduralSprites()
        {
            m_glowTexture = CreateRadialGlowTexture(64);
            m_glowSprite = CreateSprite(m_glowTexture, 64f);

            m_ringTexture = CreateShockwaveRingTexture(96);
            m_ringSprite = CreateSprite(m_ringTexture, 96f);

            m_puffTexture = CreateCartoonPuffTexture(64);
            m_puffSprite = CreateSprite(m_puffTexture, 64f);

            m_sparkTexture = CreateSparkStreakTexture(32, 16);
            m_sparkSprite = CreateSprite(m_sparkTexture, 32f);
        }

        private static Sprite CreateSprite(Texture2D texture, float pixelsPerUnit)
        {
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit);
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
                    float alpha = Mathf.Clamp01(1f - r);
                    alpha = alpha * alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateShockwaveRingTexture(int size)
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
                    float band = 1f - Mathf.Abs(r - 0.84f) / 0.14f;
                    float alpha = Mathf.Clamp01(band);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateCartoonPuffTexture(int size)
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
                    float angle = Mathf.Atan2(ny, nx);
                    // 轻微花瓣起伏模拟卡通云团轮廓，中心保留高亮层次。
                    float edge = 0.84f + 0.08f * Mathf.Sin(angle * 5f);
                    float alpha = Mathf.Clamp01((edge - r) / 0.22f);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    float shade = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(r * 0.9f));
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateSparkStreakTexture(int width, int height)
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
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static void DestroyInstance(ExplosionInstance instance)
        {
            if (instance != null && instance.Root != null)
            {
                UnityEngine.Object.Destroy(instance.Root);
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

        private struct PuffMotion
        {
            public SpriteRenderer Renderer; // 云团渲染器。
            public Vector2 Direction; // 径向扩散方向。
            public float TravelDistance; // 最大扩散距离。
            public float UpwardDrift; // 上浮高度。
            public float BaseScale; // 基础缩放。
            public float Delay; // 错峰延迟秒数。
            public float Duration; // 单个云团生命周期。
            public float RotationDeg; // 起始旋转角度。
        }

        private struct SparkMotion
        {
            public SpriteRenderer Renderer; // 火星渲染器。
            public Vector2 Velocity; // 初始飞溅速度。
            public float BaseScale; // 火星基础尺寸。
            public float Duration; // 单个火星生命周期。
        }

        private sealed class ExplosionInstance
        {
            public GameObject Root; // 爆炸实例根节点。
            public SpriteRenderer GroundGlow; // 地面热浪余辉。
            public SpriteRenderer Shockwave; // 扩散冲击波环。
            public SpriteRenderer CoreFlash; // 核心高光爆闪。
            public PuffMotion[] Puffs; // 翻滚火球与烟雾数组。
            public SparkMotion[] Sparks; // 飞溅火星数组。
            public Vector2 GroundCenter; // 地面落点坐标。
            public Vector2 BlastCenter; // 躯干高度爆心坐标。
            public float Scale; // 爆炸缩放倍率。
            public float Elapsed; // 已播放秒数。
        }
    }
}
