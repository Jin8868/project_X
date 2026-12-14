using System;
using System.Collections.Generic;
using Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 七日签到单行卡片组件：包含左侧时间轴圆节点、三区横向行卡（第N天 / 通用 RewardItem 容器 / 领取按钮）及整行置灰居中盖章态。
    /// </summary>
    public sealed class SevenDayCardItem : MonoBehaviour
    {
        private static readonly Color m_claimedGreyTint =
            new Color(0.56f, 0.56f, 0.58f, 1f); // 已领取态整行统一的置灰色调。
        private static readonly Color m_normalRowTint =
            new Color(1f, 1f, 1f, 1f); // 常规天数行背景色调。
        private static readonly Color m_claimableRowTint =
            new Color(1f, 0.96f, 0.78f, 1f); // 今日可领行暖金高光色调。
        private static readonly Color m_day3ArmorRowTint =
            new Color(0.76f, 0.91f, 1f, 1f); // 第 3 天蓝装防具行天空蓝色调。
        private static readonly Color m_day5TenPullRowTint =
            new Color(1f, 0.93f, 0.72f, 1f); // 第 5 天十连豪礼行暖金色调。
        private static readonly Color m_nodeActiveColor =
            new Color(1f, 0.92f, 0.48f, 1f); // 左侧时间轴已领/可领节点亮金色。
        private static readonly Color m_nodeLockedColor =
            new Color(0.84f, 0.72f, 0.58f, 1f); // 左侧时间轴未解锁节点暖铜色。

        [SerializeField] private int m_dayIndex = 1; // 对应的签到天数（1~7）。
        [SerializeField] private float m_rewardItemScale = 0.62f; // 行内动态创建的通用奖励项缩放比例。
        [SerializeField] private Button m_cardButton; // 整行可点击快捷按钮（可领取时激活）。
        [SerializeField] private Button m_claimButton; // 行内右侧独立绿色领取按钮。
        [SerializeField] private Image m_cardBackground; // 行卡片主体背景图。
        [SerializeField] private GameObject m_dayPillRoot; // 行内右侧未解锁状态胶囊节点。
        [SerializeField] private TMP_Text m_dayTitleText; // 左侧「第N天」标题文本。
        [SerializeField] private RectTransform m_rewardContainer; // 中间区动态实例化通用 RewardItem 的容器节点。
        [SerializeField] private GameObject m_claimableGlow; // 今日可领金色外框高亮节点。
        [SerializeField] private GameObject m_grandHighlightGlow; // 第 7 天终极豪礼常驻流金外光环节点。
        [SerializeField] private GameObject m_claimedOverlay; // 已领取整行圆角置灰遮罩与居中红章根节点。
        [SerializeField] private Image m_timelineNodeImage; // 左侧时间轴圆形天数节点背景图。
        [SerializeField] private GameObject m_timelineActiveGlow; // 左侧时间轴今日可领发光光环。
        [SerializeField] private GameObject m_timelineCheckMark; // 左侧时间轴已领取绿色对勾角标。
        [SerializeField] private GameObject m_timelineStarBadge; // 左侧时间轴重点日星星装饰。

        private readonly List<RewardPopupCardItem> m_activeRewardItems =
            new List<RewardPopupCardItem>(4); // 当前行内正在展示的通用奖励卡片实例。
        private readonly Stack<RewardPopupCardItem> m_pooledRewardItems =
            new Stack<RewardPopupCardItem>(4); // 当前行内回收复用的通用奖励卡片对象池。

        private int m_boundDay; // 当前绑定的签到天数。
        private bool m_isListenerBound; // 是否已绑定按钮点击回调。
        private bool m_isClaimedState; // 当前是否处于已领取置灰状态。

        /// <summary>
        /// 点击当前行或行内领取按钮时触发，参数为卡片对应的签到天数（1~7）。
        /// </summary>
        public event Action<int> Clicked;

        /// <summary>
        /// 点击行内任意通用奖励项查看详情时触发。
        /// </summary>
        public event Action<RewardPopupEntry> RewardItemClicked;

        /// <summary>
        /// 获取预制体中配置的签到天数编号（1~7）。
        /// </summary>
        public int DayIndex => m_dayIndex;

        /// <summary>
        /// 获取当前是否处于已领取状态。
        /// </summary>
        public bool IsClaimedState => m_isClaimedState;

        private void Awake()
        {
            BindButtonListeners();
        }

        private void OnDestroy()
        {
            if (m_isListenerBound)
            {
                if (m_cardButton != null)
                {
                    m_cardButton.onClick.RemoveListener(HandleCardClicked);
                }

                if (m_claimButton != null)
                {
                    m_claimButton.onClick.RemoveListener(HandleCardClicked);
                }
            }

            ClearAndDestroyRewardItems();
            m_isListenerBound = false;
            Clicked = null;
            RewardItemClicked = null;
        }

        /// <summary>
        /// 绑定单日三区横向行的天数标题、操作按钮状态、时间轴节点及整行置灰居中盖章态。
        /// </summary>
        /// <param name="entry">单日签到状态快照。</param>
        /// <param name="dayTitle">左侧标题文案（如「第1天」）。</param>
        public void BindState(SevenDayEntrySnapshot entry, string dayTitle)
        {
            BindButtonListeners();
            m_boundDay = entry.Day;

            bool isClaimable = entry.Status == ESevenDayStatus.Claimable;
            bool isClaimed = entry.Status == ESevenDayStatus.Claimed;
            m_isClaimedState = isClaimed;

            if (m_dayTitleText != null)
            {
                m_dayTitleText.text = dayTitle ?? string.Empty;
            }

            if (m_claimButton != null)
            {
                m_claimButton.gameObject.SetActive(isClaimable);
                m_claimButton.interactable = isClaimable;
            }

            if (m_dayPillRoot != null)
            {
                m_dayPillRoot.SetActive(!isClaimable);
            }

            if (m_claimableGlow != null)
            {
                m_claimableGlow.SetActive(isClaimable);
            }

            if (m_grandHighlightGlow != null)
            {
                m_grandHighlightGlow.SetActive(!isClaimed);
            }

            if (m_claimedOverlay != null)
            {
                m_claimedOverlay.SetActive(isClaimed);
            }

            if (m_cardButton != null)
            {
                m_cardButton.interactable = isClaimable;
            }

            ApplyRowTint(entry.Day, isClaimable, isClaimed);
            ApplyTimelineNodeVisual(entry.Day, isClaimable, isClaimed);
        }

        /// <summary>
        /// 回收当前行内已创建的全部通用奖励卡片以备重新填充。
        /// </summary>
        public void RecycleRewardItems()
        {
            for (int index = m_activeRewardItems.Count - 1; index >= 0; index--)
            {
                RewardPopupCardItem item = m_activeRewardItems[index];
                if (item != null)
                {
                    item.gameObject.SetActive(false);
                    m_pooledRewardItems.Push(item);
                }
            }

            m_activeRewardItems.Clear();
        }

        /// <summary>
        /// 从对象池或模板在当前行的奖励容器中创建一个通用 RewardPopupCardItem。
        /// </summary>
        /// <param name="template">通用奖励项模板组件。</param>
        /// <returns>激活并缩放到行内规格的通用奖励卡片实例；容器缺失时返回 null。</returns>
        public RewardPopupCardItem AcquireRewardItem(RewardPopupCardItem template)
        {
            if (template == null || m_rewardContainer == null)
            {
                return null;
            }

            RewardPopupCardItem item;
            if (m_pooledRewardItems.Count > 0)
            {
                item = m_pooledRewardItems.Pop();
            }
            else
            {
                item = UnityEngine.Object.Instantiate(template, m_rewardContainer);
                item.Clicked += HandleRewardItemClicked;
            }

            item.transform.SetAsLastSibling();
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.identity;
            item.transform.localScale = new Vector3(m_rewardItemScale, m_rewardItemScale, 1f);
            item.SetGrayed(m_isClaimedState);
            item.gameObject.SetActive(true);
            m_activeRewardItems.Add(item);
            return item;
        }

        /// <summary>
        /// 强制刷新行内通用奖励项容器的横向布局。
        /// </summary>
        public void RebuildRewardLayout()
        {
            if (m_rewardContainer != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(m_rewardContainer);
            }
        }

        private void ApplyRowTint(int day, bool isClaimable, bool isClaimed)
        {
            if (m_cardBackground == null)
            {
                return;
            }

            if (isClaimed)
            {
                m_cardBackground.color = m_claimedGreyTint;
            }
            else if (isClaimable)
            {
                m_cardBackground.color = m_claimableRowTint;
            }
            else if (day == 3)
            {
                m_cardBackground.color = m_day3ArmorRowTint;
            }
            else if (day == 5)
            {
                m_cardBackground.color = m_day5TenPullRowTint;
            }
            else
            {
                m_cardBackground.color = m_normalRowTint;
            }
        }

        private void ApplyTimelineNodeVisual(int day, bool isClaimable, bool isClaimed)
        {
            if (m_timelineNodeImage != null)
            {
                m_timelineNodeImage.color = (isClaimed || isClaimable)
                    ? m_nodeActiveColor
                    : m_nodeLockedColor;
            }

            if (m_timelineActiveGlow != null)
            {
                m_timelineActiveGlow.SetActive(isClaimable);
            }

            if (m_timelineCheckMark != null)
            {
                m_timelineCheckMark.SetActive(isClaimed);
            }

            bool isMilestoneDay = day == 3 || day == 5 || day == 7;
            if (m_timelineStarBadge != null)
            {
                m_timelineStarBadge.SetActive(isMilestoneDay && !isClaimed);
            }
        }

        private void ClearAndDestroyRewardItems()
        {
            for (int index = 0; index < m_activeRewardItems.Count; index++)
            {
                RewardPopupCardItem item = m_activeRewardItems[index];
                if (item != null)
                {
                    item.Clicked -= HandleRewardItemClicked;
                    Destroy(item.gameObject);
                }
            }

            m_activeRewardItems.Clear();

            while (m_pooledRewardItems.Count > 0)
            {
                RewardPopupCardItem item = m_pooledRewardItems.Pop();
                if (item != null)
                {
                    item.Clicked -= HandleRewardItemClicked;
                    Destroy(item.gameObject);
                }
            }
        }

        private void BindButtonListeners()
        {
            if (m_isListenerBound)
            {
                return;
            }

            if (m_cardButton != null)
            {
                m_cardButton.onClick.AddListener(HandleCardClicked);
            }

            if (m_claimButton != null)
            {
                m_claimButton.onClick.AddListener(HandleCardClicked);
            }

            m_isListenerBound = true;
        }

        private void HandleCardClicked()
        {
            if (m_boundDay > 0)
            {
                Clicked?.Invoke(m_boundDay);
            }
        }

        private void HandleRewardItemClicked(RewardPopupEntry entry)
        {
            RewardItemClicked?.Invoke(entry);
        }
    }
}
