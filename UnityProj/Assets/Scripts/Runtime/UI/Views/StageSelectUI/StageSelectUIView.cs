using AlloyFramework.UI;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 选关界面视图组件，持有章节切换、2×5 关卡网格与底部关卡详情区强类型引用。
    /// </summary>
    public sealed partial class StageSelectUIView : UIView
    {
        [SerializeField]
        private Sprite m_normalCardSprite; // 已解锁普通关卡卡片底图精灵。

        [SerializeField]
        private Sprite m_lockedCardSprite; // 未解锁关卡卡片底图精灵。

        [SerializeField]
        private Sprite m_bossCardSprite; // 第 10 关关底红金 Boss 卡片底图精灵。

        [SerializeField]
        private Sprite m_rexBadgeSprite; // 机械霸王龙 Boss 头像徽章精灵。

        [SerializeField]
        private Sprite m_normalStageIconSprite; // 普通关卡详情区默认战斗图标精灵。

        /// <summary>获取已解锁普通关卡卡片底图精灵。</summary>
        public Sprite NormalCardSprite => m_normalCardSprite;

        /// <summary>获取未解锁关卡卡片底图精灵。</summary>
        public Sprite LockedCardSprite => m_lockedCardSprite;

        /// <summary>获取章末红金 Boss 卡片底图精灵。</summary>
        public Sprite BossCardSprite => m_bossCardSprite;

        /// <summary>获取机械霸王龙头像徽章精灵。</summary>
        public Sprite RexBadgeSprite => m_rexBadgeSprite;

        /// <summary>获取普通关卡详情区默认图标精灵。</summary>
        public Sprite NormalStageIconSprite => m_normalStageIconSprite;

        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnBackdrop;

        public UnityEngine.UI.Button BtnBackdrop => m_btnBackdrop;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpChapterProgress;

        public TMPro.TMP_Text TmpChapterProgress => m_tmpChapterProgress;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnNextChapter;

        public UnityEngine.UI.Button BtnNextChapter => m_btnNextChapter;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnPrevChapter;

        public UnityEngine.UI.Button BtnPrevChapter => m_btnPrevChapter;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpChapterTitle;

        public TMPro.TMP_Text TmpChapterTitle => m_tmpChapterTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDetailPower;

        public TMPro.TMP_Text TmpDetailPower => m_tmpDetailPower;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpRewardHeader;

        public TMPro.TMP_Text TmpRewardHeader => m_tmpRewardHeader;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnStartBattle;

        public UnityEngine.UI.Button BtnStartBattle => m_btnStartBattle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgStartStaminaIcon;

        public UnityEngine.UI.Image ImgStartStaminaIcon => m_imgStartStaminaIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpStartLabel;

        public TMPro.TMP_Text TmpStartLabel => m_tmpStartLabel;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goRewardItemTemplate;

        public UnityEngine.GameObject GoRewardItemTemplate => m_goRewardItemTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Image m_imgDetailBossIcon;

        public UnityEngine.UI.Image ImgDetailBossIcon => m_imgDetailBossIcon;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtRewardList;

        public UnityEngine.RectTransform RtRewardList => m_rtRewardList;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private TMPro.TMP_Text m_tmpDetailTitle;

        public TMPro.TMP_Text TmpDetailTitle => m_tmpDetailTitle;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.UI.Button m_btnClose;

        public UnityEngine.UI.Button BtnClose => m_btnClose;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.GameObject m_goStageNodeTemplate;

        public UnityEngine.GameObject GoStageNodeTemplate => m_goStageNodeTemplate;

        [UnityEngine.SerializeField, AlloyFramework.UI.UIBindingReference]
        private UnityEngine.RectTransform m_rtStageGrid;

        public UnityEngine.RectTransform RtStageGrid => m_rtStageGrid;
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>
    }
}
