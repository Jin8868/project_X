using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 全项目通用顶部货币栏组件，支持按货币 ID 列表动态展示图标、数量、体力倒计时及内置补给弹窗入口。
    /// </summary>
    public sealed class CurrencyHeaderWidget : MonoBehaviour
    {
        private const float STAMINATICKINTERVAL = 1f; // 体力倒计时刷新间隔（秒）。
        private const float WIDTHFORTWOORLESS = 220f; // 展示 1~2 种货币时的统一紧凑槽位宽度。
        private const float WIDTHFORTHREE = 204f; // 展示 3 种货币时的统一紧凑槽位宽度（预留右侧设置按钮与清晰间距）。
        private const float WIDTHFORFOURORMORE = 174f; // 展示 4 种及以上货币时的统一紧凑槽位宽度。

        [SerializeField]
        private RectTransform m_slotContainer; // 货币槽位水平排列容器。

        [SerializeField]
        private CurrencySlotItem m_slotTemplate; // 隐藏的货币槽位克隆模板。

        private readonly List<CurrencySlotItem> m_activeSlots =
            new List<CurrencySlotItem>(); // 当前激活显示的货币槽位列表。

        private readonly Stack<CurrencySlotItem> m_pooledSlots =
            new Stack<CurrencySlotItem>(); // 回收复用的货币槽位对象池。

        private readonly List<int> m_currencyIDs =
            new List<int>(); // 当前展示的货币配置 ID 列表。

        private InventoryModel m_inventoryModel; // 已订阅的背包模型缓存引用。
        private StaminaModel m_staminaModel; // 已订阅的体力模型缓存引用。
        private PlayerSaveModel m_playerSaveModel; // 已订阅的玩家存档模型缓存引用。
        private bool m_isSubscribed; // 是否已订阅背包与体力模型变更事件。
        private bool m_hasStaminaSlot; // 当前展示列表中是否包含体力槽位。
        private bool m_isOpeningSupply; // 是否正在异步打开货币补给弹窗，防止连点重复打开。
        private float m_staminaTickAccumulator; // 体力倒计时秒级节拍累计器。
        private int m_iconLoadVersion; // 图标异步加载版本号，用于丢弃过期回调。
        private CancellationTokenSource m_iconLoadCts; // 图标加载取消令牌源。

        /// <summary>
        /// 点击未配置补给渠道的货币槽位时触发（参数：货币 ID、来源说明文案），便于接入全局轻提示。
        /// </summary>
        public event Action<int, string> SourceTipRequested;

        /// <summary>
        /// 按传入的货币 ID 列表显示并刷新顶部货币栏（兼容 List&lt;int&gt; 与数组）。
        /// </summary>
        /// <param name="currencyIDs">需要显示的货币配置 ID 列表（来自 GameDefine.ItemID）。</param>
        public void Show(IReadOnlyList<int> currencyIDs)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            m_currencyIDs.Clear();
            m_hasStaminaSlot = false;
            if (currencyIDs != null)
            {
                for (int index = 0; index < currencyIDs.Count; index++)
                {
                    int currencyID = currencyIDs[index];
                    if (currencyID <= 0 || ContainsCurrencyID(currencyID))
                    {
                        continue;
                    }

                    m_currencyIDs.Add(currencyID);
                    if (currencyID == GameDefine.ItemID.STAMINA)
                    {
                        m_hasStaminaSlot = true;
                    }
                }
            }

            EnsureTemplateHidden();
            SubscribeModels();
            RebuildSlots();
            RefreshAll(false);
            LoadAllIcons();
            m_staminaTickAccumulator = 0f;
        }

        /// <summary>
        /// 隐藏顶部货币栏并退订底层模型事件。
        /// </summary>
        public void Hide()
        {
            CancelIconLoading();
            UnsubscribeModels();
            RecycleAllSlots();
            m_currencyIDs.Clear();
            m_hasStaminaSlot = false;
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 立即刷新当前所有货币槽位的余额、体力倒计时与加号状态。
        /// </summary>
        /// <param name="playPulse">是否播放数值跳动缩放反馈。</param>
        public void RefreshAll(bool playPulse = false)
        {
            if (m_activeSlots.Count == 0 || ModelManager.Instance == null)
            {
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
            for (int index = 0; index < m_activeSlots.Count; index++)
            {
                RefreshSlot(m_activeSlots[index], inventoryModel, staminaModel, playPulse);
            }
        }

        private void OnEnable()
        {
            if (m_currencyIDs.Count > 0)
            {
                SubscribeModels();
                RefreshAll(false);
            }
        }

        private void OnDisable()
        {
            CancelIconLoading();
            UnsubscribeModels();
        }

        private void OnDestroy()
        {
            CancelIconLoading();
            UnsubscribeModels();
            DetachAllSlotListeners();
            SourceTipRequested = null;
        }

        private void Update()
        {
            if (!m_hasStaminaSlot || m_activeSlots.Count == 0 || ModelManager.Instance == null)
            {
                return;
            }

            m_staminaTickAccumulator += Time.unscaledDeltaTime;
            if (m_staminaTickAccumulator < STAMINATICKINTERVAL)
            {
                return;
            }

            m_staminaTickAccumulator -= STAMINATICKINTERVAL;
            StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
            staminaModel.SyncRegen();
            RefreshStaminaSlotOnly(staminaModel, false);
        }

        private void EnsureTemplateHidden()
        {
            if (m_slotTemplate != null && m_slotTemplate.gameObject.activeSelf)
            {
                m_slotTemplate.gameObject.SetActive(false);
            }
        }

        private void RebuildSlots()
        {
            RecycleAllSlots();
            if (m_slotContainer == null || m_slotTemplate == null || m_currencyIDs.Count == 0)
            {
                return;
            }

            CurrencySupplyModel supplyModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<CurrencySupplyModel>()
                : null;
            float slotWidth = ResolveSlotWidth(m_currencyIDs.Count);

            for (int index = 0; index < m_currencyIDs.Count; index++)
            {
                int currencyID = m_currencyIDs[index];
                CurrencySlotItem slot = AcquireSlot();
                slot.gameObject.name = $"CurrencySlot_{currencyID}";
                slot.transform.SetAsLastSibling();
                bool showAddButton = supplyModel != null && supplyModel.HasEnabledSupply(currencyID);
                slot.Bind(currencyID, showAddButton, slotWidth);
                slot.gameObject.SetActive(true);
                m_activeSlots.Add(slot);
            }
        }

        private CurrencySlotItem AcquireSlot()
        {
            if (m_pooledSlots.Count > 0)
            {
                return m_pooledSlots.Pop();
            }

            CurrencySlotItem instance = Instantiate(m_slotTemplate, m_slotContainer);
            instance.AddClicked += HandleSlotAddClicked;
            instance.SlotClicked += HandleSlotBodyClicked;
            return instance;
        }

        private void RecycleAllSlots()
        {
            for (int index = m_activeSlots.Count - 1; index >= 0; index--)
            {
                CurrencySlotItem slot = m_activeSlots[index];
                if (slot != null)
                {
                    slot.UnbindRedDot();
                    slot.gameObject.SetActive(false);
                    m_pooledSlots.Push(slot);
                }
            }

            m_activeSlots.Clear();
        }

        private void DetachAllSlotListeners()
        {
            for (int index = 0; index < m_activeSlots.Count; index++)
            {
                CurrencySlotItem slot = m_activeSlots[index];
                if (slot != null)
                {
                    slot.UnbindRedDot();
                    slot.AddClicked -= HandleSlotAddClicked;
                    slot.SlotClicked -= HandleSlotBodyClicked;
                }
            }

            foreach (CurrencySlotItem slot in m_pooledSlots)
            {
                if (slot != null)
                {
                    slot.UnbindRedDot();
                    slot.AddClicked -= HandleSlotAddClicked;
                    slot.SlotClicked -= HandleSlotBodyClicked;
                }
            }
        }

        private void SubscribeModels()
        {
            if (m_isSubscribed || ModelManager.Instance == null)
            {
                return;
            }

            m_inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            m_staminaModel = ModelManager.Instance.Get<StaminaModel>();
            m_playerSaveModel = ModelManager.Instance.Get<PlayerSaveModel>();

            m_inventoryModel.ItemChanged += HandleItemChanged;
            m_staminaModel.StaminaChanged += HandleStaminaChanged;
            m_playerSaveModel.SaveReset += HandleSaveReset;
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

            if (m_playerSaveModel != null)
            {
                m_playerSaveModel.SaveReset -= HandleSaveReset;
                m_playerSaveModel = null;
            }

            m_isSubscribed = false;
        }

        private void HandleItemChanged(int itemID, long oldCount, long newCount)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
            for (int index = 0; index < m_activeSlots.Count; index++)
            {
                CurrencySlotItem slot = m_activeSlots[index];
                if (slot != null && slot.CurrencyID == itemID)
                {
                    RefreshSlot(slot, inventoryModel, staminaModel, newCount != oldCount);
                }
            }
        }

        private void HandleStaminaChanged(int current, int max)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            RefreshStaminaSlotOnly(ModelManager.Instance.Get<StaminaModel>(), true);
        }

        private void HandleSaveReset()
        {
            RefreshAll(false);
        }

        private void RefreshStaminaSlotOnly(StaminaModel staminaModel, bool playPulse)
        {
            for (int index = 0; index < m_activeSlots.Count; index++)
            {
                CurrencySlotItem slot = m_activeSlots[index];
                if (slot != null && slot.CurrencyID == GameDefine.ItemID.STAMINA)
                {
                    slot.SetAmountText(
                        CurrencyNumberFormatter.FormatStamina(staminaModel.CurrentStamina, staminaModel.MaxStamina),
                        playPulse);
                    bool showCountdown = !staminaModel.IsFull;
                    string countdownText = showCountdown
                        ? CurrencyNumberFormatter.FormatCountdown(staminaModel.SecondsToNextRegen)
                        : string.Empty;
                    slot.SetCountdown(countdownText, showCountdown);
                }
            }
        }

        private static void RefreshSlot(
            CurrencySlotItem slot,
            InventoryModel inventoryModel,
            StaminaModel staminaModel,
            bool playPulse)
        {
            if (slot == null)
            {
                return;
            }

            if (slot.CurrencyID == GameDefine.ItemID.STAMINA)
            {
                slot.SetAmountText(
                    CurrencyNumberFormatter.FormatStamina(staminaModel.CurrentStamina, staminaModel.MaxStamina),
                    playPulse);
                bool showCountdown = !staminaModel.IsFull;
                string countdownText = showCountdown
                    ? CurrencyNumberFormatter.FormatCountdown(staminaModel.SecondsToNextRegen)
                    : string.Empty;
                slot.SetCountdown(countdownText, showCountdown);
                return;
            }

            long count = inventoryModel.GetCount(slot.CurrencyID);
            slot.SetAmountText(CurrencyNumberFormatter.FormatAmount(count), playPulse);
            slot.SetCountdown(string.Empty, false);
        }

        private void LoadAllIcons()
        {
            CancelIconLoading();
            if (m_activeSlots.Count == 0)
            {
                return;
            }

            m_iconLoadVersion++;
            m_iconLoadCts = new CancellationTokenSource();
            int version = m_iconLoadVersion;
            CancellationToken token = m_iconLoadCts.Token;
            for (int index = 0; index < m_activeSlots.Count; index++)
            {
                LoadSlotIconAsync(m_activeSlots[index], version, token).Forget();
            }
        }

        private async UniTaskVoid LoadSlotIconAsync(
            CurrencySlotItem slot,
            int version,
            CancellationToken cancellationToken)
        {
            if (slot == null)
            {
                return;
            }

            int currencyID = slot.CurrencyID;
            try
            {
                CurrencyIconLoadResult result = await CurrencyIconCache.LoadItemIconAsync(
                    currencyID,
                    cancellationToken);
                if (cancellationToken.IsCancellationRequested || version != m_iconLoadVersion || slot == null)
                {
                    return;
                }

                if (slot.CurrencyID == currencyID)
                {
                    slot.SetIconSprite(result.Sprite, result.IsFallback);
                }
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

        private void HandleSlotAddClicked(int currencyID)
        {
            OpenSupplyPopupAsync(currencyID).Forget();
        }

        private void HandleSlotBodyClicked(int currencyID)
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            CurrencySupplyModel supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();
            if (supplyModel.HasEnabledSupply(currencyID))
            {
                OpenSupplyPopupAsync(currencyID).Forget();
                return;
            }

            string tip = ModelManager.Instance.Get<InventoryModel>().GetSourceTip(currencyID);
            if (SourceTipRequested != null)
            {
                SourceTipRequested.Invoke(currencyID, tip);
            }
            else
            {
                AlloyDebug.Log($"[CurrencyHeader] {tip}");
            }
        }

        private async UniTaskVoid OpenSupplyPopupAsync(int currencyID)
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
                    new CurrencySupplyUIData(currencyID));
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[CurrencyHeader] 打开货币补给弹窗失败（currencyID={currencyID}）：{exception}");
            }
            finally
            {
                m_isOpeningSupply = false;
            }
        }

        private bool ContainsCurrencyID(int currencyID)
        {
            for (int index = 0; index < m_currencyIDs.Count; index++)
            {
                if (m_currencyIDs[index] == currencyID)
                {
                    return true;
                }
            }

            return false;
        }

        private static float ResolveSlotWidth(int count)
        {
            if (count <= 2)
            {
                return WIDTHFORTWOORLESS;
            }

            if (count == 3)
            {
                return WIDTHFORTHREE;
            }

            return WIDTHFORFOURORMORE;
        }
    }
}
