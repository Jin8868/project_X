using AlloyFramework.UI;

namespace Game.UI
{
    /// <summary>
    /// 七日登录签到界面视图。
    /// </summary>
    public sealed partial class SevenDayUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClaim;

        public UnityEngine.UI.Button BtnClaim => m_btnClaim;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goRewardItemTemplate;

        public UnityEngine.GameObject GoRewardItemTemplate => m_goRewardItemTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgTimelineFill;

        public UnityEngine.UI.Image ImgTimelineFill => m_imgTimelineFill;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtDayGrid;

        public UnityEngine.RectTransform RtDayGrid => m_rtDayGrid;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpClaimLabel;

        public TMPro.TMP_Text TmpClaimLabel => m_tmpClaimLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSubtitle;

        public TMPro.TMP_Text TmpSubtitle => m_tmpSubtitle;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
