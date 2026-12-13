using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class BattleBossWarningUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgRedFlash;

        public UnityEngine.UI.Image ImgRedFlash => m_imgRedFlash;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtBannerRoot;

        public UnityEngine.RectTransform RtBannerRoot => m_rtBannerRoot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpBossName;

        public TMPro.TMP_Text TmpBossName => m_tmpBossName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpWarningTitle;

        public TMPro.TMP_Text TmpWarningTitle => m_tmpWarningTitle;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
