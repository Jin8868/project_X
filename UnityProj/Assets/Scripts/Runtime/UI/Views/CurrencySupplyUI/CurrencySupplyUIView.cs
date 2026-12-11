using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class CurrencySupplyUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBackdrop;

        public UnityEngine.UI.Button BtnBackdrop => m_btnBackdrop;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgCurrencyIcon;

        public UnityEngine.UI.Image ImgCurrencyIcon => m_imgCurrencyIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpBalance;

        public TMPro.TMP_Text TmpBalance => m_tmpBalance;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpTitle;

        public TMPro.TMP_Text TmpTitle => m_tmpTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtOfferList;

        public UnityEngine.RectTransform RtOfferList => m_rtOfferList;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goOfferItemTemplate;

        public UnityEngine.GameObject GoOfferItemTemplate => m_goOfferItemTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatusTip;

        public TMPro.TMP_Text TmpStatusTip => m_tmpStatusTip;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
