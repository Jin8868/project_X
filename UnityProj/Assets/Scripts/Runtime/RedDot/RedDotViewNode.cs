using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.RedDot
{
    /// <summary>
    /// 声明式红点视图组件：可挂载于任意 UI 节点上按路径自动订阅与解绑红点，统一使用 TMP 文本。
    /// </summary>
    public sealed class RedDotViewNode : MonoBehaviour
    {
        private const int MAXDISPLAYCOUNT = 99; // 数字红点展示上限，超出显示 99+。

        [SerializeField]
        private string m_redDotPath; // 绑定的红点路径（如 Home|CheckIn）。
        [SerializeField]
        private GameObject m_redDotVisual; // 控制显隐的红点图标子节点（请勿指向自身，避免关闭后触发 OnDisable）。
        [SerializeField]
        private TMP_Text m_countLabel; // 可选的红点数字徽章 TMP 文本组件。
        [SerializeField]
        private bool m_showCountText; // 是否在数量大于 0 时展示具体数字徽章。

        private string m_subscribedPath; // 当前已向红点树注册的路径，用于安全解绑。
        private Graphic m_fallbackGraphic; // 未配置独立视觉子节点时，退化控制自身 Graphic 显隐。

        /// <summary>
        /// 获取当前组件配置的红点路径（供编辑器树状调试器反查与定位）。
        /// </summary>
        public string RedDotPath => m_redDotPath;

        /// <summary>
        /// 在运行时动态切换该视图节点绑定的红点路径并立即刷新显示。
        /// </summary>
        /// <param name="redDotPath">新的红点路径。</param>
        public void SetPath(string redDotPath)
        {
            if (string.Equals(m_redDotPath, redDotPath, System.StringComparison.Ordinal) &&
                string.Equals(m_subscribedPath, redDotPath, System.StringComparison.Ordinal))
            {
                return;
            }

            UnsubscribeCurrent();
            m_redDotPath = redDotPath;

            if (isActiveAndEnabled)
            {
                SubscribeCurrent();
            }
        }

        private void Awake()
        {
            m_fallbackGraphic = GetComponent<Graphic>();
        }

        private void OnEnable()
        {
            SubscribeCurrent();
        }

        private void OnDisable()
        {
            UnsubscribeCurrent();
        }

        private void SubscribeCurrent()
        {
            if (string.IsNullOrEmpty(m_redDotPath))
            {
                ApplyVisual(0);
                return;
            }

            m_subscribedPath = m_redDotPath;
            GameRedDot.Instance.AddListener(m_subscribedPath, HandleRedDotChanged, notifyImmediately: true);
        }

        private void UnsubscribeCurrent()
        {
            if (string.IsNullOrEmpty(m_subscribedPath))
            {
                return;
            }

            GameRedDot.Instance.RemoveListener(m_subscribedPath, HandleRedDotChanged);
            m_subscribedPath = null;
        }

        private void HandleRedDotChanged(RedDotDataNode node)
        {
            int count = node != null ? node.AllCount : 0;
            ApplyVisual(count);
        }

        private void ApplyVisual(int allCount)
        {
            bool visible = allCount > 0;

            if (m_redDotVisual != null && m_redDotVisual != gameObject)
            {
                m_redDotVisual.SetActive(visible);
            }
            else if (m_fallbackGraphic != null)
            {
                m_fallbackGraphic.enabled = visible;
            }

            if (m_countLabel != null)
            {
                bool showLabel = visible && m_showCountText;
                m_countLabel.gameObject.SetActive(showLabel);
                if (showLabel)
                {
                    m_countLabel.text = allCount > MAXDISPLAYCOUNT ? "99+" : allCount.ToString();
                }
            }
        }
    }
}
