using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class DrawUIView
    {
        private const float GUARANTEEMINVISIBLEPROGRESS = 0.0001f; // 保底进度低于该阈值时隐藏填充条。
        private const float GUARANTEEANCHORMINX = 0.020f; // 填充条嵌合外框凹槽的左端锚点。
        private const float GUARANTEEANCHORMAXX = 0.980f; // 填充条嵌合外框凹槽的右端锚点。
        private const float GUARANTEEANCHORMINY = 0.175f; // 填充条嵌合外框凹槽的底部锚点。
        private const float GUARANTEEANCHORMAXY = 0.825f; // 填充条嵌合外框凹槽的顶部锚点。
        private const float GUARANTEEMINCAPRATIO = 0.036f; // 九宫格左右小圆角不挤压所需的最小宽度占比。

        [SerializeField]
        private Image m_imgDraw1CostIcon; // 单抽按钮上的消耗货币/盲盒券图标。

        [SerializeField]
        private Image m_imgDraw10CostIcon; // 十连按钮上的消耗货币/盲盒券图标。

        [SerializeField]
        private TMP_Text m_tmpFreeDraw1Label; // 免费广告单抽按钮上的动态文案（含看视频次数）。

        [SerializeField]
        private TMP_Text m_tmpFreeDraw10Label; // 免费广告十连按钮上的动态文案（含看视频累计进度）。

        [SerializeField]
        private RectTransform m_showcaseRect; // 盲盒展示舞台容器，开盒期间整体居中突出显示。

        [SerializeField]
        private Image m_revealHoldBackdrop; // 开盒连续演出期间维持全屏纯黑背景的常驻遮罩。

        [SerializeField]
        private GameObject m_skipRevealOverlay; // 十连多次开盒期间显示的进度与跳过按钮容器。

        [SerializeField]
        private Button m_skipRevealButton; // 十连开盒期间一键跳至恭喜获得总览的按钮。

        [SerializeField]
        private TMP_Text m_revealStepCounter; // 十连连续开盒当前步数文案（如 1 / 10）。

        /// <summary>
        /// 获取单抽按钮上的消耗图标组件。
        /// </summary>
        public Image ImgDraw1CostIcon => m_imgDraw1CostIcon;

        /// <summary>
        /// 获取十连按钮上的消耗图标组件。
        /// </summary>
        public Image ImgDraw10CostIcon => m_imgDraw10CostIcon;

        /// <summary>
        /// 获取免费广告单抽按钮上的动态文本组件。
        /// </summary>
        public TMP_Text TmpFreeDraw1Label => m_tmpFreeDraw1Label;

        /// <summary>
        /// 获取免费广告十连按钮上的动态文本组件。
        /// </summary>
        public TMP_Text TmpFreeDraw10Label => m_tmpFreeDraw10Label;

        /// <summary>
        /// 获取十连开盒期间的跳过按钮组件。
        /// </summary>
        public Button SkipRevealButton => m_skipRevealButton;

        /// <summary>
        /// 获取当前是否正处于单抽开盒演出或结算总览展示过程中。
        /// </summary>
        public bool IsPlayingReveal => m_activeReveal != null || m_hasTenResults;

        /// <summary>
        /// 按百分比直接缩放九宫格保底填充条长度，使其圆角自然嵌合外框凹槽。
        /// </summary>
        /// <param name="progress">进度比例，范围 0~1。</param>
        public void SetGuaranteeProgress(float progress)
        {
            if (ImgGuaranteeFill == null)
            {
                return;
            }

            float clamped = Mathf.Clamp01(progress);
            bool isVisible = clamped > GUARANTEEMINVISIBLEPROGRESS;
            if (ImgGuaranteeFill.enabled != isVisible)
            {
                ImgGuaranteeFill.enabled = isVisible;
            }

            if (!isVisible)
            {
                return;
            }

            // 最低进度保留左右圆角最小宽度，随后随百分比线性延伸至右端凹槽边界。
            float minRightAnchor = Mathf.Min(GUARANTEEANCHORMAXX, GUARANTEEANCHORMINX + GUARANTEEMINCAPRATIO);
            float targetRightAnchor = Mathf.Lerp(minRightAnchor, GUARANTEEANCHORMAXX, clamped);
            RectTransform fillRect = ImgGuaranteeFill.rectTransform;
            fillRect.anchorMin = new Vector2(GUARANTEEANCHORMINX, GUARANTEEANCHORMINY);
            fillRect.anchorMax = new Vector2(targetRightAnchor, GUARANTEEANCHORMAXY);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
        }
    }
}
