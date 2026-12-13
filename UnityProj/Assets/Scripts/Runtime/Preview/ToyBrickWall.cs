using UnityEngine;

namespace Game
{
    /// <summary>控制玩具城墙的平铺宽度、耐久同步和受击闪色（耐久条表现已迁至 BattleHudUI）。</summary>
    public sealed class ToyBrickWall : MonoBehaviour
    {
        [SerializeField, Min(1)] private int m_maxHealth = 3; // 整段城墙的最大耐久。
        [SerializeField] private SpriteRenderer m_bricks; // 横向重复的积木模块。
        [SerializeField] private ToyHealthBar m_healthBar; // 历史世界空间耐久条（已迁移至 BattleHudUI，运行时保持隐藏）。
        [SerializeField] private Transform m_labelAnchor; // 历史耐久数字挂点（已迁移至 BattleHudUI，运行时保持隐藏）。
        [SerializeField] private Transform m_contactPoint; // 城墙上沿的默认接触点。
        private float m_flashUntil; // 恢复积木原色的时间。
        private float m_visibleWidth; // 上一次适配的可见宽度。

        /// <summary>城墙当前剩余耐久。</summary>
        public int CurrentHealth { get; private set; }

        /// <summary>城墙最大耐久。</summary>
        public int MaxHealth => m_maxHealth;

        /// <summary>面向怪物的城墙接触点。</summary>
        public Vector3 ContactPosition => m_contactPoint.position;

        private void Awake()
        {
            // 防线血条已统一迁移到 BattleHudUI，隐藏旧世界空间耐久条与数字挂点。
            if (m_healthBar != null)
            {
                m_healthBar.gameObject.SetActive(false);
            }

            if (m_labelAnchor != null)
            {
                m_labelAnchor.gameObject.SetActive(false);
            }

            RestoreHealth();
        }

        /// <summary>根据相机可见宽度重复墙块。</summary>
        /// <param name="width">城墙所在平面的可见世界宽度。</param>
        public void FitWidth(float width)
        {
            if (Mathf.Approximately(width, m_visibleWidth))
            {
                return;
            }

            // 墙面铺满视口。
            m_visibleWidth = width;
            m_bricks.size = new Vector2(width, m_bricks.size.y);
        }

        /// <summary>恢复城墙耐久和积木颜色。</summary>
        public void RestoreHealth()
        {
            CurrentHealth = Mathf.Max(1, m_maxHealth);
            m_bricks.color = Color.white;
            m_flashUntil = 0f;
        }

        /// <summary>同步战斗逻辑层的城墙生命值，并在受击时按需触发红色闪光反馈。</summary>
        /// <param name="currentHealth">当前逻辑血量。</param>
        /// <param name="maxHealth">最大逻辑血量。</param>
        /// <param name="flashOnDamage">本次同步是否触发受击闪红。</param>
        public void SyncHealth(float currentHealth, float maxHealth, bool flashOnDamage)
        {
            int roundedMax = Mathf.Max(1, Mathf.CeilToInt(maxHealth));
            int roundedCurrent = Mathf.Clamp(Mathf.CeilToInt(currentHealth), 0, roundedMax);
            m_maxHealth = roundedMax;
            CurrentHealth = roundedCurrent;
            if (flashOnDamage)
            {
                m_bricks.color = new Color(1f, 0.47f, 0.42f);
                m_flashUntil = Time.time + 0.14f;
            }
            else
            {
                m_bricks.color = Color.white;
                m_flashUntil = 0f;
            }
        }

        /// <summary>扣除伤害并短暂点亮受击的城墙。</summary>
        /// <param name="amount">命中造成的耐久损失。</param>
        public void TakeDamage(int amount)
        {
            if (amount <= 0 || CurrentHealth == 0)
            {
                return;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            m_bricks.color = new Color(1f, 0.47f, 0.42f);
            m_flashUntil = Time.time + 0.14f;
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
