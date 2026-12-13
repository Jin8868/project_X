using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 通用恭喜获得弹窗控制器，支持统一展示碎片合成、转盘、7天登录与活动发放的多项道具或装备奖励。
    /// </summary>
    public sealed class RewardPopupUIController : UIController<RewardPopupUIView, RewardPopupUIData>
    {
        private const string SLOTGRAYLOCATION = "Atlas/UI/EquipmentUI/SlotGray"; // 普通道具默认底框地址。
        private const string SLOTGREENLOCATION = "Atlas/UI/EquipmentUI/SlotGreen"; // 绿色品质底框地址。
        private const string SLOTBLUELOCATION = "Atlas/UI/EquipmentUI/SlotBlue"; // 蓝色品质底框地址。
        private const string SLOTPURPLELOCATION = "Atlas/UI/EquipmentUI/SlotPurple"; // 紫色品质底框地址。

        private static readonly Vector2 m_largeCardSize = new Vector2(184f, 222f); // 1~4 项奖励时的大卡片尺寸。
        private static readonly Vector2 m_largeCardSpacing = new Vector2(20f, 20f); // 1~4 项奖励时的卡片间距。
        private static readonly Vector2 m_mediumCardSize = new Vector2(166f, 202f); // 5~8 项奖励时的中等卡片尺寸。
        private static readonly Vector2 m_mediumCardSpacing = new Vector2(16f, 18f); // 5~8 项奖励时的卡片间距。
        private static readonly Vector2 m_compactCardSize = new Vector2(142f, 178f); // 9 项及以上（十连）5×2 紧凑尺寸。
        private static readonly Vector2 m_compactCardSpacing = new Vector2(14f, 18f); // 9 项及以上时的紧凑卡片间距。

        private readonly List<RewardPopupCardItem> m_activeCards =
            new List<RewardPopupCardItem>(); // 当前已展示的奖励卡片列表。

        private readonly Stack<RewardPopupCardItem> m_pooledCards =
            new Stack<RewardPopupCardItem>(); // 回收复用的奖励卡片对象池。

        private readonly List<RewardPopupEntry> m_entries =
            new List<RewardPopupEntry>(); // 本次打开需要展示的奖励条目缓冲。

        private int m_loadVersion; // 异步图标与底框加载版本号，避免旧回调污染新弹窗。
        private bool m_isOpeningDetail; // 是否正在异步打开通用物品/装备详情弹窗。
        private CancellationTokenSource m_loadCts; // 本次打开周期内的异步取消令牌源。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnConfirm?.onClick.AddListener(HandleConfirmClicked);
            View.BtnBackdrop?.onClick.AddListener(HandleConfirmClicked);
            if (View.GoRewardCardTemplate != null)
            {
                View.GoRewardCardTemplate.SetActive(false);
            }
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override UniTask OnPrepareAsync(
            RewardPopupUIData data,
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(RewardPopupUIData data)
        {
            BindPopupData(data);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(RewardPopupUIData data)
        {
            BindPopupData(data);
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
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
            CancelLoading();
            RecycleAllCards();
            m_entries.Clear();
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
            CancelLoading();
            DestroyAllCards();
            m_entries.Clear();
            View.BtnConfirm?.onClick.RemoveListener(HandleConfirmClicked);
            View.BtnBackdrop?.onClick.RemoveListener(HandleConfirmClicked);
        }

        private void BindPopupData(RewardPopupUIData data)
        {
            string title = data != null ? data.Title : "恭喜获得";
            string subtitle = data != null ? data.Subtitle : string.Empty;
            string confirmLabel = data != null ? data.ConfirmLabel : "收入囊中";

            if (View.TmpTitle != null)
            {
                View.TmpTitle.text = title;
            }

            if (View.TmpSubtitle != null)
            {
                bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
                View.TmpSubtitle.gameObject.SetActive(hasSubtitle);
                if (hasSubtitle)
                {
                    View.TmpSubtitle.text = subtitle;
                }
            }

            if (View.TmpConfirmLabel != null)
            {
                View.TmpConfirmLabel.text = confirmLabel;
            }

            m_entries.Clear();
            if (data != null && data.Entries != null)
            {
                for (int index = 0; index < data.Entries.Count; index++)
                {
                    m_entries.Add(data.Entries[index]);
                }
            }

            RebuildRewardCards();
            LoadAllCardSprites();
        }

        private void RebuildRewardCards()
        {
            RecycleAllCards();
            if (View.GoRewardCardTemplate == null || View.RtRewardGrid == null)
            {
                return;
            }

            View.GoRewardCardTemplate.SetActive(false);
            ApplyGridLayoutForCount(m_entries.Count);
            RewardPopupCardItem template = View.GoRewardCardTemplate.GetComponent<RewardPopupCardItem>();
            if (template == null)
            {
                AlloyDebug.Error("[RewardPopupUI] go_RewardCardTemplate 缺少 RewardPopupCardItem 组件。");
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;

            for (int index = 0; index < m_entries.Count; index++)
            {
                RewardPopupEntry entry = m_entries[index];
                RewardPopupCardItem card = AcquireCard(template);
                card.gameObject.name = $"RewardCard_{index}_{entry.TargetID}";
                card.transform.SetAsLastSibling();

                string displayName = ResolveDisplayName(entry, inventoryModel);
                card.Bind(entry, displayName, entry.Count, null);
                card.gameObject.SetActive(true);
                m_activeCards.Add(card);
            }
        }

        private void ApplyGridLayoutForCount(int entryCount)
        {
            GridLayoutGroup grid = View.RtRewardGrid != null
                ? View.RtRewardGrid.GetComponent<GridLayoutGroup>()
                : null;
            if (grid == null)
            {
                return;
            }

            // 按奖励数量自适应调整卡片格尺寸，确保单抽、四项奖励与十连 5×2 阵列均完整居中不溢出。
            if (entryCount >= 9)
            {
                grid.cellSize = m_compactCardSize;
                grid.spacing = m_compactCardSpacing;
                return;
            }

            if (entryCount >= 5)
            {
                grid.cellSize = m_mediumCardSize;
                grid.spacing = m_mediumCardSpacing;
                return;
            }

            grid.cellSize = m_largeCardSize;
            grid.spacing = m_largeCardSpacing;
        }

        private RewardPopupCardItem AcquireCard(RewardPopupCardItem template)
        {
            if (m_pooledCards.Count > 0)
            {
                return m_pooledCards.Pop();
            }

            RewardPopupCardItem created = UnityEngine.Object.Instantiate(template, View.RtRewardGrid);
            created.Clicked += HandleRewardCardClicked;
            return created;
        }

        private void RecycleAllCards()
        {
            for (int index = m_activeCards.Count - 1; index >= 0; index--)
            {
                RewardPopupCardItem card = m_activeCards[index];
                if (card != null)
                {
                    card.gameObject.SetActive(false);
                    m_pooledCards.Push(card);
                }
            }

            m_activeCards.Clear();
        }

        private void DestroyAllCards()
        {
            for (int index = 0; index < m_activeCards.Count; index++)
            {
                if (m_activeCards[index] != null)
                {
                    m_activeCards[index].Clicked -= HandleRewardCardClicked;
                    UnityEngine.Object.Destroy(m_activeCards[index].gameObject);
                }
            }

            m_activeCards.Clear();

            while (m_pooledCards.Count > 0)
            {
                RewardPopupCardItem card = m_pooledCards.Pop();
                if (card != null)
                {
                    card.Clicked -= HandleRewardCardClicked;
                    UnityEngine.Object.Destroy(card.gameObject);
                }
            }
        }

        private void LoadAllCardSprites()
        {
            CancelLoading();
            if (m_activeCards.Count == 0)
            {
                return;
            }

            m_loadVersion++;
            m_loadCts = new CancellationTokenSource();
            int version = m_loadVersion;
            CancellationToken token = m_loadCts.Token;

            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;

            for (int index = 0; index < m_activeCards.Count && index < m_entries.Count; index++)
            {
                RewardPopupCardItem card = m_activeCards[index];
                RewardPopupEntry entry = m_entries[index];
                string displayName = ResolveDisplayName(entry, inventoryModel);
                LoadSingleCardVisualsAsync(card, entry, displayName, version, token).Forget();
            }
        }

        private async UniTaskVoid LoadSingleCardVisualsAsync(
            RewardPopupCardItem card,
            RewardPopupEntry entry,
            string displayName,
            int version,
            CancellationToken cancellationToken)
        {
            if (card == null)
            {
                return;
            }

            try
            {
                string frameAddress = ResolveFrameAddress(entry);
                Sprite frameSprite = await CurrencyIconCache.TryLoadSpriteAsync(frameAddress, cancellationToken);
                CurrencyIconLoadResult iconResult = entry.Kind == ERewardDisplayKind.Equipment
                    ? await CurrencyIconCache.LoadEquipmentIconAsync(entry.TargetID, cancellationToken)
                    : await CurrencyIconCache.LoadItemIconAsync(entry.TargetID, cancellationToken);

                if (cancellationToken.IsCancellationRequested || version != m_loadVersion || card == null)
                {
                    return;
                }

                card.Bind(entry, displayName, entry.Count, frameSprite);
                card.SetIconSprite(iconResult.Sprite, iconResult.IsFallback);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelLoading()
        {
            m_loadVersion++;
            if (m_loadCts != null)
            {
                m_loadCts.Cancel();
                m_loadCts.Dispose();
                m_loadCts = null;
            }
        }

        private static string ResolveDisplayName(RewardPopupEntry entry, InventoryModel inventoryModel)
        {
            if (!string.IsNullOrEmpty(entry.CustomName))
            {
                return entry.CustomName;
            }

            if (inventoryModel == null)
            {
                return entry.Kind == ERewardDisplayKind.Equipment
                    ? $"装备{entry.TargetID}"
                    : $"道具{entry.TargetID}";
            }

            return entry.Kind == ERewardDisplayKind.Equipment
                ? inventoryModel.GetEquipmentDisplayName(entry.TargetID)
                : inventoryModel.GetDisplayName(entry.TargetID);
        }

        private static string ResolveFrameAddress(RewardPopupEntry entry)
        {
            if (entry.Kind == ERewardDisplayKind.Item && !entry.HasQualityFrame)
            {
                return SLOTGRAYLOCATION;
            }

            EEquipmentQuality quality = entry.Quality;
            if (entry.Kind == ERewardDisplayKind.Equipment && !entry.HasQualityFrame && ModelManager.Instance != null)
            {
                quality = ModelManager.Instance.Get<InventoryModel>().GetEquipmentQuality(entry.TargetID);
            }

            switch (quality)
            {
                case EEquipmentQuality.Purple:
                    return SLOTPURPLELOCATION;
                case EEquipmentQuality.Blue:
                    return SLOTBLUELOCATION;
                default:
                    return SLOTGREENLOCATION;
            }
        }

        private void HandleRewardCardClicked(RewardPopupEntry entry)
        {
            OpenItemDetailAsync(entry).Forget();
        }

        private async UniTaskVoid OpenItemDetailAsync(RewardPopupEntry entry)
        {
            if (m_isOpeningDetail || UIManager.Instance == null || entry.TargetID <= 0)
            {
                return;
            }

            ItemDetailPopupUIData detailData = entry.Kind == ERewardDisplayKind.Equipment
                ? ItemDetailPopupUIData.ForEquipmentPreview(entry.TargetID)
                : ItemDetailPopupUIData.ForItem(entry.TargetID);

            m_isOpeningDetail = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.ItemDetailPopupUI, detailData);
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[RewardPopupUI] 打开物品详情弹窗失败：{exception}");
            }
            finally
            {
                m_isOpeningDetail = false;
            }
        }

        private void HandleConfirmClicked()
        {
            CloseAsync().Forget();
        }
    }
}
