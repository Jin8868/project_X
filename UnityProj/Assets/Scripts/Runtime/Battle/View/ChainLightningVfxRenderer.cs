using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 连锁闪电电弧表现渲染器：单道利落折线采用三层同顶点同心渲染（深电蓝外描边 + 电青中层 + 纯白高光芯），
    /// 并通过宽度曲线使闪电中段明显加粗、两端干脆收束，干净无杂乱重影，与蓝色闪电弹画风完全统一。
    /// </summary>
    public sealed class ChainLightningVfxRenderer : IDisposable
    {
        private const int SEGMENTCOUNT = 6; // 单道闪电的清晰折线段数（含起终点共 7 个顶点，利落不杂乱）。
        private const int OUTERORDER = 18; // 深电蓝外描边层级。
        private const int MIDORDER = 19; // 炽亮电青中层层级。
        private const int COREORDER = 20; // 纯白高压电芯层级。
        private const float BOLTDURATION = 0.24f; // 单次闪电电弧持续秒数。
        private const float JITTERINTERVAL = 0.055f; // 电弧折点刷新间隔（秒）。
        private const float BODYOFFSETY = 0.72f; // 将电弧起终点抬升至怪物躯干中心的高度偏移。
        private const float OUTERWIDTH = 0.30f; // 外层深电蓝描边中段峰值宽度。
        private const float MIDWIDTH = 0.21f; // 中层电青主体中段峰值宽度。
        private const float COREWIDTH = 0.10f; // 内层纯白电芯中段峰值宽度。

        private static readonly Color m_outerColor = new Color(0.05f, 0.24f, 0.98f, 1f); // 深电蓝外描边色。
        private static readonly Color m_midColor = new Color(0.08f, 0.90f, 1f, 1f); // 炽亮电青主体色。
        private static readonly Color m_coreColor = new Color(1f, 1f, 1f, 1f); // 纯白高光电芯色。

        private readonly Transform m_parentRoot; // 电弧对象挂载父节点。
        private readonly IBattleTimeSource m_timeSource; // 战斗时钟源（同步倍速与暂停）。
        private readonly List<LightningBoltItem> m_activeBolts = new List<LightningBoltItem>(12); // 活跃电弧列表。
        private readonly Stack<LightningBoltItem> m_idlePool = new Stack<LightningBoltItem>(12); // 可复用电弧池。
        private readonly AnimationCurve m_widthProfile; // 中段加粗、两端干脆收尖的共享宽度曲线。

        private Material m_sharedMaterial; // 全部电弧共用的纯色精灵材质（避免实例化打断合批）。
        private int m_seedCounter; // 伪随机扰动序号。
        private bool m_isDisposed; // 是否已释放。

        /// <summary>
        /// 构造干净利落的三层同心粗闪电渲染器。
        /// </summary>
        /// <param name="parentRoot">电弧视图挂载根节点。</param>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        public ChainLightningVfxRenderer(Transform parentRoot, IBattleTimeSource timeSource)
        {
            m_parentRoot = parentRoot;
            m_timeSource = timeSource;
            // 两端干脆收细（0.38），中段饱满加粗（1.0），呈现极具冲击力的粗闪电轮廓。
            m_widthProfile = new AnimationCurve(
                new Keyframe(0f, 0.38f),
                new Keyframe(0.25f, 0.88f),
                new Keyframe(0.50f, 1.00f),
                new Keyframe(0.75f, 0.88f),
                new Keyframe(1f, 0.38f));

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                m_sharedMaterial = new Material(shader);
                m_sharedMaterial.name = "ChainLightningCleanMat";
            }
        }

        /// <summary>
        /// 在两个逻辑坐标点之间播放一道中段粗壮、层次干净的蓝白连锁闪电。
        /// </summary>
        /// <param name="fromLogical">起点逻辑坐标。</param>
        /// <param name="toLogical">终点逻辑坐标。</param>
        public void SpawnArc(Vector2 fromLogical, Vector2 toLogical)
        {
            if (m_isDisposed || m_parentRoot == null)
            {
                return;
            }

            Vector3 startPos = new Vector3(fromLogical.x, fromLogical.y + BODYOFFSETY, -0.06f);
            Vector3 endPos = new Vector3(toLogical.x, toLogical.y + BODYOFFSETY, -0.06f);
            if ((endPos - startPos).sqrMagnitude < 0.01f)
            {
                return;
            }

            LightningBoltItem bolt = AcquireBolt();
            bolt.StartPos = startPos;
            bolt.EndPos = endPos;
            bolt.Elapsed = 0f;
            bolt.JitterTimer = 0f;
            bolt.Seed = ++m_seedCounter;
            bolt.Root.SetActive(true);
            RebuildBoltGeometry(bolt, 1f);
            m_activeBolts.Add(bolt);
        }

        /// <summary>
        /// 每帧推进活跃电弧的折线微抖与淡出回收。
        /// </summary>
        /// <param name="rawDeltaTime">渲染帧原始间隔时间。</param>
        public void Tick(float rawDeltaTime)
        {
            if (m_isDisposed || m_activeBolts.Count == 0)
            {
                return;
            }

            float scale = m_timeSource != null ? m_timeSource.EffectiveTimeScale : 1f;
            if (scale <= 0f)
            {
                return;
            }

            float dt = rawDeltaTime * scale;
            for (int index = m_activeBolts.Count - 1; index >= 0; index--)
            {
                LightningBoltItem bolt = m_activeBolts[index];
                bolt.Elapsed += dt;
                if (bolt.Elapsed >= BOLTDURATION)
                {
                    bolt.Root.SetActive(false);
                    m_activeBolts.RemoveAt(index);
                    m_idlePool.Push(bolt);
                    continue;
                }

                float fadeProgress = (bolt.Elapsed - BOLTDURATION * 0.42f) / (BOLTDURATION * 0.58f);
                float remainingAlpha = 1f - Mathf.Clamp01(fadeProgress);
                bolt.JitterTimer += dt;
                if (bolt.JitterTimer >= JITTERINTERVAL)
                {
                    bolt.JitterTimer = 0f;
                    bolt.Seed += 17;
                    RebuildBoltGeometry(bolt, remainingAlpha);
                }
                else
                {
                    ApplyBoltVisuals(bolt, remainingAlpha);
                }
            }
        }

        /// <summary>
        /// 立即回收全部播放中的闪电电弧（波次结束清场时调用）。
        /// </summary>
        public void ClearActiveBolts()
        {
            for (int index = 0; index < m_activeBolts.Count; index++)
            {
                LightningBoltItem bolt = m_activeBolts[index];
                if (bolt != null && bolt.Root != null)
                {
                    bolt.Root.SetActive(false);
                    m_idlePool.Push(bolt);
                }
            }

            m_activeBolts.Clear();
        }

        /// <summary>
        /// 释放所有电弧节点与共享材质。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            for (int index = 0; index < m_activeBolts.Count; index++)
            {
                DestroyBolt(m_activeBolts[index]);
            }

            m_activeBolts.Clear();

            while (m_idlePool.Count > 0)
            {
                DestroyBolt(m_idlePool.Pop());
            }

            if (m_sharedMaterial != null)
            {
                UnityEngine.Object.Destroy(m_sharedMaterial);
                m_sharedMaterial = null;
            }
        }

        private LightningBoltItem AcquireBolt()
        {
            while (m_idlePool.Count > 0)
            {
                LightningBoltItem pooled = m_idlePool.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            GameObject go = new GameObject("ChainLightningBolt");
            go.transform.SetParent(m_parentRoot, false);

            LineRenderer outerLine = CreateStrand(go, OUTERWIDTH, OUTERORDER);

            GameObject midGo = new GameObject("MidCyan");
            midGo.transform.SetParent(go.transform, false);
            LineRenderer midLine = CreateStrand(midGo, MIDWIDTH, MIDORDER);

            GameObject coreGo = new GameObject("WhiteCore");
            coreGo.transform.SetParent(go.transform, false);
            LineRenderer coreLine = CreateStrand(coreGo, COREWIDTH, COREORDER);

            return new LightningBoltItem
            {
                Root = go,
                OuterLine = outerLine,
                MidLine = midLine,
                CoreLine = coreLine,
                Points = new Vector3[SEGMENTCOUNT + 1],
            };
        }

        private LineRenderer CreateStrand(GameObject target, float widthMultiplier, int sortingOrder)
        {
            LineRenderer line = target.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = SEGMENTCOUNT + 1;
            line.widthCurve = m_widthProfile;
            line.widthMultiplier = widthMultiplier;
            line.numCapVertices = 2;
            line.numCornerVertices = 0;
            line.sortingOrder = sortingOrder;
            if (m_sharedMaterial != null)
            {
                line.sharedMaterial = m_sharedMaterial;
            }

            return line;
        }

        private static void RebuildBoltGeometry(LightningBoltItem bolt, float alpha)
        {
            Vector3 delta = bolt.EndPos - bolt.StartPos;
            float length = delta.magnitude;
            Vector3 perp = length > 0.001f
                ? new Vector3(-delta.y / length, delta.x / length, 0f)
                : Vector3.right;
            float maxOffset = Mathf.Clamp(length * 0.14f, 0.16f, 0.42f);

            // 交替正负折角生成干脆锐利的锯齿主干，三层同心渲染共用完全一致的顶点。
            for (int index = 0; index <= SEGMENTCOUNT; index++)
            {
                float t = (float)index / SEGMENTCOUNT;
                Vector3 point = Vector3.Lerp(bolt.StartPos, bolt.EndPos, t);
                if (index > 0 && index < SEGMENTCOUNT)
                {
                    float sign = ((index + bolt.Seed) & 1) == 0 ? 1f : -1f;
                    float amp = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(bolt.Seed * 13.7f + index * 5.3f));
                    float taper = Mathf.Sin(t * Mathf.PI);
                    point += perp * (sign * amp * maxOffset * taper);
                }

                bolt.Points[index] = point;
            }

            if (bolt.OuterLine != null)
            {
                bolt.OuterLine.SetPositions(bolt.Points);
            }

            if (bolt.MidLine != null)
            {
                bolt.MidLine.SetPositions(bolt.Points);
            }

            if (bolt.CoreLine != null)
            {
                bolt.CoreLine.SetPositions(bolt.Points);
            }

            ApplyBoltVisuals(bolt, alpha);
        }

        private static void ApplyBoltVisuals(LightningBoltItem bolt, float alpha)
        {
            float widthScale = Mathf.Lerp(0.55f, 1.05f, alpha);
            ApplyStrandStyle(bolt.OuterLine, m_outerColor, OUTERWIDTH * widthScale, alpha);
            ApplyStrandStyle(bolt.MidLine, m_midColor, MIDWIDTH * widthScale, alpha);
            ApplyStrandStyle(bolt.CoreLine, m_coreColor, COREWIDTH * widthScale, alpha);
        }

        private static void ApplyStrandStyle(LineRenderer line, Color baseColor, float width, float alpha)
        {
            if (line == null)
            {
                return;
            }

            line.widthMultiplier = width;
            Color c = baseColor;
            c.a = alpha;
            line.startColor = c;
            line.endColor = c;
        }

        private static void DestroyBolt(LightningBoltItem bolt)
        {
            if (bolt != null && bolt.Root != null)
            {
                UnityEngine.Object.Destroy(bolt.Root);
                bolt.Root = null;
                bolt.OuterLine = null;
                bolt.MidLine = null;
                bolt.CoreLine = null;
                bolt.Points = null;
            }
        }

        private sealed class LightningBoltItem
        {
            public GameObject Root; // 电弧根节点。
            public LineRenderer OuterLine; // 外层深电蓝描边线。
            public LineRenderer MidLine; // 中层电青主体线。
            public LineRenderer CoreLine; // 内层纯白高光电芯线。
            public Vector3[] Points; // 三层共用的折线顶点缓冲（零 GC 复用）。
            public Vector3 StartPos; // 电弧起点世界坐标。
            public Vector3 EndPos; // 电弧终点世界坐标。
            public float Elapsed; // 当前已播放秒数。
            public float JitterTimer; // 折线刷新计时。
            public int Seed; // 伪随机扰动种子。
        }
    }
}
