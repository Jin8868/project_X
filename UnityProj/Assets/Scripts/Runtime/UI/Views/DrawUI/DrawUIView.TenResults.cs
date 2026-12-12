using System;
using System.Collections.Generic;
using AlloyFramework.UI;
using UnityEngine;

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

        /// <summary>是否为紫色稀有度道具（如紫装碎片，结算展示时使用紫色品质框突出展示）。</summary>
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
        private const int TENDRAWCOUNT = 10; // 十连抽固定最大连续开盒数量。
        private const float REVEALCENTEROFFSETY = -340f; // 开盒期间盲盒居中显示时的垂直偏移量。
        private const float REVEALBACKDROPALPHA = 0.88f; // 开盒期间全屏黑幕的不透明度。

        private readonly DrawRevealItem[] m_pendingResults =
            new DrawRevealItem[TENDRAWCOUNT]; // 本轮连续开盒演出的结算结果缓存。

        private int m_pendingResultCount; // 本轮需要依次开盒展示的奖励总数。
        private int m_currentRevealIndex; // 当前正在播放第几个礼盒的索引。
        private bool m_isSkippingSequence; // 是否正在执行一键跳过剩余开盒流程。
        private bool m_hasTenResults; // 开盒演出进行期间独占播放器，避免重复触发。

        /// <summary>
        /// 单抽或十连的全部开盒动画播放完毕（或玩家点击跳过）时触发，供控制器弹出通用恭喜获得弹窗。
        /// </summary>
        public event Action RevealSequenceCompleted;

        /// <summary>展示已结算的单抽或十连开盒动画（十连支持跳过），完成后派发 RevealSequenceCompleted 交由通用恭喜获得弹窗展示。</summary>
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
                ResetRevealSequence();
                throw;
            }
        }

        /// <summary>展示已结算的十连开盒演出，支持中途跳过并在结束后派发完成事件。</summary>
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
        /// 在十连连续开盒期间跳过剩余盲盒动画，直接结束演出并弹出通用恭喜获得弹窗。
        /// </summary>
        public void SkipRemainingReveals()
        {
            if (!m_hasTenResults || m_activeReveal == null)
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

            FinishRevealSequence();
        }

        internal void ResetRevealSequence()
        {
            SetSkipOverlayVisible(false);
            SetRevealStageActive(false);
            m_pendingResultCount = 0;
            m_currentRevealIndex = 0;
            m_isSkippingSequence = false;
            m_hasTenResults = false;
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
                ResetRevealSequence();
                return;
            }

            m_currentRevealIndex++;
            if (m_currentRevealIndex < m_pendingResultCount)
            {
                // 十连抽按结果顺序连续开盒，期间保持黑幕与居中礼盒位置稳定不闪烁。
                PlayNextRevealStep();
                return;
            }

            FinishRevealSequence();
        }

        private void FinishRevealSequence()
        {
            if (!isActiveAndEnabled || !m_hasTenResults)
            {
                ResetRevealSequence();
                return;
            }

            ResetRevealSequence();
            RevealSequenceCompleted?.Invoke();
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

        private void SetSkipOverlayVisible(bool isVisible)
        {
            if (m_skipRevealOverlay != null && m_skipRevealOverlay.activeSelf != isVisible)
            {
                m_skipRevealOverlay.SetActive(isVisible);
            }
        }
    }
}
