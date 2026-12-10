using Spine.Unity;
using UnityEngine;

namespace Game
{
    /// <summary>承载怪物骨架与独立的头顶血条。</summary>
    public sealed class ToyMonsterView : MonoBehaviour
    {
        [SerializeField] private SkeletonAnimation m_spine; // 仅负责动画的子节点。
        [SerializeField] private ToyHealthBar m_healthBar; // 与骨架同级的头顶血条。
        [SerializeField, Min(1)] private int m_maxHealth = 5; // 展示用的最大生命值。
        private int m_health; // 当前生命值。

        /// <summary>用于播放动作和读取命中挂点的骨架。</summary>
        public SkeletonAnimation Spine => m_spine;

        /// <summary>在每次入场前恢复生命值。</summary>
        public void RestoreHealth()
        {
            m_health = Mathf.Max(1, m_maxHealth);
            m_healthBar.SetRatio(1f);
        }

        /// <summary>按战斗逻辑层的当前血量与最大血量同步头顶血条显示（仅 Boss 单位启用血条）。</summary>
        /// <param name="currentHealth">当前逻辑生命值。</param>
        /// <param name="maxHealth">最大逻辑生命值。</param>
        /// <param name="showHealthBar">是否允许展示头顶血条（通常仅 Boss 为 true）。</param>
        public void SyncHealth(float currentHealth, float maxHealth, bool showHealthBar)
        {
            if (m_healthBar == null)
            {
                return;
            }

            float safeMax = Mathf.Max(1f, maxHealth);
            float ratio = Mathf.Clamp01(currentHealth / safeMax);
            bool shouldShowBar = showHealthBar && ratio > 0f;
            if (m_healthBar.gameObject.activeSelf != shouldShowBar)
            {
                m_healthBar.gameObject.SetActive(shouldShowBar);
            }

            if (shouldShowBar)
            {
                m_healthBar.SetRatio(ratio);
            }
        }

        /// <summary>在命中时扣血并更新头顶血条。</summary>
        /// <param name="amount">此次命中的伤害值。</param>
        public void TakeDamage(int amount)
        {
            m_health = Mathf.Max(0, m_health - Mathf.Max(0, amount));
            m_healthBar.SetRatio((float)m_health / Mathf.Max(1, m_maxHealth));
        }
    }
}
