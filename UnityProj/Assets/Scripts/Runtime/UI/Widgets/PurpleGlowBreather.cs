using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 紫色史诗装备外围流光呼吸动效组件：基于非缩放时间驱动透明度与轻微缩放起伏。
    /// </summary>
    public sealed class PurpleGlowBreather : MonoBehaviour
    {
        private const float PULSESPEED = 2.6f; // 呼吸动效角速度（弧度/秒）。
        private const float MINALPHA = 0.58f; // 最低流光透明度。
        private const float MAXALPHA = 1f; // 最高流光透明度。
        private const float MINSCALE = 1f; // 最小流光缩放。
        private const float MAXSCALE = 1.045f; // 最大流光缩放。

        private Image m_targetImage; // 驱动透明度的流光图片组件。
        private float m_phase; // 当前相位累计值。

        private void Awake()
        {
            m_targetImage = GetComponent<Image>();
        }

        private void OnEnable()
        {
            m_phase = 0f;
        }

        private void Update()
        {
            if (m_targetImage == null)
            {
                m_targetImage = GetComponent<Image>();
                if (m_targetImage == null)
                {
                    return;
                }
            }

            m_phase += Time.unscaledDeltaTime * PULSESPEED;
            float factor = 0.5f + 0.5f * Mathf.Sin(m_phase);

            Color color = m_targetImage.color;
            color.a = Mathf.Lerp(MINALPHA, MAXALPHA, factor);
            m_targetImage.color = color;

            float scale = Mathf.Lerp(MINSCALE, MAXSCALE, factor);
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
