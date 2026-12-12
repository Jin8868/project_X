using System;
using System.Collections.Generic;
using AlloyFramework.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>一格已经结算的抽取结果，保留原始顺序、奖励图标和数量。</summary>
    public readonly struct DrawRevealItem
    {
        /// <summary>道具或装备的演出类型。</summary>
        public EDrawRevealResult Result { get; }

        /// <summary>实际获得的道具或装备图标。</summary>
        public Sprite Icon { get; }

        /// <summary>本格获得的奖励数量。</summary>
        public int Count { get; }

        /// <summary>是否为紫色稀有度道具（如紫装碎片，十连总览时使用紫色品质框突出展示）。</summary>
        public bool UsePurpleFrame { get; }

        /// <summary>创建一个用于单格展示的结算结果。</summary>
        /// <param name="result">道具或装备品质。</param>
        /// <param name="icon">本格实际获得的奖励图标。</param>
        /// <param name="count">本格获得的数量，默认为一。</param>
        /// <param name="usePurpleFrame">道具类高稀有度奖励是否启用紫色底框。</param>
        public DrawRevealItem(
            EDrawRevealResult result,
            Sprite icon,
            int count = 1,
            bool usePurpleFrame = false)
        {
            Result = result;
            Icon = icon;
            Count = count;
            UsePurpleFrame = usePurpleFrame;
        }
    }

    public sealed partial class DrawUIView
    {
        private const int TENDRAWCOUNT = 10; // 十连结算固定展示的格数。
        [SerializeField] private Image[] m_resultFrames; // 按抽取顺序绑定的十个品质框。
        [SerializeField] private Image[] m_resultIcons; // 与品质框一一对应的图标。
        [SerializeField] private Sprite m_graySlot; // 普通道具的中性底框。
        [SerializeField] private Sprite m_greenSlot; // 绿色品质底框。
        [SerializeField] private Sprite m_blueSlot; // 蓝色品质底框。
        [SerializeField] private Sprite m_purpleSlot; // 紫色品质底框。
        [SerializeField] private TextMeshProUGUI[] m_resultCounts; // 各格复用的道具数量文本。
        private bool m_hasTenResults; // 十连开盒开始到收起总览期间独占播放器。
        private bool m_gridIsOpening; // 结果格的入场动画正在播放。

        /// <summary>
        /// 玩家点击收起十连结果总览板或界面取消清理十连状态后触发。
        /// </summary>
        public event Action TenResultsDismissed;

        /// <summary>展示已结算的十连结果，最高品质只揭晓一次，随后按原顺序展示十格，直到玩家点击继续。</summary>
        /// <param name="results">恰好十项已结算的结果，同档时选先抽到的奖励。</param>
        /// <returns>已接收展示请求时返回真，界面未激活或有演出正在展示时返回假。</returns>
        /// <exception cref="ArgumentNullException">缺少结果列表或奖励图标。</exception>
        /// <exception cref="ArgumentException">结果数量不等于十。</exception>
        /// <exception cref="ArgumentOutOfRangeException">包含不受支持的品质或无效数量。</exception>
        /// <exception cref="InvalidOperationException">预制体缺少用于开盒的动画。</exception>
        public bool TryPlayTenDrawResults(IReadOnlyList<DrawRevealItem> results)
        {
            if (!CanStartReveal)
            {
                return false;
            }

            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            if (results.Count != TENDRAWCOUNT)
            {
                throw new ArgumentException("十连演出需要完整的十项结算结果。", nameof(results));
            }

            // 先验证整批数据，一项无效时也不会改动已经绑定的图标。
            DrawRevealItem featured = results[0];
            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                DrawRevealItem item = results[index];
                ValidateRevealItem(item);
                if ((int)item.Result > (int)featured.Result)
                {
                    featured = item;
                }
            }

            // 立即拷贝表现所需的引用，后续回调不依赖调用方的列表生命周期。
            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                DrawRevealItem item = results[index];
                m_resultFrames[index].overrideSprite = GetResultFrame(item);
                m_resultIcons[index].overrideSprite = item.Icon;
                m_resultCounts[index].text = item.Result == EDrawRevealResult.Item
                    ? FormatItemCount(item.Count)
                    : string.Empty;
            }

            m_hasTenResults = true;
            try
            {
                StartReveal(featured, HandleTenSpotlightCompleted, default);
                return true;
            }
            catch
            {
                HideTenResults();
                throw;
            }
        }

        internal void HideTenResults()
        {
            if (!m_hasTenResults)
            {
                return;
            }

            // 先结束入场再清透明度，防止下一帧采样把已关闭的格子重新显示。
            if (m_gridIsOpening)
            {
                GetComponent<UIAnimationPlayer>().Stop(EUIAnimationStopMode.SampleStart);
            }

            var group = RtDrawResults.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                m_resultFrames[index].overrideSprite = null;
                m_resultIcons[index].overrideSprite = null;
                m_resultCounts[index].text = string.Empty;
            }

            m_gridIsOpening = false;
            m_hasTenResults = false;
            TenResultsDismissed?.Invoke();
        }

        private Sprite GetResultFrame(DrawRevealItem item)
        {
            if (item.Result == EDrawRevealResult.Item && item.UsePurpleFrame)
            {
                return m_purpleSlot;
            }

            switch (item.Result)
            {
                case EDrawRevealResult.Green: return m_greenSlot;
                case EDrawRevealResult.Blue: return m_blueSlot;
                case EDrawRevealResult.Purple: return m_purpleSlot;
                default: return m_graySlot;
            }
        }

        private void HandleTenSpotlightCompleted(Exception error)
        {
            if (error != null || !isActiveAndEnabled)
            {
                HideTenResults();
                return;
            }

            // 摘要入场后持续拦截底层抽卡按钮，阅读时间由玩家决定。
            var group = RtDrawResults.GetComponent<CanvasGroup>();
            group.interactable = true;
            group.blocksRaycasts = true;
            m_gridIsOpening = true;
            Play(AnimationKeys.ANIMATION5, HandleGridOpened);
        }

        private void HandleGridOpened(Exception error)
        {
            m_gridIsOpening = false;
            if (error != null)
            {
                HideTenResults();
            }
        }
    }
}
