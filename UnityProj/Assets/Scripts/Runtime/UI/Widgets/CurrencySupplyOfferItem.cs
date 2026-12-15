using System;
using AlloyFramework.UI;
using Game.Config;
using Game.Data;
using Game.RedDot;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 通用货币补给弹窗内的单条补给档位卡片组件（支持每日免费、统一激励视频按钮、货币兑换与使用背包消耗品）。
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
        private TMP_Text m_limitText; // 保留兼容的次要限次文本节点（已统一收口至按钮文案，默认隐藏）。

        [SerializeField]
        private Button m_actionButton; // 普通领取/兑换/使用操作按钮（btn_small）。

        [SerializeField]
        private Image m_actionButtonImage; // 普通操作按钮底图，用于状态视觉反馈。

        [SerializeField]
        private Image m_actionIconImage; // 普通操作按钮内置消耗货币图标（如钻石图标）。

        [SerializeField]
        private TMP_Text m_actionLabel; // 普通操作按钮文字。

        [SerializeField]
        private RectTransform m_actionRedDotMount; // 普通操作按钮右上角红点挂载点。

        [SerializeField]
        private UIAdButton m_adActionButton; // 统一激励视频操作按钮（btn_video_small）。

        [SerializeField]
        private Image m_adActionButtonImage; // 激励视频按钮底图，用于状态视觉反馈。

        [SerializeField]
        private TMP_Text m_adActionLabel; // 激励视频按钮文字。

        private int m_offerID; // 当前卡片绑定的补给档位配置 ID。
        private bool m_expectsActionIcon; // 当前普通按钮状态是否需要展示内置图标。
        private RedDotViewHandle m_redDotHandle; // 当前每日免费档位按钮挂载的红点视图句柄。

        /// <summary>
        /// 点击普通操作按钮时触发（参数：补给档位 ID）。
        /// </summary>
        public event Action<int> ActionClicked;

        /// <summary>
        /// 点击统一激励视频按钮并完成广告播放流程时触发（参数：补给档位 ID，是否完整观看）。
        /// </summary>
        public event Action<int, bool> AdCompleted;

        /// <summary>
        /// 获取当前卡片绑定的补给档位 ID。
        /// </summary>
        public int OfferID => m_offerID;

        /// <summary>
        /// 绑定档位快照并刷新标题、奖励、按钮样式（普通/视频）、内联次数与红点。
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

            // 今日剩余次数与体力电池个数均直接展示在按钮文案后，隐藏独立限次行。
            if (m_limitText != null && m_limitText.gameObject.activeSelf)
            {
                m_limitText.gameObject.SetActive(false);
            }

            bool isVideoOffer = snapshot.SupplyType == ECurrencySupplyType.RewardedVideo;
            if (isVideoOffer && m_adActionButton != null)
            {
                RefreshAdActionButton(snapshot);
            }
            else
            {
                RefreshNormalActionButton(snapshot, costOwnedCount);
            }

            RefreshRedDot(snapshot);
        }

        /// <summary>
        /// 主动解绑当前卡片按钮上挂载的红点视图（在回收至对象池或销毁时调用）。
        /// </summary>
        public void UnbindRedDot()
        {
            if (m_redDotHandle.IsValid)
            {
                GameRedDot.Instance.DeleteRedDotView(m_redDotHandle);
                m_redDotHandle = RedDotViewHandle.Invalid;
            }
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

        /// <summary>
        /// 设置普通操作按钮内置消耗货币图标精灵（如钻石图标；为空时隐藏图标）。
        /// </summary>
        /// <param name="sprite">目标图标精灵。</param>
        public void SetActionIconSprite(Sprite sprite)
        {
            if (m_actionIconImage == null)
            {
                return;
            }

            m_actionIconImage.sprite = sprite;
            m_actionIconImage.gameObject.SetActive(m_expectsActionIcon && sprite != null);
            RebuildButtonLayout(m_actionLabel);
        }

        private void Awake()
        {
            if (m_actionButton != null)
            {
                m_actionButton.onClick.AddListener(HandleActionButtonClicked);
            }

            if (m_adActionButton != null)
            {
                m_adActionButton.AddListener(HandleAdActionCompleted);
            }
        }

        private void OnDestroy()
        {
            UnbindRedDot();

            if (m_actionButton != null)
            {
                m_actionButton.onClick.RemoveListener(HandleActionButtonClicked);
            }

            if (m_adActionButton != null)
            {
                m_adActionButton.RemoveListener(HandleAdActionCompleted);
            }

            ActionClicked = null;
            AdCompleted = null;
        }

        private void RefreshAdActionButton(CurrencySupplyOfferSnapshot snapshot)
        {
            if (m_actionButton != null && m_actionButton.gameObject.activeSelf)
            {
                m_actionButton.gameObject.SetActive(false);
            }

            if (!m_adActionButton.gameObject.activeSelf)
            {
                m_adActionButton.gameObject.SetActive(true);
            }

            bool canInteract = snapshot.State == ECurrencySupplyOfferState.Available;
            m_adActionButton.SetAdUnitID(snapshot.AdPlacementID);
            m_adActionButton.Interactable = canInteract;

            if (m_adActionButtonImage != null)
            {
                m_adActionButtonImage.color = canInteract ? m_availableButtonColor : m_disabledButtonColor;
            }

            if (m_adActionLabel == null)
            {
                return;
            }

            if (snapshot.State == ECurrencySupplyOfferState.DailyLimitReached)
            {
                m_adActionLabel.text = snapshot.DailyLimit > 0
                    ? $"已用完 (0/{snapshot.DailyLimit})"
                    : "已达上限";
            }
            else if (snapshot.State == ECurrencySupplyOfferState.Busy)
            {
                m_adActionLabel.text = "播放中";
            }
            else
            {
                m_adActionLabel.text = snapshot.DailyLimit > 0
                    ? $"看视频 ({snapshot.RemainingToday}/{snapshot.DailyLimit})"
                    : "看视频";
            }

            RebuildButtonLayout(m_adActionLabel);
        }

        private void RefreshNormalActionButton(
            CurrencySupplyOfferSnapshot snapshot,
            long costOwnedCount)
        {
            if (m_adActionButton != null && m_adActionButton.gameObject.activeSelf)
            {
                m_adActionButton.gameObject.SetActive(false);
            }

            if (m_actionButton != null && !m_actionButton.gameObject.activeSelf)
            {
                m_actionButton.gameObject.SetActive(true);
            }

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

            if (snapshot.SupplyType == ECurrencySupplyType.DailyFree)
            {
                string freeText = snapshot.State == ECurrencySupplyOfferState.DailyLimitReached
                    ? (snapshot.DailyLimit > 0 ? $"已领取 (0/{snapshot.DailyLimit})" : "已领取")
                    : (snapshot.DailyLimit > 0
                        ? $"免费领取 ({snapshot.RemainingToday}/{snapshot.DailyLimit})"
                        : "免费领取");
                SetNormalActionContent(false, freeText);
                return;
            }

            if (snapshot.State == ECurrencySupplyOfferState.DailyLimitReached)
            {
                string limitText = snapshot.DailyLimit > 0
                    ? $"已达上限 (0/{snapshot.DailyLimit})"
                    : "已达上限";
                SetNormalActionContent(false, limitText);
                return;
            }

            if (snapshot.State == ECurrencySupplyOfferState.Busy)
            {
                SetNormalActionContent(false, "播放中");
                return;
            }

            if (snapshot.SupplyType == ECurrencySupplyType.UseConsumable)
            {
                // 体力电池等消耗品不限每日次数时直接把持有个数展示在按钮后。
                string consumableText = snapshot.DailyLimit > 0
                    ? $"使用 ({snapshot.RemainingToday}/{snapshot.DailyLimit})"
                    : $"使用 ({CurrencyNumberFormatter.FormatAmount(costOwnedCount)})";
                SetNormalActionContent(false, consumableText);
                return;
            }

            // 钻石等货币兑换按钮显示“货币图标 + 数量”，有每日限次时直接拼接 (x/y)。
            string costAmountText = CurrencyNumberFormatter.FormatAmount(snapshot.CostCount);
            string exchangeText = snapshot.DailyLimit > 0
                ? $"{costAmountText} ({snapshot.RemainingToday}/{snapshot.DailyLimit})"
                : costAmountText;
            SetNormalActionContent(snapshot.CostItemID > 0, exchangeText);
        }

        private void RefreshRedDot(CurrencySupplyOfferSnapshot snapshot)
        {
            UnbindRedDot();
            if (snapshot.SupplyType != ECurrencySupplyType.DailyFree)
            {
                return;
            }

            string redDotPath = RedDotPaths.GetCurrencySupplyOfferPath(snapshot.CurrencyID, snapshot.OfferID);
            Transform mount = m_actionRedDotMount != null
                ? m_actionRedDotMount
                : GameRedDot.FindMount(m_actionButton);
            m_redDotHandle = GameRedDot.Instance.CreateRedDotView(redDotPath, mount, ERedDotStyle.Dot);
        }

        private void SetNormalActionContent(bool showIcon, string labelText)
        {
            m_expectsActionIcon = showIcon;
            if (m_actionLabel != null)
            {
                m_actionLabel.text = labelText;
            }

            if (m_actionIconImage != null)
            {
                m_actionIconImage.gameObject.SetActive(showIcon && m_actionIconImage.sprite != null);
            }

            RebuildButtonLayout(m_actionLabel);
        }

        private static void RebuildButtonLayout(TMP_Text label)
        {
            if (label != null && label.rectTransform.parent is RectTransform contentRow)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRow);
            }
        }

        private void HandleActionButtonClicked()
        {
            ActionClicked?.Invoke(m_offerID);
        }

        private void HandleAdActionCompleted(bool isCompleted)
        {
            AdCompleted?.Invoke(m_offerID, isCompleted);
        }
    }
}
