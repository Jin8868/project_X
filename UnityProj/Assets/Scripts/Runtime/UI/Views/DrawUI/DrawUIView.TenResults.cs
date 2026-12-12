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

        /// <summary>是否为紫色稀有度道具（如紫装碎片，结算总览时使用紫色品质框突出展示）。</summary>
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
        private const float REVEALCENTEROFFSETY = -340f; // 开盒期间盲盒居中显示时的垂直偏移量。
        private const float REVEALBACKDROPALPHA = 0.88f; // 开盒期间全屏黑幕的不透明度。

        private static readonly Vector2 m_singleResultAnchorMin =
            new Vector2(0.37f, 0.18f); // 单抽恭喜获得居中槽位左下锚点。

        private static readonly Vector2 m_singleResultAnchorMax =
            new Vector2(0.63f, 0.82f); // 单抽恭喜获得居中槽位右上锚点。

        [SerializeField] private Image[] m_resultFrames; // 按抽取顺序绑定的十个品质框。
        [SerializeField] private Image[] m_resultIcons; // 与品质框一一对应的图标。
        [SerializeField] private Sprite m_graySlot; // 普通道具的中性底框。
        [SerializeField] private Sprite m_greenSlot; // 绿色品质底框。
        [SerializeField] private Sprite m_blueSlot; // 蓝色品质底框。
        [SerializeField] private Sprite m_purpleSlot; // 紫色品质底框。
        [SerializeField] private TextMeshProUGUI[] m_resultCounts; // 各格复用的道具数量文本。

        private readonly DrawRevealItem[] m_pendingResults =
            new DrawRevealItem[TENDRAWCOUNT]; // 本轮连续开盒演出的结算结果缓存。

        private int m_pendingResultCount; // 本轮需要依次开盒展示的奖励总数。
        private int m_currentRevealIndex; // 当前正在播放第几个礼盒的索引。
        private bool m_isSkippingSequence; // 是否正在执行一键跳过剩余开盒流程。
        private bool m_hasTenResults; // 开盒开始到收起恭喜获得总览期间独占播放器。
        private bool m_gridIsOpening; // 结果格的入场动画正在播放。
        private bool m_hasCachedFirstSlotAnchors; // 是否已缓存首格在十连布局中的原始锚点。
        private Vector2 m_defaultFirstSlotAnchorMin; // 首格在十连布局中的默认左下锚点。
        private Vector2 m_defaultFirstSlotAnchorMax; // 首格在十连布局中的默认右上锚点。

        /// <summary>
        /// 玩家点击收起恭喜获得总览板或界面取消清理状态后触发。
        /// </summary>
        public event Action TenResultsDismissed;

        /// <summary>展示已结算的单抽或十连结果：单抽开盒 1 次，十连依次连续开盒 10 次（支持跳过），随后弹出恭喜获得界面。</summary>
        /// <param name="results">1 项（单抽）或 10 项（十连）已结算的结果。</param>
        /// <returns>已接收展示请求时返回真，界面未激活或有演出正在展示时返回假。</returns>
        /// <exception cref="ArgumentNullException">缺少结果列表或奖励图标。</exception>
        /// <exception cref="ArgumentException">结果数量超出 1~10 范围。</exception>
        /// <exception cref="ArgumentOutOfRangeException">包含不受支持的品质或无效数量。</exception>
        /// <exception cref="InvalidOperationException">预制体缺少用于开盒的动画。</exception>
        public bool TryPlayDrawResults(IReadOnlyList<DrawRevealItem> results)
        {
            if (!CanStartReveal)
            {
                return false;
            }

            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            int resultCount = results.Count;
            if (resultCount < 1 || resultCount > TENDRAWCOUNT)
            {
                throw new ArgumentException("抽卡结算结果数量必须在 1 到 10 之间。", nameof(results));
            }

            // 先校验整批数据并拷贝到内部缓存，避免后续回调依赖外部列表。
            for (int index = 0; index < resultCount; index++)
            {
                DrawRevealItem item = results[index];
                ValidateRevealItem(item);
                m_pendingResults[index] = item;
            }

            m_pendingResultCount = resultCount;
            m_currentRevealIndex = 0;
            m_isSkippingSequence = false;

            CacheFirstSlotAnchorsIfNeeded();
            ApplyResultBoardLayout(resultCount);

            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                bool activeSlot = index < resultCount;
                m_resultFrames[index].gameObject.SetActive(activeSlot);
                if (!activeSlot)
                {
                    m_resultFrames[index].overrideSprite = null;
                    m_resultIcons[index].overrideSprite = null;
                    m_resultCounts[index].text = string.Empty;
                    continue;
                }

                DrawRevealItem item = m_pendingResults[index];
                m_resultFrames[index].overrideSprite = GetResultFrame(item);
                m_resultIcons[index].overrideSprite = item.Icon;
                m_resultCounts[index].text = item.Result == EDrawRevealResult.Item
                    ? FormatItemCount(item.Count)
                    : string.Empty;
            }

            m_hasTenResults = true;
            SetRevealStageActive(true);
            SetSkipOverlayVisible(resultCount > 1);
            try
            {
                PlayNextRevealStep();
                return true;
            }
            catch
            {
                HideTenResults();
                throw;
            }
        }

        /// <summary>展示已结算的十连结果，连续开盒十次后展示十格总览，直到玩家点击继续。</summary>
        /// <param name="results">恰好十项已结算的结果。</param>
        /// <returns>已接收展示请求时返回真，界面未激活或有演出正在展示时返回假。</returns>
        /// <exception cref="ArgumentNullException">缺少结果列表或奖励图标。</exception>
        /// <exception cref="ArgumentException">结果数量不等于十。</exception>
        /// <exception cref="ArgumentOutOfRangeException">包含不受支持的品质或无效数量。</exception>
        /// <exception cref="InvalidOperationException">预制体缺少用于开盒的动画。</exception>
        public bool TryPlayTenDrawResults(IReadOnlyList<DrawRevealItem> results)
        {
            if (results != null && results.Count != TENDRAWCOUNT)
            {
                throw new ArgumentException("十连演出需要完整的十项结算结果。", nameof(results));
            }

            return TryPlayDrawResults(results);
        }

        /// <summary>
        /// 在十连连续开盒期间跳过剩余盲盒动画，直接弹出恭喜获得总览板。
        /// </summary>
        public void SkipRemainingReveals()
        {
            if (!m_hasTenResults || m_gridIsOpening || m_activeReveal == null)
            {
                return;
            }

            m_isSkippingSequence = true;
            try
            {
                GetComponent<UIAnimationPlayer>().Stop(EUIAnimationStopMode.SampleStart);
                if (m_revealAudio != null)
                {
                    m_revealAudio.Stop();
                }
            }
            finally
            {
                m_isSkippingSequence = false;
            }

            OpenDrawResultsBoard();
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

            CanvasGroup group = RtDrawResults.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            for (int index = 0; index < TENDRAWCOUNT; index++)
            {
                m_resultFrames[index].overrideSprite = null;
                m_resultIcons[index].overrideSprite = null;
                m_resultCounts[index].text = string.Empty;
            }

            RestoreFirstSlotAnchors();
            SetSkipOverlayVisible(false);
            SetRevealStageActive(false);
            m_pendingResultCount = 0;
            m_currentRevealIndex = 0;
            m_isSkippingSequence = false;
            m_gridIsOpening = false;
            m_hasTenResults = false;
            TenResultsDismissed?.Invoke();
        }

        private void PlayNextRevealStep()
        {
            if (m_revealStepCounter != null && m_pendingResultCount > 1)
            {
                m_revealStepCounter.text = $"{m_currentRevealIndex + 1} / {m_pendingResultCount}";
            }

            StartReveal(m_pendingResults[m_currentRevealIndex], HandleSequenceStepCompleted, default);
        }

        private void HandleSequenceStepCompleted(Exception error)
        {
            if (m_isSkippingSequence)
            {
                return;
            }

            if (error != null || !isActiveAndEnabled)
            {
                HideTenResults();
                return;
            }

            m_currentRevealIndex++;
            if (m_currentRevealIndex < m_pendingResultCount)
            {
                // 十连抽按结果顺序连续开盒，期间保持黑幕与居中礼盒位置稳定不闪烁。
                PlayNextRevealStep();
                return;
            }

            OpenDrawResultsBoard();
        }

        private void OpenDrawResultsBoard()
        {
            if (!isActiveAndEnabled || !m_hasTenResults)
            {
                HideTenResults();
                return;
            }

            // 隐藏跳过浮层并复位盲盒舞台，保持黑幕无缝过渡至恭喜获得总览板。
            SetSkipOverlayVisible(false);
            ResetShowcasePosition();

            CanvasGroup group = RtDrawResults.GetComponent<CanvasGroup>();
            group.interactable = true;
            group.blocksRaycasts = true;
            m_gridIsOpening = true;
            Play(AnimationKeys.ANIMATION5, HandleGridOpened);
        }

        private void SetRevealStageActive(bool isActive)
        {
            if (m_revealHoldBackdrop != null)
            {
                m_revealHoldBackdrop.color = isActive
                    ? new Color(0f, 0f, 0f, REVEALBACKDROPALPHA)
                    : new Color(0f, 0f, 0f, 0f);
                m_revealHoldBackdrop.raycastTarget = isActive;
            }

            if (m_showcaseRect != null)
            {
                m_showcaseRect.anchoredPosition = isActive
                    ? new Vector2(0f, REVEALCENTEROFFSETY)
                    : Vector2.zero;
            }
        }

        private void ResetShowcasePosition()
        {
            if (m_showcaseRect != null)
            {
                m_showcaseRect.anchoredPosition = Vector2.zero;
            }
        }

        private void SetSkipOverlayVisible(bool isVisible)
        {
            if (m_skipRevealOverlay != null && m_skipRevealOverlay.activeSelf != isVisible)
            {
                m_skipRevealOverlay.SetActive(isVisible);
            }
        }

        private void CacheFirstSlotAnchorsIfNeeded()
        {
            if (m_hasCachedFirstSlotAnchors || m_resultFrames == null || m_resultFrames.Length == 0)
            {
                return;
            }

            RectTransform firstRect = m_resultFrames[0].rectTransform;
            m_defaultFirstSlotAnchorMin = firstRect.anchorMin;
            m_defaultFirstSlotAnchorMax = firstRect.anchorMax;
            m_hasCachedFirstSlotAnchors = true;
        }

        private void ApplyResultBoardLayout(int resultCount)
        {
            if (!m_hasCachedFirstSlotAnchors || m_resultFrames == null || m_resultFrames.Length == 0)
            {
                return;
            }

            // 单抽时将首个结果槽放大并居中展示，十连时恢复原有 2×5 阵列位置。
            RectTransform firstRect = m_resultFrames[0].rectTransform;
            if (resultCount == 1)
            {
                firstRect.anchorMin = m_singleResultAnchorMin;
                firstRect.anchorMax = m_singleResultAnchorMax;
            }
            else
            {
                firstRect.anchorMin = m_defaultFirstSlotAnchorMin;
                firstRect.anchorMax = m_defaultFirstSlotAnchorMax;
            }

            firstRect.anchoredPosition = Vector2.zero;
            firstRect.sizeDelta = Vector2.zero;
        }

        private void RestoreFirstSlotAnchors()
        {
            if (!m_hasCachedFirstSlotAnchors || m_resultFrames == null || m_resultFrames.Length == 0)
            {
                return;
            }

            RectTransform firstRect = m_resultFrames[0].rectTransform;
            firstRect.anchorMin = m_defaultFirstSlotAnchorMin;
            firstRect.anchorMax = m_defaultFirstSlotAnchorMax;
            firstRect.anchoredPosition = Vector2.zero;
            firstRect.sizeDelta = Vector2.zero;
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
