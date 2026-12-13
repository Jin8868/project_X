using System;
using System.Collections.Generic;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 紫色史诗装备框内顺时针流光组件：固定在装备框内不缩放、不外溢，通过顶点局部 UV1 与 Res/Materials 下单一共享流光材质驱动双道顺时针流光。
    /// </summary>
    public sealed class PurpleGlowBreather : BaseMeshEffect
    {
        private const string FLOWMATERIALADDRESS = "Materials/UI_PurpleBorderFlow"; // 共享紫装顺时针流光材质 Res 资源地址。
        private const string FLOWSHADERNAME = "Game/UI/PurpleBorderFlow"; // 紫装流光着色器名称。

        private static readonly int m_flowTimePropertyID =
            Shader.PropertyToID("_PurpleFlowTime"); // 全局非缩放流光时间着色器属性 ID。

        private static readonly List<PurpleGlowBreather> m_pendingBinders =
            new List<PurpleGlowBreather>(16); // 等待共享流光材质异步加载完成的组件队列（零闭包通知）。

        private static IAssetHandle<Material> m_sharedMaterialHandle; // 共享流光材质的 YooAsset 资源句柄。
        private static Material m_sharedFlowMaterial; // 全项目复用的单一紫装流光材质，保持 UGUI 合批零克隆。
        private static bool m_isLoadingMaterial; // 是否正在通过 ResourceManager 异步加载共享流光材质。
        private static int m_lastUpdatedFrame = -1; // 上一次刷新全局流光时间的帧编号，避免同帧重复写入。

        private Image m_targetImage; // 当前挂载的紫装边框叠加图片组件。
        private RectTransform m_rectTransform; // 当前流光图 RectTransform 缓存。

        /// <summary>
        /// 尝试获取已就绪的全项目共享紫装顺时针流光材质（尚未加载时可由组件自动通过 ResourceManager 异步补齐）。
        /// </summary>
        /// <returns>已缓存的共享流光材质；尚未就绪时返回 null。</returns>
        public static Material TryGetSharedFlowMaterial()
        {
            return m_sharedFlowMaterial;
        }

        /// <inheritdoc/>
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null || vh.currentVertCount == 0)
            {
                return;
            }

            if (m_rectTransform == null)
            {
                m_rectTransform = transform as RectTransform;
            }

            if (m_rectTransform == null)
            {
                return;
            }

            Rect rect = m_rectTransform.rect;
            float invWidth = rect.width > 0.0001f ? 1f / rect.width : 1f;
            float invHeight = rect.height > 0.0001f ? 1f / rect.height : 1f;

            // 将 RectTransform 归一化坐标写入 uv1，使顺时针极角流光完全不受 SpriteAtlas 图集打包 UV 偏移影响。
            UIVertex vertex = default;
            int vertCount = vh.currentVertCount;
            for (int index = 0; index < vertCount; index++)
            {
                vh.PopulateUIVertex(ref vertex, index);
                float u = Mathf.Clamp01((vertex.position.x - rect.xMin) * invWidth);
                float v = Mathf.Clamp01((vertex.position.y - rect.yMin) * invHeight);
                vertex.uv1 = new Vector4(u, v, 0f, 0f);
                vh.SetUIVertex(vertex, index);
            }
        }

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            m_targetImage = GetComponent<Image>();
            m_rectTransform = transform as RectTransform;
        }

        /// <inheritdoc/>
        protected override void OnEnable()
        {
            base.OnEnable();
            transform.localScale = Vector3.one;
            ApplySharedMaterialOrRequestLoad();
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        /// <inheritdoc/>
        protected override void OnDisable()
        {
            m_pendingBinders.Remove(this);
            base.OnDisable();
        }

        private void Update()
        {
            int frame = Time.frameCount;
            if (m_lastUpdatedFrame != frame)
            {
                m_lastUpdatedFrame = frame;
                Shader.SetGlobalFloat(m_flowTimePropertyID, Time.unscaledTime);
            }
        }

        private void ApplySharedMaterialOrRequestLoad()
        {
            if (m_targetImage == null)
            {
                m_targetImage = GetComponent<Image>();
            }

            if (m_targetImage == null)
            {
                return;
            }

            // 保持严格 1:1 框内显示与统一共享材质，避免呼吸放大导致溢出装备框。
            m_targetImage.color = Color.white;
            EnsureCanvasTexCoord1();

            // 若预制体本身已序列化引用了共享流光材质，顺便缓存供运行时动态格子复用。
            Material existing = m_targetImage.material;
            if (m_sharedFlowMaterial == null &&
                existing != null &&
                existing.shader != null &&
                string.Equals(existing.shader.name, FLOWSHADERNAME, StringComparison.Ordinal))
            {
                m_sharedFlowMaterial = existing;
            }

            if (m_sharedFlowMaterial != null)
            {
                if (m_targetImage.material != m_sharedFlowMaterial)
                {
                    m_targetImage.material = m_sharedFlowMaterial;
                }

                return;
            }

            if (!m_pendingBinders.Contains(this))
            {
                m_pendingBinders.Add(this);
            }

            if (!m_isLoadingMaterial)
            {
                LoadSharedFlowMaterialAsync().Forget();
            }
        }

        private void EnsureCanvasTexCoord1()
        {
            Canvas canvas = m_targetImage != null ? m_targetImage.canvas : null;
            if (canvas != null && canvas.rootCanvas != null)
            {
                Canvas rootCanvas = canvas.rootCanvas;
                if ((rootCanvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) == 0)
                {
                    rootCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                }
            }
        }

        private static async UniTaskVoid LoadSharedFlowMaterialAsync()
        {
            m_isLoadingMaterial = true;
            try
            {
                if (ResourceManager.Instance != null && ResourceManager.Instance.IsReady)
                {
                    IAssetHandle<Material> handle =
                        await ResourceManager.Instance.LoadAssetAsync<Material>(FLOWMATERIALADDRESS);
                    if (handle != null && handle.Asset != null)
                    {
                        m_sharedMaterialHandle = handle;
                        m_sharedFlowMaterial = handle.Asset;
                    }
                    else
                    {
                        handle?.Dispose();
                    }
                }

                // 兜底：若资源管线未就绪（如纯编辑器预览），直接按着色器名构造共享材质。
                if (m_sharedFlowMaterial == null)
                {
                    Shader shader = Shader.Find(FLOWSHADERNAME);
                    if (shader != null)
                    {
                        m_sharedFlowMaterial = new Material(shader);
                        m_sharedFlowMaterial.hideFlags = HideFlags.HideAndDontSave;
                    }
                }
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[PurpleGlowBreather] 加载共享流光材质失败：{exception.Message}");
            }
            finally
            {
                m_isLoadingMaterial = false;
            }

            if (m_sharedFlowMaterial == null)
            {
                m_pendingBinders.Clear();
                return;
            }

            for (int index = m_pendingBinders.Count - 1; index >= 0; index--)
            {
                PurpleGlowBreather binder = m_pendingBinders[index];
                if (binder != null && binder.isActiveAndEnabled && binder.m_targetImage != null)
                {
                    binder.EnsureCanvasTexCoord1();
                    binder.m_targetImage.material = m_sharedFlowMaterial;
                    if (binder.graphic != null)
                    {
                        binder.graphic.SetVerticesDirty();
                    }
                }
            }

            m_pendingBinders.Clear();
        }
    }
}
