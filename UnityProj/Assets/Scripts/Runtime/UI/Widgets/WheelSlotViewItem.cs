using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 幸运转盘单个扇区展示项组件（挂于每个扇区节点上，内部子节点不带 UIView 绑定前缀）。
    /// </summary>
    public sealed class WheelSlotViewItem : MonoBehaviour
    {
        [SerializeField] private Image m_iconImage; // 扇区奖励图标。
        [SerializeField] private TMP_Text m_labelText; // 扇区奖励名称或数量文本。
        [SerializeField] private GameObject m_jackpotTag; // 紫武头奖专属角标节点（可为空）。

        /// <summary>
        /// 绑定扇区展示文本与紫武高亮标识。
        /// </summary>
        /// <param name="label">扇区展示文案。</param>
        /// <param name="isPurpleJackpot">是否为紫武头奖格。</param>
        public void BindText(string label, bool isPurpleJackpot)
        {
            if (m_labelText != null)
            {
                m_labelText.text = label ?? string.Empty;
            }

            if (m_jackpotTag != null)
            {
                m_jackpotTag.SetActive(isPurpleJackpot);
            }
        }

        /// <summary>
        /// 设置异步加载完成的扇区奖品图标精灵。
        /// </summary>
        /// <param name="sprite">图标精灵。</param>
        public void SetIconSprite(Sprite sprite)
        {
            if (m_iconImage == null)
            {
                return;
            }

            m_iconImage.sprite = sprite;
            m_iconImage.enabled = sprite != null;
            m_iconImage.preserveAspect = true;
        }
    }
}
