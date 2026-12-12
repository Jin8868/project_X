using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class DrawUIView
    {
        [SerializeField]
        private Image m_imgDraw1CostIcon; // 单抽按钮上的消耗货币/盲盒券图标。

        [SerializeField]
        private Image m_imgDraw10CostIcon; // 十连按钮上的消耗货币/盲盒券图标。

        [SerializeField]
        private TMP_Text m_tmpFreeDraw1Label; // 免费广告单抽按钮上的动态文案（含剩余次数）。

        [SerializeField]
        private TMP_Text m_tmpFreeDraw10Label; // 免费广告十连按钮上的动态文案（含累计进度）。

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
        /// 获取当前是否正处于单抽开盒演出或十连结算展示过程中。
        /// </summary>
        public bool IsPlayingReveal => m_activeReveal != null || m_hasTenResults;
    }
}
