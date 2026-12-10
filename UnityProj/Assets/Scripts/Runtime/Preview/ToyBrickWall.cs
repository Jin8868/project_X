using UnityEngine;

namespace Game
{
    /// <summary>控制玩具城墙的平铺宽度、耐久显示和受击闪色。</summary>
    public sealed class ToyBrickWall : MonoBehaviour
    {
        [SerializeField, Min(1)] private int m_maxHealth = 3; // 整段城墙的最大耐久。
        [SerializeField] private SpriteRenderer m_bricks; // 横向重复的积木模块。
        [SerializeField] private ToyHealthBar m_healthBar; // 贴着墙下沿的耐久条。
        [SerializeField] private Transform m_labelAnchor; // 耐久数字的右对齐位置。
        [SerializeField] private Transform m_contactPoint; // 城墙上沿的默认接触点。
        private TextMesh m_label; // 右侧心形标记和数字。
        private TextMesh m_labelShadow; // 文字在亮色积木上的深色衬底。
        private float m_flashUntil; // 恢复积木原色的时间。
        private float m_visibleWidth; // 上一次适配的可见宽度。

        /// <summary>城墙当前剩余耐久。</summary>
        public int CurrentHealth { get; private set; }

        /// <summary>面向怪物的城墙接触点。</summary>
        public Vector3 ContactPosition => m_contactPoint.position;

        private void Awake()
        {
            // 数字用独立排序层覆盖墙面，采用右端对齐以稳定不同位数的显示位置。
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_labelShadow = CreateLabel(font, "Shadow", new Vector3(0.018f, -0.018f, 0f), 10);
            m_labelShadow.color = new Color(0.14f, 0.08f, 0.18f);
            m_label = CreateLabel(font, "Value", Vector3.zero, 11);
            RestoreHealth();
        }

        private TextMesh CreateLabel(Font font, string objectName, Vector3 offset, int order)
        {
            GameObject item = new GameObject(objectName);
            item.transform.SetParent(m_labelAnchor, false);
            item.transform.localPosition = offset;
            TextMesh label = item.AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 48;
            label.characterSize = 0.064f;
            label.richText = true;
            label.anchor = TextAnchor.MiddleRight;
            label.fontStyle = FontStyle.Bold;
            MeshRenderer mesh = item.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = font.material;
            mesh.sortingOrder = order;
            return label;
        }

        /// <summary>根据相机可见宽度重复墙块并居中排列耐久条。</summary>
        /// <param name="width">城墙所在平面的可见世界宽度。</param>
        public void FitWidth(float width)
        {
            if (Mathf.Approximately(width, m_visibleWidth))
            {
                return;
            }

            // 墙面铺满视口，耐久条在宽屏下仍集中于可玩的区域。
            m_visibleWidth = width;
            m_bricks.size = new Vector2(width, m_bricks.size.y);
            float meterWidth = Mathf.Min(8.4f, width * 0.64f);
            m_healthBar.SetWidth(meterWidth);
            m_labelAnchor.localPosition = new Vector3(meterWidth * 0.5f, 0.34f, 0f);
        }

        /// <summary>恢复城墙耐久和积木颜色。</summary>
        public void RestoreHealth()
        {
            CurrentHealth = Mathf.Max(1, m_maxHealth);
            RefreshMeter();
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
            RefreshMeter();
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
            RefreshMeter();
            m_bricks.color = new Color(1f, 0.47f, 0.42f);
            m_flashUntil = Time.time + 0.14f;
        }

        private void RefreshMeter()
        {
            m_healthBar.SetRatio((float)CurrentHealth / Mathf.Max(1, m_maxHealth));
            m_label.text = $"<color=#70ef66>♥</color> {CurrentHealth}";
            m_labelShadow.text = $"♥ {CurrentHealth}";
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
