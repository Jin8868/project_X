using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Data;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 货币与道具图标加载结果。
    /// </summary>
    public readonly struct CurrencyIconLoadResult
    {
        /// <summary>最终用于显示的精灵，全部加载失败时可能为 null。</summary>
        public readonly Sprite Sprite;

        /// <summary>是否使用了兜底占位图标（如新美术资源尚未导入工程时）。</summary>
        public readonly bool IsFallback;

        /// <summary>
        /// 构造图标加载结果。
        /// </summary>
        /// <param name="sprite">加载得到的精灵。</param>
        /// <param name="isFallback">是否为兜底图标。</param>
        public CurrencyIconLoadResult(Sprite sprite, bool isFallback)
        {
            Sprite = sprite;
            IsFallback = isFallback;
        }
    }

    /// <summary>
    /// 货币与补给弹窗共用的图标加载缓存，复用 YooAsset 句柄并自动兜底缺失图标。
    /// </summary>
    public static class CurrencyIconCache
    {
        private static readonly Dictionary<string, IAssetHandle<Sprite>> m_loadedHandles =
            new Dictionary<string, IAssetHandle<Sprite>>(StringComparer.Ordinal); // 已缓存的精灵资源句柄。

        private static readonly HashSet<string> m_missingLocations =
            new HashSet<string>(StringComparer.Ordinal); // 已确认缺失的地址，避免重复报错加载。

        /// <summary>
        /// 按道具 ID 异步加载对应图标；若目标资源尚未放入工程，则自动降级返回兜底图标。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>包含精灵与是否兜底标记的加载结果。</returns>
        public static async UniTask<CurrencyIconLoadResult> LoadItemIconAsync(
            int itemID,
            CancellationToken cancellationToken)
        {
            InventoryModel inventoryModel = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;
            string iconPath = inventoryModel != null ? inventoryModel.GetIconPath(itemID) : string.Empty;

            Sprite sprite = await TryLoadSpriteAsync(iconPath, cancellationToken);
            if (sprite != null)
            {
                return new CurrencyIconLoadResult(sprite, false);
            }

            Sprite fallback = await TryLoadSpriteAsync(GameDefine.AssetPath.FALLBACKCURRENCYICON, cancellationToken);
            return new CurrencyIconLoadResult(fallback, true);
        }

        /// <summary>
        /// 按 YooAsset 资源地址异步加载精灵并缓存句柄。
        /// </summary>
        /// <param name="location">相对 Assets/Res/ 且不含扩展名的精灵地址。</param>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>加载成功时返回精灵，否则返回 null。</returns>
        public static async UniTask<Sprite> TryLoadSpriteAsync(
            string location,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(location) || ResourceManager.Instance == null)
            {
                return null;
            }

            if (m_loadedHandles.TryGetValue(location, out IAssetHandle<Sprite> cachedHandle))
            {
                if (cachedHandle != null && cachedHandle.Asset != null)
                {
                    return cachedHandle.Asset;
                }

                m_loadedHandles.Remove(location);
            }

            if (m_missingLocations.Contains(location))
            {
                return null;
            }

            try
            {
                IAssetHandle<Sprite> handle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                    location,
                    cancellationToken: cancellationToken);
                if (handle != null && handle.Asset != null)
                {
                    m_loadedHandles[location] = handle;
                    return handle.Asset;
                }

                handle?.Dispose();
                m_missingLocations.Add(location);
                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                // 资源尚未导入工程时静默记录缺失，避免刷屏阻断 UI 流程。
                m_missingLocations.Add(location);
                return null;
            }
        }

        /// <summary>
        /// 释放全部已缓存的图标句柄并清空缺失记录。
        /// </summary>
        public static void ReleaseAll()
        {
            foreach (KeyValuePair<string, IAssetHandle<Sprite>> pair in m_loadedHandles)
            {
                pair.Value?.Dispose();
            }

            m_loadedHandles.Clear();
            m_missingLocations.Clear();
        }
    }
}
