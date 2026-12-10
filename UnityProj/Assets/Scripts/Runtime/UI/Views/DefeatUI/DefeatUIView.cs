using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class DefeatUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnReturn;

        public UnityEngine.UI.Button BtnReturn => m_btnReturn;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnRevive;

        public UnityEngine.UI.Button BtnRevive => m_btnRevive;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpReviveLabel;

        public TMPro.TMP_Text TmpReviveLabel => m_tmpReviveLabel;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
