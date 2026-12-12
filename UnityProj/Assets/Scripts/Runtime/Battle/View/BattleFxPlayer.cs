using System;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 枪口闪光/命中火花/爆炸特效自管生命周期组件：从单一战斗时间源推进缩放爆发与淡出动效，播完自动回池或销毁。
    /// </summary>
    public sealed class BattleFxPlayer : MonoBehaviour
    {
        private SpriteRenderer m_spriteRenderer; // 特效精灵渲染器（可为空，兼容纯占位模式）。
        private IBattleTimeSource m_timeSource; // 战斗单一时间源。
        private Action<BattleFxPlayer> m_onCompleted; // 播放完成时的池回收回调（为空则直接销毁）。
        private Color m_baseColor = Color.white; // 特效初始叠加色。
        private Vector3 m_startScale = Vector3.one; // 爆发起始缩放。
        private Vector3 m_peakScale = Vector3.one; // 爆发峰值缩放。
        private Vector3 m_endScale = Vector3.one; // 淡出结束缩放。
        private float m_duration; // 特效总持续秒数。
        private float m_elapsed; // 已播放秒数。
        private float m_peakNormalizedTime = 0.25f; // 达到峰值缩放的归一化时间点。
        private float m_fadeStartNormalizedTime = 0.45f; // 开始透明淡出的归一化时间点。
        private bool m_isPlaying; // 是否已启动播放。

        /// <summary>
        /// 以纯定时占位模式启动特效播放（兼容无精灵渲染器的轻量逻辑验证场景）。
        /// </summary>
        /// <param name="duration">特效持续秒数。</param>
        /// <param name="timeSource">战斗单一时间源（暂停与倍速同步）。</param>
        public void Play(float duration, IBattleTimeSource timeSource)
        {
            PlaySprite(
                sprite: null,
                duration: duration,
                timeSource: timeSource,
                color: Color.white,
                startScale: Vector3.one,
                peakScale: Vector3.one,
                endScale: Vector3.one,
                sortingOrder: 14,
                onCompleted: null);
        }

        /// <summary>
        /// 以真实精灵动画模式启动特效播放（支持弹出缩放、峰值定格、淡出以及对象池回收）。
        /// </summary>
        /// <param name="sprite">要渲染的精灵资源。</param>
        /// <param name="duration">总持续秒数。</param>
        /// <param name="timeSource">战斗单一时间源。</param>
        /// <param name="color">特效着色。</param>
        /// <param name="startScale">初始缩放。</param>
        /// <param name="peakScale">爆发峰值缩放。</param>
        /// <param name="endScale">结束淡出缩放。</param>
        /// <param name="sortingOrder">精灵渲染层级。</param>
        /// <param name="onCompleted">播完回池回调（传 null 则自动销毁对象）。</param>
        /// <param name="peakNormalizedTime">峰值缩放归一化时刻（默认 0.24）。</param>
        /// <param name="fadeStartNormalizedTime">淡出起始归一化时刻（默认 0.42）。</param>
        public void PlaySprite(
            Sprite sprite,
            float duration,
            IBattleTimeSource timeSource,
            Color color,
            Vector3 startScale,
            Vector3 peakScale,
            Vector3 endScale,
            int sortingOrder,
            Action<BattleFxPlayer> onCompleted,
            float peakNormalizedTime = 0.24f,
            float fadeStartNormalizedTime = 0.42f)
        {
            if (sprite != null)
            {
                EnsureSpriteRenderer();
                m_spriteRenderer.sprite = sprite;
                m_spriteRenderer.sortingOrder = sortingOrder;
                m_spriteRenderer.color = color;
                m_spriteRenderer.enabled = true;
            }
            else if (m_spriteRenderer != null)
            {
                m_spriteRenderer.sprite = null;
                m_spriteRenderer.enabled = false;
            }

            m_timeSource = timeSource;
            m_onCompleted = onCompleted;
            m_baseColor = color;
            m_startScale = startScale;
            m_peakScale = peakScale;
            m_endScale = endScale;
            m_duration = Mathf.Max(0.05f, duration);
            m_elapsed = 0f;
            m_peakNormalizedTime = Mathf.Clamp(peakNormalizedTime, 0.05f, 0.85f);
            m_fadeStartNormalizedTime = Mathf.Clamp(fadeStartNormalizedTime, 0.1f, 0.95f);
            m_isPlaying = true;

            transform.localScale = m_startScale;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// 立刻中止当前特效播放（供绑定器释放或清理对象池时调用）。
        /// </summary>
        public void StopImmediately()
        {
            m_isPlaying = false;
            m_onCompleted = null;
            m_timeSource = null;
        }

        private void EnsureSpriteRenderer()
        {
            if (m_spriteRenderer == null)
            {
                m_spriteRenderer = GetComponent<SpriteRenderer>();
                if (m_spriteRenderer == null)
                {
                    m_spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
                }
            }
        }

        private void Update()
        {
            if (!m_isPlaying)
            {
                return;
            }

            // 特效计时统一跟随战斗时间源，暂停时冻结、倍速时加速，到期自动回池或销毁。
            float timeScale = m_timeSource != null ? m_timeSource.EffectiveTimeScale : 1f;
            if (timeScale <= 0f)
            {
                return;
            }

            m_elapsed += Time.deltaTime * timeScale;
            float progress = Mathf.Clamp01(m_elapsed / m_duration);

            // 1. 缩放动效：快起爆发至峰值，再平滑收尾。
            Vector3 currentScale;
            if (progress < m_peakNormalizedTime)
            {
                float t = progress / m_peakNormalizedTime;
                float eased = 1f - (1f - t) * (1f - t);
                currentScale = Vector3.LerpUnclamped(m_startScale, m_peakScale, eased);
            }
            else
            {
                float t = (progress - m_peakNormalizedTime) / Mathf.Max(0.001f, 1f - m_peakNormalizedTime);
                currentScale = Vector3.LerpUnclamped(m_peakScale, m_endScale, t);
            }

            transform.localScale = currentScale;

            // 2. 透明度淡出。
            if (m_spriteRenderer != null)
            {
                float alpha = progress <= m_fadeStartNormalizedTime
                    ? m_baseColor.a
                    : m_baseColor.a * (1f - (progress - m_fadeStartNormalizedTime) /
                        Mathf.Max(0.001f, 1f - m_fadeStartNormalizedTime));
                m_spriteRenderer.color = new Color(m_baseColor.r, m_baseColor.g, m_baseColor.b, Mathf.Clamp01(alpha));
            }

            if (progress >= 1f)
            {
                m_isPlaying = false;
                Action<BattleFxPlayer> completedCallback = m_onCompleted;
                m_onCompleted = null;
                if (completedCallback != null)
                {
                    gameObject.SetActive(false);
                    completedCallback(this);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
