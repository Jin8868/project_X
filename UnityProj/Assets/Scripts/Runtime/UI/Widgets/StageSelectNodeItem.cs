using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 选关界面中单个关卡格子的只读展示快照。
    /// </summary>
    public readonly struct StageSelectNodeSnapshot
    {
        /// <summary>关卡配置 ID（如 1001~1200）。</summary>
        public readonly int LevelID;

        /// <summary>全局关卡序号（从 1 开始）。</summary>
        public readonly int DisplayNumber;

        /// <summary>本章内序号（1~10）。</summary>
        public readonly int StageInBatch;

        /// <summary>是否已通关。</summary>
        public readonly bool IsCleared;

        /// <summary>是否已解锁可挑战。</summary>
        public readonly bool IsUnlocked;

        /// <summary>是否为当前最新推进关卡。</summary>
        public readonly bool IsLatestPlayable;

        /// <summary>当前在选关弹窗内是否被玩家选中。</summary>
        public readonly bool IsSelected;

        /// <summary>是否为本章中段小 Boss 关（第 5 关）。</summary>
        public readonly bool IsMiniBoss;

        /// <summary>是否为本章关底霸王龙 Boss 关（第 10 关）。</summary>
        public readonly bool IsChapterBoss;

        /// <summary>
        /// 构造单个关卡格子快照。
        /// </summary>
        /// <param name="levelID">关卡配置 ID。</param>
        /// <param name="displayNumber">全局关卡序号。</param>
        /// <param name="stageInBatch">本章内序号。</param>
        /// <param name="isCleared">是否已通关。</param>
        /// <param name="isUnlocked">是否已解锁。</param>
        /// <param name="isLatestPlayable">是否为当前最新推进关卡。</param>
        /// <param name="isSelected">是否被选中。</param>
        /// <param name="isMiniBoss">是否为小 Boss 关。</param>
        /// <param name="isChapterBoss">是否为章末 Boss 关。</param>
        public StageSelectNodeSnapshot(
            int levelID,
            int displayNumber,
            int stageInBatch,
            bool isCleared,
            bool isUnlocked,
            bool isLatestPlayable,
            bool isSelected,
            bool isMiniBoss,
            bool isChapterBoss)
        {
            LevelID = levelID;
            DisplayNumber = displayNumber;
            StageInBatch = stageInBatch;
            IsCleared = isCleared;
            IsUnlocked = isUnlocked;
            IsLatestPlayable = isLatestPlayable;
            IsSelected = isSelected;
            IsMiniBoss = isMiniBoss;
            IsChapterBoss = isChapterBoss;
        }
    }

    /// <summary>
    /// 选关界面 2×5 网格内的单个关卡卡片组件（区分已通关、当前最新、小 Boss、关底 Boss 与未解锁锁头态）。
    /// </summary>
    public sealed class StageSelectNodeItem : MonoBehaviour
    {
        private static readonly Color m_unlockedNumberColor =
            new Color(0.27f, 0.13f, 0.06f, 1f); // 已解锁普通关卡数字深木棕色。

        private static readonly Color m_lockedNumberColor =
            new Color(0.32f, 0.18f, 0.10f, 0.78f); // 未解锁关卡数字柔和暗棕色。

        private static readonly Color m_bossNumberColor =
            new Color(1f, 0.94f, 0.68f, 1f); // 关底 Boss 关卡数字暖金色。

        private static readonly Color m_lockedCardTint =
            new Color(0.76f, 0.63f, 0.50f, 1f); // 未解锁木板卡片暗化着色。

        [SerializeField]
        private Button m_button; // 关卡卡片点击按钮。

        [SerializeField]
        private Image m_backgroundImage; // 关卡卡片底图（羊皮纸 / 暗木 / 红金 Boss 卡框）。

        [SerializeField]
        private GameObject m_selectedFrame; // 当前选中状态下的金色发光高亮外框。

        [SerializeField]
        private TMP_Text m_numberText; // 关卡序号大字文本。

        [SerializeField]
        private GameObject m_starsRoot; // 已通关三星标志根节点。

        [SerializeField]
        private GameObject m_lockIcon; // 未解锁古铜锁头图标节点。

        [SerializeField]
        private Image m_miniBossIcon; // 中段第 5 关小 Boss 迷你霸王龙头图标。

        [SerializeField]
        private Image m_chapterBossIcon; // 第 10 关关底 Boss 霸王龙头图标。

        [SerializeField]
        private GameObject m_bossLabelRoot; // 第 10 关底部“BOSS”文案节点。

        [SerializeField]
        private GameObject m_currentBadgeRoot; // 当前最新可推进关卡的红色“当前”角标节点。

        private int m_levelID; // 当前卡片绑定的关卡 ID。

        /// <summary>
        /// 点击该关卡卡片时触发（参数：关卡配置 ID）。
        /// </summary>
        public event Action<int> Clicked;

        /// <summary>
        /// 获取当前卡片绑定的关卡 ID。
        /// </summary>
        public int LevelID => m_levelID;

        /// <summary>
        /// 绑定关卡快照并刷新卡片底图、数字、星标、锁头、Boss 徽章与选中态。
        /// </summary>
        /// <param name="snapshot">关卡只读展示快照。</param>
        /// <param name="normalBg">普通已解锁卡片底图。</param>
        /// <param name="lockedBg">未解锁卡片底图。</param>
        /// <param name="bossBg">章末 Boss 专属红金卡片底图。</param>
        /// <param name="rexBadge">霸王龙 Boss 头像精灵。</param>
        public void Bind(
            StageSelectNodeSnapshot snapshot,
            Sprite normalBg,
            Sprite lockedBg,
            Sprite bossBg,
            Sprite rexBadge)
        {
            m_levelID = snapshot.LevelID;

            // 1. 按关卡类型与解锁状态切换底板与配色。
            if (m_backgroundImage != null)
            {
                if (snapshot.IsChapterBoss && bossBg != null)
                {
                    m_backgroundImage.sprite = bossBg;
                    m_backgroundImage.type = Image.Type.Simple;
                    m_backgroundImage.preserveAspect = false;
                    m_backgroundImage.color = snapshot.IsUnlocked
                        ? Color.white
                        : new Color(0.75f, 0.68f, 0.68f, 1f);
                }
                else if (snapshot.IsUnlocked)
                {
                    if (normalBg != null)
                    {
                        m_backgroundImage.sprite = normalBg;
                    }

                    m_backgroundImage.type = Image.Type.Sliced;
                    m_backgroundImage.color = Color.white;
                }
                else
                {
                    if (lockedBg != null)
                    {
                        m_backgroundImage.sprite = lockedBg;
                    }

                    m_backgroundImage.type = Image.Type.Sliced;
                    m_backgroundImage.color = m_lockedCardTint;
                }
            }

            // 2. 更新关卡序号文本、颜色及按卡型微调纵向位置（避免与迷你/关底霸王龙图标重叠）。
            if (m_numberText != null)
            {
                m_numberText.text = snapshot.DisplayNumber.ToString();
                m_numberText.color = snapshot.IsChapterBoss
                    ? m_bossNumberColor
                    : (snapshot.IsUnlocked ? m_unlockedNumberColor : m_lockedNumberColor);

                RectTransform numberRect = m_numberText.rectTransform;
                float targetY = snapshot.IsChapterBoss
                    ? 42f
                    : (snapshot.IsMiniBoss ? -2f : 34f);
                numberRect.anchoredPosition = new Vector2(0f, targetY);
            }

            // 3. 切换选中发光框、当前角标、三星、锁头与大小 Boss 头像。
            SetActiveSafe(m_selectedFrame, snapshot.IsSelected);
            SetActiveSafe(m_currentBadgeRoot, snapshot.IsLatestPlayable && !snapshot.IsChapterBoss);
            SetActiveSafe(m_starsRoot, snapshot.IsCleared && !snapshot.IsChapterBoss);
            SetActiveSafe(m_lockIcon, !snapshot.IsUnlocked && !snapshot.IsChapterBoss);
            SetActiveSafe(m_bossLabelRoot, snapshot.IsChapterBoss);

            if (m_miniBossIcon != null)
            {
                bool showMiniBoss = snapshot.IsMiniBoss && rexBadge != null;
                m_miniBossIcon.gameObject.SetActive(showMiniBoss);
                if (showMiniBoss)
                {
                    m_miniBossIcon.sprite = rexBadge;
                    m_miniBossIcon.color = snapshot.IsUnlocked ? Color.white : new Color(0.65f, 0.65f, 0.65f, 0.9f);
                }
            }

            if (m_chapterBossIcon != null)
            {
                bool showChapterBoss = snapshot.IsChapterBoss && rexBadge != null;
                m_chapterBossIcon.gameObject.SetActive(showChapterBoss);
                if (showChapterBoss)
                {
                    m_chapterBossIcon.sprite = rexBadge;
                    m_chapterBossIcon.color = snapshot.IsUnlocked
                        ? Color.white
                        : new Color(0.62f, 0.62f, 0.62f, 0.9f);
                }
            }
        }

        private void Awake()
        {
            if (m_button != null)
            {
                m_button.onClick.AddListener(HandleClicked);
            }
        }

        private void OnDestroy()
        {
            if (m_button != null)
            {
                m_button.onClick.RemoveListener(HandleClicked);
            }

            Clicked = null;
        }

        private void HandleClicked()
        {
            Clicked?.Invoke(m_levelID);
        }

        private static void SetActiveSafe(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
