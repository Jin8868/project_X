using AlloyFramework.UI;

namespace Game.UI
{
    /// <summary>
    /// 10 格幸运转盘界面视图。
    /// </summary>
    public sealed partial class WheelUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtPointer;

        public UnityEngine.RectTransform RtPointer => m_rtPointer;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtWheelDisc;

        public UnityEngine.RectTransform RtWheelDisc => m_rtWheelDisc;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtSlotContainer;

        public UnityEngine.RectTransform RtSlotContainer => m_rtSlotContainer;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private AlloyFramework.UI.UIAdButton m_adbtnAdSpin;

        public AlloyFramework.UI.UIAdButton AdbtnAdSpin => m_adbtnAdSpin;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpAdSpinLabel;

        public TMPro.TMP_Text TmpAdSpinLabel => m_tmpAdSpinLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnFreeSpin;

        public UnityEngine.UI.Button BtnFreeSpin => m_btnFreeSpin;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpFreeSpinLabel;

        public TMPro.TMP_Text TmpFreeSpinLabel => m_tmpFreeSpinLabel;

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
