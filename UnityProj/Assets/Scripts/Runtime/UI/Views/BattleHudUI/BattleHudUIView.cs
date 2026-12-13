using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class BattleHudUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgWallHpFill;

        public UnityEngine.UI.Image ImgWallHpFill => m_imgWallHpFill;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpWallHp;

        public TMPro.TMP_Text TmpWallHp => m_tmpWallHp;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnPause;

        public UnityEngine.UI.Button BtnPause => m_btnPause;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnSpeed;

        public UnityEngine.UI.Button BtnSpeed => m_btnSpeed;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSpeedLabel;

        public TMPro.TMP_Text TmpSpeedLabel => m_tmpSpeedLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgWaveProgressFill;

        public UnityEngine.UI.Image ImgWaveProgressFill => m_imgWaveProgressFill;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpRemainingCount;

        public TMPro.TMP_Text TmpRemainingCount => m_tmpRemainingCount;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpWaveTitle;

        public TMPro.TMP_Text TmpWaveTitle => m_tmpWaveTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goCountdownBanner;

        public UnityEngine.GameObject GoCountdownBanner => m_goCountdownBanner;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpCountdown;

        public TMPro.TMP_Text TmpCountdown => m_tmpCountdown;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
