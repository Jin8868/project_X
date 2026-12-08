using UnityEngine;

namespace Game
{
    /// <summary>管理玩具城墙的血量、血条和积木受击颜色。</summary>
    public sealed class ToyBrickWall : MonoBehaviour
    {
        [SerializeField, Min(1)] private int m_maxHealth = 3; // 完整城墙能承受的伤害总量。
        [SerializeField] private SpriteRenderer m_bricks; // 两层积木共用的独立渲染器。
        [SerializeField] private Transform m_healthFill; // 左端为缩放原点的血条填充节点。
        [SerializeField] private Transform m_contactPoint; // 上层积木的受击挂点。
        private float m_flashUntil; // 恢复积木原色的时间。

        /// <summary>城墙当前的剩余血量。</summary>
        public int CurrentHealth { get; private set; }

        /// <summary>怪物拍击上层积木时的世界坐标。</summary>
        public Vector3 ContactPosition => m_contactPoint.position;

        private void Awake()
        {
            RestoreHealth();
        }

        /// <summary>恢复城墙血量、血条和积木颜色。</summary>
        public void RestoreHealth()
        {
            CurrentHealth = Mathf.Max(1, m_maxHealth);
            m_healthFill.localScale = Vector3.one;
            m_bricks.color = Color.white;
            m_flashUntil = 0f;
        }

        /// <summary>扣除伤害量，在城墙上显示一次受击闪红。</summary>
        /// <param name="amount">本次命中造成的正整数伤害。</param>
        public void TakeDamage(int amount)
        {
            if (amount <= 0 || CurrentHealth == 0)
            {
                return;
            }

            // 血量和血条在同一帧更新，连续命中会延长闪红。
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            m_healthFill.localScale = new Vector3((float)CurrentHealth / Mathf.Max(1, m_maxHealth), 1f, 1f);
            m_bricks.color = new Color(1f, 0.12f, 0.12f);
            m_flashUntil = Time.time + 0.16f;
        }

        private void Update()
        {
            if (m_flashUntil > 0f && Time.time >= m_flashUntil)
            {
                m_bricks.color = Color.white;
                m_flashUntil = 0f;
            }
        }
    }
}
