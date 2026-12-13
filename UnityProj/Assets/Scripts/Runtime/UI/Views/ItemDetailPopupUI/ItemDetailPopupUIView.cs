using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class ItemDetailPopupUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBackdrop;

        public UnityEngine.UI.Button BtnBackdrop => m_btnBackdrop;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgIcon;

        public UnityEngine.UI.Image ImgIcon => m_imgIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgPurpleGlow;

        public UnityEngine.UI.Image ImgPurpleGlow => m_imgPurpleGlow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgQualityFrame;

        public UnityEngine.UI.Image ImgQualityFrame => m_imgQualityFrame;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpCategory;

        public TMPro.TMP_Text TmpCategory => m_tmpCategory;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpLevelAndStars;

        public TMPro.TMP_Text TmpLevelAndStars => m_tmpLevelAndStars;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpName;

        public TMPro.TMP_Text TmpName => m_tmpName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goDescBox;

        public UnityEngine.GameObject GoDescBox => m_goDescBox;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDescLock;

        public UnityEngine.UI.Image ImgDescLock => m_imgDescLock;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDesc;

        public TMPro.TMP_Text TmpDesc => m_tmpDesc;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goStatBox;

        public UnityEngine.GameObject GoStatBox => m_goStatBox;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat1Name;

        public TMPro.TMP_Text TmpStat1Name => m_tmpStat1Name;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat1Value;

        public TMPro.TMP_Text TmpStat1Value => m_tmpStat1Value;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goStatRow2;

        public UnityEngine.GameObject GoStatRow2 => m_goStatRow2;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgStat2Lock;

        public UnityEngine.UI.Image ImgStat2Lock => m_imgStat2Lock;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat2Name;

        public TMPro.TMP_Text TmpStat2Name => m_tmpStat2Name;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat2Value;

        public TMPro.TMP_Text TmpStat2Value => m_tmpStat2Value;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goStatRow3;

        public UnityEngine.GameObject GoStatRow3 => m_goStatRow3;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgStat3Lock;

        public UnityEngine.UI.Image ImgStat3Lock => m_imgStat3Lock;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat3Name;

        public TMPro.TMP_Text TmpStat3Name => m_tmpStat3Name;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStat3Value;

        public TMPro.TMP_Text TmpStat3Value => m_tmpStat3Value;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goWeaponTraitBox;

        public UnityEngine.GameObject GoWeaponTraitBox => m_goWeaponTraitBox;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpWeaponTrait;

        public TMPro.TMP_Text TmpWeaponTrait => m_tmpWeaponTrait;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpTitle;

        public TMPro.TMP_Text TmpTitle => m_tmpTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goActionRow;

        public UnityEngine.GameObject GoActionRow => m_goActionRow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnEquipToggle;

        public UnityEngine.UI.Button BtnEquipToggle => m_btnEquipToggle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpEquipToggleLabel;

        public TMPro.TMP_Text TmpEquipToggleLabel => m_tmpEquipToggleLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnOpenUpgrade;

        public UnityEngine.UI.Button BtnOpenUpgrade => m_btnOpenUpgrade;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpOpenUpgradeLabel;

        public TMPro.TMP_Text TmpOpenUpgradeLabel => m_tmpOpenUpgradeLabel;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
