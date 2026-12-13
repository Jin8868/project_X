using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 首领来袭高能预警独立界面控制器：驱动全屏危险红光频闪、中央警示横幅弹性入场并在播完后自动关闭。
    /// </summary>
    public sealed class BattleBossWarningUIController : UIController<BattleBossWarningUIView>, IUpdateable
    {
        private const float TOTALDURATION = 2.4f; // 首领预警横幅与全屏闪红总展示时长（秒）。
        private const float ENTERDURATION = 0.28f; // 横幅入场弹入时长（秒）。
        private const float EXITDURATION = 0.35f; // 横幅与红闪淡出退场时长（秒）。
        private const float FLASHFREQUENCY = 2.6f; // 全屏红色警戒闪烁频率（Hz）。

        private CanvasGroup m_redFlashGroup; // 全屏红色警戒层（含四边红晕）的透明度控制组。
        private CanvasGroup m_bannerGroup; // 中央横幅容器的透明度控制组。
        private float m_elapsed; // 当前已播放时长（非缩放时间）。
        private bool m_isRegisteredToLoop; // 是否已注册到全局帧循环。
        private bool m_isClosingRequested; // 是否已触发自动关闭。

        /// <inheritdoc/>
        protected override void OnCreate()
        {
            if (View.ImgRedFlash != null)
            {
                m_redFlashGroup = View.ImgRedFlash.GetComponent<CanvasGroup>();
            }

            if (View.RtBannerRoot != null)
            {
                m_bannerGroup = View.RtBannerRoot.GetComponent<CanvasGroup>();
            }
        }

        /// <inheritdoc/>
        protected override void OnInitData(UIEmptyData data)
        {
            ResetPlayback();
        }

        /// <inheritdoc/>
        protected override void OnRefresh(UIEmptyData data)
        {
            ResetPlayback();
        }

        /// <inheritdoc/>
        protected override void OnOpen()
        {
            ResetPlayback();
            RegisterUpdateLoop();
        }

        /// <inheritdoc/>
        protected override void OnClose()
        {
            UnregisterUpdateLoop();
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            UnregisterUpdateLoop();
            m_redFlashGroup = null;
            m_bannerGroup = null;
        }

        /// <inheritdoc/>
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <inheritdoc/>
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// 每帧驱动全屏红光危险闪烁与中央横幅弹入/淡出动画，播完后自动关闭界面。
        /// </summary>
        /// <param name="deltaTime">缩放帧间隔。</param>
        /// <param name="unscaledDeltaTime">非缩放帧间隔。</param>
        public void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            m_elapsed += unscaledDeltaTime;
            ApplyVisualState(m_elapsed);

            if (!m_isClosingRequested && m_elapsed >= TOTALDURATION)
            {
                m_isClosingRequested = true;
                UnregisterUpdateLoop();
                CloseSelfAsync().Forget();
            }
        }

        private void ResetPlayback()
        {
            m_elapsed = 0f;
            m_isClosingRequested = false;

            BattleContext context = BattleFlowManager.Instance.Context;
            string bossName = context != null && !string.IsNullOrEmpty(context.CurrentBossDisplayName)
                ? context.CurrentBossDisplayName
                : "强敌首领";

            if (View.TmpWarningTitle != null)
            {
                View.TmpWarningTitle.text = "高能预警 · 首领来袭";
            }

            if (View.TmpBossName != null)
            {
                View.TmpBossName.text = $"{bossName} 登场！";
            }

            ApplyVisualState(0f);
        }

        private void ApplyVisualState(float elapsed)
        {
            float exitStart = TOTALDURATION - EXITDURATION;
            float fadeMultiplier = 1f;
            if (elapsed < ENTERDURATION)
            {
                fadeMultiplier = Mathf.Clamp01(elapsed / ENTERDURATION);
            }
            else if (elapsed > exitStart)
            {
                fadeMultiplier = Mathf.Clamp01(1f - (elapsed - exitStart) / EXITDURATION);
            }

            // 全屏红光以正弦脉冲节奏频闪，营造危险压迫感。
            float pulseWave = 0.5f + 0.5f * Mathf.Sin(elapsed * Mathf.PI * 2f * FLASHFREQUENCY - Mathf.PI * 0.5f);
            float redAlpha = Mathf.Lerp(0.18f, 0.92f, pulseWave) * fadeMultiplier;
            if (m_redFlashGroup != null)
            {
                m_redFlashGroup.alpha = redAlpha;
            }

            if (m_bannerGroup != null)
            {
                m_bannerGroup.alpha = fadeMultiplier;
            }

            if (View.RtBannerRoot != null)
            {
                float scale = 1f;
                if (elapsed < ENTERDURATION)
                {
                    float t = Mathf.Clamp01(elapsed / ENTERDURATION);
                    scale = Mathf.Lerp(1.18f, 1f, 1f - (1f - t) * (1f - t));
                }

                View.RtBannerRoot.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void RegisterUpdateLoop()
        {
            if (m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Register(this);
            m_isRegisteredToLoop = true;
        }

        private void UnregisterUpdateLoop()
        {
            if (!m_isRegisteredToLoop)
            {
                return;
            }

            GameLoop.Unregister(this);
            m_isRegisteredToLoop = false;
        }

        private static async UniTaskVoid CloseSelfAsync()
        {
            if (UIManager.Instance != null && UIManager.Instance.IsOpen(GameUI.BattleBossWarningUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.BattleBossWarningUI);
            }
        }
    }
}
