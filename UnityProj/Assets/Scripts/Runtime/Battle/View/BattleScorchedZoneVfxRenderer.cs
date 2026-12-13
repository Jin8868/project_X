using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 紫·烈焰榴弹炮 3 阶觉醒「3 秒持续汽油弹火滩」表现渲染器：
    /// 使用 70° 高俯视角汽油弹泼溅燃烧火滩贴图（<c>Fx_ScorchedPuddle</c>）贴地铺展并模拟火光摇曳，
    /// 叠加细长尖尾赛璐璐火星碎屑斜飞上升，全程对象池复用并同步战斗时间源（倍速与暂停）。
    /// </summary>
    public sealed class BattleScorchedZoneVfxRenderer : IDisposable
    {
        private const int SPARKCOUNT = 7; // 单个汽油弹火滩边缘飞溅上升的尖尾卡通火星数量。
        private const float FLOORPERSPECTIVERATIO = 0.78f; // 玩具房地毯 70° 高俯视角纵横比例。
        private const float PUDDLEWIDTHRADIUSRATIO = 1.65f; // 火滩贴图宽幅与逻辑作用半径的换算比例。
        private const int SCORCHPUDDLEORDER = -5; // 汽油弹火滩渲染层级（高于背景 -20，严格低于怪物影子 1 与怪物 2）。
        private const int SPARKORDER = 3; // 尖尾卡通火星碎屑渲染层级（轻盈飘在怪物 2 上方空中，低于城墙 4）。

        private readonly Transform m_parent; // 特效挂点父节点。
        private readonly IBattleTimeSource m_timeSource; // 单一战斗时间源（同步暂停与倍速）。
        private readonly List<ScorchedZoneInstance> m_activeInstances =
            new List<ScorchedZoneInstance>(6); // 当前活跃燃烧中的汽油弹火滩实例。
        private readonly Stack<ScorchedZoneInstance> m_idlePool =
            new Stack<ScorchedZoneInstance>(6); // 闲置可复用的汽油弹火滩对象池。

        private Sprite m_puddleSprite; // 高俯视角汽油弹火滩美术精灵（由绑定器预加载注入）。
        private Texture2D m_sparkTexture; // 细长尖尾赛璐璐卡通火星程序化纹理。
        private Sprite m_sparkSprite; // 细长尖尾赛璐璐卡通火星精灵。
        private int m_sequence; // 火滩递增随机错峰序号。
        private bool m_isDisposed; // 是否已释放全部资源。

        /// <summary>
        /// 构造汽油弹落地燃烧火滩特效渲染器。
        /// </summary>
        /// <param name="parent">特效挂点父节点。</param>
        /// <param name="timeSource">战斗单一时间源（可为空）。</param>
        public BattleScorchedZoneVfxRenderer(Transform parent, IBattleTimeSource timeSource)
        {
            m_parent = parent;
            m_timeSource = timeSource;
            BuildCartoonSparkSprite();
        }

        /// <summary>
        /// 注入预加载完成的汽油弹火滩精灵，并立即补全已激活与池内实例的精灵引用。
        /// </summary>
        /// <param name="puddleSprite">已加载的 <c>Fx_ScorchedPuddle</c> 精灵。</param>
        public void SetPuddleSprite(Sprite puddleSprite)
        {
            if (m_isDisposed || puddleSprite == null || m_puddleSprite == puddleSprite)
            {
                return;
            }

            m_puddleSprite = puddleSprite;
            for (int index = 0; index < m_activeInstances.Count; index++)
            {
                ScorchedZoneInstance instance = m_activeInstances[index];
                if (instance != null && instance.PuddleRenderer != null)
                {
                    instance.PuddleRenderer.sprite = m_puddleSprite;
                    EvaluateInstance(instance);
                }
            }

            foreach (ScorchedZoneInstance pooled in m_idlePool)
            {
                if (pooled != null && pooled.PuddleRenderer != null)
                {
                    pooled.PuddleRenderer.sprite = m_puddleSprite;
                }
            }
        }

        /// <summary>
        /// 在指定地面逻辑坐标生成一处持续燃烧的汽油弹火滩。
        /// </summary>
        /// <param name="center">火滩圆心逻辑坐标。</param>
        /// <param name="radius">逻辑作用半径。</param>
        /// <param name="duration">持续燃烧秒数。</param>
        public void SpawnZone(Vector2 center, float radius, float duration)
        {
            if (m_isDisposed || m_parent == null)
            {
                return;
            }

            ScorchedZoneInstance instance = AcquireInstance();
            float clampedRadius = Mathf.Clamp(radius, 1.0f, 4.0f);
            int seed = m_sequence++;

            instance.Center = center;
            instance.Radius = clampedRadius;
            instance.Duration = Mathf.Max(0.6f, duration);
            instance.Elapsed = 0f;
            instance.Seed = seed;
            instance.Root.transform.position = new Vector3(center.x, center.y, 0.30f);

            if (instance.PuddleRenderer != null)
            {
                instance.PuddleRenderer.sprite = m_puddleSprite;
                // 交替水平镜像翻转，避免多个火滩叠加时呈完全一致的图章感。
                instance.PuddleRenderer.flipX = (seed & 1) == 1;
            }

            // 在火滩范围内错峰排布细长尖尾卡通火星碎屑，避免任何圆球气泡感。
            for (int index = 0; index < SPARKCOUNT; index++)
            {
                float angleRad = ((seed * 41 + index * 51) % 360) * Mathf.Deg2Rad;
                float distRatio = 0.20f + ((index * 3 + seed) % 5) * 0.13f;
                float startX = Mathf.Cos(angleRad) * clampedRadius * 0.56f * distRatio;
                float startY = Mathf.Sin(angleRad) * clampedRadius * 0.56f * FLOORPERSPECTIVERATIO * distRatio;
                float swaySign = (index & 1) == 0 ? 1f : -1f;

                instance.Sparks[index] = new SparkState
                {
                    Renderer = instance.Sparks[index].Renderer,
                    StartLocalPos = new Vector2(startX, startY),
                    RiseHeight = 0.72f + (index % 4) * 0.20f,
                    DriftX = swaySign * (0.16f + (index % 3) * 0.08f),
                    CycleDuration = 0.58f + (index % 4) * 0.13f,
                    PhaseOffset = index / (float)SPARKCOUNT,
                    BaseWidth = 0.11f + (index % 3) * 0.025f,
                    BaseHeight = 0.24f + (index % 3) * 0.055f,
                };
            }

            instance.Root.SetActive(true);
            EvaluateInstance(instance);
            m_activeInstances.Add(instance);
        }

        /// <summary>
        /// 按渲染帧推进全部汽油弹火滩动画（自动同步战斗暂停与倍速）。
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
                ScorchedZoneInstance instance = m_activeInstances[index];
                instance.Elapsed += deltaTime;
                if (instance.Elapsed >= instance.Duration)
                {
                    RecycleInstanceAt(index);
                    continue;
                }

                EvaluateInstance(instance);
            }
        }

        /// <summary>
        /// 立即回收全部活跃汽油弹火滩回对象池（波次清空或清场时调用）。
        /// </summary>
        public void ClearActive()
        {
            for (int index = m_activeInstances.Count - 1; index >= 0; index--)
            {
                RecycleInstanceAt(index);
            }
        }

        /// <summary>
        /// 销毁全部对象池节点与程序化火星纹理资源。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            ClearActive();
            while (m_idlePool.Count > 0)
            {
                ScorchedZoneInstance inst = m_idlePool.Pop();
                if (inst != null && inst.Root != null)
                {
                    UnityEngine.Object.Destroy(inst.Root);
                }
            }

            m_puddleSprite = null;
            if (m_sparkSprite != null)
            {
                UnityEngine.Object.Destroy(m_sparkSprite);
                m_sparkSprite = null;
            }

            if (m_sparkTexture != null)
            {
                UnityEngine.Object.Destroy(m_sparkTexture);
                m_sparkTexture = null;
            }
        }

        private ScorchedZoneInstance AcquireInstance()
        {
            while (m_idlePool.Count > 0)
            {
                ScorchedZoneInstance pooled = m_idlePool.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            return CreateInstance();
        }

        private ScorchedZoneInstance CreateInstance()
        {
            GameObject root = new GameObject("AwakeningScorchedZone");
            root.transform.SetParent(m_parent, false);

            SpriteRenderer puddleRenderer = CreateChildRenderer(
                root.transform,
                "ScorchedPuddle",
                m_puddleSprite,
                SCORCHPUDDLEORDER);

            SparkState[] sparks = new SparkState[SPARKCOUNT];
            for (int index = 0; index < SPARKCOUNT; index++)
            {
                sparks[index] = new SparkState
                {
                    Renderer = CreateChildRenderer(root.transform, $"FireSpark_{index}", m_sparkSprite, SPARKORDER),
                };
            }

            root.SetActive(false);
            return new ScorchedZoneInstance
            {
                Root = root,
                PuddleRenderer = puddleRenderer,
                Sparks = sparks,
            };
        }

        private void EvaluateInstance(ScorchedZoneInstance instance)
        {
            float elapsed = instance.Elapsed;
            float remaining = Mathf.Max(0f, instance.Duration - elapsed);

            // 快速泼溅展开（0.12s）与收尾熄灭（最后 0.42s）。
            float fadeIn = Mathf.Clamp01(elapsed / 0.12f);
            float fadeOut = Mathf.Clamp01(remaining / 0.42f);
            float envelope = fadeIn * fadeOut;

            // 1. 70° 高俯视角汽油弹火滩：保留原图 1:1 透视比例，配合轻微火焰跳动伸缩模拟持续燃烧。
            if (instance.PuddleRenderer != null)
            {
                Sprite activeSprite = instance.PuddleRenderer.sprite;
                float spriteWidth = activeSprite != null ? Mathf.Max(0.1f, activeSprite.bounds.size.x) : 5.12f;
                float baseScale = (instance.Radius * PUDDLEWIDTHRADIUSRATIO) / spriteWidth;
                float popScale = 0.56f + 0.44f * fadeIn;
                float flicker = Mathf.Sin(elapsed * 9.5f + instance.Seed) * 0.65f +
                    Mathf.Sin(elapsed * 15.2f + instance.Seed * 1.7f) * 0.35f;
                float scaleX = baseScale * popScale * (1f + 0.026f * flicker);
                float scaleY = baseScale * popScale * (1f - 0.022f * flicker);

                instance.PuddleRenderer.transform.localScale = new Vector3(scaleX, scaleY, 1f);
                float warmTint = 0.94f + 0.06f * flicker;
                instance.PuddleRenderer.color = new Color(1f, warmTint, warmTint * 0.96f, 0.97f * envelope);
            }

            // 2. 7 颗细长尖尾卡通火星碎屑沿弧线斜飞消散。
            for (int index = 0; index < instance.Sparks.Length; index++)
            {
                SparkState spark = instance.Sparks[index];
                if (spark.Renderer == null)
                {
                    continue;
                }

                float cycleT = Mathf.Repeat(elapsed / spark.CycleDuration + spark.PhaseOffset, 1f);
                float easeT = 1f - (1f - cycleT) * (1f - cycleT);
                float offsetX = spark.DriftX * easeT + Mathf.Sin(cycleT * Mathf.PI * 2f + index) * 0.05f;
                float offsetY = spark.RiseHeight * easeT;
                float lifeScale = Mathf.Sin(cycleT * Mathf.PI);
                float tiltDeg = -Mathf.Atan2(spark.DriftX, spark.RiseHeight) * Mathf.Rad2Deg * 0.65f;

                Transform tf = spark.Renderer.transform;
                tf.localPosition = new Vector3(
                    spark.StartLocalPos.x + offsetX,
                    spark.StartLocalPos.y + offsetY,
                    -0.01f);
                tf.localRotation = Quaternion.Euler(0f, 0f, tiltDeg);
                tf.localScale = new Vector3(
                    spark.BaseWidth * (0.50f + 0.65f * lifeScale) * envelope,
                    spark.BaseHeight * (0.45f + 0.75f * lifeScale) * envelope,
                    1f);
                spark.Renderer.color = new Color(1f, 1f, 1f, Mathf.Clamp01(lifeScale * 1.5f) * envelope);
            }
        }

        private void RecycleInstanceAt(int activeIndex)
        {
            ScorchedZoneInstance instance = m_activeInstances[activeIndex];
            m_activeInstances.RemoveAt(activeIndex);
            if (instance != null && instance.Root != null)
            {
                instance.Root.SetActive(false);
                m_idlePool.Push(instance);
            }
        }

        private void BuildCartoonSparkSprite()
        {
            const int width = 24;
            const int height = 48;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[width * height];
            float invX = 1f / (width - 1);
            float invY = 1f / (height - 1);

            Color outlineColor = new Color(0.18f, 0.08f, 0.05f, 1f);
            Color orangeColor = new Color(1f, 0.44f, 0.08f, 1f);
            Color yellowCoreColor = new Color(1f, 0.96f, 0.62f, 1f);

            for (int y = 0; y < height; y++)
            {
                float v = y * invY;
                // 尖锐细长菱形/火苗火星轮廓：下端稍收尖、中下饱满、顶端拉出利落火尾（彻底去除圆形气泡感）。
                float halfWidth = v < 0.35f
                    ? Mathf.Pow(v / 0.35f, 0.65f)
                    : Mathf.Pow(Mathf.Clamp01((1f - v) / 0.65f), 1.35f);
                halfWidth *= 0.86f;

                for (int x = 0; x < width; x++)
                {
                    float u = Mathf.Abs(x * invX * 2f - 1f);
                    if (halfWidth <= 0.01f || u > halfWidth)
                    {
                        pixels[y * width + x] = Color.clear;
                        continue;
                    }

                    float radial = u / halfWidth;
                    float edgeAlpha = Mathf.Clamp01((1f - radial) * 8f) *
                        Mathf.Clamp01(v * 10f) *
                        Mathf.Clamp01((1f - v) * 8f);

                    Color pixelColor;
                    if (radial > 0.66f || v < 0.12f || v > 0.88f)
                    {
                        pixelColor = outlineColor;
                    }
                    else if (radial > 0.34f || v > 0.60f)
                    {
                        pixelColor = orangeColor;
                    }
                    else
                    {
                        pixelColor = yellowCoreColor;
                    }

                    pixelColor.a = edgeAlpha;
                    pixels[y * width + x] = pixelColor;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            m_sparkTexture = tex;
            m_sparkSprite = Sprite.Create(
                m_sparkTexture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.40f),
                height);
        }

        private static SpriteRenderer CreateChildRenderer(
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

        private struct SparkState
        {
            public SpriteRenderer Renderer; // 尖尾火星精灵渲染器。
            public Vector2 StartLocalPos; // 火星起飞局部坐标。
            public float RiseHeight; // 单周期上升高度。
            public float DriftX; // 水平斜飞偏移量。
            public float CycleDuration; // 单周期秒数。
            public float PhaseOffset; // 周期归一化相位错峰。
            public float BaseWidth; // 火星基础宽度缩放。
            public float BaseHeight; // 火星基础高度缩放。
        }

        private sealed class ScorchedZoneInstance
        {
            public GameObject Root; // 汽油弹火滩根节点。
            public SpriteRenderer PuddleRenderer; // 70° 高俯视角汽油弹火滩渲染器。
            public SparkState[] Sparks; // 细长尖尾卡通火星数组。
            public Vector2 Center; // 圆心逻辑坐标。
            public float Radius; // 逻辑作用半径。
            public float Duration; // 持续燃烧秒数。
            public float Elapsed; // 已燃烧秒数。
            public int Seed; // 随机错峰种子。
        }
    }
}
