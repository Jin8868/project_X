using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 命中/受击/死亡特效自管生命周期组件：从单一战斗时间源取时间推进，到期自动销毁，绝不阻塞逻辑层。
    /// </summary>
    public sealed class BattleFxPlayer : MonoBehaviour
    {
        private IBattleTimeSource m_timeSource; // 战斗单一时间源。
        private float m_remainingLifetime; // 剩余存活秒数。
        private bool m_isPlaying; // 是否已启动计时。

        /// <summary>
        /// 初始化特效播放时长并绑定战斗单一时间源。
        /// </summary>
        /// <param name="duration">特效持续秒数。</param>
        /// <param name="timeSource">战斗单一时间源（暂停与倍速同步）。</param>
        public void Play(float duration, IBattleTimeSource timeSource)
        {
            m_timeSource = timeSource;
            m_remainingLifetime = Mathf.Max(0.05f, duration);
            m_isPlaying = true;
        }

        private void Update()
        {
            if (!m_isPlaying)
            {
                return;
            }

            // 特效计时统一跟随战斗时间源，暂停时冻结、倍速时加速，到期自动自毁。
            float timeScale = m_timeSource != null ? m_timeSource.EffectiveTimeScale : 1f;
            if (timeScale <= 0f)
            {
                return;
            }

            m_remainingLifetime -= Time.deltaTime * timeScale;
            if (m_remainingLifetime <= 0f)
            {
                m_isPlaying = false;
                Destroy(gameObject);
            }
        }
    }
}
