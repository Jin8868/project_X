using System;
using Game.Config;
using Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 通用货币补给弹窗内的单条补给档位卡片组件（支持看视频、钻石兑换与使用背包消耗品）。
    /// </summary>
    public sealed class CurrencySupplyOfferItem : MonoBehaviour
    {
        private static readonly Color m_availableButtonColor =
            new Color(1f, 1f, 1f, 1f); // 可操作状态下的按钮颜色。

        private static readonly Color m_disabledButtonColor =
            new Color(0.68f, 0.68f, 0.68f, 0.9f); // 达到上限或余额不足时的按钮置灰颜色。

        [SerializeField]
        private Image m_iconImage; // 档位左侧渠道或道具图标。

        [SerializeField]
        private TMP_Text m_titleText; // 档位名称标题文本。

        [SerializeField]
        private TMP_Text m_rewardText; // 本次可获得的目标货币数量文本。

        [SerializeField]
        private TMP_Text m_limitText; // 今日剩余次数或背包库存说明文本。

        [SerializeField]
        private Button m_actionButton; // 右侧领取或兑换操作按钮。

        [SerializeField]
        private Image m_actionButtonImage; // 右侧操作按钮底图，用于状态视觉反馈。

        [SerializeField]
        private TMP_Text m_actionLabel; // 右侧操作按钮文字。

        private int m_offerID; // 当前卡片绑定的补给档位配置 ID。

        /// <summary>
        /// 点击右侧操作按钮时触发（参数：补给档位 ID）。
        /// </summary>
        public event Action<int> ActionClicked;

        /// <summary>
        /// 获取当前卡片绑定的补给档位 ID。
        /// </summary>
        public int OfferID => m_offerID;

        /// <summary>
        /// 绑定档位快照并刷新标题、奖励、限次与按钮可交互状态。
        /// </summary>
        /// <param name="snapshot">当前档位只读领域快照。</param>
        /// <param name="currencyName">目标补给货币的中文名称。</param>
        /// <param name="costItemName">消耗货币或消耗品的中文名称。</param>
        /// <param name="costOwnedCount">玩家当前持有的消耗品数量。</param>
        public void Bind(
            CurrencySupplyOfferSnapshot snapshot,
            string currencyName,
            string costItemName,
            long costOwnedCount)
        {
            m_offerID = snapshot.OfferID;

            if (m_titleText != null)
            {
                m_titleText.text = snapshot.Title;
            }

            if (m_rewardText != null)
            {
                m_rewardText.text = $"+{CurrencyNumberFormatter.FormatAmount(snapshot.RewardAmount)} {currencyName}";
            }

            RefreshLimitText(snapshot, costItemName, costOwnedCount);
            RefreshActionButton(snapshot, costItemName);
        }

        /// <summary>
        /// 设置档位左侧图标精灵。
        /// </summary>
        /// <param name="sprite">图标精灵。</param>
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

        private void Awake()
        {
            if (m_actionButton != null)
            {
                m_actionButton.onClick.AddListener(HandleActionButtonClicked);
            }
        }

        private void OnDestroy()
        {
            if (m_actionButton != null)
            {
                m_actionButton.onClick.RemoveListener(HandleActionButtonClicked);
            }

            ActionClicked = null;
        }

        private void RefreshLimitText(
            CurrencySupplyOfferSnapshot snapshot,
            string costItemName,
            long costOwnedCount)
        {
            if (m_limitText == null)
            {
                return;
            }

            if (snapshot.DailyLimit > 0)
            {
                m_limitText.gameObject.SetActive(true);
                m_limitText.text = $"今日剩余 {snapshot.RemainingToday}/{snapshot.DailyLimit}";
                return;
            }

            if (snapshot.SupplyType == ECurrencySupplyType.UseConsumable)
            {
                m_limitText.gameObject.SetActive(true);
                m_limitText.text = $"背包持有 {costItemName} x{costOwnedCount}";
                return;
            }

            m_limitText.gameObject.SetActive(false);
        }

        private void RefreshActionButton(
            CurrencySupplyOfferSnapshot snapshot,
            string costItemName)
        {
            bool canInteract = snapshot.State == ECurrencySupplyOfferState.Available;
            if (m_actionButton != null)
            {
                m_actionButton.interactable = canInteract;
            }

            if (m_actionButtonImage != null)
            {
                m_actionButtonImage.color = canInteract ? m_availableButtonColor : m_disabledButtonColor;
            }

            if (m_actionLabel == null)
            {
                return;
            }

            if (snapshot.State == ECurrencySupplyOfferState.DailyLimitReached)
            {
                m_actionLabel.text = "已达上限";
                return;
            }

            if (snapshot.State == ECurrencySupplyOfferState.Busy)
            {
                m_actionLabel.text = "播放中";
                return;
            }

            if (snapshot.SupplyType == ECurrencySupplyType.RewardedVideo)
            {
                m_actionLabel.text = "看视频";
                return;
            }

            if (snapshot.SupplyType == ECurrencySupplyType.UseConsumable)
            {
                m_actionLabel.text = $"使用 x{snapshot.CostCount}";
                return;
            }

            m_actionLabel.text = $"{snapshot.CostCount} {costItemName}";
        }

        private void HandleActionButtonClicked()
        {
            ActionClicked?.Invoke(m_offerID);
        }
    }
}
