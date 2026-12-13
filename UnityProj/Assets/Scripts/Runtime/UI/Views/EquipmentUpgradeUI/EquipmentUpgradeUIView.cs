using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class EquipmentUpgradeUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBackdrop;

        public UnityEngine.UI.Button BtnBackdrop => m_btnBackdrop;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goCostSlotsRow;

        public UnityEngine.GameObject GoCostSlotsRow => m_goCostSlotsRow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goDupCostSlot;

        public UnityEngine.GameObject GoDupCostSlot => m_goDupCostSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDupFrame;

        public UnityEngine.UI.Image ImgDupFrame => m_imgDupFrame;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDupIcon;

        public UnityEngine.UI.Image ImgDupIcon => m_imgDupIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDupCost;

        public TMPro.TMP_Text TmpDupCost => m_tmpDupCost;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goGoldCostSlot;

        public UnityEngine.GameObject GoGoldCostSlot => m_goGoldCostSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgGoldIcon;

        public UnityEngine.UI.Image ImgGoldIcon => m_imgGoldIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpGoldCost;

        public TMPro.TMP_Text TmpGoldCost => m_tmpGoldCost;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goPartCostSlot;

        public UnityEngine.GameObject GoPartCostSlot => m_goPartCostSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgPartIcon;

        public UnityEngine.UI.Image ImgPartIcon => m_imgPartIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpPartCost;

        public TMPro.TMP_Text TmpPartCost => m_tmpPartCost;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpCostTitle;

        public TMPro.TMP_Text TmpCostTitle => m_tmpCostTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpMaxTip;

        public TMPro.TMP_Text TmpMaxTip => m_tmpMaxTip;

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
        private UnityEngine.UI.Image m_imgUpgradeBurst;

        public UnityEngine.UI.Image ImgUpgradeBurst => m_imgUpgradeBurst;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpLevelInfo;

        public TMPro.TMP_Text TmpLevelInfo => m_tmpLevelInfo;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpName;

        public TMPro.TMP_Text TmpName => m_tmpName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStars;

        public TMPro.TMP_Text TmpStars => m_tmpStars;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnUpgrade;

        public UnityEngine.UI.Button BtnUpgrade => m_btnUpgrade;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpUpgradeLabel;

        public TMPro.TMP_Text TmpUpgradeLabel => m_tmpUpgradeLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpPrimaryCurrent;

        public TMPro.TMP_Text TmpPrimaryCurrent => m_tmpPrimaryCurrent;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpPrimaryName;

        public TMPro.TMP_Text TmpPrimaryName => m_tmpPrimaryName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpPrimaryNext;

        public TMPro.TMP_Text TmpPrimaryNext => m_tmpPrimaryNext;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goAwakeningRow;

        public UnityEngine.GameObject GoAwakeningRow => m_goAwakeningRow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgAwakeningLock;

        public UnityEngine.UI.Image ImgAwakeningLock => m_imgAwakeningLock;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpAwakening;

        public TMPro.TMP_Text TmpAwakening => m_tmpAwakening;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goSubRow;

        public UnityEngine.GameObject GoSubRow => m_goSubRow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgSubLock;

        public UnityEngine.UI.Image ImgSubLock => m_imgSubLock;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSubArrow;

        public TMPro.TMP_Text TmpSubArrow => m_tmpSubArrow;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSubCurrent;

        public TMPro.TMP_Text TmpSubCurrent => m_tmpSubCurrent;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSubName;

        public TMPro.TMP_Text TmpSubName => m_tmpSubName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSubNext;

        public TMPro.TMP_Text TmpSubNext => m_tmpSubNext;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnDismantle;

        public UnityEngine.UI.Button BtnDismantle => m_btnDismantle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDismantleLabel;

        public TMPro.TMP_Text TmpDismantleLabel => m_tmpDismantleLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnReset;

        public UnityEngine.UI.Button BtnReset => m_btnReset;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpResetLabel;

        public TMPro.TMP_Text TmpResetLabel => m_tmpResetLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatusTip;

        public TMPro.TMP_Text TmpStatusTip => m_tmpStatusTip;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpTitle;

        public TMPro.TMP_Text TmpTitle => m_tmpTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtCurrencyHeaderSlot;

        public UnityEngine.RectTransform RtCurrencyHeaderSlot => m_rtCurrencyHeaderSlot;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
