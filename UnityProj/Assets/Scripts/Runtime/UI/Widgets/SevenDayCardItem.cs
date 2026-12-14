using System;
using Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 七日签到单日卡片组件（支持 1~6 天常规日历卡与第 7 天豪华蓝武横卡，内部子节点不带 UIView 绑定前缀）。
    /// </summary>
    public sealed class SevenDayCardItem : MonoBehaviour
    {
        [SerializeField] private int m_dayIndex = 1; // 对应的签到天数（1~7）。
        [SerializeField] private Button m_cardButton; // 整卡可点击按钮（可领取时快捷点击领取）。
        [SerializeField] private Image m_cardBackground; // 卡片背景图。
        [SerializeField] private TMP_Text m_dayTitleText; // 顶部天数标题文本（如「第1天」）。
        [SerializeField] private Image m_mainIconImage; // 主奖励图标。
        [SerializeField] private TMP_Text m_mainLabelText; // 主奖励数量或名称文本。
        [SerializeField] private Image m_subIconImage; // 副奖励小图标（可为空）。
        [SerializeField] private TMP_Text m_subLabelText; // 副奖励文本（如「体力×15」）。
        [SerializeField] private GameObject m_claimableGlow; // 今日可领金色高亮边框节点。
        [SerializeField] private GameObject m_highlightBadge; // 重点大奖角标节点（如防具大奖/十连豪礼）。
        [SerializeField] private TMP_Text m_highlightBadgeText; // 重点大奖角标文案。
        [SerializeField] private GameObject m_claimedOverlay; // 已领取压暗遮罩与红印章根节点。

        private int m_boundDay; // 当前绑定的签到天数。
        private bool m_isListenerBound; // 是否已绑定按钮点击回调。

        /// <summary>
        /// 点击当前卡片时触发，参数为卡片对应的签到天数（1~7）。
        /// </summary>
        public event Action<int> Clicked;

        /// <summary>
        /// 获取预制体中配置的签到天数编号（1~7）。
        /// </summary>
        public int DayIndex => m_dayIndex;

        private void Awake()
        {
            BindButtonListener();
        }

        private void OnDestroy()
        {
            if (m_isListenerBound && m_cardButton != null)
            {
                m_cardButton.onClick.RemoveListener(HandleCardClicked);
            }

            m_isListenerBound = false;
            Clicked = null;
        }

        /// <summary>
        /// 绑定单日签到文案、状态高亮、重点角标与已领取印章。
        /// </summary>
        /// <param name="entry">单日签到状态快照。</param>
        /// <param name="dayTitle">天数标题文案。</param>
        /// <param name="mainLabel">主奖励文案。</param>
        /// <param name="subLabel">副奖励文案。</param>
        /// <param name="badgeText">重点角标文案（为空时隐藏角标）。</param>
        public void Bind(
            SevenDayEntrySnapshot entry,
            string dayTitle,
            string mainLabel,
            string subLabel,
            string badgeText)
        {
            BindButtonListener();
            m_boundDay = entry.Day;

            if (m_dayTitleText != null)
            {
                m_dayTitleText.text = dayTitle ?? string.Empty;
            }

            if (m_mainLabelText != null)
            {
                m_mainLabelText.text = mainLabel ?? string.Empty;
            }

            if (m_subLabelText != null)
            {
                m_subLabelText.text = subLabel ?? string.Empty;
                m_subLabelText.gameObject.SetActive(!string.IsNullOrEmpty(subLabel));
            }

            bool isClaimable = entry.Status == ESevenDayStatus.Claimable;
            bool isClaimed = entry.Status == ESevenDayStatus.Claimed;

            if (m_claimableGlow != null)
            {
                m_claimableGlow.SetActive(isClaimable);
            }

            if (m_claimedOverlay != null)
            {
                m_claimedOverlay.SetActive(isClaimed);
            }

            bool showBadge = !string.IsNullOrEmpty(badgeText) && !isClaimed;
            if (m_highlightBadge != null)
            {
                m_highlightBadge.SetActive(showBadge);
            }

            if (m_highlightBadgeText != null && showBadge)
            {
                m_highlightBadgeText.text = badgeText;
            }

            if (m_cardButton != null)
            {
                m_cardButton.interactable = isClaimable;
            }

            // 第 3 天装备卡与第 5 天十连卡在常规卡底上做轻微品质着色区分，已领取态略微压暗。
            if (m_cardBackground != null && entry.Day < 7)
            {
                if (isClaimed)
                {
                    m_cardBackground.color = new Color(0.84f, 0.80f, 0.76f, 1f);
                }
                else if (entry.Day == 3)
                {
                    m_cardBackground.color = new Color(0.82f, 0.93f, 1f, 1f);
                }
                else if (entry.Day == 5)
                {
                    m_cardBackground.color = new Color(1f, 0.94f, 0.78f, 1f);
                }
                else
                {
                    m_cardBackground.color = Color.white;
                }
            }
        }

        /// <summary>
        /// 设置异步加载完成的主奖励与副奖励图标。
        /// </summary>
        /// <param name="mainSprite">主奖励图标精灵。</param>
        /// <param name="subSprite">副奖励图标精灵（可为空）。</param>
        public void SetIcons(Sprite mainSprite, Sprite subSprite)
        {
            if (m_mainIconImage != null)
            {
                m_mainIconImage.sprite = mainSprite;
                m_mainIconImage.enabled = mainSprite != null;
                m_mainIconImage.preserveAspect = true;
            }

            if (m_subIconImage != null)
            {
                m_subIconImage.sprite = subSprite;
                m_subIconImage.gameObject.SetActive(subSprite != null);
                m_subIconImage.preserveAspect = true;
            }
        }

        private void BindButtonListener()
        {
            if (m_isListenerBound || m_cardButton == null)
            {
                return;
            }

            m_cardButton.onClick.AddListener(HandleCardClicked);
            m_isListenerBound = true;
        }

        private void HandleCardClicked()
        {
            if (m_boundDay > 0)
            {
                Clicked?.Invoke(m_boundDay);
            }
        }
    }
}
