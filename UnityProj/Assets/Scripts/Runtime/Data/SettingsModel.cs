using System;
using AlloyFramework;
using AlloyFramework.Audio;
using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 系统设置业务模型，负责管理背景音乐/音效开关与连续音量、目标帧率并同步至 AudioManager 与本地存档。
    /// </summary>
    public sealed class SettingsModel : ModelBase
    {
        private const int LOWFRAMERATE = 30; // 省电档目标帧率。
        private const int HIGHFRAMERATE = 60; // 流畅档目标帧率。
        private const float VOLUMEEPSILON = 0.001f; // 判定音量是否为静音或发生变化的阈值。

        /// <summary>
        /// 任意系统设置项（音乐、音效、帧率）变更后触发。
        /// </summary>
        public event Action SettingsChanged;

        /// <summary>
        /// 获取背景音乐是否已开启。
        /// </summary>
        public bool IsMusicEnabled => GetSaveModel().Data.MusicEnabled;

        /// <summary>
        /// 获取背景音乐当前生效音量（关闭时返回 0）。
        /// </summary>
        public float EffectiveMusicVolume
        {
            get
            {
                PlayerSaveData save = GetSaveModel().Data;
                return save.MusicEnabled ? Mathf.Clamp01(save.MusicVolume) : 0f;
            }
        }

        /// <summary>
        /// 获取游戏音效是否已开启。
        /// </summary>
        public bool IsSfxEnabled => GetSaveModel().Data.SfxEnabled;

        /// <summary>
        /// 获取游戏音效当前生效音量（关闭时返回 0）。
        /// </summary>
        public float EffectiveSfxVolume
        {
            get
            {
                PlayerSaveData save = GetSaveModel().Data;
                return save.SfxEnabled ? Mathf.Clamp01(save.SfxVolume) : 0f;
            }
        }

        /// <summary>
        /// 获取当前目标渲染帧率（30 或 60）。
        /// </summary>
        public int TargetFrameRate
        {
            get
            {
                int saved = GetSaveModel().Data.TargetFrameRate;
                return saved == LOWFRAMERATE ? LOWFRAMERATE : HIGHFRAMERATE;
            }
        }

        /// <summary>
        /// 获取当前是否处于高帧率模式（60 FPS）。
        /// </summary>
        public bool IsHighFrameRate => TargetFrameRate >= HIGHFRAMERATE;

        /// <summary>
        /// 将存档中的音量与帧率配置立即应用到运行时 AudioManager 与 Application.targetFrameRate。
        /// </summary>
        public void ApplySavedSettings()
        {
            PlayerSaveData save = GetSaveModel().Data;
            float musicVolume = save.MusicEnabled ? Mathf.Clamp01(save.MusicVolume) : 0f;
            float sfxVolume = save.SfxEnabled ? Mathf.Clamp01(save.SfxVolume) : 0f;
            ApplyAudioSettings(musicVolume, sfxVolume);
            ApplyFrameRateSetting(save.TargetFrameRate);
        }

        /// <summary>
        /// 设置背景音乐开关状态并持久化存档（开启时若原音量为 0 则自动恢复至 1.0）。
        /// </summary>
        /// <param name="enabled">是否开启背景音乐。</param>
        public void SetMusicEnabled(bool enabled)
        {
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            if (save.MusicEnabled == enabled)
            {
                return;
            }

            save.MusicEnabled = enabled;
            if (enabled && save.MusicVolume <= VOLUMEEPSILON)
            {
                save.MusicVolume = 1f;
            }

            ApplySavedSettings();
            saveModel.RequestSave();
            SettingsChanged?.Invoke();
        }

        /// <summary>
        /// 设置背景音乐连续音量（0~1）并自动联动开关状态。
        /// </summary>
        /// <param name="volume">目标背景音乐音量。</param>
        public void SetMusicVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            bool nextEnabled = clamped > VOLUMEEPSILON;
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            if (Mathf.Abs(save.MusicVolume - clamped) <= VOLUMEEPSILON && save.MusicEnabled == nextEnabled)
            {
                return;
            }

            save.MusicVolume = clamped;
            save.MusicEnabled = nextEnabled;
            ApplySavedSettings();
            saveModel.RequestSave();
            SettingsChanged?.Invoke();
        }

        /// <summary>
        /// 切换背景音乐开关状态。
        /// </summary>
        /// <returns>切换后的最新开启状态。</returns>
        public bool ToggleMusic()
        {
            bool nextState = !IsMusicEnabled;
            SetMusicEnabled(nextState);
            return nextState;
        }

        /// <summary>
        /// 设置游戏音效开关状态并持久化存档（开启时若原音量为 0 则自动恢复至 1.0）。
        /// </summary>
        /// <param name="enabled">是否开启游戏音效。</param>
        public void SetSfxEnabled(bool enabled)
        {
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            if (save.SfxEnabled == enabled)
            {
                return;
            }

            save.SfxEnabled = enabled;
            if (enabled && save.SfxVolume <= VOLUMEEPSILON)
            {
                save.SfxVolume = 1f;
            }

            ApplySavedSettings();
            saveModel.RequestSave();
            SettingsChanged?.Invoke();
        }

        /// <summary>
        /// 设置游戏音效连续音量（0~1）并自动联动开关状态。
        /// </summary>
        /// <param name="volume">目标游戏音效音量。</param>
        public void SetSfxVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            bool nextEnabled = clamped > VOLUMEEPSILON;
            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            if (Mathf.Abs(save.SfxVolume - clamped) <= VOLUMEEPSILON && save.SfxEnabled == nextEnabled)
            {
                return;
            }

            save.SfxVolume = clamped;
            save.SfxEnabled = nextEnabled;
            ApplySavedSettings();
            saveModel.RequestSave();
            SettingsChanged?.Invoke();
        }

        /// <summary>
        /// 切换游戏音效开关状态。
        /// </summary>
        /// <returns>切换后的最新开启状态。</returns>
        public bool ToggleSfx()
        {
            bool nextState = !IsSfxEnabled;
            SetSfxEnabled(nextState);
            return nextState;
        }

        /// <summary>
        /// 设置目标渲染帧率（支持 30 与 60 档位）并持久化存档。
        /// </summary>
        /// <param name="targetFrameRate">目标帧率值。</param>
        public void SetTargetFrameRate(int targetFrameRate)
        {
            int normalized = targetFrameRate <= LOWFRAMERATE ? LOWFRAMERATE : HIGHFRAMERATE;
            PlayerSaveModel saveModel = GetSaveModel();
            if (saveModel.Data.TargetFrameRate == normalized)
            {
                return;
            }

            saveModel.Data.TargetFrameRate = normalized;
            ApplyFrameRateSetting(normalized);
            saveModel.RequestSave();
            SettingsChanged?.Invoke();
        }

        /// <summary>
        /// 在 60 FPS 与 30 FPS 之间切换目标渲染帧率。
        /// </summary>
        /// <returns>切换后的最新目标帧率。</returns>
        public int ToggleFrameRate()
        {
            int nextFps = IsHighFrameRate ? LOWFRAMERATE : HIGHFRAMERATE;
            SetTargetFrameRate(nextFps);
            return nextFps;
        }

        protected override void OnDispose()
        {
            SettingsChanged = null;
        }

        private static void ApplyAudioSettings(float musicVolume, float sfxVolume)
        {
            if (AudioManager.Instance == null)
            {
                return;
            }

            AudioManager.Instance.SetBGMVolume(Mathf.Clamp01(musicVolume));
            AudioManager.Instance.SetSFXVolume(Mathf.Clamp01(sfxVolume));
        }

        private static void ApplyFrameRateSetting(int targetFrameRate)
        {
            int normalized = targetFrameRate <= LOWFRAMERATE ? LOWFRAMERATE : HIGHFRAMERATE;
            Application.targetFrameRate = normalized;
        }

        private static PlayerSaveModel GetSaveModel()
        {
            return ModelManager.Instance.Get<PlayerSaveModel>();
        }
    }
}
