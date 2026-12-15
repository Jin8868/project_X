using System;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace Game.RedDot
{
    /// <summary>
    /// 内部红点视图对象（纯 View 层）：负责样式预制体按需实例化、显隐切换、数字徽章与尺寸适配，完全不依赖前缀树数据层。
    /// </summary>
    internal sealed class RedDotView
    {
        private const int MAXDISPLAYCOUNT = 99; // 数字样式展示上限，超出显示 99+。
        private const float SINGLEDIGITWIDTH = 52f; // 1 位数字时的红点胶囊宽度。
        private const float DOUBLEDIGITWIDTH = 66f; // 2 位数字时的红点胶囊宽度。
        private const float OVERFLOWDIGITWIDTH = 82f; // 显示 99+ 时的红点胶囊宽度。
        private const float NUMBERBADGEHEIGHT = 46f; // 数字红点胶囊高度。

        private readonly int m_id; // 视图唯一标识。
        private readonly string m_path; // 所属红点路径标识。
        private readonly Transform m_mountParent; // 界面上预留的空红点挂点父节点。
        private readonly ERedDotStyle m_style; // 采用的通用红点样式枚举。
        private readonly string m_prefabLocation; // 样式对应的通用红点预制体资源地址。

        private CancellationTokenSource m_loadCts; // 异步实例化取消令牌源。
        private IInstanceHandle m_instanceHandle; // 动态实例化的资源句柄。
        private GameObject m_visualObject; // 已实例化的红点根节点对象。
        private RectTransform m_visualRect; // 已实例化的红点矩形变换组件。
        private TMP_Text m_countLabel; // 数字样式预制体内部自带的 TMP 数字文本组件。
        private int m_latestCount; // 最近一次收到的汇总红点数量。
        private bool m_isLoading; // 是否正处于异步实例化加载中。
        private bool m_isReleased; // 当前视图是否已销毁释放。

        internal RedDotView(
            int id,
            string path,
            Transform mountParent,
            ERedDotStyle style,
            string prefabLocation)
        {
            m_id = id;
            m_path = path ?? string.Empty;
            m_mountParent = mountParent;
            m_style = style;
            m_prefabLocation = prefabLocation ?? string.Empty;
        }

        internal int Id => m_id;

        internal string Path => m_path;

        internal Transform MountParent => m_mountParent;

        internal ERedDotStyle Style => m_style;

        internal bool IsReleased => m_isReleased;

        internal RedDotViewHandle ToHandle()
        {
            return new RedDotViewHandle(m_id, m_path, m_style);
        }

        internal void Refresh(int count)
        {
            if (m_isReleased)
            {
                return;
            }

            m_latestCount = count < 0 ? 0 : count;

            if (m_visualObject != null)
            {
                ApplyVisual(m_latestCount);
                return;
            }

            // 按需懒加载：红点数为 0 时不生成多余节点，首次点亮时自动实例化并复用。
            if (m_latestCount > 0 && !m_isLoading)
            {
                LoadPrefabAsync().Forget();
            }
        }

        internal void Release()
        {
            if (m_isReleased)
            {
                return;
            }

            m_isReleased = true;

            if (m_loadCts != null)
            {
                m_loadCts.Cancel();
                m_loadCts.Dispose();
                m_loadCts = null;
            }

            if (m_instanceHandle != null)
            {
                m_instanceHandle.Dispose();
                m_instanceHandle = null;
            }
            else if (m_visualObject != null)
            {
                UnityEngine.Object.Destroy(m_visualObject);
            }

            m_visualObject = null;
            m_visualRect = null;
            m_countLabel = null;
        }

        private async UniTaskVoid LoadPrefabAsync()
        {
            if (m_isReleased || m_isLoading || m_mountParent == null || string.IsNullOrEmpty(m_prefabLocation))
            {
                return;
            }

            if (ResourceManager.Instance == null || !ResourceManager.Instance.IsReady)
            {
                AlloyDebug.Warning($"[RedDotView] ResourceManager 尚未就绪，暂无法加载红点预制体：{m_prefabLocation}");
                return;
            }

            m_isLoading = true;
            m_loadCts?.Cancel();
            m_loadCts?.Dispose();
            m_loadCts = new CancellationTokenSource();
            CancellationToken token = m_loadCts.Token;

            try
            {
                IInstanceHandle handle = await ResourceManager.Instance.InstantiateAsync(
                    m_prefabLocation,
                    m_mountParent,
                    cancellationToken: token);

                if (m_isReleased || token.IsCancellationRequested || m_mountParent == null)
                {
                    handle?.Dispose();
                    return;
                }

                if (handle == null || handle.Instance == null)
                {
                    handle?.Dispose();
                    AlloyDebug.Warning($"[RedDotView] 实例化通用红点预制体返回空对象：{m_prefabLocation}");
                    return;
                }

                m_instanceHandle = handle;
                m_visualObject = handle.Instance;
                m_visualRect = m_visualObject.transform as RectTransform;
                ResetMountTransform(m_visualObject.transform);

                if (m_style == ERedDotStyle.Number)
                {
                    m_countLabel = m_visualObject.GetComponentInChildren<TMP_Text>(true);
                }

                ApplyVisual(m_latestCount);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[RedDotView] 加载通用红点预制体失败 '{m_prefabLocation}'：{exception}");
            }
            finally
            {
                m_isLoading = false;
            }
        }

        private void ApplyVisual(int count)
        {
            if (m_visualObject == null)
            {
                return;
            }

            bool visible = count > 0;
            if (m_visualObject.activeSelf != visible)
            {
                m_visualObject.SetActive(visible);
            }

            if (!visible || m_style != ERedDotStyle.Number)
            {
                return;
            }

            string displayText = count > MAXDISPLAYCOUNT ? "99+" : count.ToString();
            if (m_countLabel != null)
            {
                m_countLabel.text = displayText;
            }

            // 按数字位数动态微调数字红点胶囊宽度，避免两位数或 99+ 产生裁剪。
            if (m_visualRect != null)
            {
                float targetWidth = count > MAXDISPLAYCOUNT
                    ? OVERFLOWDIGITWIDTH
                    : count >= 10
                        ? DOUBLEDIGITWIDTH
                        : SINGLEDIGITWIDTH;
                m_visualRect.sizeDelta = new Vector2(targetWidth, NUMBERBADGEHEIGHT);
            }
        }

        private static void ResetMountTransform(Transform target)
        {
            if (target == null)
            {
                return;
            }

            target.localRotation = Quaternion.identity;
            target.localScale = Vector3.one;

            if (target is RectTransform rectTransform)
            {
                rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                target.localPosition = Vector3.zero;
            }
        }
    }
}
