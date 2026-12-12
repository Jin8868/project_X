using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 系统设置弹窗控制器，负责音乐/音效开关与音量滑条调节、30/60 帧率切换及隐私政策展示。
    /// </summary>
    public sealed class SettingsUIController : UIController<SettingsUIView>
    {
        private const string TOGGLEONLOCATION = "Atlas/UI/Common/Toggle_On"; // 开关开启态精灵地址。
        private const string TOGGLEOFFLOCATION = "Atlas/UI/Common/Toggle_Off"; // 开关关闭态精灵地址。

        private const string PRIVACYPOLICYTEXT =
            "本游戏仅在本地保存进度、道具与偏好设置，不主动收集与玩法无关的个人敏感信息。" +
            "激励视频广告由合作平台提供，你可在系统隐私设置中随时管理授权。"; // 隐私政策简要说明文案。

        private Sprite m_toggleOnSprite; // 缓存的开关开启精灵。
        private Sprite m_toggleOffSprite; // 缓存的开关关闭精灵。
        private bool m_isSubscribed; // 是否已订阅设置变更事件。
        private bool m_isPrivacyExpanded; // 隐私政策说明区当前是否展开。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            View.BtnMusicToggle?.onClick.AddListener(HandleMusicToggleClicked);
            View.BtnSfxToggle?.onClick.AddListener(HandleSfxToggleClicked);
            View.BtnFpsToggle?.onClick.AddListener(HandleFpsToggleClicked);
            View.BtnPrivacy?.onClick.AddListener(HandlePrivacyClicked);
            View.SliderMusicVolume?.onValueChanged.AddListener(HandleMusicVolumeChanged);
            View.SliderSfxVolume?.onValueChanged.AddListener(HandleSfxVolumeChanged);
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await EnsureToggleSpritesLoadedAsync(cancellationToken);
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(UIEmptyData data)
        {
            m_isPrivacyExpanded = false;
            SubscribeModel();
            RefreshStaticLabels();
            SetStatusTip(string.Empty);
            RefreshView();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            SubscribeModel();
            RefreshView();
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 打开动画执行完成后调用。
        protected override void OnEndOpenAnimation()
        {
        }

        // 界面完成打开并可以交互后调用。
        protected override void OnOpen()
        {
        }

        // 界面被更高层界面暂停时调用。
        protected override void OnPause()
        {
        }

        // 界面从暂停状态恢复时调用。
        protected override void OnResume()
        {
            RefreshView();
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            UnsubscribeModel();
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 关闭动画执行完成后调用。
        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时调用。
        protected override void OnDispose()
        {
            UnsubscribeModel();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnMusicToggle?.onClick.RemoveListener(HandleMusicToggleClicked);
            View.BtnSfxToggle?.onClick.RemoveListener(HandleSfxToggleClicked);
            View.BtnFpsToggle?.onClick.RemoveListener(HandleFpsToggleClicked);
            View.BtnPrivacy?.onClick.RemoveListener(HandlePrivacyClicked);
            View.SliderMusicVolume?.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            View.SliderSfxVolume?.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
        }

        private async UniTask EnsureToggleSpritesLoadedAsync(CancellationToken cancellationToken)
        {
            if (m_toggleOnSprite == null)
            {
                m_toggleOnSprite = await CurrencyIconCache.TryLoadSpriteAsync(TOGGLEONLOCATION, cancellationToken);
            }

            if (m_toggleOffSprite == null)
            {
                m_toggleOffSprite = await CurrencyIconCache.TryLoadSpriteAsync(TOGGLEOFFLOCATION, cancellationToken);
            }
        }

        private void SubscribeModel()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().SettingsChanged += HandleSettingsChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModel()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().SettingsChanged -= HandleSettingsChanged;
            m_isSubscribed = false;
        }

        private void RefreshStaticLabels()
        {
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = "系统设置";
            }

            if (View.TmpPrivacyContent != null)
            {
                View.TmpPrivacyContent.text = PRIVACYPOLICYTEXT;
            }

            if (View.TmpVersion != null)
            {
                View.TmpVersion.text = $"版本 v{Application.version}";
            }
        }

        private void RefreshView()
        {
            if (ModelManager.Instance == null || View == null)
            {
                return;
            }

            SettingsModel settings = ModelManager.Instance.Get<SettingsModel>();

            // 刷新音乐、音效滑条与开关联动显示。
            ApplyToggleVisual(View.ImgMusicToggle, settings.IsMusicEnabled);
            View.SliderMusicVolume?.SetValueWithoutNotify(settings.EffectiveMusicVolume);

            ApplyToggleVisual(View.ImgSfxToggle, settings.IsSfxEnabled);
            View.SliderSfxVolume?.SetValueWithoutNotify(settings.EffectiveSfxVolume);

            // 刷新高刷新率开关与当前档位文本。
            ApplyToggleVisual(View.ImgFpsToggle, settings.IsHighFrameRate);
            if (View.TmpFpsState != null)
            {
                View.TmpFpsState.text = settings.IsHighFrameRate ? "60 FPS" : "30 FPS";
            }

            // 刷新隐私说明区展开状态。
            if (View.GoPrivacyPanel != null)
            {
                View.GoPrivacyPanel.SetActive(m_isPrivacyExpanded);
            }

            if (View.TmpPrivacyButtonLabel != null)
            {
                View.TmpPrivacyButtonLabel.text = m_isPrivacyExpanded ? "收起隐私政策" : "隐私政策";
            }
        }

        private void ApplyToggleVisual(Image toggleImage, bool isOn)
        {
            if (toggleImage == null)
            {
                return;
            }

            Sprite targetSprite = isOn ? m_toggleOnSprite : m_toggleOffSprite;
            if (targetSprite != null)
            {
                toggleImage.sprite = targetSprite;
            }
        }

        private void SetStatusTip(string message)
        {
            if (View == null || View.TmpStatusTip == null)
            {
                return;
            }

            bool hasMessage = !string.IsNullOrEmpty(message);
            View.TmpStatusTip.gameObject.SetActive(hasMessage);
            if (hasMessage)
            {
                View.TmpStatusTip.text = message;
            }
        }

        private void HandleSettingsChanged()
        {
            RefreshView();
        }

        private void HandleMusicToggleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().ToggleMusic();
            SetStatusTip(string.Empty);
            RefreshView();
        }

        private void HandleMusicVolumeChanged(float value)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().SetMusicVolume(value);
            SetStatusTip(string.Empty);
        }

        private void HandleSfxToggleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().ToggleSfx();
            SetStatusTip(string.Empty);
            RefreshView();
        }

        private void HandleSfxVolumeChanged(float value)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SettingsModel>().SetSfxVolume(value);
            SetStatusTip(string.Empty);
        }

        private void HandleFpsToggleClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            int nextFps = ModelManager.Instance.Get<SettingsModel>().ToggleFrameRate();
            SetStatusTip($"目标刷新率已切换为 {nextFps} FPS");
            RefreshView();
        }

        private void HandlePrivacyClicked()
        {
            m_isPrivacyExpanded = !m_isPrivacyExpanded;
            RefreshView();
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }
    }
}
