using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class RewardPopupUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBackdrop;

        public UnityEngine.UI.Button BtnBackdrop => m_btnBackdrop;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnConfirm;

        public UnityEngine.UI.Button BtnConfirm => m_btnConfirm;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpConfirmLabel;

        public TMPro.TMP_Text TmpConfirmLabel => m_tmpConfirmLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpTitle;

        public TMPro.TMP_Text TmpTitle => m_tmpTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtRewardGrid;

        public UnityEngine.RectTransform RtRewardGrid => m_rtRewardGrid;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goRewardCardTemplate;

        public UnityEngine.GameObject GoRewardCardTemplate => m_goRewardCardTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtSunburst;

        public UnityEngine.RectTransform RtSunburst => m_rtSunburst;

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
