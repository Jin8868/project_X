using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using Game.Data;
using Game.RedDot;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 主界面控制器，负责首页关卡展示、进关体力扣除、设置入口及底部主导航页签切换。
    /// </summary>
    public sealed class HomeUIController : UIController<HomeUIView>
    {
        private const string STAMINACOSTCOLORHEX = "#FFE65A"; // 开始按钮体力消耗数值高亮金色。

        private static readonly string[] m_chineseDigits =
            { "零", "一", "二", "三", "四", "五", "六", "七", "八", "九" }; // 中文关卡数字映射表。

        private readonly List<RedDotViewHandle> m_redDotHandles =
            new List<RedDotViewHandle>(5); // 首页及底部页签全部红点视图句柄。

        private PlayerSaveModel m_saveModel; // 已订阅的玩家存档模型缓存引用。
        private bool m_isSwitchingTab; // 是否正处于底部页签切换过程中，防止重复点击。
        private bool m_isOpeningPopup; // 是否正处于弹窗打开过程中，防止重复点击。
        private bool m_isSubscribed; // 是否已订阅存档重置与体力变更事件。
        private CurrencyHeaderWidget m_currencyHeader; // 首页顶部通用货币栏组件引用。

        /// <summary>
        /// 校验并扣除进关体力后启动目标关卡战斗流程；体力不足时自动打开体力补给弹窗。
        /// </summary>
        /// <param name="levelID">目标关卡 ID，默认进入当前最新可挑战关卡。</param>
        /// <param name="isFirstClear">是否按首次通关结算奖励。</param>
        public void StartBattle(int levelID = GameDefine.LevelID.FIRST, bool isFirstClear = true)
        {
            int staminaCost = ResolveLevelStaminaCost(levelID);
            if (ModelManager.Instance != null && staminaCost > 0)
            {
                InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
                if (!inventoryModel.TryConsume(GameDefine.ItemID.STAMINA, staminaCost))
                {
                    // 体力不足时自动打开体力补给弹窗，引导看视频领 +15 体力或使用电池。
                    OpenStaminaSupplyAsync().Forget();
                    return;
                }
            }

            // 进入关卡状态机后，由 BattleEnterState 负责关闭首页界面。
            BattleFlowManager.Instance.StartLevel(levelID, isFirstClear);
        }

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            // 绑定首页主入口按钮、设置齿轮按钮、底部页签切换监听及顶部货币栏组件。
            m_currencyHeader = View.GetComponentInChildren<CurrencyHeaderWidget>(true);
            View.BtnStart?.onClick.AddListener(HandleStartClicked);
            View.BtnSettings?.onClick.AddListener(HandleSettingsClicked);
            View.BtnCheckIn?.onClick.AddListener(HandleCheckInClicked);
            View.BtnWheel?.onClick.AddListener(HandleWheelClicked);
            View.BtnStageSelect?.onClick.AddListener(HandleStageSelectClicked);
            View.BtnTabDraw?.onClick.AddListener(HandleTabDrawClicked);
            View.BtnTabEquipment?.onClick.AddListener(HandleTabEquipmentClicked);

            // 在预留空挂点上挂载首页与底部导航的全部通用红点视图。
            MountRedDot(RedDotPaths.HOME, View.RtTabHomeRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.DRAW, View.RtTabDrawRedDot, ERedDotStyle.Exclamation);
            MountRedDot(RedDotPaths.EQUIPMENT, View.RtTabEquipmentRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.HOMECHECKIN, View.RtCheckInRedDot, ERedDotStyle.Exclamation);
            MountRedDot(RedDotPaths.HOMEWHEEL, View.RtWheelRedDot, ERedDotStyle.Exclamation);
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_isOpeningPopup = false;
            SubscribeModels();
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Home);
            RefreshStageView();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_isOpeningPopup = false;
            SubscribeModels();
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Home);
            RefreshStageView();
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 打开动画执行完成后调用。
        protected override void OnEndOpenAnimation()
        {
        }

        // 界面完成打开并可以交互后调用。
        protected override void OnOpen()
        {
        }

        // 界面被更高层界面暂停时调用。
        protected override void OnPause()
        {
        }

        // 界面从暂停状态恢复时调用。
        protected override void OnResume()
        {
            RefreshStageView();
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            UnsubscribeModels();
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 关闭动画执行完成后调用。
        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时调用。
        protected override void OnDispose()
        {
            UnsubscribeModels();
            ReleaseAllRedDots();
            View.BtnStart?.onClick.RemoveListener(HandleStartClicked);
            View.BtnSettings?.onClick.RemoveListener(HandleSettingsClicked);
            View.BtnCheckIn?.onClick.RemoveListener(HandleCheckInClicked);
            View.BtnWheel?.onClick.RemoveListener(HandleWheelClicked);
            View.BtnStageSelect?.onClick.RemoveListener(HandleStageSelectClicked);
            View.BtnTabDraw?.onClick.RemoveListener(HandleTabDrawClicked);
            View.BtnTabEquipment?.onClick.RemoveListener(HandleTabEquipmentClicked);
        }

        private void MountRedDot(string path, Transform parent, ERedDotStyle style)
        {
            RedDotViewHandle handle = GameRedDot.Instance.CreateRedDotView(path, parent, style);
            if (handle.IsValid)
            {
                m_redDotHandles.Add(handle);
            }
        }

        private void ReleaseAllRedDots()
        {
            for (int index = 0; index < m_redDotHandles.Count; index++)
            {
                GameRedDot.Instance.DeleteRedDotView(m_redDotHandles[index]);
            }

            m_redDotHandles.Clear();
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            m_saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            m_saveModel.SaveReset += HandleSaveReset;
            m_saveModel.StageProgressChanged += HandleStageProgressChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (m_saveModel != null)
            {
                m_saveModel.SaveReset -= HandleSaveReset;
                m_saveModel.StageProgressChanged -= HandleStageProgressChanged;
                m_saveModel = null;
            }

            m_isSubscribed = false;
        }

        private void RefreshStageView()
        {
            int targetLevelID = ResolveTargetPlayableLevelID(out bool isFirstClear);
            int staminaCost = ResolveLevelStaminaCost(targetLevelID);

            if (View.TmpLevel != null)
            {
                int displayIndex = Math.Max(1, targetLevelID - GameDefine.LevelID.FIRST + 1);
                View.TmpLevel.text = FormatChineseLevelTitle(displayIndex);
            }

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

        private static string FormatChineseLevelTitle(int levelIndex)
        {
            if (levelIndex <= 0)
            {
                return "第一关";
            }

            if (levelIndex < 10)
            {
                return $"第{m_chineseDigits[levelIndex]}关";
            }

            if (levelIndex < 100)
            {
                int tens = levelIndex / 10;
                int ones = levelIndex % 10;
                string tensPrefix = tens == 1 ? "十" : $"{m_chineseDigits[tens]}十";
                string onesSuffix = ones == 0 ? string.Empty : m_chineseDigits[ones];
                return $"第{tensPrefix}{onesSuffix}关";
            }

            return $"第{levelIndex}关";
        }

        private static int ResolveTargetPlayableLevelID(out bool isFirstClear)
        {
            int highestCleared = 0;
            int selectedLevelID = 0;
            if (ModelManager.Instance != null)
            {
                PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
                highestCleared = saveModel.Data.HighestClearedLevelID;
                selectedLevelID = saveModel.SelectedLevelID;
            }

            int latestPlayable = ResolveLatestPlayableLevelID(highestCleared);

            // 若玩家在选关界面手动指定了某已解锁关卡，则首页同步展示并进入该关卡。
            if (selectedLevelID >= GameDefine.LevelID.FIRST && selectedLevelID <= latestPlayable)
            {
                if (ResolveLevelConfig(selectedLevelID) != null || !GameConfig.IsStartupLoaded)
                {
                    isFirstClear = selectedLevelID > highestCleared;
                    return selectedLevelID;
                }
            }

            isFirstClear = latestPlayable > highestCleared;
            return latestPlayable;
        }

        private static int ResolveLatestPlayableLevelID(int highestCleared)
        {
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

                // 若已通关配置表内全部关卡，则停留在已配置的最后一关供玩家复刷。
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

        private static int ResolveLevelStaminaCost(int levelID)
        {
            LevelConfig levelConfig = ResolveLevelConfig(levelID);
            if (levelConfig != null && levelConfig.StaminaCost > 0)
            {
                return levelConfig.StaminaCost;
            }

            if (ModelManager.Instance != null)
            {
                return ModelManager.Instance.Get<StaminaModel>().PerBattleCost;
            }

            return 5;
        }

        private static LevelConfig ResolveLevelConfig(int levelID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.LevelConfigTable.GetOrDefault(levelID);
        }

        private void HandleSaveReset()
        {
            RefreshStageView();
        }

        private void HandleStageProgressChanged()
        {
            RefreshStageView();
        }

        private void HandleCheckInClicked()
        {
            OpenSevenDayAsync().Forget();
        }

        private void HandleWheelClicked()
        {
            OpenWheelAsync().Forget();
        }

        private void HandleStageSelectClicked()
        {
            OpenStageSelectAsync().Forget();
        }

        private async UniTaskVoid OpenStageSelectAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.StageSelectUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 打开选关弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private async UniTaskVoid OpenSevenDayAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.SevenDayUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 打开七日签到弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private async UniTaskVoid OpenWheelAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.WheelUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 打开幸运转盘弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private void HandleStartClicked()
        {
            int targetLevelID = ResolveTargetPlayableLevelID(out bool isFirstClear);
            StartBattle(targetLevelID, isFirstClear);
        }

        private void HandleSettingsClicked()
        {
            OpenSettingsAsync().Forget();
        }

        private void HandleTabDrawClicked()
        {
            SwitchToDrawAsync().Forget();
        }

        private void HandleTabEquipmentClicked()
        {
            SwitchToEquipmentAsync().Forget();
        }

        private async UniTaskVoid OpenSettingsAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.SettingsUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 打开系统设置弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private async UniTaskVoid OpenStaminaSupplyAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.CurrencySupplyUI,
                    new CurrencySupplyUIData(GameDefine.ItemID.STAMINA));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 打开体力补给弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private async UniTaskVoid SwitchToDrawAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.DrawUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 切换抽卡界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }

        private async UniTaskVoid SwitchToEquipmentAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.EquipmentUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 切换装备界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }
    }
}
