using System;
using Game.RedDot;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 顶部货币栏的单个货币槽位表现组件，负责图标、数量、体力倒计时与加号点击转发。
    /// </summary>
    public sealed class CurrencySlotItem : MonoBehaviour
    {
        private const float PULSEDURATION = 0.16f; // 数值变化时轻缩放脉冲总时长（秒）。
        private const float PULSESCALE = 1.12f; // 数值变化时文本峰值缩放比例。
        private const float ICONCLEARANCELEFT = 58f; // 文本区左侧避让货币图标的边距（像素）。
        private const float TEXTRIGHTNOADD = 18f; // 无加号按钮时文本区右侧留白，保证数字居中（像素）。
        private const float TEXTRIGHTWITHADD = 62f; // 有加号按钮时文本区右侧避让加号边距（像素）。

        [SerializeField]
        private Image m_iconImage; // 货币图标图片组件。

        [SerializeField]
        private TMP_Text m_amountText; // 货币数量或体力比例文本。

        [SerializeField]
        private TMP_Text m_countdownText; // 体力自然恢复倒计时文本，非体力或满体力时隐藏。

        [SerializeField]
        private Button m_addButton; // 右侧加号按钮，仅在配置了补给档位时显示。

        [SerializeField]
        private Button m_slotButton; // 整条槽位点击按钮，可选用于快速触发补给或来源提示。

        [SerializeField]
        private LayoutElement m_layoutElement; // 用于按当前展示货币数量动态调整槽位宽度。

        [SerializeField]
        private RectTransform m_redDotMount; // 槽位右上角补给红点挂载点。

        private int m_currencyID; // 当前槽位绑定的货币配置 ID。
        private bool m_showAddButton; // 当前槽位是否显示右侧补给加号按钮。
        private float m_pulseElapsed = PULSEDURATION; // 当前脉冲动画已经过时间。
        private RedDotViewHandle m_redDotHandle; // 当前货币槽位挂载的补给红点视图句柄。

        /// <summary>
        /// 点击该槽位加号按钮时触发（参数：货币配置 ID）。
        /// </summary>
        public event Action<int> AddClicked;

        /// <summary>
        /// 点击该槽位主体区域时触发（参数：货币配置 ID）。
        /// </summary>
        public event Action<int> SlotClicked;

        /// <summary>
        /// 获取当前槽位绑定的货币配置 ID。
        /// </summary>
        public int CurrencyID => m_currencyID;

        /// <summary>
        /// 获取槽位右上角红点挂载点。
        /// </summary>
        public Transform RedDotMount => m_redDotMount;

        /// <summary>
        /// 绑定槽位目标货币、加号显隐与统一紧凑布局宽度。
        /// </summary>
        /// <param name="currencyID">货币配置 ID。</param>
        /// <param name="showAddButton">是否显示右侧加号按钮。</param>
        /// <param name="preferredWidth">同排货币槽位统一的紧凑宽度（像素）。</param>
        public void Bind(int currencyID, bool showAddButton, float preferredWidth)
        {
            m_currencyID = currencyID;
            m_showAddButton = showAddButton;
            if (m_addButton != null)
            {
                m_addButton.gameObject.SetActive(showAddButton);
            }

            if (m_layoutElement != null && preferredWidth > 0f)
            {
                m_layoutElement.minWidth = preferredWidth;
                m_layoutElement.preferredWidth = preferredWidth;
            }

            ApplyAmountTextInsets();
            SetCountdown(string.Empty, false);
            ResetPulse();
            RefreshRedDot(currencyID, showAddButton);
        }

        /// <summary>
        /// 主动解绑当前槽位的补给红点视图（在槽位回收到对象池或销毁时调用）。
        /// </summary>
        public void UnbindRedDot()
        {
            if (m_redDotHandle.IsValid)
            {
                GameRedDot.Instance.DeleteRedDotView(m_redDotHandle);
                m_redDotHandle = RedDotViewHandle.Invalid;
            }
        }

        /// <summary>
        /// 更新槽位展示的货币数量或体力比例文本。
        /// </summary>
        /// <param name="text">格式化后的展示文本。</param>
        /// <param name="playPulse">是否播放轻量缩放脉冲反馈。</param>
        public void SetAmountText(string text, bool playPulse)
        {
            if (m_amountText == null)
            {
                return;
            }

            m_amountText.text = text;
            if (playPulse)
            {
                m_pulseElapsed = 0f;
            }
        }

        /// <summary>
        /// 更新体力恢复倒计时文本与显隐状态。
        /// </summary>
        /// <param name="text">倒计时文本（如 08:42）。</param>
        /// <param name="isVisible">是否显示倒计时节点。</param>
        public void SetCountdown(string text, bool isVisible)
        {
            if (m_countdownText == null)
            {
                return;
            }

            if (m_countdownText.gameObject.activeSelf != isVisible)
            {
                m_countdownText.gameObject.SetActive(isVisible);
            }

            if (isVisible)
            {
                m_countdownText.text = text;
            }
        }

        /// <summary>
        /// 设置货币图标精灵；若使用兜底占位图标则按货币类型着色以便快速区分。
        /// </summary>
        /// <param name="sprite">图标精灵。</param>
        /// <param name="isFallback">是否为缺失资源兜底图。</param>
        public void SetIconSprite(Sprite sprite, bool isFallback)
        {
            if (m_iconImage == null)
            {
                return;
            }

            if (sprite != null)
            {
                m_iconImage.sprite = sprite;
            }

            m_iconImage.color = isFallback ? ResolveFallbackTint(m_currencyID) : Color.white;
        }

        private void Awake()
        {
            if (m_addButton != null)
            {
                m_addButton.onClick.AddListener(HandleAddButtonClicked);
            }

            if (m_slotButton != null)
            {
                m_slotButton.onClick.AddListener(HandleSlotButtonClicked);
            }
        }

        private void Update()
        {
            if (m_pulseElapsed >= PULSEDURATION || m_amountText == null)
            {
                return;
            }

            m_pulseElapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(m_pulseElapsed / PULSEDURATION);
            float wave = Mathf.Sin(progress * Mathf.PI);
            float scale = Mathf.Lerp(1f, PULSESCALE, wave);
            m_amountText.rectTransform.localScale = new Vector3(scale, scale, 1f);
            if (progress >= 1f)
            {
                m_amountText.rectTransform.localScale = Vector3.one;
            }
        }

        private void OnDestroy()
        {
            UnbindRedDot();

            if (m_addButton != null)
            {
                m_addButton.onClick.RemoveListener(HandleAddButtonClicked);
            }

            if (m_slotButton != null)
            {
                m_slotButton.onClick.RemoveListener(HandleSlotButtonClicked);
            }

            AddClicked = null;
            SlotClicked = null;
        }

        private void HandleAddButtonClicked()
        {
            AddClicked?.Invoke(m_currencyID);
        }

        private void HandleSlotButtonClicked()
        {
            SlotClicked?.Invoke(m_currencyID);
        }

        private void RefreshRedDot(int currencyID, bool showAddButton)
        {
            UnbindRedDot();
            if (!showAddButton)
            {
                return;
            }

            string redDotPath = RedDotPaths.GetCurrencySupplyPath(currencyID);
            if (string.IsNullOrEmpty(redDotPath))
            {
                return;
            }

            Transform mount = m_redDotMount != null ? m_redDotMount : transform.Find("RedDotMount");
            m_redDotHandle = GameRedDot.Instance.CreateRedDotView(redDotPath, mount, ERedDotStyle.Dot);
        }

        private void ApplyAmountTextInsets()
        {
            if (m_amountText == null)
            {
                return;
            }

            // 固定像素避让左侧图标与右侧加号；无加号时左右对称居中，保持统一等宽且不空荡。
            RectTransform textRect = m_amountText.rectTransform;
            float rightInset = m_showAddButton ? TEXTRIGHTWITHADD : TEXTRIGHTNOADD;
            textRect.offsetMin = new Vector2(ICONCLEARANCELEFT, textRect.offsetMin.y);
            textRect.offsetMax = new Vector2(-rightInset, textRect.offsetMax.y);
        }

        private void ResetPulse()
        {
            m_pulseElapsed = PULSEDURATION;
            if (m_amountText != null)
            {
                m_amountText.rectTransform.localScale = Vector3.one;
            }
        }

        private static Color ResolveFallbackTint(int currencyID)
        {
            switch (currencyID)
            {
                case GameDefine.ItemID.GEM:
                    return new Color(0.45f, 0.85f, 1f, 1f);
                case GameDefine.ItemID.STAMINA:
                    return new Color(0.45f, 0.95f, 0.55f, 1f);
                case GameDefine.ItemID.GEARPART:
                    return new Color(0.75f, 0.8f, 0.88f, 1f);
                case GameDefine.ItemID.GACHATICKET:
                    return new Color(1f, 0.65f, 0.95f, 1f);
                case GameDefine.ItemID.PURPLEFRAGMENT:
                    return new Color(0.76f, 0.52f, 1f, 1f);
                default:
                    return Color.white;
            }
        }
    }
}
