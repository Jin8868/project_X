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
    /// 装备主界面控制器：负责 6 槽穿戴展示、可滚动 5 列装备背包、紫装流光、实时总攻血面板、一键最强、批量分解绿装及打开通用详情弹窗。
    /// </summary>
    public sealed class EquipmentUIController : UIController<EquipmentUIView>
    {
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 灰色空槽底框地址。
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿色品质底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝色品质底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫色品质底框地址。
        private const string PURPLEGLOWLOCATION = "Atlas/UI/Common/PurpleGlowFrame"; // 紫装流光边框地址。
        private const string ICONSTARLOCATION = "Atlas/UI/Common/IconStar"; // 已激活金色星图标地址。

        private static readonly EEquipmentSlot[] m_slotOrder =
        {
            EEquipmentSlot.Weapon,
            EEquipmentSlot.Gloves,
            EEquipmentSlot.Battery,
            EEquipmentSlot.Vest,
            EEquipmentSlot.Helmet,
            EEquipmentSlot.Spring,
        }; // 6 个穿戴槽位与按钮的固定映射顺序。

        private readonly EquipmentSlotCell[] m_wearSlotCells =
            new EquipmentSlotCell[6]; // 上方 6 个穿戴位格子组件。

        private readonly List<EquipmentItemSnapshot> m_snapshotBuffer =
            new List<EquipmentItemSnapshot>(32); // 收集全背包装备时复用的快照列表缓冲。

        private readonly List<EquipmentBagItemData> m_bagItemDataBuffer =
            new List<EquipmentBagItemData>(32); // 供框架无限列表绑定的未穿戴装备数据缓冲。

        private readonly List<RedDotViewHandle> m_redDotHandles =
            new List<RedDotViewHandle>(10); // 装备页签、一键穿戴及 6 槽强化红点视图句柄。

        private bool m_isSwitchingTab; // 是否正处于底部页签切换过程中。
        private bool m_isOpeningPopup; // 是否正在打开详情或奖励弹窗，防止连点重复打开。
        private bool m_isSubscribed; // 是否已订阅装备、背包与存档事件。
        private bool m_isBagListBound; // 框架无限列表是否已完成首次数据源绑定。
        private int m_iconLoadVersion; // 上方 6 槽异步图标加载版本号，防止切换时串图。
        private CurrencyHeaderWidget m_currencyHeader; // 顶部通用货币栏组件引用。
        private CancellationTokenSource m_iconLoadCts; // 当前刷新周期内的图标加载取消源。
        private Sprite m_slotGraySprite; // 缓存空槽灰框精灵。
        private Sprite m_slotGreenSprite; // 缓存绿框精灵。
        private Sprite m_slotBlueSprite; // 缓存蓝框精灵。
        private Sprite m_slotPurpleSprite; // 缓存紫框精灵。
        private Sprite m_purpleGlowSprite; // 缓存紫装流光精灵。
        private Sprite m_starActiveSprite; // 缓存已激活金色星精灵。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            m_currencyHeader = View.GoCurrencyHeader != null
                ? View.GoCurrencyHeader.GetComponent<CurrencyHeaderWidget>()
                : null;

            if (View.GoEquipmentActions != null)
            {
                View.GoEquipmentActions.SetActive(false);
            }

            View.BtnTabHome?.onClick.AddListener(HandleTabHomeClicked);
            View.BtnTabDraw?.onClick.AddListener(HandleTabDrawClicked);
            View.BtnEquipBest?.onClick.AddListener(HandleEquipBestClicked);
            View.BtnBatchDismantle?.onClick.AddListener(HandleBatchDismantleClicked);

            InitializeWearSlots();
            MountAllRedDots();
        }

        // 每次打开前预加载品质底框与紫装流光贴图。
        protected override async UniTask OnPrepareAsync(
            UIEmptyData data,
            CancellationToken cancellationToken)
        {
            await EnsureFrameSpritesLoadedAsync(cancellationToken);
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_isOpeningPopup = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
            SubscribeModels();
            RefreshAll();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_isOpeningPopup = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
            SubscribeModels();
            RefreshAll();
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
            RefreshAll();
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelIconLoading();
            UnsubscribeModels();
            m_isOpeningPopup = false;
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
            CancelIconLoading();
            UnsubscribeModels();
            ReleaseAllRedDots();
            DetachCellListeners();
            View.ListInventory?.Clear(true);
            m_isBagListBound = false;
            View.BtnTabHome?.onClick.RemoveListener(HandleTabHomeClicked);
            View.BtnTabDraw?.onClick.RemoveListener(HandleTabDrawClicked);
            View.BtnEquipBest?.onClick.RemoveListener(HandleEquipBestClicked);
            View.BtnBatchDismantle?.onClick.RemoveListener(HandleBatchDismantleClicked);
        }

        private void MountAllRedDots()
        {
            // 挂载底部导航页签、一键最强按钮与上方 6 个穿戴槽位的可强化/升阶红点视图。
            MountRedDot(RedDotPaths.HOME, View.RtTabHomeRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.DRAW, View.RtTabDrawRedDot, ERedDotStyle.Exclamation);
            MountRedDot(RedDotPaths.EQUIPMENT, View.RtTabEquipmentRedDot, ERedDotStyle.Dot);
            MountRedDot(RedDotPaths.EQUIPMENTBETTERGEAR, GameRedDot.FindMount(View.BtnEquipBest), ERedDotStyle.Dot);

            for (int index = 0; index < m_wearSlotCells.Length && index < m_slotOrder.Length; index++)
            {
                EquipmentSlotCell cell = m_wearSlotCells[index];
                if (cell != null)
                {
                    string slotPath = RedDotPaths.GetEquipmentSlotUpgradePath(m_slotOrder[index]);
                    MountRedDot(slotPath, cell.RedDotMount, ERedDotStyle.Dot);
                }
            }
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

        private void InitializeWearSlots()
        {
            Button[] slotButtons =
            {
                View.BtnWaterPistolSlot,
                View.BtnGlovesSlot,
                View.BtnBatterySlot,
                View.BtnVestSlot,
                View.BtnHelmetSlot,
                View.BtnSpringSlot,
            };

            for (int index = 0; index < slotButtons.Length && index < m_wearSlotCells.Length; index++)
            {
                Button btn = slotButtons[index];
                if (btn == null)
                {
                    continue;
                }

                EquipmentSlotCell cell = btn.GetComponent<EquipmentSlotCell>();
                if (cell == null)
                {
                    cell = btn.gameObject.AddComponent<EquipmentSlotCell>();
                }

                cell.Initialize(true, m_slotOrder[index]);
                cell.Clicked += HandleSlotOrBagCellClicked;
                m_wearSlotCells[index] = cell;
            }
        }

        private async UniTask EnsureFrameSpritesLoadedAsync(CancellationToken cancellationToken)
        {
            if (m_slotGraySprite == null)
            {
                m_slotGraySprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTGRAYLOCATION, cancellationToken);
            }

            if (m_slotGreenSprite == null)
            {
                m_slotGreenSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTGREENLOCATION, cancellationToken);
            }

            if (m_slotBlueSprite == null)
            {
                m_slotBlueSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTBLUELOCATION, cancellationToken);
            }

            if (m_slotPurpleSprite == null)
            {
                m_slotPurpleSprite = await CurrencyIconCache.TryLoadSpriteAsync(SLOTPURPLELOCATION, cancellationToken);
            }

            if (m_purpleGlowSprite == null)
            {
                m_purpleGlowSprite = await CurrencyIconCache.TryLoadSpriteAsync(PURPLEGLOWLOCATION, cancellationToken);
            }

            if (m_starActiveSprite == null)
            {
                m_starActiveSprite = await CurrencyIconCache.TryLoadSpriteAsync(ICONSTARLOCATION, cancellationToken);
            }
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<EquipmentModel>().EquipmentChanged += HandleModelChanged;
            ModelManager.Instance.Get<PlayerSaveModel>().SaveReset += HandleModelChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (!m_isSubscribed || ModelManager.Instance == null)
            {
                m_isSubscribed = false;
                return;
            }

            ModelManager.Instance.Get<EquipmentModel>().EquipmentChanged -= HandleModelChanged;
            ModelManager.Instance.Get<PlayerSaveModel>().SaveReset -= HandleModelChanged;
            m_isSubscribed = false;
        }

        private void DetachCellListeners()
        {
            for (int index = 0; index < m_wearSlotCells.Length; index++)
            {
                if (m_wearSlotCells[index] != null)
                {
                    m_wearSlotCells[index].Clicked -= HandleSlotOrBagCellClicked;
                }
            }
        }

        private void RefreshAll()
        {
            if (ModelManager.Instance == null || View == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();

            // 1. 刷新中央攻击力与生命值总属性。
            ComposedPlayerStats stats = equipmentModel.ComposePlayerStats();
            if (View.TmpAttackValue != null)
            {
                View.TmpAttackValue.text = CurrencyNumberFormatter.FormatAmount(Mathf.RoundToInt(stats.Atk));
            }

            if (View.TmpHealthValue != null)
            {
                View.TmpHealthValue.text = CurrencyNumberFormatter.FormatAmount(Mathf.RoundToInt(stats.MaxHp));
            }

            // 2. 刷新上方 6 个穿戴槽位与下方背包格子，并异步拉取图标。
            CancelIconLoading();
            m_iconLoadVersion++;
            m_iconLoadCts = new CancellationTokenSource();
            int version = m_iconLoadVersion;
            CancellationToken token = m_iconLoadCts.Token;

            for (int index = 0; index < m_wearSlotCells.Length; index++)
            {
                EquipmentSlotCell cell = m_wearSlotCells[index];
                if (cell == null)
                {
                    continue;
                }

                if (equipmentModel.TryGetEquippedSnapshot(m_slotOrder[index], out EquipmentItemSnapshot equipped))
                {
                    cell.BindEquipment(
                        equipped,
                        ResolveQualityFrame(equipped.Quality),
                        m_purpleGlowSprite,
                        m_starActiveSprite,
                        false);
                    LoadCellIconAsync(cell, equipped.Uid, equipped.ConfigID, version, token).Forget();
                }
                else
                {
                    cell.BindEmpty(m_slotGraySprite);
                }
            }

            // 4. 下方背包通过框架 UIInfiniteList 从左上起排列展示全部未穿戴装备；为空时展示提示文案。
            equipmentModel.CollectAllSnapshots(m_snapshotBuffer);
            m_bagItemDataBuffer.Clear();
            for (int index = 0; index < m_snapshotBuffer.Count; index++)
            {
                EquipmentItemSnapshot item = m_snapshotBuffer[index];
                if (item.IsEquipped)
                {
                    continue;
                }

                m_bagItemDataBuffer.Add(new EquipmentBagItemData(
                    item,
                    ResolveQualityFrame(item.Quality),
                    m_purpleGlowSprite,
                    m_starActiveSprite,
                    HandleSlotOrBagCellClicked));
            }

            if (View.ListInventory != null)
            {
                if (!m_isBagListBound)
                {
                    View.ListInventory.BindData(m_bagItemDataBuffer);
                    m_isBagListBound = true;
                }
                else
                {
                    View.ListInventory.Refresh();
                }
            }

            if (View.TmpEmptyBagTip != null)
            {
                bool isBagEmpty = m_bagItemDataBuffer.Count == 0;
                View.TmpEmptyBagTip.gameObject.SetActive(isBagEmpty);
                if (isBagEmpty)
                {
                    View.TmpEmptyBagTip.text = "当前无可用装备";
                }
            }
        }

        private async UniTaskVoid LoadCellIconAsync(
            EquipmentSlotCell cell,
            int expectedUid,
            int configID,
            int version,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadEquipmentIconAsync(
                    configID,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_iconLoadVersion || cell == null)
                {
                    return;
                }

                cell.ApplyLoadedIcon(expectedUid, result.Sprite);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelIconLoading()
        {
            m_iconLoadVersion++;
            if (m_iconLoadCts != null)
            {
                m_iconLoadCts.Cancel();
                m_iconLoadCts.Dispose();
                m_iconLoadCts = null;
            }
        }

        private Sprite ResolveQualityFrame(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple: return m_slotPurpleSprite;
                case EEquipmentQuality.Blue: return m_slotBlueSprite;
                default: return m_slotGreenSprite;
            }
        }

        private void HandleModelChanged()
        {
            RefreshAll();
        }

        private void HandleSlotOrBagCellClicked(int equipmentUid)
        {
            if (equipmentUid <= 0)
            {
                return;
            }

            OpenEquipmentDetailAsync(equipmentUid).Forget();
        }

        private void HandleEquipBestClicked()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            EquipmentOperationResult result = ModelManager.Instance.Get<EquipmentModel>().TryEquipBestAll();
            AlloyDebug.Log($"[EquipmentUI] {result.Message}");
        }

        private void HandleBatchDismantleClicked()
        {
            OpenDismantlePopupAsync().Forget();
        }

        private async UniTaskVoid OpenDismantlePopupAsync()
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.EquipmentDismantlePopupUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUI] 打开分解装备选择弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private async UniTaskVoid OpenEquipmentDetailAsync(int equipmentUid)
        {
            if (m_isOpeningPopup || UIManager.Instance == null)
            {
                return;
            }

            m_isOpeningPopup = true;
            try
            {
                await UIManager.Instance.OpenAsync(
                    GameUI.ItemDetailPopupUI,
                    ItemDetailPopupUIData.ForOwnedEquipment(equipmentUid));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUI] 打开装备详情弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningPopup = false;
            }
        }

        private void HandleTabHomeClicked()
        {
            SwitchToHomeAsync().Forget();
        }

        private void HandleTabDrawClicked()
        {
            SwitchToDrawAsync().Forget();
        }

        private async UniTaskVoid SwitchToHomeAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.HomeUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUI] 切换首页失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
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
                AlloyDebug.Error($"[EquipmentUI] 切换抽卡界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }
    }
}
