using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Ads;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 通用货币补给弹窗控制器，统一承接顶部货币栏加号打开的看视频、钻石兑换与道具使用流程。
    /// </summary>
    public sealed class CurrencySupplyUIController : UIController<CurrencySupplyUIView, CurrencySupplyUIData>
    {
        private readonly List<CurrencySupplyOfferSnapshot> m_offerSnapshots =
            new List<CurrencySupplyOfferSnapshot>(); // 当前货币对应的补给档位快照复用列表。

        private readonly List<CurrencySupplyOfferSnapshot> m_displayedSnapshots =
            new List<CurrencySupplyOfferSnapshot>(); // 与当前已展示卡片一一对应的快照列表，避免视频开关隐藏时错位。

        private readonly List<CurrencySupplyOfferItem> m_activeOfferItems =
            new List<CurrencySupplyOfferItem>(); // 当前已展示的补给档位卡片列表。

        private readonly Stack<CurrencySupplyOfferItem> m_pooledOfferItems =
            new Stack<CurrencySupplyOfferItem>(); // 回收复用的补给档位卡片对象池。

        private InventoryModel m_inventoryModel; // 已订阅的背包模型缓存引用。
        private StaminaModel m_staminaModel; // 已订阅的体力模型缓存引用。
        private CurrencySupplyModel m_supplyModel; // 已订阅的货币补给模型缓存引用。
        private int m_currencyID = GameDefine.ItemID.GOLD; // 当前弹窗正在展示的目标货币 ID。
        private bool m_isSubscribed; // 是否已订阅底层资产与补给变更事件。
        private int m_iconLoadVersion; // 图标异步加载版本号，防止切换货币时串图。
        private CancellationTokenSource m_iconLoadCts; // 图标异步加载取消令牌源。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnClose?.onClick.AddListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleCloseClicked);
            if (View.GoOfferItemTemplate != null)
            {
                View.GoOfferItemTemplate.SetActive(false);
            }
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override UniTask OnPrepareAsync(
            CurrencySupplyUIData data,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(CurrencySupplyUIData data)
        {
            m_currencyID = data != null && data.CurrencyID > 0
                ? data.CurrencyID
                : GameDefine.ItemID.GOLD;
            SetStatusTip(string.Empty);
            SubscribeModels();
            RefreshView(true);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(CurrencySupplyUIData data)
        {
            m_currencyID = data != null && data.CurrencyID > 0
                ? data.CurrencyID
                : GameDefine.ItemID.GOLD;
            SetStatusTip(string.Empty);
            SubscribeModels();
            RefreshView(true);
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
            RefreshView(false);
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelIconLoading();
            UnsubscribeModels();
            RecycleOfferItems();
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
            DetachAllOfferItems();
            View.BtnClose?.onClick.RemoveListener(HandleCloseClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleCloseClicked);
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            m_inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            m_staminaModel = ModelManager.Instance.Get<StaminaModel>();
            m_supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();

            m_inventoryModel.ItemChanged += HandleItemChanged;
            m_staminaModel.StaminaChanged += HandleStaminaChanged;
            m_supplyModel.SupplyStateChanged += HandleSupplyStateChanged;
            AdManager.RewardedVideoEnabledChanged += HandleRewardedVideoSwitchChanged;
            m_isSubscribed = true;
        }

        private void UnsubscribeModels()
        {
            if (!m_isSubscribed)
            {
                return;
            }

            if (m_inventoryModel != null)
            {
                m_inventoryModel.ItemChanged -= HandleItemChanged;
                m_inventoryModel = null;
            }

            if (m_staminaModel != null)
            {
                m_staminaModel.StaminaChanged -= HandleStaminaChanged;
                m_staminaModel = null;
            }

            if (m_supplyModel != null)
            {
                m_supplyModel.SupplyStateChanged -= HandleSupplyStateChanged;
                m_supplyModel = null;
            }

            AdManager.RewardedVideoEnabledChanged -= HandleRewardedVideoSwitchChanged;
            m_isSubscribed = false;
        }

        private void HandleRewardedVideoSwitchChanged(bool isEnabled)
        {
            RefreshView(true);
        }

        private void RefreshView(bool reloadIcons)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
            CurrencySupplyModel supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();

            // 刷新标题与当前目标货币余额。
            string currencyName = inventoryModel.GetDisplayName(m_currencyID);
            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = $"{currencyName}补给";
            }

            if (View.TmpBalance != null)
            {
                if (m_currencyID == GameDefine.ItemID.STAMINA)
                {
                    string staminaText = CurrencyNumberFormatter.FormatStamina(
                        staminaModel.CurrentStamina,
                        staminaModel.MaxStamina);
                    View.TmpBalance.text = $"当前：{staminaText}";
                }
                else
                {
                    View.TmpBalance.text =
                        $"当前：{CurrencyNumberFormatter.FormatAmount(inventoryModel.GetCount(m_currencyID))}";
                }
            }

            // 重新收集并渲染全部补给档位卡片。
            supplyModel.CollectOfferSnapshots(m_currencyID, m_offerSnapshots);
            RebuildOfferItems(inventoryModel, currencyName);

            if (reloadIcons)
            {
                ReloadAllIcons();
            }
        }

        private void RebuildOfferItems(InventoryModel inventoryModel, string currencyName)
        {
            RecycleOfferItems();
            if (View.GoOfferItemTemplate == null || View.RtOfferList == null)
            {
                return;
            }

            View.GoOfferItemTemplate.SetActive(false);
            CurrencySupplyOfferItem templateComponent =
                View.GoOfferItemTemplate.GetComponent<CurrencySupplyOfferItem>();
            if (templateComponent == null)
            {
                AlloyDebug.Error("[CurrencySupplyUI] go_OfferItemTemplate 缺少 CurrencySupplyOfferItem 组件。");
                return;
            }

            for (int index = 0; index < m_offerSnapshots.Count; index++)
            {
                CurrencySupplyOfferSnapshot snapshot = m_offerSnapshots[index];
                if (snapshot.SupplyType == ECurrencySupplyType.RewardedVideo && !AdManager.IsRewardedVideoEnabled)
                {
                    continue;
                }

                CurrencySupplyOfferItem item = AcquireOfferItem(templateComponent);
                item.gameObject.name = $"OfferItem_{snapshot.OfferID}";
                item.transform.SetAsLastSibling();
                string costName = snapshot.CostItemID > 0
                    ? inventoryModel.GetDisplayName(snapshot.CostItemID)
                    : string.Empty;
                long ownedCost = snapshot.CostItemID > 0
                    ? inventoryModel.GetCount(snapshot.CostItemID)
                    : 0;
                item.Bind(snapshot, currencyName, costName, ownedCost);
                item.gameObject.SetActive(true);
                m_activeOfferItems.Add(item);
                m_displayedSnapshots.Add(snapshot);
            }
        }

        private CurrencySupplyOfferItem AcquireOfferItem(CurrencySupplyOfferItem template)
        {
            if (m_pooledOfferItems.Count > 0)
            {
                return m_pooledOfferItems.Pop();
            }

            CurrencySupplyOfferItem instance = UnityEngine.Object.Instantiate(template, View.RtOfferList);
            instance.ActionClicked += HandleOfferActionClicked;
            instance.AdCompleted += HandleOfferAdCompleted;
            return instance;
        }

        private void RecycleOfferItems()
        {
            for (int index = m_activeOfferItems.Count - 1; index >= 0; index--)
            {
                CurrencySupplyOfferItem item = m_activeOfferItems[index];
                if (item != null)
                {
                    item.UnbindRedDot();
                    item.gameObject.SetActive(false);
                    m_pooledOfferItems.Push(item);
                }
            }

            m_activeOfferItems.Clear();
            m_displayedSnapshots.Clear();
        }

        private void DetachAllOfferItems()
        {
            for (int index = 0; index < m_activeOfferItems.Count; index++)
            {
                CurrencySupplyOfferItem item = m_activeOfferItems[index];
                if (item != null)
                {
                    item.UnbindRedDot();
                    item.ActionClicked -= HandleOfferActionClicked;
                    item.AdCompleted -= HandleOfferAdCompleted;
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }

            m_activeOfferItems.Clear();
            m_displayedSnapshots.Clear();

            while (m_pooledOfferItems.Count > 0)
            {
                CurrencySupplyOfferItem item = m_pooledOfferItems.Pop();
                if (item != null)
                {
                    item.UnbindRedDot();
                    item.ActionClicked -= HandleOfferActionClicked;
                    item.AdCompleted -= HandleOfferAdCompleted;
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }
        }

        private void ReloadAllIcons()
        {
            CancelIconLoading();
            m_iconLoadVersion++;
            m_iconLoadCts = new CancellationTokenSource();
            int version = m_iconLoadVersion;
            CancellationToken token = m_iconLoadCts.Token;

            LoadHeaderIconAsync(m_currencyID, version, token).Forget();
            int count = Math.Min(m_displayedSnapshots.Count, m_activeOfferItems.Count);
            for (int index = 0; index < count; index++)
            {
                LoadOfferIconAsync(m_activeOfferItems[index], m_displayedSnapshots[index], version, token).Forget();
            }
        }

        private async UniTaskVoid LoadHeaderIconAsync(
            int currencyID,
            int version,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadItemIconAsync(
                    currencyID,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_iconLoadVersion)
                {
                    return;
                }

                if (View != null && View.ImgCurrencyIcon != null && result.Sprite != null)
                {
                    View.ImgCurrencyIcon.sprite = result.Sprite;
                    View.ImgCurrencyIcon.color = result.IsFallback
                        ? new Color(0.85f, 0.92f, 1f, 1f)
                        : Color.white;
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async UniTaskVoid LoadOfferIconAsync(
            CurrencySupplyOfferItem item,
            CurrencySupplyOfferSnapshot snapshot,
            int version,
            CancellationToken cancellationToken)
        {
            if (item == null)
            {
                return;
            }

            try
            {
                // 左侧档位图标展示消耗品或目标补给货币，右侧按钮内置图标统一展示视频图标或钻石图标。
                int leftIconItemID = snapshot.SupplyType == ECurrencySupplyType.UseConsumable
                    ? snapshot.CostItemID
                    : snapshot.CurrencyID;
                CurrencyIconLoadResult leftResult = await CurrencyIconCache.LoadItemIconAsync(
                    leftIconItemID,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_iconLoadVersion || item == null)
                {
                    return;
                }

                item.SetIconSprite(leftResult.Sprite, leftResult.IsFallback);

                // 激励视频已使用统一视频按钮内置图标，仅货币兑换档位动态加载消耗货币图标。
                if (snapshot.SupplyType == ECurrencySupplyType.ItemExchange && snapshot.CostItemID > 0)
                {
                    CurrencyIconLoadResult costResult = await CurrencyIconCache.LoadItemIconAsync(
                        snapshot.CostItemID,
                        cancellationToken);
                    if (!cancellationToken.IsCancellationRequested && version == m_iconLoadVersion && item != null)
                    {
                        item.SetActionIconSprite(costResult.Sprite);
                    }

                    return;
                }

                item.SetActionIconSprite(null);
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

        private void HandleOfferActionClicked(int offerID)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            CurrencySupplyModel supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();
            supplyModel.TryExecuteOffer(offerID, HandleOfferExecuted);
            RefreshView(false);
        }

        private void HandleOfferAdCompleted(int offerID, bool isCompleted)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            if (!isCompleted)
            {
                ShowFeedbackMessage("未完整观看视频，未获得奖励");
                RefreshView(false);
                return;
            }

            CurrencySupplyModel supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();
            CurrencySupplyExecuteResult result = supplyModel.CompleteRewardedVideoOffer(offerID);
            HandleOfferExecuted(result);
        }

        private void HandleOfferExecuted(CurrencySupplyExecuteResult result)
        {
            ShowFeedbackMessage(result.Message);
            RefreshView(false);
        }

        private void ShowFeedbackMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ShowTips(message);
                SetStatusTip(string.Empty);
                return;
            }

            SetStatusTip(message);
        }

        private void HandleItemChanged(int itemID, long oldCount, long newCount)
        {
            RefreshView(false);
        }

        private void HandleStaminaChanged(int current, int max)
        {
            RefreshView(false);
        }

        private void HandleSupplyStateChanged(int currencyID)
        {
            if (currencyID == m_currencyID)
            {
                RefreshView(false);
            }
        }

        private void SetStatusTip(string message)
        {
            if (View == null || View.TmpStatusTip == null)
            {
                return;
            }

            bool hasMessage = !string.IsNullOrEmpty(message);
            View.TmpStatusTip.gameObject.SetActive(hasMessage);
            if (hasMessage)
            {
                View.TmpStatusTip.text = message;
            }
        }

        private void HandleCloseClicked()
        {
            CloseAsync().Forget();
        }
    }
}
