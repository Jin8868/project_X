using System;
using System.Threading;
using AlloyFramework.Audio;
using AlloyFramework.UI;
using UnityEngine;

namespace Game.UI
{
    /// <summary>已结算的单次抽取结果对应的演出类型。</summary>
    public enum EDrawRevealResult
    {
        Item,
        Green,
        Blue,
        Purple
    }

    public sealed partial class DrawUIView
    {
        [SerializeField] private AudioSource m_revealAudio; // 跟随界面启停的二维音源。
        [SerializeField] private AudioClip m_boxRattle; // 开盒前纸盒晃动的声音。
        [SerializeField] private AudioClip m_itemSound; // 普通道具弹出时的拾取音。
        [SerializeField] private AudioClip m_greenSound; // 绿色装备的两音提示。
        [SerializeField] private AudioClip m_blueSound; // 蓝色装备的三音提示。
        [SerializeField] private AudioClip m_purpleSound; // 紫色装备的和声音阶。
        private AnimationClip m_activeReveal; // 本次演出取消时用于恢复待机姿态的片段。
        private bool m_isClosingReveal; // 关闭过程中阻止完成回调启动下一段。
        private Action<Exception> m_revealCompleted; // 当前演出结束时通知结算界面的回调。

        private bool CanStartReveal =>
            isActiveAndEnabled && m_activeReveal == null && !m_isClosingReveal && !m_hasTenResults;

        /// <summary>根据已结算的结果播放一次开盒演出，可在完成回调中继续展示下一份奖励。</summary>
        /// <param name="result">道具或装备品质。</param>
        /// <param name="rewardIcon">实际获得的道具或装备图标。</param>
        /// <param name="onCompleted">演出结束回调，成功时参数为空，取消或出错时传入异常。</param>
        /// <param name="cancellationToken">用于取消本次演出的令牌。</param>
        /// <param name="count">本次获得的数量，普通道具将显示该数值。</param>
        /// <returns>已接收播放请求时返回真；界面未激活或上一段演出尚未结束时返回假。</returns>
        /// <exception cref="ArgumentOutOfRangeException">结果类型不受支持或数量小于一。</exception>
        /// <exception cref="ArgumentNullException">缺少奖励图标。</exception>
        /// <exception cref="InvalidOperationException">预制体缺少对应品质的动效。</exception>
        /// <exception cref="OperationCanceledException">开始前令牌已经取消。</exception>
        public bool TryPlayDrawResult(
            EDrawRevealResult result,
            Sprite rewardIcon,
            Action<Exception> onCompleted = null,
            CancellationToken cancellationToken = default,
            int count = 1)
        {
            // 同一个播放器一次只展示一项，防止后到的结果改写正在展示的图标。
            if (!CanStartReveal)
            {
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var reward = new DrawRevealItem(result, rewardIcon, count);
            ValidateRevealItem(reward);
            StartReveal(reward, onCompleted, cancellationToken);
            return true;
        }

        private static void ValidateRevealItem(DrawRevealItem reward)
        {
            // 道具与装备都必须携带真实图标，禁止缺失数据时展示预览图。
            if ((uint)reward.Result > (uint)EDrawRevealResult.Purple || reward.Count < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(reward), "奖励类型无效或数量小于一。");
            }

            if (reward.Icon == null)
            {
                throw new ArgumentNullException(nameof(reward.Icon));
            }
        }

        private void StartReveal(
            DrawRevealItem reward,
            Action<Exception> onCompleted,
            CancellationToken cancellationToken)
        {
            // 图标和数量来自结算，品质着色、帧事件和时间推进由框架播放器负责。
            string key = GetRevealKey(reward.Result);
            var player = GetComponent<UIAnimationPlayer>();
            foreach (var definition in player.Animations)
            {
                if (definition.Key != key)
                {
                    continue;
                }

                m_activeReveal = definition.Clip;
                m_revealCompleted = onCompleted;
                if (reward.Result == EDrawRevealResult.Item)
                {
                    ImgRevealItem.overrideSprite = reward.Icon;
                    TmpRevealCount.text = FormatItemCount(reward.Count);
                }
                else
                {
                    ImgRevealEquipment.overrideSprite = reward.Icon;
                }

                Play(key, HandleRevealCompleted, cancellationToken);
                return;
            }

            throw new InvalidOperationException($"DrawUI 未配置动效 {key}。");
        }

        private static string FormatItemCount(int count)
        {
            return $"×{count}";
        }

        internal void PlayRevealSound(UIAnimationEventContext context)
        {
            // 帧事件跟随实际采样时间，低帧率下也能对齐揭晓。
            AudioClip impact = GetImpactSound(context.AnimationKey);
            if (impact == null || m_revealAudio == null)
            {
                return;
            }

            AudioClip cue;
            if (context.EventKey == UIAnimationEventKeys.START)
            {
                m_revealAudio.Stop();
                cue = m_boxRattle;
            }
            else if (context.EventKey == UIAnimationEventKeys.IMPACT)
            {
                cue = impact;
            }
            else
            {
                return;
            }

            AudioManager audio = AudioManager.Instance;
            float volume = audio != null ? audio.GetMasterVolume() * audio.GetSFXVolume() : 1f;
            m_revealAudio.PlayOneShot(cue, volume);
        }

        internal void CancelDrawResult()
        {
            if (m_activeReveal != null)
            {
                // 关闭界面属于取消，回调不应把它当成正常揭晓完成并继续播放下一项。
                m_isClosingReveal = true;
                try
                {
                    GetComponent<UIAnimationPlayer>().Stop(EUIAnimationStopMode.SampleStart);
                }
                finally
                {
                    m_isClosingReveal = false;
                }
            }

            ResetRevealSequence();
            if (m_revealAudio != null)
            {
                m_revealAudio.Stop();
            }
        }

        private static string GetRevealKey(EDrawRevealResult result)
        {
            switch (result)
            {
                case EDrawRevealResult.Item: return AnimationKeys.ANIMATION1;
                case EDrawRevealResult.Green: return AnimationKeys.ANIMATION2;
                case EDrawRevealResult.Blue: return AnimationKeys.ANIMATION3;
                case EDrawRevealResult.Purple: return AnimationKeys.ANIMATION4;
                default: throw new ArgumentOutOfRangeException(nameof(result));
            }
        }

        private AudioClip GetImpactSound(string animationKey)
        {
            switch (animationKey)
            {
                case AnimationKeys.ANIMATION1: return m_itemSound;
                case AnimationKeys.ANIMATION2: return m_greenSound;
                case AnimationKeys.ANIMATION3: return m_blueSound;
                case AnimationKeys.ANIMATION4: return m_purpleSound;
                default: return null;
            }
        }

        private void HandleRevealCompleted(Exception error)
        {
            // 框架取消时会保留当前姿态，先复位再允许回调启动下一段。
            if (error != null && this != null && m_activeReveal != null)
            {
                m_activeReveal.SampleAnimation(gameObject, 0f);
                if (m_revealAudio != null)
                {
                    m_revealAudio.Stop();
                }
            }

            if (this != null)
            {
                if (ImgRevealEquipment != null)
                {
                    ImgRevealEquipment.overrideSprite = null;
                }

                if (ImgRevealItem != null)
                {
                    ImgRevealItem.overrideSprite = null;
                }

                if (TmpRevealCount != null)
                {
                    TmpRevealCount.text = string.Empty;
                }
            }

            var completed = m_revealCompleted;
            m_revealCompleted = null;
            m_activeReveal = null;
            completed?.Invoke(m_isClosingReveal ? new OperationCanceledException() : error);
        }
    }
}
