using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 选关界面控制器：按章节（每 10 关一章）展示 2×5 关卡进度、Boss 标记、关卡推荐战力与首通/复刷奖励，并支持直接扣除体力进关。
    /// </summary>
    public sealed class StageSelectUIController : UIController<StageSelectUIView>
    {
        private const int MAXREWARDPREVIEWCOUNT = 4; // 底部奖励预览栏单行最多展示的奖励格数。
        private const string STAMINACOSTCOLORHEX = "#FFE65A"; // 开始按钮体力消耗数字高亮金色。
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 通用奖励项普通道具品质底框地址。

        private static readonly string[] m_chapterThemeNames =
        {
            "玩具卧室",
            "积木走廊",
            "发条车间",
            "齿轮回廊",
            "玩具堡垒",
            "童话书架",
            "星空阁楼",
            "动力工坊",
            "蒸汽要塞",
            "终极玩具城",
        }; // 章节主题名称循环映射表（对应每 10 关一章）。

        private readonly List<LevelConfig> m_chapterLevels =
            new List<LevelConfig>(10); // 当前查看章节对应的关卡配置复用缓冲。

        private readonly List<StageSelectNodeItem> m_activeStageNodes =
            new List<StageSelectNodeItem>(10); // 当前激活显示的 10 个关卡卡片组件。

        private readonly Stack<StageSelectNodeItem> m_pooledStageNodes =
            new Stack<StageSelectNodeItem>(10); // 复用的关卡卡片对象池。

        private readonly List<RewardPopupCardItem> m_activeRewardItems =
            new List<RewardPopupCardItem>(MAXREWARDPREVIEWCOUNT); // 当前激活显示的通用奖励项列表。

        private readonly Stack<RewardPopupCardItem> m_pooledRewardItems =
            new Stack<RewardPopupCardItem>(MAXREWARDPREVIEWCOUNT); // 复用的通用奖励项对象池。

        private PlayerSaveModel m_saveModel; // 已订阅的玩家存档模型缓存引用。
        private Sprite m_slotGraySprite; // 通用奖励项品质底框精灵。
        private int m_currentBatch = 1; // 当前浏览的章节编号（从 1 开始）。
        private int m_maxBatch = 1; // 配置表内最大章节编号。
        private int m_selectedLevelID = GameDefine.LevelID.FIRST; // 当前选中的关卡 ID。
        private bool m_isSubscribed; // 是否已订阅存档与进度事件。
        private bool m_isOpeningSupply; // 是否正在打开体力补给弹窗。
        private bool m_isOpeningDetail; // 是否正在打开通用物品详情弹窗，防连点重入。
        private int m_rewardIconVersion; // 奖励图标异步加载版本号。
        private CancellationTokenSource m_iconLoadCts; // 奖励图标异步加载取消令牌源。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnPrevChapter?.onClick.AddListener(HandlePrevChapterClicked);
            View.BtnNextChapter?.onClick.AddListener(HandleNextChapterClicked);
            View.BtnStartBattle?.onClick.AddListener(HandleStartBattleClicked);

            if (View.GoStageNodeTemplate != null)
            {
                View.GoStageNodeTemplate.SetActive(false);
            }

            if (View.GoRewardItemTemplate != null)
            {
                View.GoRewardItemTemplate.SetActive(false);
            }
        }

        // 每次打开前预加载通用奖励项的品质底框精灵。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            if (m_slotGraySprite == null)
            {
                m_slotGraySprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTGRAYLOCATION, cancellationToken);
            }
        }

        // 每次打开时定位到当前选中或最新可挑战关卡所在章节。
        protected override void OnInitData(UIEmptyData data)
        {
            m_isOpeningSupply = false;
            m_isOpeningDetail = false;
            SubscribeModels();
            InitializeInitialSelection();
            RefreshChapterAndDetail();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isOpeningSupply = false;
            m_isOpeningDetail = false;
            SubscribeModels();
            InitializeInitialSelection();
            RefreshChapterAndDetail();
        }

        protected override void OnStartOpenAnimation()
        {
        }

        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndOpenAnimation()
        {
        }

        protected override void OnOpen()
        {
        }

        protected override void OnPause()
        {
        }

        protected override void OnResume()
        {
            RefreshChapterAndDetail();
        }

        protected override void OnClose()
        {
            CancelRewardIconLoading();
            UnsubscribeModels();
            RecycleStageNodes();
            RecycleRewardItems();
        }

        protected override void OnStartCloseAnimation()
        {
        }

        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        protected override void OnEndCloseAnimation()
        {
        }

        protected override void OnDispose()
        {
            CancelRewardIconLoading();
            UnsubscribeModels();
            DetachAllDynamicItems();

            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnPrevChapter?.onClick.RemoveListener(HandlePrevChapterClicked);
            View.BtnNextChapter?.onClick.RemoveListener(HandleNextChapterClicked);
            View.BtnStartBattle?.onClick.RemoveListener(HandleStartBattleClicked);
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            m_saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            m_saveModel.SaveReset += HandleProgressChanged;
            m_saveModel.StageProgressChanged += HandleProgressChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (!m_isSubscribed)
            {
                return;
            }

            if (m_saveModel != null)
            {
                m_saveModel.SaveReset -= HandleProgressChanged;
                m_saveModel.StageProgressChanged -= HandleProgressChanged;
                m_saveModel = null;
            }

            m_isSubscribed = false;
        }

        private void InitializeInitialSelection()
        {
            m_maxBatch = ResolveMaxBatchCount();
            int latestPlayable = ResolveLatestPlayableLevelID();
            int savedSelection = m_saveModel != null ? m_saveModel.SelectedLevelID : 0;
            m_selectedLevelID = savedSelection >= GameDefine.LevelID.FIRST && savedSelection <= latestPlayable
                ? savedSelection
                : latestPlayable;

            LevelConfig selectedConfig = ResolveLevelConfig(m_selectedLevelID);
            m_currentBatch = selectedConfig != null && selectedConfig.BatchId > 0
                ? Mathf.Clamp(selectedConfig.BatchId, 1, m_maxBatch)
                : 1;
        }

        private void RefreshChapterAndDetail()
        {
            CollectBatchLevels(m_currentBatch, m_chapterLevels);
            int highestCleared = ResolveHighestClearedLevelID();
            int latestPlayable = ResolveLatestPlayableLevelID();

            // 1. 刷新顶部章节标题、进度统计与左右翻页按钮可用态。
            if (View.TmpChapterTitle != null)
            {
                View.TmpChapterTitle.text = $"第{m_currentBatch}章 · {ResolveChapterThemeName(m_currentBatch)}";
            }

            int clearedInBatch = 0;
            for (int index = 0; index < m_chapterLevels.Count; index++)
            {
                if (m_chapterLevels[index].Id <= highestCleared)
                {
                    clearedInBatch++;
                }
            }

            if (View.TmpChapterProgress != null)
            {
                View.TmpChapterProgress.text = $"{clearedInBatch}/{m_chapterLevels.Count}";
            }

            if (View.BtnPrevChapter != null)
            {
                View.BtnPrevChapter.interactable = m_currentBatch > 1;
            }

            if (View.BtnNextChapter != null)
            {
                View.BtnNextChapter.interactable = m_currentBatch < m_maxBatch;
            }

            // 2. 重建本章 2×5 关卡网格卡片。
            RebuildStageNodes(highestCleared, latestPlayable);

            // 3. 刷新底部选中关卡详情与奖励预览。
            RefreshSelectedStageDetail(highestCleared);
        }

        private void RebuildStageNodes(int highestCleared, int latestPlayable)
        {
            RecycleStageNodes();
            if (View.GoStageNodeTemplate == null || View.RtStageGrid == null)
            {
                return;
            }

            View.GoStageNodeTemplate.SetActive(false);
            StageSelectNodeItem template = View.GoStageNodeTemplate.GetComponent<StageSelectNodeItem>();
            if (template == null)
            {
                AlloyDebug.Error("[StageSelectUI] go_StageNodeTemplate 缺少 StageSelectNodeItem 组件。");
                return;
            }

            for (int index = 0; index < m_chapterLevels.Count; index++)
            {
                LevelConfig config = m_chapterLevels[index];
                bool isCleared = config.Id <= highestCleared;
                bool isUnlocked = config.Id <= latestPlayable;
                bool isLatest = config.Id == latestPlayable;
                bool isSelected = config.Id == m_selectedLevelID;
                bool isMiniBoss = config.StageInBatch == 5;
                bool isChapterBoss = config.StageInBatch == 10;
                int displayNumber = Math.Max(1, config.Id - GameDefine.LevelID.FIRST + 1);

                StageSelectNodeSnapshot snapshot = new StageSelectNodeSnapshot(
                    config.Id,
                    displayNumber,
                    config.StageInBatch,
                    isCleared,
                    isUnlocked,
                    isLatest,
                    isSelected,
                    isMiniBoss,
                    isChapterBoss);

                StageSelectNodeItem node = AcquireStageNode(template);
                node.gameObject.name = $"StageNode_{config.Id}";
                node.transform.SetAsLastSibling();
                node.Bind(
                    snapshot,
                    View.NormalCardSprite,
                    View.LockedCardSprite,
                    View.BossCardSprite,
                    View.RexBadgeSprite);
                node.gameObject.SetActive(true);
                m_activeStageNodes.Add(node);
            }
        }

        private void RefreshSelectedStageDetail(int highestCleared)
        {
            LevelConfig config = ResolveLevelConfig(m_selectedLevelID);
            if (config == null && m_chapterLevels.Count > 0)
            {
                config = m_chapterLevels[0];
                m_selectedLevelID = config.Id;
            }

            if (config == null)
            {
                return;
            }

            bool isFirstClear = config.Id > highestCleared;
            bool isBossStage = config.StageInBatch == 5 || config.StageInBatch == 10;
            int displayNumber = Math.Max(1, config.Id - GameDefine.LevelID.FIRST + 1);

            if (View.ImgDetailBossIcon != null)
            {
                Sprite detailSprite = isBossStage && View.RexBadgeSprite != null
                    ? View.RexBadgeSprite
                    : View.NormalStageIconSprite;
                if (detailSprite != null)
                {
                    View.ImgDetailBossIcon.sprite = detailSprite;
                }
            }

            if (View.TmpDetailTitle != null)
            {
                string subtitle = config.StageInBatch == 10
                    ? "机械霸王龙总攻"
                    : (config.StageInBatch == 5 ? "齿轮暴龙来袭" : ResolveChapterThemeName(config.BatchId));
                View.TmpDetailTitle.text = $"第{displayNumber}关 · {subtitle}";
            }

            if (View.TmpDetailPower != null)
            {
                View.TmpDetailPower.text = $"推荐战力 {config.RecommendedPower:N0}";
            }

            if (View.TmpRewardHeader != null)
            {
                View.TmpRewardHeader.text = isFirstClear ? "首通奖励" : "通关奖励";
            }

            // 刷新奖励预览格并异步加载对应道具图标。
            IReadOnlyList<ItemReward> rewards = isFirstClear
                ? config.FirstClearRewards
                : config.RepeatClearRewards;
            RebuildRewardItems(rewards);

            // 刷新底部绿色开始战斗按钮与体力消耗。
            int staminaCost = ResolveLevelStaminaCost(config);
            bool hasStaminaCost = staminaCost > 0;
            if (View.ImgStartStaminaIcon != null)
            {
                View.ImgStartStaminaIcon.gameObject.SetActive(hasStaminaCost);
            }

            if (View.TmpStartLabel != null)
            {
                string actionTitle = isFirstClear ? "开始战斗" : "再次挑战";
                View.TmpStartLabel.text = hasStaminaCost
                    ? $"<color={STAMINACOSTCOLORHEX}>{staminaCost}</color>  {actionTitle}"
                    : actionTitle;
                if (View.TmpStartLabel.rectTransform.parent is RectTransform titleRow)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(titleRow);
                }
            }
        }

        private void RebuildRewardItems(IReadOnlyList<ItemReward> rewards)
        {
            CancelRewardIconLoading();
            RecycleRewardItems();

            if (rewards == null || rewards.Count == 0 ||
                View.GoRewardItemTemplate == null || View.RtRewardList == null)
            {
                return;
            }

            View.GoRewardItemTemplate.SetActive(false);
            RewardPopupCardItem template = View.GoRewardItemTemplate.GetComponent<RewardPopupCardItem>();
            if (template == null)
            {
                AlloyDebug.Error("[StageSelectUI] 缺少通用奖励模板 go_RewardItemTemplate 或 RewardPopupCardItem 组件。");
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;

            m_rewardIconVersion++;
            m_iconLoadCts = new CancellationTokenSource();
            int version = m_rewardIconVersion;
            CancellationToken token = m_iconLoadCts.Token;

            int count = Math.Min(rewards.Count, MAXREWARDPREVIEWCOUNT);
            for (int index = 0; index < count; index++)
            {
                ItemReward reward = rewards[index];
                if (reward == null || reward.ItemId <= 0 || reward.Count <= 0)
                {
                    continue;
                }

                RewardPopupCardItem slot = AcquireRewardItem(template);
                slot.gameObject.name = $"RewardItem_{reward.ItemId}";
                slot.transform.SetAsLastSibling();

                RewardPopupEntry entry = new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    reward.ItemId,
                    reward.Count,
                    hasQualityFrame: false,
                    quality: EEquipmentQuality.Green);
                string displayName = inventoryModel != null
                    ? inventoryModel.GetDisplayName(reward.ItemId)
                    : "道具";
                slot.Bind(entry, displayName, reward.Count, m_slotGraySprite);
                slot.ResetNameColor();
                slot.gameObject.SetActive(true);
                m_activeRewardItems.Add(slot);
                LoadRewardIconAsync(slot, reward.ItemId, version, token).Forget();
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(View.RtRewardList);
        }

        private async UniTaskVoid LoadRewardIconAsync(
            RewardPopupCardItem slot,
            int itemID,
            int version,
            CancellationToken cancellationToken)
        {
            if (slot == null)
            {
                return;
            }

            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadItemIconAsync(itemID, cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_rewardIconVersion || slot == null)
                {
                    return;
                }

                slot.SetIconSprite(result.Sprite, result.IsFallback);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private StageSelectNodeItem AcquireStageNode(StageSelectNodeItem template)
        {
            if (m_pooledStageNodes.Count > 0)
            {
                return m_pooledStageNodes.Pop();
            }

            StageSelectNodeItem instance = UnityEngine.Object.Instantiate(template, View.RtStageGrid);
            instance.Clicked += HandleStageNodeClicked;
            return instance;
        }

        private void RecycleStageNodes()
        {
            for (int index = m_activeStageNodes.Count - 1; index >= 0; index--)
            {
                StageSelectNodeItem node = m_activeStageNodes[index];
                if (node != null)
                {
                    node.gameObject.SetActive(false);
                    m_pooledStageNodes.Push(node);
                }
            }

            m_activeStageNodes.Clear();
        }

        private RewardPopupCardItem AcquireRewardItem(RewardPopupCardItem template)
        {
            if (m_pooledRewardItems.Count > 0)
            {
                return m_pooledRewardItems.Pop();
            }

            RewardPopupCardItem instance = UnityEngine.Object.Instantiate(template, View.RtRewardList);
            instance.Clicked += HandleRewardItemClicked;
            return instance;
        }

        private void RecycleRewardItems()
        {
            for (int index = m_activeRewardItems.Count - 1; index >= 0; index--)
            {
                RewardPopupCardItem item = m_activeRewardItems[index];
                if (item != null)
                {
                    item.gameObject.SetActive(false);
                    m_pooledRewardItems.Push(item);
                }
            }

            m_activeRewardItems.Clear();
        }

        private void DetachAllDynamicItems()
        {
            for (int index = 0; index < m_activeStageNodes.Count; index++)
            {
                StageSelectNodeItem node = m_activeStageNodes[index];
                if (node != null)
                {
                    node.Clicked -= HandleStageNodeClicked;
                    UnityEngine.Object.Destroy(node.gameObject);
                }
            }

            m_activeStageNodes.Clear();

            while (m_pooledStageNodes.Count > 0)
            {
                StageSelectNodeItem node = m_pooledStageNodes.Pop();
                if (node != null)
                {
                    node.Clicked -= HandleStageNodeClicked;
                    UnityEngine.Object.Destroy(node.gameObject);
                }
            }

            for (int index = 0; index < m_activeRewardItems.Count; index++)
            {
                RewardPopupCardItem item = m_activeRewardItems[index];
                if (item != null)
                {
                    item.Clicked -= HandleRewardItemClicked;
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }

            m_activeRewardItems.Clear();

            while (m_pooledRewardItems.Count > 0)
            {
                RewardPopupCardItem item = m_pooledRewardItems.Pop();
                if (item != null)
                {
                    item.Clicked -= HandleRewardItemClicked;
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }
        }

        private void HandleRewardItemClicked(RewardPopupEntry entry)
        {
            if (m_isOpeningDetail || UIManager.Instance == null || entry.TargetID <= 0)
            {
                return;
            }

            OpenItemDetailAsync(entry).Forget();
        }

        private async UniTaskVoid OpenItemDetailAsync(RewardPopupEntry entry)
        {
            m_isOpeningDetail = true;
            try
            {
                ItemDetailPopupUIData data = entry.Kind == ERewardDisplayKind.Equipment
                    ? ItemDetailPopupUIData.ForEquipmentPreview(entry.TargetID)
                    : ItemDetailPopupUIData.ForItem(entry.TargetID);
                await UIManager.Instance.OpenAsync(GameUI.ItemDetailPopupUI, data);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[StageSelectUI] 打开关卡奖励物品详情失败：{exception}");
            }
            finally
            {
                m_isOpeningDetail = false;
            }
        }

        private void CancelRewardIconLoading()
        {
            m_rewardIconVersion++;
            if (m_iconLoadCts != null)
            {
                m_iconLoadCts.Cancel();
                m_iconLoadCts.Dispose();
                m_iconLoadCts = null;
            }
        }

        private void HandleStageNodeClicked(int levelID)
        {
            int latestPlayable = ResolveLatestPlayableLevelID();
            if (levelID > latestPlayable)
            {
                UIManager.Instance?.ShowTips("请先通关前置关卡");
                return;
            }

            m_selectedLevelID = levelID;
            if (m_saveModel != null)
            {
                m_saveModel.SetSelectedLevel(levelID);
            }

            RefreshChapterAndDetail();
        }

        private void HandlePrevChapterClicked()
        {
            if (m_currentBatch <= 1)
            {
                return;
            }

            m_currentBatch--;
            AutoSelectChapterStageIfUnlocked();
            RefreshChapterAndDetail();
        }

        private void HandleNextChapterClicked()
        {
            if (m_currentBatch >= m_maxBatch)
            {
                return;
            }

            m_currentBatch++;
            AutoSelectChapterStageIfUnlocked();
            RefreshChapterAndDetail();
        }

        private void AutoSelectChapterStageIfUnlocked()
        {
            CollectBatchLevels(m_currentBatch, m_chapterLevels);
            int latestPlayable = ResolveLatestPlayableLevelID();
            int bestLevel = 0;
            for (int index = 0; index < m_chapterLevels.Count; index++)
            {
                int id = m_chapterLevels[index].Id;
                if (id <= latestPlayable)
                {
                    bestLevel = id;
                }
            }

            if (bestLevel > 0)
            {
                m_selectedLevelID = bestLevel;
                m_saveModel?.SetSelectedLevel(bestLevel);
            }
        }

        private void HandleStartBattleClicked()
        {
            LevelConfig config = ResolveLevelConfig(m_selectedLevelID);
            if (config == null)
            {
                return;
            }

            int latestPlayable = ResolveLatestPlayableLevelID();
            if (config.Id > latestPlayable)
            {
                UIManager.Instance?.ShowTips("该关卡尚未解锁");
                return;
            }

            int staminaCost = ResolveLevelStaminaCost(config);
            if (ModelManager.Instance != null && staminaCost > 0)
            {
                InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
                if (!inventoryModel.TryConsume(GameDefine.ItemID.STAMINA, staminaCost))
                {
                    OpenStaminaSupplyAsync().Forget();
                    return;
                }
            }

            bool isFirstClear = config.Id > ResolveHighestClearedLevelID();
            CloseAsync().Forget();
            BattleFlowManager.Instance.StartLevel(config.Id, isFirstClear);
        }

        private async UniTaskVoid OpenStaminaSupplyAsync()
        {
            if (m_isOpeningSupply || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningSupply = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.CurrencySupplyUI,
                    new CurrencySupplyUIData(GameDefine.ItemID.STAMINA));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[StageSelectUI] 打开体力补给弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningSupply = false;
            }
        }

        private void HandleProgressChanged()
        {
            RefreshChapterAndDetail();
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }

        private static int ResolveHighestClearedLevelID()
        {
            if (ModelManager.Instance == null)
            {
                return 0;
            }

            return ModelManager.Instance.Get<PlayerSaveModel>().Data.HighestClearedLevelID;
        }

        private static int ResolveLatestPlayableLevelID()
        {
            int highestCleared = ResolveHighestClearedLevelID();
            int candidate = highestCleared >= GameDefine.LevelID.FIRST
                ? highestCleared + 1
                : GameDefine.LevelID.FIRST;

            if (GameConfig.IsStartupLoaded && GameConfig.StartupTables != null)
            {
                LevelConfigTable table = GameConfig.StartupTables.LevelConfigTable;
                if (table.GetOrDefault(candidate) != null)
                {
                    return candidate;
                }

                IReadOnlyList<LevelConfig> allLevels = table.DataList;
                if (allLevels != null && allLevels.Count > 0)
                {
                    LevelConfig lastLevel = allLevels[allLevels.Count - 1];
                    if (lastLevel != null)
                    {
                        return lastLevel.Id;
                    }
                }
            }

            return candidate;
        }

        private static int ResolveMaxBatchCount()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return 1;
            }

            int maxBatch = 1;
            IReadOnlyList<LevelConfig> allLevels = GameConfig.StartupTables.LevelConfigTable.DataList;
            for (int index = 0; index < allLevels.Count; index++)
            {
                if (allLevels[index] != null && allLevels[index].BatchId > maxBatch)
                {
                    maxBatch = allLevels[index].BatchId;
                }
            }

            return maxBatch;
        }

        private static void CollectBatchLevels(int batchID, List<LevelConfig> results)
        {
            results.Clear();
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return;
            }

            IReadOnlyList<LevelConfig> allLevels = GameConfig.StartupTables.LevelConfigTable.DataList;
            for (int index = 0; index < allLevels.Count; index++)
            {
                LevelConfig config = allLevels[index];
                if (config != null && config.BatchId == batchID)
                {
                    results.Add(config);
                }
            }
        }

        private static LevelConfig ResolveLevelConfig(int levelID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.LevelConfigTable.GetOrDefault(levelID);
        }

        private static int ResolveLevelStaminaCost(LevelConfig config)
        {
            if (config != null && config.StaminaCost > 0)
            {
                return config.StaminaCost;
            }

            if (ModelManager.Instance != null)
            {
                return ModelManager.Instance.Get<StaminaModel>().PerBattleCost;
            }

            return 5;
        }

        private static string ResolveChapterThemeName(int batchID)
        {
            if (batchID <= 0)
            {
                return m_chapterThemeNames[0];
            }

            return m_chapterThemeNames[(batchID - 1) % m_chapterThemeNames.Length];
        }
    }
}
