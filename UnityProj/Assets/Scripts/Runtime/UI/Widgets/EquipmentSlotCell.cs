using System;
using Game.Config;
using Game.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 装备主界面槽位与背包格子通用展示组件：统一控制品质框、装备图标、等级星标、已穿戴角标与紫装呼吸流光。
    /// </summary>
    public sealed class EquipmentSlotCell : MonoBehaviour
    {
        private const int MAXSTARCOUNT = 3; // 装备星级图标行最大星数上限。

        private static readonly Color m_emptyIconColor = new Color(1f, 1f, 1f, 0.28f); // 空槽位占位图标半透明色。
        private static readonly Color m_activeIconColor = Color.white; // 正常装备图标不透明色。

        private Button m_button; // 格子根部按钮。
        private Image m_frameImage; // 格子品质底框图片。
        private Image m_iconImage; // 中心装备图标图片。
        private TMP_Text m_levelText; // 底部纯等级文本。
        private GameObject m_equippedBadge; // 右上角已穿戴角标对象。
        private Image m_purpleGlowImage; // 紫装外围呼吸流光叠加图（运行时按需创建）。
        private GameObject m_starRowObject; // 图标顶部居中展示已激活星级的图片行。
        private Image[] m_starImages; // 星级行内复用的 3 颗星图标组件。
        private Transform m_redDotMount; // 右上角通用红点空挂点节点。
        private Sprite m_defaultPlaceholderIcon; // 槽位为空时显示的默认部位剪影图标。
        private int m_boundUid; // 当前绑定的装备实例 Uid（0 表示空槽）。
        private EEquipmentSlot m_boundSlot; // 所属装备槽位（用于空槽提示）。
        private bool m_isSlotCell; // true 表示上方 6 槽穿戴格，false 表示下方背包格。
        private bool m_isInitialized; // 是否已完成子节点缓存与事件挂载。

        /// <summary>
        /// 点击格子时触发（参数：绑定的装备 Uid；空槽为 0）。
        /// </summary>
        public event Action<int> Clicked;

        /// <summary>
        /// 获取当前格子绑定的装备 Uid（空槽返回 0）。
        /// </summary>
        public int BoundUid => m_boundUid;

        /// <summary>
        /// 获取当前格子右上角的空红点挂点 Transform（供 GameRedDot.Instance.CreateRedDotView 使用）。
        /// </summary>
        public Transform RedDotMount => m_redDotMount != null ? m_redDotMount : transform;

        /// <summary>
        /// 初始化格子引用的子节点组件与点击监听。
        /// </summary>
        /// <param name="isSlotCell">是否为上方 6 槽穿戴位。</param>
        /// <param name="slot">关联部位槽位。</param>
        public void Initialize(bool isSlotCell, EEquipmentSlot slot)
        {
            m_isSlotCell = isSlotCell;
            m_boundSlot = slot;
            if (m_isInitialized)
            {
                return;
            }

            m_button = GetComponent<Button>();
            m_frameImage = GetComponent<Image>();

            Transform iconTf = transform.Find("Icon");
            m_iconImage = iconTf != null ? iconTf.GetComponent<Image>() : null;
            if (m_iconImage != null)
            {
                m_defaultPlaceholderIcon = m_iconImage.sprite;
            }

            Transform levelTf = transform.Find("Level");
            m_levelText = levelTf != null ? levelTf.GetComponent<TMP_Text>() : null;

            Transform equippedTf = transform.Find("Equipped");
            m_equippedBadge = equippedTf != null ? equippedTf.gameObject : null;
            m_redDotMount = transform.Find("RedDotMount");

            CachePrefabStarRow();

            if (m_button != null)
            {
                m_button.onClick.AddListener(HandleClicked);
            }

            m_isInitialized = true;
        }

        /// <summary>
        /// 绑定真实装备快照并刷新品质底框、顶部图片星标、底部纯等级、已穿戴角标及紫装流光。
        /// </summary>
        /// <param name="snapshot">目标装备只读领域快照。</param>
        /// <param name="frameSprite">品质对应的底框精灵。</param>
        /// <param name="purpleGlowSprite">紫装外围流光贴图。</param>
        /// <param name="starSprite">已激活金色星图标精灵。</param>
        /// <param name="showEquippedBadge">是否显示右上角已穿戴角标。</param>
        public void BindEquipment(
            EquipmentItemSnapshot snapshot,
            Sprite frameSprite,
            Sprite purpleGlowSprite,
            Sprite starSprite,
            bool showEquippedBadge)
        {
            m_boundUid = snapshot.Uid;
            if (m_frameImage != null && frameSprite != null)
            {
                m_frameImage.sprite = frameSprite;
            }

            if (m_iconImage != null)
            {
                m_iconImage.enabled = true;
                m_iconImage.color = m_activeIconColor;
            }

            if (m_levelText != null)
            {
                m_levelText.gameObject.SetActive(true);
                m_levelText.text = $"Lv.{snapshot.Level}";
            }

            if (m_equippedBadge != null)
            {
                m_equippedBadge.SetActive(showEquippedBadge && snapshot.IsEquipped);
            }

            SetPurpleGlowActive(snapshot.Quality == EEquipmentQuality.Purple, purpleGlowSprite);
            SetActiveStars(snapshot.AscendTier, starSprite);
        }

        /// <summary>
        /// 将当前格子渲染为空槽状态（统一展示空白灰槽底图，不显示图标与内部文字，部位标题由格子上方独立文本展示）。
        /// </summary>
        /// <param name="emptyFrameSprite">灰色空槽底框精灵。</param>
        public void BindEmpty(Sprite emptyFrameSprite)
        {
            m_boundUid = 0;
            if (m_frameImage != null && emptyFrameSprite != null)
            {
                m_frameImage.sprite = emptyFrameSprite;
            }

            if (m_iconImage != null)
            {
                m_iconImage.enabled = false;
                m_iconImage.sprite = null;
            }

            if (m_levelText != null)
            {
                m_levelText.gameObject.SetActive(false);
            }

            if (m_equippedBadge != null)
            {
                m_equippedBadge.SetActive(false);
            }

            SetPurpleGlowActive(false, null);
            SetActiveStars(0, null);
        }

        /// <summary>
        /// 设置异步加载完成的装备图标精灵。
        /// </summary>
        /// <param name="expectedUid">发起加载时的装备 Uid，防止异步串图。</param>
        /// <param name="sprite">图标精灵。</param>
        public void ApplyLoadedIcon(int expectedUid, Sprite sprite)
        {
            if (m_boundUid != expectedUid || m_iconImage == null || sprite == null)
            {
                return;
            }

            m_iconImage.enabled = true;
            m_iconImage.sprite = sprite;
            m_iconImage.color = m_activeIconColor;
        }

        private void OnDestroy()
        {
            if (m_button != null)
            {
                m_button.onClick.RemoveListener(HandleClicked);
            }

            Clicked = null;
        }

        private void SetPurpleGlowActive(bool isActive, Sprite glowSprite)
        {
            if (!isActive || glowSprite == null)
            {
                if (m_purpleGlowImage != null)
                {
                    m_purpleGlowImage.gameObject.SetActive(false);
                }

                return;
            }

            if (m_purpleGlowImage == null)
            {
                GameObject glowObj = new GameObject("PurpleGlowOverlay", typeof(RectTransform), typeof(Image));
                glowObj.layer = gameObject.layer;
                RectTransform glowRect = (RectTransform)glowObj.transform;
                glowRect.SetParent(transform, false);
                // 严格收缩在紫色装备框外黑边之内，杜绝流光溢出装备框。
                glowRect.anchorMin = new Vector2(0.025f, 0.025f);
                glowRect.anchorMax = new Vector2(0.975f, 0.975f);
                glowRect.offsetMin = Vector2.zero;
                glowRect.offsetMax = Vector2.zero;
                glowRect.localScale = Vector3.one;
                glowRect.SetAsLastSibling();

                m_purpleGlowImage = glowObj.GetComponent<Image>();
                m_purpleGlowImage.raycastTarget = false;
                m_purpleGlowImage.preserveAspect = true;
                Material sharedFlowMaterial = PurpleGlowBreather.TryGetSharedFlowMaterial();
                if (sharedFlowMaterial != null)
                {
                    m_purpleGlowImage.material = sharedFlowMaterial;
                }

                glowObj.AddComponent<PurpleGlowBreather>();
            }

            m_purpleGlowImage.sprite = glowSprite;
            m_purpleGlowImage.color = Color.white;
            m_purpleGlowImage.gameObject.SetActive(true);
        }

        private void SetActiveStars(int ascendTier, Sprite starSprite)
        {
            if (m_starRowObject == null || m_starImages == null)
            {
                return;
            }

            int activeCount = Mathf.Clamp(ascendTier, 0, m_starImages.Length);
            if (activeCount <= 0)
            {
                m_starRowObject.SetActive(false);
                return;
            }

            m_starRowObject.SetActive(true);
            // 始终置顶于图标与紫装流光之上，使激活星清晰醒目地位于装备图标顶部。
            m_starRowObject.transform.SetAsLastSibling();

            for (int index = 0; index < m_starImages.Length; index++)
            {
                Image starImg = m_starImages[index];
                if (starImg == null)
                {
                    continue;
                }

                bool isVisible = index < activeCount;
                starImg.gameObject.SetActive(isVisible);
                if (isVisible)
                {
                    if (starSprite != null)
                    {
                        starImg.sprite = starSprite;
                    }

                    starImg.color = Color.white;
                }
            }
        }

        private void CachePrefabStarRow()
        {
            Transform rowTf = transform.Find("TopStarRow");
            if (rowTf == null)
            {
                return;
            }

            m_starRowObject = rowTf.gameObject;
            m_starImages = new Image[MAXSTARCOUNT];
            for (int index = 0; index < MAXSTARCOUNT; index++)
            {
                Transform starTf = rowTf.Find($"Star_{index + 1}");
                m_starImages[index] = starTf != null ? starTf.GetComponent<Image>() : null;
            }

            m_starRowObject.SetActive(false);
        }

        private void HandleClicked()
        {
            Clicked?.Invoke(m_boundUid);
        }
    }
}
