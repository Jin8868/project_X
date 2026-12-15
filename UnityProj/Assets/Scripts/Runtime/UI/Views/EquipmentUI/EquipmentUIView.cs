using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class EquipmentUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBatchDismantle;

        public UnityEngine.UI.Button BtnBatchDismantle => m_btnBatchDismantle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnEquipBest;

        public UnityEngine.UI.Button BtnEquipBest => m_btnEquipBest;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtInventory;

        public UnityEngine.RectTransform RtInventory => m_rtInventory;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private AlloyFramework.UI.UIInfiniteList m_listInventory;

        public AlloyFramework.UI.UIInfiniteList ListInventory => m_listInventory;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpEmptyBagTip;

        public TMPro.TMP_Text TmpEmptyBagTip => m_tmpEmptyBagTip;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpAttackValue;

        public TMPro.TMP_Text TmpAttackValue => m_tmpAttackValue;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpHealthValue;

        public TMPro.TMP_Text TmpHealthValue => m_tmpHealthValue;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBatterySlot;

        public UnityEngine.UI.Button BtnBatterySlot => m_btnBatterySlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnGlovesSlot;

        public UnityEngine.UI.Button BtnGlovesSlot => m_btnGlovesSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnHelmetSlot;

        public UnityEngine.UI.Button BtnHelmetSlot => m_btnHelmetSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnSpringSlot;

        public UnityEngine.UI.Button BtnSpringSlot => m_btnSpringSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnVestSlot;

        public UnityEngine.UI.Button BtnVestSlot => m_btnVestSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnWaterPistolSlot;

        public UnityEngine.UI.Button BtnWaterPistolSlot => m_btnWaterPistolSlot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnTabDraw;

        public UnityEngine.UI.Button BtnTabDraw => m_btnTabDraw;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtTabDrawRedDot;

        public UnityEngine.RectTransform RtTabDrawRedDot => m_rtTabDrawRedDot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnTabEquipment;

        public UnityEngine.UI.Button BtnTabEquipment => m_btnTabEquipment;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtTabEquipmentRedDot;

        public UnityEngine.RectTransform RtTabEquipmentRedDot => m_rtTabEquipmentRedDot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnTabHome;

        public UnityEngine.UI.Button BtnTabHome => m_btnTabHome;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtTabHomeRedDot;

        public UnityEngine.RectTransform RtTabHomeRedDot => m_rtTabHomeRedDot;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goCurrencyHeader;

        public UnityEngine.GameObject GoCurrencyHeader => m_goCurrencyHeader;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goEquipmentActions;

        public UnityEngine.GameObject GoEquipmentActions => m_goEquipmentActions;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnEquip;

        public UnityEngine.UI.Button BtnEquip => m_btnEquip;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnUnequip;

        public UnityEngine.UI.Button BtnUnequip => m_btnUnequip;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnUpgrade;

        public UnityEngine.UI.Button BtnUpgrade => m_btnUpgrade;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpUpgradeCost;

        public TMPro.TMP_Text TmpUpgradeCost => m_tmpUpgradeCost;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtBannerSlot;

        public UnityEngine.RectTransform RtBannerSlot => m_rtBannerSlot;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
