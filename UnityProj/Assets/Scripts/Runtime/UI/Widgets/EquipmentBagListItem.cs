using System;
using System.Threading;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 装备背包无限列表单项展示数据。
    /// </summary>
    public readonly struct EquipmentBagItemData
    {
        /// <summary>装备只读领域快照。</summary>
        public readonly EquipmentItemSnapshot Snapshot;

        /// <summary>品质对应的底框精灵。</summary>
        public readonly Sprite FrameSprite;

        /// <summary>紫装外围流光贴图。</summary>
        public readonly Sprite PurpleGlowSprite;

        /// <summary>已激活金色星图标精灵。</summary>
        public readonly Sprite StarSprite;

        /// <summary>点击格子时的具名回调（参数：装备实例 Uid）。</summary>
        public readonly Action<int> OnClicked;

        /// <summary>
        /// 构造背包装备列表单项数据。
        /// </summary>
        /// <param name="snapshot">装备只读领域快照。</param>
        /// <param name="frameSprite">品质底框精灵。</param>
        /// <param name="purpleGlowSprite">紫装外围流光贴图。</param>
        /// <param name="starSprite">已激活金色星图标精灵。</param>
        /// <param name="onClicked">点击具名回调。</param>
        public EquipmentBagItemData(
            EquipmentItemSnapshot snapshot,
            Sprite frameSprite,
            Sprite purpleGlowSprite,
            Sprite starSprite,
            Action<int> onClicked)
        {
            Snapshot = snapshot;
            FrameSprite = frameSprite;
            PurpleGlowSprite = purpleGlowSprite;
            StarSprite = starSprite;
            OnClicked = onClicked;
        }
    }

    /// <summary>
    /// 装备背包无限列表复用项：承接框架 UIInfiniteList 的对象池复用、左上对齐网格布局与异步图标防串图加载。
    /// </summary>
    public sealed class EquipmentBagListItem : UIListItem
    {
        private EquipmentSlotCell m_cell; // 复用的装备格子视觉组件。
        private Action<int> m_onClicked; // 当前绑定数据对应的点击回调。
        private CancellationTokenSource m_iconCts; // 当前绑定周期的异步图标取消源。

        /// <inheritdoc/>
        protected override void OnInitialize()
        {
            m_cell = GetComponent<EquipmentSlotCell>();
            if (m_cell == null)
            {
                m_cell = gameObject.AddComponent<EquipmentSlotCell>();
            }

            m_cell.Initialize(false, EEquipmentSlot.Weapon);
            m_cell.Clicked += HandleCellClicked;
        }

        /// <inheritdoc/>
        protected override void OnBind()
        {
            if (!(Data is EquipmentBagItemData itemData) || m_cell == null)
            {
                return;
            }

            CancelIconLoading();
            m_onClicked = itemData.OnClicked;
            m_cell.BindEquipment(
                itemData.Snapshot,
                itemData.FrameSprite,
                itemData.PurpleGlowSprite,
                itemData.StarSprite,
                false);

            m_iconCts = new CancellationTokenSource();
            LoadIconAsync(
                itemData.Snapshot.Uid,
                itemData.Snapshot.ConfigID,
                BindingVersion,
                m_iconCts.Token).Forget();
        }

        /// <inheritdoc/>
        protected override void OnUnbind()
        {
            CancelIconLoading();
            m_onClicked = null;
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            CancelIconLoading();
            m_onClicked = null;
            if (m_cell != null)
            {
                m_cell.Clicked -= HandleCellClicked;
            }
        }

        private async UniTaskVoid LoadIconAsync(
            int expectedUid,
            int configID,
            uint expectedVersion,
            CancellationToken cancellationToken)
        {
            try
            {
                CurrencyIconLoadResult result =
                    await CurrencyIconCache.LoadEquipmentIconAsync(configID, cancellationToken);
                if (cancellationToken.IsCancellationRequested ||
                    BindingVersion != expectedVersion ||
                    m_cell == null ||
                    result.Sprite == null)
                {
                    return;
                }

                m_cell.ApplyLoadedIcon(expectedUid, result.Sprite);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelIconLoading()
        {
            if (m_iconCts == null)
            {
                return;
            }

            m_iconCts.Cancel();
            m_iconCts.Dispose();
            m_iconCts = null;
        }

        private void HandleCellClicked(int uid)
        {
            m_onClicked?.Invoke(uid);
        }
    }
}
