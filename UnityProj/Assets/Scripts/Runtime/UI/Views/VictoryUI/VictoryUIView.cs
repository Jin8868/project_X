using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class VictoryUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private AlloyFramework.UI.UIAdButton m_adbtnDoubleReward;

        public AlloyFramework.UI.UIAdButton AdbtnDoubleReward => m_adbtnDoubleReward;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnReturn;

        public UnityEngine.UI.Button BtnReturn => m_btnReturn;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtRewardList;

        public UnityEngine.RectTransform RtRewardList => m_rtRewardList;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goRewardItemTemplate;

        public UnityEngine.GameObject GoRewardItemTemplate => m_goRewardItemTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpRewardTitle;

        public TMPro.TMP_Text TmpRewardTitle => m_tmpRewardTitle;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
