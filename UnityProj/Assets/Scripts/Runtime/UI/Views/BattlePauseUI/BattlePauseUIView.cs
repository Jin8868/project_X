using AlloyFramework.UI;

namespace Game.UI
{
    public sealed partial class BattlePauseUIView : UIView
    {
        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnExitBattle;

        public UnityEngine.UI.Button BtnExitBattle => m_btnExitBattle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnResumeBattle;

        public UnityEngine.UI.Button BtnResumeBattle => m_btnResumeBattle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnMusicToggle;

        public UnityEngine.UI.Button BtnMusicToggle => m_btnMusicToggle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgMusicSwitch;

        public UnityEngine.UI.Image ImgMusicSwitch => m_imgMusicSwitch;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnSfxToggle;

        public UnityEngine.UI.Button BtnSfxToggle => m_btnSfxToggle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgSfxSwitch;

        public UnityEngine.UI.Image ImgSfxSwitch => m_imgSfxSwitch;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpSkillCount;

        public TMPro.TMP_Text TmpSkillCount => m_tmpSkillCount;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtSkillGrid;

        public UnityEngine.RectTransform RtSkillGrid => m_rtSkillGrid;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goSkillSlotTemplate;

        public UnityEngine.GameObject GoSkillSlotTemplate => m_goSkillSlotTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpEmptySkills;

        public TMPro.TMP_Text TmpEmptySkills => m_tmpEmptySkills;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatAtk;

        public TMPro.TMP_Text TmpStatAtk => m_tmpStatAtk;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatSpeed;

        public TMPro.TMP_Text TmpStatSpeed => m_tmpStatSpeed;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatCrit;

        public TMPro.TMP_Text TmpStatCrit => m_tmpStatCrit;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStatWallHp;

        public TMPro.TMP_Text TmpStatWallHp => m_tmpStatWallHp;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpTitle;

        public TMPro.TMP_Text TmpTitle => m_tmpTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStageWave;

        public TMPro.TMP_Text TmpStageWave => m_tmpStageWave;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goSkillDetailPopup;

        public UnityEngine.GameObject GoSkillDetailPopup => m_goSkillDetailPopup;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDetailFrame;

        public UnityEngine.UI.Image ImgDetailFrame => m_imgDetailFrame;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDetailIcon;

        public UnityEngine.UI.Image ImgDetailIcon => m_imgDetailIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDetailDesc;

        public TMPro.TMP_Text TmpDetailDesc => m_tmpDetailDesc;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDetailMeta;

        public TMPro.TMP_Text TmpDetailMeta => m_tmpDetailMeta;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDetailName;

        public TMPro.TMP_Text TmpDetailName => m_tmpDetailName;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnSkillDetailBackdrop;

        public UnityEngine.UI.Button BtnSkillDetailBackdrop => m_btnSkillDetailBackdrop;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
