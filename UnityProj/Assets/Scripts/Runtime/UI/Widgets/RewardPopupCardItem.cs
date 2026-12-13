using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 通用恭喜获得弹窗内的单张奖励卡片组件，负责展示品质底框、道具或装备图标、数量与名称，并支持点击弹出通用物品/装备详情。
    /// </summary>
    public sealed class RewardPopupCardItem : MonoBehaviour
    {
        [SerializeField]
        private Image m_frameImage; // 卡片外圈品质底框图片。

        [SerializeField]
        private Image m_iconImage; // 卡片中心道具或装备图标。

        [SerializeField]
        private TMP_Text m_countText; // 右下角数量文本（如 x200）。

        [SerializeField]
        private TMP_Text m_nameText; // 卡片底部物品名称文本。

        private Button m_clickButton; // 卡片点击交互按钮（运行时自动挂载并复用）。
        private RewardPopupEntry m_boundEntry; // 当前卡片绑定的奖励条目数据。
        private bool m_hasEntry; // 当前卡片是否已绑定有效条目。

        /// <summary>
        /// 玩家点击该奖励卡片查看详情时触发（参数：当前绑定的奖励条目）。
        /// </summary>
        public event Action<RewardPopupEntry> Clicked;

        /// <summary>
        /// 绑定单张奖励卡片的条目数据、展示文案与品质底框。
        /// </summary>
        /// <param name="entry">对应的奖励条目。</param>
        /// <param name="displayName">物品或装备中文名称。</param>
        /// <param name="count">获得数量。</param>
        /// <param name="frameSprite">对应的品质底框精灵（为空时保持默认底框）。</param>
        public void Bind(RewardPopupEntry entry, string displayName, long count, Sprite frameSprite)
        {
            m_boundEntry = entry;
            m_hasEntry = true;
            EnsureClickButton();

            if (m_frameImage != null && frameSprite != null)
            {
                m_frameImage.sprite = frameSprite;
            }

            if (m_countText != null)
            {
                m_countText.text = $"x{CurrencyNumberFormatter.FormatAmount(count)}";
            }

            if (m_nameText != null)
            {
                m_nameText.text = displayName ?? string.Empty;
            }
        }

        /// <summary>
        /// 设置卡片中心加载完成的图标精灵。
        /// </summary>
        /// <param name="sprite">目标图标精灵。</param>
        /// <param name="isFallback">是否为缺失图标兜底图。</param>
        public void SetIconSprite(Sprite sprite, bool isFallback)
        {
            if (m_iconImage == null)
            {
                return;
            }

            if (sprite != null)
            {
                m_iconImage.sprite = sprite;
            }

            m_iconImage.color = isFallback ? new Color(0.85f, 0.92f, 1f, 1f) : Color.white;
        }

        private void OnDestroy()
        {
            if (m_clickButton != null)
            {
                m_clickButton.onClick.RemoveListener(HandleCardClicked);
            }

            Clicked = null;
        }

        private void EnsureClickButton()
        {
            if (m_clickButton != null)
            {
                return;
            }

            // 复用底框图片作为射线命中区域，避免影响原有预制体层级并支持点击任意奖励卡弹出详情。
            GameObject buttonHost = m_frameImage != null ? m_frameImage.gameObject : gameObject;
            if (m_frameImage != null)
            {
                m_frameImage.raycastTarget = true;
            }

            m_clickButton = buttonHost.GetComponent<Button>();
            if (m_clickButton == null)
            {
                m_clickButton = buttonHost.AddComponent<Button>();
                m_clickButton.targetGraphic = m_frameImage;
            }

            m_clickButton.onClick.AddListener(HandleCardClicked);
        }

        private void HandleCardClicked()
        {
            if (m_hasEntry)
            {
                Clicked?.Invoke(m_boundEntry);
            }
        }
    }
}
