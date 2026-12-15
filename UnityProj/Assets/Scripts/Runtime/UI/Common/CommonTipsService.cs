using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 通用黑框上浮提示（Tips）运行时服务：挂载于 UILayer.TOAST 层，支持对象池复用、连续多条自动避让与非缩放时间动画。
    /// </summary>
    public sealed class CommonTipsService : IUpdateable, IDisposable
    {
        private const string FONTASSETLOCATION = "Fonts/AlibabaPuHuiTi-Medium SDF"; // 项目主 TMP 字体地址。
        private const string UNIFIEDMATERIALLOCATION = "Materials/TMP/TMP_Font"; // 项目唯一共享 TMP 材质地址。
        private const int UILAYERINDEX = 5; // Unity 默认 UI 层索引。
        private const int OVERLAYSORTINGORDER = 6100; // 位于 TOAST 层顶部且低于 LOADING 层的画布排序值。
        private const int MAXVISIBLECOUNT = 5; // 同时可见的最大提示条数，超出时优先回收最早条目。
        private const float DEFAULTDURATION = 1.6f; // 默认单条提示完整展示时长（秒）。
        private const float MINDURATION = 0.6f; // 允许的最小提示展示时长（秒）。
        private const float ENTERDURATION = 0.16f; // 入场淡入与轻弹时长（秒）。
        private const float EXITDURATION = 0.42f; // 尾段上浮淡出时长（秒）。
        private const float STARTANCHOREDY = 60f; // 提示初始纵坐标（屏幕中偏上，避开底部按钮）。
        private const float TOTALRISEDISTANCE = 165f; // 单条提示完整生命周期的上移总距离（像素）。
        private const float STACKSEPARATIONY = 92f; // 连续弹出多条提示时相邻条目的最小纵向间距（像素）。
        private const float PUSHSMOOTHING = 14f; // 顶推错位平滑插值速率。
        private const float FONTSIZE = 36f; // 提示文字字号。
        private const float MINBOXWIDTH = 280f; // 黑框最小宽度（像素）。
        private const float MAXBOXWIDTH = 880f; // 黑框最大宽度（像素）。
        private const float MINBOXHEIGHT = 82f; // 黑框最小高度（像素）。
        private const float HORIZONTALPADDING = 52f; // 黑框左右内边距之和（像素）。
        private const float VERTICALPADDING = 26f; // 黑框上下内边距之和（像素）。
        private const int ROUNDEDTEXTURESIZE = 32; // 程序化圆角黑框九宫格贴图边长。
        private const int ROUNDEDCORNERRADIUS = 12; // 程序化圆角半径（像素）。

        private static readonly Vector2 m_referenceResolution =
            new Vector2(1080f, 1920f); // 竖屏设计参考分辨率。
        private static readonly Color m_boxColor =
            new Color(0.05f, 0.05f, 0.07f, 0.84f); // 通用黑框半透明底色。
        private static readonly Color m_textColor =
            new Color(1f, 1f, 1f, 1f); // 提示文字纯白色。

        private static CommonTipsService m_instance; // 全局唯一提示服务实例。

        private readonly List<TipEntry> m_activeEntries =
            new List<TipEntry>(MAXVISIBLECOUNT); // 当前正在播放上浮动画的提示列表。
        private readonly Stack<TipEntry> m_idlePool =
            new Stack<TipEntry>(MAXVISIBLECOUNT); // 可复用的闲置提示条目对象池。

        private GameObject m_overlayRoot; // 挂载于 TOAST 层的独立提示画布根节点。
        private RectTransform m_containerRect; // 提示条目父容器。
        private Canvas m_overlayCanvas; // 提示独立画布组件。
        private Texture2D m_roundedTexture; // 程序化生成的圆角底框贴图。
        private Sprite m_roundedSprite; // 九宫格圆角底框精灵。
        private IAssetHandle<TMP_FontAsset> m_fontHandle; // TMP 主字体资产句柄。
        private IAssetHandle<Material> m_materialHandle; // TMP 统一共享材质句柄。
        private TMP_FontAsset m_fontAsset; // 已加载的 TMP 主字体资产。
        private Material m_sharedMaterial; // 已加载的唯一共享 TMP 材质。
        private CancellationTokenSource m_preloadCts; // 异步预加载取消源。
        private bool m_isPreloading; // 是否正在异步加载字体与材质。
        private bool m_isRegisteredToLoop; // 是否已注册到全局帧循环。
        private bool m_isDisposed; // 服务是否已释放。

        /// <summary>
        /// 获取通用提示服务的全局单例实例。
        /// </summary>
        public static CommonTipsService Instance
        {
            get
            {
                if (m_instance == null || m_instance.m_isDisposed)
                {
                    m_instance = new CommonTipsService();
                }

                return m_instance;
            }
        }

        /// <summary>
        /// 异步预加载主 TMP 字体与唯一共享材质，避免首次弹提示时出现字体闪烁。
        /// </summary>
        /// <param name="cancellationToken">用于取消预加载的令牌。</param>
        /// <returns>预加载完成的任务。</returns>
        public async UniTask PreloadAsync(CancellationToken cancellationToken = default)
        {
            if (m_isDisposed || m_isPreloading)
            {
                return;
            }

            if (m_fontAsset != null && m_sharedMaterial != null)
            {
                return;
            }

            if (ResourceManager.Instance == null || !ResourceManager.Instance.IsReady)
            {
                return;
            }

            m_isPreloading = true;
            m_preloadCts?.Cancel();
            m_preloadCts?.Dispose();
            m_preloadCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            CancellationToken linkedToken = m_preloadCts.Token;

            try
            {
                // 依次加载项目统一主字体与唯一共享材质，确保与全项目 TMP 合批规范一致。
                if (m_fontAsset == null)
                {
                    IAssetHandle<TMP_FontAsset> fontHandle =
                        await ResourceManager.Instance.LoadAssetAsync<TMP_FontAsset>(
                            FONTASSETLOCATION,
                            cancellationToken: linkedToken);
                    if (m_isDisposed || linkedToken.IsCancellationRequested)
                    {
                        fontHandle.Dispose();
                        return;
                    }

                    m_fontHandle?.Dispose();
                    m_fontHandle = fontHandle;
                    m_fontAsset = fontHandle.Asset;
                }

                if (m_sharedMaterial == null)
                {
                    IAssetHandle<Material> materialHandle =
                        await ResourceManager.Instance.LoadAssetAsync<Material>(
                            UNIFIEDMATERIALLOCATION,
                            cancellationToken: linkedToken);
                    if (m_isDisposed || linkedToken.IsCancellationRequested)
                    {
                        materialHandle.Dispose();
                        return;
                    }

                    m_materialHandle?.Dispose();
                    m_materialHandle = materialHandle;
                    m_sharedMaterial = materialHandle.Asset;
                }

                RefreshLoadedFontOnAllEntries();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[CommonTips] 预加载 TMP 字体或共享材质失败：{exception.Message}");
            }
            finally
            {
                m_isPreloading = false;
            }
        }

        /// <summary>
        /// 显示一条黑框文字上浮提示。
        /// </summary>
        /// <param name="message">要展示的提示文案。</param>
        /// <param name="durationSeconds">完整展示时长（秒），默认 1.6 秒。</param>
        public void Show(string message, float durationSeconds = DEFAULTDURATION)
        {
            if (m_isDisposed || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            if (!EnsureOverlayHost())
            {
                AlloyDebug.Warning($"[CommonTips] UIManager 尚未就绪，跳过提示：{message}");
                return;
            }

            // 若字体尚未完成预加载，立即补发一次异步加载并在完成后自动刷新当前条目。
            if (m_fontAsset == null || m_sharedMaterial == null)
            {
                PreloadAsync().Forget();
            }

            // 限制同屏最大条目数，并向上顶推已有提示避免文字重叠。
            while (m_activeEntries.Count >= MAXVISIBLECOUNT)
            {
                RecycleEntryAt(0);
            }

            PushExistingEntriesUp();

            TipEntry entry = AcquireEntry();
            float clampedDuration = Mathf.Max(MINDURATION, durationSeconds);
            ConfigureEntry(entry, message.Trim(), clampedDuration);
            m_activeEntries.Add(entry);
            RegisterUpdateLoop();
        }

        /// <summary>
        /// 立即清空并回收当前屏幕上全部正在播放的提示条目。
        /// </summary>
        public void Clear()
        {
            for (int index = m_activeEntries.Count - 1; index >= 0; index--)
            {
                RecycleEntryAt(index);
            }

            UnregisterUpdateLoop();
        }

        /// <summary>
        /// 每帧驱动全部活跃提示条目的平滑上移、缩放与淡入淡出动画。
        /// </summary>
        /// <param name="deltaTime">缩放帧间隔。</param>
        /// <param name="unscaledDeltaTime">非缩放帧间隔。</param>
        public void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (m_isDisposed || m_overlayRoot == null)
            {
                Clear();
                return;
            }

            float step = Mathf.Min(unscaledDeltaTime, 0.05f);
            for (int index = m_activeEntries.Count - 1; index >= 0; index--)
            {
                TipEntry entry = m_activeEntries[index];
                entry.Elapsed += step;

                if (entry.Elapsed >= entry.Duration)
                {
                    RecycleEntryAt(index);
                    continue;
                }

                // 平滑逼近连续弹出带来的额外上推高度。
                float pushLerp = 1f - Mathf.Exp(-PUSHSMOOTHING * step);
                entry.CurrentPushOffset = Mathf.Lerp(entry.CurrentPushOffset, entry.TargetPushOffset, pushLerp);
                ApplyVisualState(entry);
            }

            if (m_activeEntries.Count == 0)
            {
                UnregisterUpdateLoop();
            }
        }

        /// <summary>
        /// 释放提示服务持有的画布节点、程序化圆角贴图与 TMP 资源句柄。
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            UnregisterUpdateLoop();

            if (m_preloadCts != null)
            {
                m_preloadCts.Cancel();
                m_preloadCts.Dispose();
                m_preloadCts = null;
            }

            m_activeEntries.Clear();
            m_idlePool.Clear();

            if (m_overlayRoot != null)
            {
                UnityEngine.Object.Destroy(m_overlayRoot);
                m_overlayRoot = null;
            }

            m_containerRect = null;
            m_overlayCanvas = null;

            if (m_roundedSprite != null)
            {
                UnityEngine.Object.Destroy(m_roundedSprite);
                m_roundedSprite = null;
            }

            if (m_roundedTexture != null)
            {
                UnityEngine.Object.Destroy(m_roundedTexture);
                m_roundedTexture = null;
            }

            m_fontHandle?.Dispose();
            m_fontHandle = null;
            m_materialHandle?.Dispose();
            m_materialHandle = null;
            m_fontAsset = null;
            m_sharedMaterial = null;

            if (ReferenceEquals(m_instance, this))
            {
                m_instance = null;
            }
        }

        private bool EnsureOverlayHost()
        {
            if (UIManager.Instance == null)
            {
                return false;
            }

            if (m_overlayRoot != null && m_containerRect != null)
            {
                SyncOverlayCamera();
                return true;
            }

            RectTransform toastLayer = UIManager.Instance.GetLayerRoot(UILayer.TOAST);
            if (toastLayer == null)
            {
                return false;
            }

            // 创建独立画布挂载于 TOAST 层，不挂载 GraphicRaycaster 以保持完全穿透且零射线开销。
            GameObject hostObject = new GameObject("CommonTipsOverlay");
            hostObject.layer = UILAYERINDEX;

            RectTransform hostRect = hostObject.AddComponent<RectTransform>();
            hostRect.SetParent(toastLayer, false);
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.anchoredPosition = Vector2.zero;
            hostRect.sizeDelta = Vector2.zero;
            hostRect.localScale = Vector3.one;

            Canvas canvas = hostObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = UIManager.Instance.UICamera;
            canvas.planeDistance = 100f;
            canvas.overrideSorting = true;
            canvas.sortingOrder = OVERLAYSORTINGORDER;

            CanvasScaler scaler = hostObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = m_referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            CanvasGroup canvasGroup = hostObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            m_overlayRoot = hostObject;
            m_containerRect = hostRect;
            m_overlayCanvas = canvas;
            EnsureRoundedBoxSprite();
            return true;
        }

        private void SyncOverlayCamera()
        {
            if (m_overlayCanvas != null && UIManager.Instance != null)
            {
                Camera uiCamera = UIManager.Instance.UICamera;
                if (m_overlayCanvas.worldCamera != uiCamera)
                {
                    m_overlayCanvas.worldCamera = uiCamera;
                }
            }
        }

        private TipEntry AcquireEntry()
        {
            while (m_idlePool.Count > 0)
            {
                TipEntry pooled = m_idlePool.Pop();
                if (pooled != null && pooled.Root != null)
                {
                    return pooled;
                }
            }

            return CreateEntry();
        }

        private TipEntry CreateEntry()
        {
            GameObject itemObject = new GameObject("TipItem");
            itemObject.layer = UILAYERINDEX;

            RectTransform boxRect = itemObject.AddComponent<RectTransform>();
            boxRect.SetParent(m_containerRect, false);
            boxRect.anchorMin = new Vector2(0.5f, 0.5f);
            boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.pivot = new Vector2(0.5f, 0.5f);
            boxRect.localScale = Vector3.one;

            CanvasGroup canvasGroup = itemObject.AddComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            Image background = itemObject.AddComponent<Image>();
            background.sprite = m_roundedSprite;
            background.type = m_roundedSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            background.color = m_boxColor;
            background.raycastTarget = false;

            GameObject textObject = new GameObject("Label");
            textObject.layer = UILAYERINDEX;

            RectTransform textRect = textObject.AddComponent<RectTransform>();
            textRect.SetParent(boxRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(HORIZONTALPADDING * 0.5f, VERTICALPADDING * 0.5f);
            textRect.offsetMax = new Vector2(-HORIZONTALPADDING * 0.5f, -VERTICALPADDING * 0.5f);
            textRect.localScale = Vector3.one;

            TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
            label.color = m_textColor;
            label.fontSize = FONTSIZE;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            label.richText = true;
            ApplyFontToLabel(label);

            itemObject.SetActive(false);
            return new TipEntry(itemObject, boxRect, canvasGroup, label);
        }

        private void ConfigureEntry(TipEntry entry, string message, float durationSeconds)
        {
            entry.Elapsed = 0f;
            entry.Duration = durationSeconds;
            entry.CurrentPushOffset = 0f;
            entry.TargetPushOffset = 0f;

            ApplyFontToLabel(entry.Label);
            entry.Label.text = message;
            ResizeBoxToFitLabel(entry);

            entry.RectTransform.SetAsLastSibling();
            entry.Root.SetActive(true);
            ApplyVisualState(entry);
        }

        private void ResizeBoxToFitLabel(TipEntry entry)
        {
            float maxTextWidth = MAXBOXWIDTH - HORIZONTALPADDING;
            Vector2 preferred = entry.Label.GetPreferredValues(entry.Label.text, maxTextWidth, 0f);
            float boxWidth = Mathf.Clamp(preferred.x + HORIZONTALPADDING, MINBOXWIDTH, MAXBOXWIDTH);
            float boxHeight = Mathf.Max(MINBOXHEIGHT, preferred.y + VERTICALPADDING);
            entry.RectTransform.sizeDelta = new Vector2(boxWidth, boxHeight);
        }

        private void PushExistingEntriesUp()
        {
            for (int index = 0; index < m_activeEntries.Count; index++)
            {
                m_activeEntries[index].TargetPushOffset += STACKSEPARATIONY;
            }
        }

        private void ApplyVisualState(TipEntry entry)
        {
            float elapsed = entry.Elapsed;
            float duration = entry.Duration;
            float normalized = Mathf.Clamp01(elapsed / duration);

            // 缓出曲线驱动黑框持续上移，前半段清晰稳健、后半段柔和飘散。
            float riseCurve = 1f - ((1f - normalized) * (1f - normalized));
            float posY = STARTANCHOREDY + (TOTALRISEDISTANCE * riseCurve) + entry.CurrentPushOffset;
            entry.RectTransform.anchoredPosition = new Vector2(0f, posY);

            float alpha = 1f;
            float scale = 1f;
            float exitStart = Mathf.Max(ENTERDURATION, duration - EXITDURATION);

            if (elapsed < ENTERDURATION)
            {
                float enterT = Mathf.Clamp01(elapsed / ENTERDURATION);
                float easeOut = 1f - ((1f - enterT) * (1f - enterT));
                alpha = easeOut;
                scale = Mathf.Lerp(0.90f, 1f, easeOut);
            }
            else if (elapsed > exitStart)
            {
                float exitT = Mathf.Clamp01((elapsed - exitStart) / Mathf.Max(0.01f, duration - exitStart));
                alpha = 1f - (exitT * exitT);
            }

            entry.CanvasGroup.alpha = alpha;
            entry.RectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        private void RecycleEntryAt(int index)
        {
            TipEntry entry = m_activeEntries[index];
            m_activeEntries.RemoveAt(index);
            if (entry != null && entry.Root != null)
            {
                entry.Root.SetActive(false);
                m_idlePool.Push(entry);
            }
        }

        private void ApplyFontToLabel(TextMeshProUGUI label)
        {
            if (label == null)
            {
                return;
            }

            if (m_fontAsset != null && label.font != m_fontAsset)
            {
                label.font = m_fontAsset;
            }

            // 严禁读取或修改 fontMaterial，始终使用全项目唯一共享材质保证合批。
            if (m_sharedMaterial != null && label.fontSharedMaterial != m_sharedMaterial)
            {
                label.fontSharedMaterial = m_sharedMaterial;
            }
        }

        private void RefreshLoadedFontOnAllEntries()
        {
            for (int index = 0; index < m_activeEntries.Count; index++)
            {
                TipEntry entry = m_activeEntries[index];
                ApplyFontToLabel(entry.Label);
                ResizeBoxToFitLabel(entry);
            }

            foreach (TipEntry pooled in m_idlePool)
            {
                ApplyFontToLabel(pooled.Label);
            }
        }

        private void EnsureRoundedBoxSprite()
        {
            if (m_roundedSprite != null)
            {
                return;
            }

            // 生成一次性轻量九宫格圆角贴图，避免黑框四角生硬锯齿且不引入额外外部图片资产。
            Texture2D texture = new Texture2D(
                ROUNDEDTEXTURESIZE,
                ROUNDEDTEXTURESIZE,
                TextureFormat.RGBA32,
                false);
            texture.name = "CommonTipsRoundedBox";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[ROUNDEDTEXTURESIZE * ROUNDEDTEXTURESIZE];
            float half = (ROUNDEDTEXTURESIZE - 1) * 0.5f;
            float innerHalf = half - ROUNDEDCORNERRADIUS;

            for (int y = 0; y < ROUNDEDTEXTURESIZE; y++)
            {
                for (int x = 0; x < ROUNDEDTEXTURESIZE; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - half) - innerHalf);
                    float dy = Mathf.Max(0f, Mathf.Abs(y - half) - innerHalf);
                    float distance = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float alpha = Mathf.Clamp01(ROUNDEDCORNERRADIUS + 0.5f - distance);
                    byte alphaByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[(y * ROUNDEDTEXTURESIZE) + x] = new Color32(255, 255, 255, alphaByte);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Vector4 border = new Vector4(
                ROUNDEDCORNERRADIUS,
                ROUNDEDCORNERRADIUS,
                ROUNDEDCORNERRADIUS,
                ROUNDEDCORNERRADIUS);
            m_roundedTexture = texture;
            m_roundedSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, ROUNDEDTEXTURESIZE, ROUNDEDTEXTURESIZE),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect,
                border);
        }

        private void RegisterUpdateLoop()
        {
            if (m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Register(this);
            m_isRegisteredToLoop = true;
        }

        private void UnregisterUpdateLoop()
        {
            if (!m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Unregister(this);
            m_isRegisteredToLoop = false;
        }

        private sealed class TipEntry
        {
            internal readonly GameObject Root; // 单条提示根节点。
            internal readonly RectTransform RectTransform; // 单条提示黑框布局节点。
            internal readonly CanvasGroup CanvasGroup; // 单条提示透明度控制器。
            internal readonly TextMeshProUGUI Label; // 单条提示文字组件。

            internal float Elapsed; // 当前已播放时长（秒）。
            internal float Duration; // 当前条目总展示时长（秒）。
            internal float CurrentPushOffset; // 当前已插值生效的顶推上移量。
            internal float TargetPushOffset; // 连续弹出产生的目标顶推上移量。

            internal TipEntry(
                GameObject root,
                RectTransform rectTransform,
                CanvasGroup canvasGroup,
                TextMeshProUGUI label)
            {
                Root = root;
                RectTransform = rectTransform;
                CanvasGroup = canvasGroup;
                Label = label;
            }
        }
    }
}
