using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 连锁闪电电弧表现渲染器：基于 LineRenderer + Fx_ChainLightning 横向条带贴图与 UV 滚动，串联弹射目标间电弧。
    /// </summary>
    public sealed class ChainLightningVfxRenderer : IDisposable
    {
        private const string LIGHTNINGTEXTURELOCATION = "Textures/Battle/Fx/Fx_ChainLightning"; // 闪电条带贴图地址。
        private const int SEGMENTCOUNT = 7; // 单条电弧折线段数（含起终点共 8 个顶点）。
        private const int LIGHTNINGSORTINGORDER = 18; // 闪电电弧世界渲染层级（盖在怪物与常规弹体之上）。
        private const float BOLTDURATION = 0.24f; // 单次电弧持续秒数。
        private const float JITTERINTERVAL = 0.045f; // 电弧中段折线抖动刷新间隔（秒）。
        private const float BODYOFFSETY = 0.72f; // 将电弧起终点抬升至怪物躯干中心的高度偏移。
        private const float BOLTWIDTH = 0.44f; // 电弧条带基础宽度（世界单位）。
        private const float UVSCROLLSPEED = 3.2f; // 闪电贴图横向 UV 滚动速度。

        private static readonly Color m_boltStartColor = new Color(0.86f, 0.97f, 1f, 1f); // 闪电亮白青高光色。
        private static readonly Color m_boltEndColor = new Color(0.54f, 0.78f, 1f, 1f); // 闪电尾端电蓝紫色。

        private readonly Transform m_parentRoot; // 电弧对象挂载父节点。
        private readonly IBattleTimeSource m_timeSource; // 战斗时钟源（同步倍速与暂停）。
        private readonly List<LightningBoltItem> m_activeBolts = new List<LightningBoltItem>(12); // 活跃电弧列表。
        private readonly Stack<LightningBoltItem> m_idlePool = new Stack<LightningBoltItem>(12); // 可复用电弧池。
        private readonly CancellationTokenSource m_disposeCancellation =
            new CancellationTokenSource(); // 异步贴图加载取消源。

        private IAssetHandle<Texture2D> m_textureHandle; // 闪电条带贴图资源句柄。
        private Material m_sharedMaterial; // 全部电弧共用的唯一材质（避免实例化打断合批）。
        private int m_seedCounter; // 伪随机扰动序号。
        private bool m_isDisposed; // 是否已释放。

        /// <summary>
        /// 构造连锁闪电电弧渲染器并异步加载横向条带贴图。
        /// </summary>
        /// <param name="parentRoot">电弧视图挂载根节点。</param>
        /// <param name="timeSource">单一战斗时间源（可为空）。</param>
        public ChainLightningVfxRenderer(Transform parentRoot, IBattleTimeSource timeSource)
        {
            m_parentRoot = parentRoot;
            m_timeSource = timeSource;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                m_sharedMaterial = new Material(shader);
                m_sharedMaterial.name = "ChainLightningSharedMat";
            }

            if (m_parentRoot != null && ResourceManager.Instance.IsReady)
            {
                LoadTextureAsync().Forget();
            }
        }

        /// <summary>
        /// 在两个逻辑坐标点之间播放一条带折线抖动与 UV 滚动的连锁闪电电弧。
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
        /// 每帧推进活跃电弧的抖动、UV 滚动与淡出回收。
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
            if (m_sharedMaterial != null)
            {
                Vector2 offset = m_sharedMaterial.mainTextureOffset;
                offset.x = (offset.x - dt * UVSCROLLSPEED) % 1f;
                m_sharedMaterial.mainTextureOffset = offset;
            }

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

                float fadeProgress = (bolt.Elapsed - BOLTDURATION * 0.35f) / (BOLTDURATION * 0.65f);
                float remainingAlpha = 1f - Mathf.Clamp01(fadeProgress);
                bolt.JitterTimer += dt;
                if (bolt.JitterTimer >= JITTERINTERVAL)
                {
                    bolt.JitterTimer = 0f;
                    bolt.Seed += 13;
                    RebuildBoltGeometry(bolt, remainingAlpha);
                }
                else
                {
                    ApplyBoltColor(bolt.Line, remainingAlpha);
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
        /// 释放所有电弧节点、共享材质与贴图句柄。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_disposeCancellation.Cancel();
            m_disposeCancellation.Dispose();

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

            m_textureHandle?.Dispose();
            m_textureHandle = null;
        }

        private async UniTaskVoid LoadTextureAsync()
        {
            CancellationToken token = m_disposeCancellation.Token;
            try
            {
                IAssetHandle<Texture2D> handle = await ResourceManager.Instance.LoadAssetAsync<Texture2D>(
                    LIGHTNINGTEXTURELOCATION,
                    cancellationToken: token);
                if (m_isDisposed || token.IsCancellationRequested)
                {
                    handle.Dispose();
                    return;
                }

                m_textureHandle = handle;
                if (m_sharedMaterial != null && handle.Asset != null)
                {
                    m_sharedMaterial.mainTexture = handle.Asset;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[ChainLightningVfx] 加载闪电条带贴图失败：{exception.Message}");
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
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = SEGMENTCOUNT + 1;
            line.startWidth = BOLTWIDTH;
            line.endWidth = BOLTWIDTH * 0.72f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Tile;
            line.sortingOrder = LIGHTNINGSORTINGORDER;
            if (m_sharedMaterial != null)
            {
                line.sharedMaterial = m_sharedMaterial;
            }

            return new LightningBoltItem
            {
                Root = go,
                Line = line,
            };
        }

        private static void RebuildBoltGeometry(LightningBoltItem bolt, float alpha)
        {
            LineRenderer line = bolt.Line;
            if (line == null)
            {
                return;
            }

            Vector3 delta = bolt.EndPos - bolt.StartPos;
            float length = delta.magnitude;
            Vector3 perp = length > 0.001f
                ? new Vector3(-delta.y / length, delta.x / length, 0f)
                : Vector3.right;
            float maxOffset = Mathf.Clamp(length * 0.14f, 0.12f, 0.42f);

            for (int index = 0; index <= SEGMENTCOUNT; index++)
            {
                float t = (float)index / SEGMENTCOUNT;
                Vector3 point = Vector3.Lerp(bolt.StartPos, bolt.EndPos, t);
                if (index > 0 && index < SEGMENTCOUNT)
                {
                    float hash = Mathf.Sin((bolt.Seed * 19.31f) + (index * 7.73f));
                    float taper = Mathf.Sin(t * Mathf.PI);
                    point += perp * (hash * maxOffset * taper);
                }

                line.SetPosition(index, point);
            }

            float widthScale = Mathf.Lerp(0.55f, 1f, alpha);
            line.startWidth = BOLTWIDTH * widthScale;
            line.endWidth = BOLTWIDTH * 0.72f * widthScale;
            ApplyBoltColor(line, alpha);
        }

        private static void ApplyBoltColor(LineRenderer line, float alpha)
        {
            if (line == null)
            {
                return;
            }

            Color c0 = m_boltStartColor;
            c0.a = alpha;
            Color c1 = m_boltEndColor;
            c1.a = alpha * 0.9f;
            line.startColor = c0;
            line.endColor = c1;
        }

        private static void DestroyBolt(LightningBoltItem bolt)
        {
            if (bolt != null && bolt.Root != null)
            {
                UnityEngine.Object.Destroy(bolt.Root);
                bolt.Root = null;
                bolt.Line = null;
            }
        }

        private sealed class LightningBoltItem
        {
            public GameObject Root; // 电弧节点。
            public LineRenderer Line; // 电弧渲染组件。
            public Vector3 StartPos; // 电弧起点世界坐标。
            public Vector3 EndPos; // 电弧终点世界坐标。
            public float Elapsed; // 当前已播放秒数。
            public float JitterTimer; // 折线刷新计时。
            public int Seed; // 伪随机扰动种子。
        }
    }
}
