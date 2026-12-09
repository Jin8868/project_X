using UnityEngine;

namespace Game
{
    /// <summary>在世界坐标中显示从左向右填充的血条。</summary>
    public sealed class ToyHealthBar : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer m_track; // 带外框的底槽。
        [SerializeField] private SpriteRenderer m_fill; // 精灵轴心位于左端的填充层。
        [SerializeField, Min(0f)] private float m_inset = 0.045f; // 填充与外框之间的留白。
        private float m_ratio = 1f; // 调整显示宽度时保留当前比例。

        /// <summary>按指定宽度排列底槽与填充，保留边框厚度。</summary>
        /// <param name="width">节点局部坐标中的宽度。</param>
        public void SetWidth(float width)
        {
            Vector2 size = m_track.size;
            m_track.size = new Vector2(width, size.y);
            m_fill.transform.localPosition = new Vector3(-width * 0.5f + m_inset, 0f, 0f);
            SetRatio(m_ratio);
        }

        /// <summary>将当前血量比例投影到填充层。</summary>
        /// <param name="ratio">剩余血量占最大血量的比例。</param>
        public void SetRatio(float ratio)
        {
            m_ratio = Mathf.Clamp01(ratio);
            float width = Mathf.Max(0f, m_track.size.x - m_inset * 2f) * m_ratio;
            m_fill.enabled = width > 0f;
            m_fill.size = new Vector2(width, m_fill.size.y);
        }
    }
}
