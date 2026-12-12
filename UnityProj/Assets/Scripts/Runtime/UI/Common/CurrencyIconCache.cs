using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using UnityEngine;
using UnityEngine.U2D;

namespace Game.UI
{
    /// <summary>
    /// 货币、道具与装备图标的异步加载结果。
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
    /// 货币、道具、装备与抽卡界面共用的图标加载缓存，支持 YooAsset SpriteAtlas 与散图地址并自动兜底。
    /// </summary>
    public static class CurrencyIconCache
    {
        private const string ATLASPREFIX = "Atlas/"; // 图集资产在 Assets/Res/ 下的统一前缀。

        private static readonly Dictionary<string, IAssetHandle<Sprite>> m_loadedSpriteHandles =
            new Dictionary<string, IAssetHandle<Sprite>>(StringComparer.Ordinal); // 已缓存的散图精灵资源句柄。

        private static readonly Dictionary<string, IAssetHandle<SpriteAtlas>> m_loadedAtlasHandles =
            new Dictionary<string, IAssetHandle<SpriteAtlas>>(StringComparer.Ordinal); // 已缓存的 SpriteAtlas 资源句柄。

        private static readonly Dictionary<string, Sprite> m_clonedAtlasSprites =
            new Dictionary<string, Sprite>(StringComparer.Ordinal); // 由 SpriteAtlas.GetSprite 生成并复用的精灵缓存。

        private static readonly HashSet<string> m_missingLocations =
            new HashSet<string>(StringComparer.Ordinal); // 已确认缺失的地址，避免重复报错加载。

        private static readonly HashSet<string> m_missingAtlases =
            new HashSet<string>(StringComparer.Ordinal); // 已确认缺失的图集地址。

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
        /// 按装备配置 ID 异步加载对应装备图标；若目标资源缺失则自动降级返回兜底图标。
        /// </summary>
        /// <param name="equipmentID">装备配置 ID。</param>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>包含精灵与是否兜底标记的加载结果。</returns>
        public static async UniTask<CurrencyIconLoadResult> LoadEquipmentIconAsync(
            int equipmentID,
            CancellationToken cancellationToken)
        {
            string iconPath = ResolveEquipmentIconPath(equipmentID);
            Sprite sprite = await TryLoadSpriteAsync(iconPath, cancellationToken);
            if (sprite != null)
            {
                return new CurrencyIconLoadResult(sprite, false);
            }

            Sprite fallback = await TryLoadSpriteAsync(GameDefine.AssetPath.FALLBACKCURRENCYICON, cancellationToken);
            return new CurrencyIconLoadResult(fallback, true);
        }

        /// <summary>
        /// 按 YooAsset 资源地址异步加载精灵并缓存句柄（同时兼容 Atlas/X:Sprite、Atlas/X/Sprite 与散图地址）。
        /// </summary>
        /// <param name="location">相对 Assets/Res/ 且不含扩展名的精灵或图集子精灵地址。</param>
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

            if (m_missingLocations.Contains(location))
            {
                return null;
            }

            // 优先检查图集子精灵格式（支持 "Atlas/UI/EquipmentUI:WaterPistol" 与 "Atlas/UI/Icons/Item_Gem"）。
            if (TrySplitAtlasAddress(location, out string atlasLocation, out string spriteName))
            {
                Sprite atlasSprite = await TryLoadFromAtlasAsync(atlasLocation, spriteName, cancellationToken);
                if (atlasSprite != null)
                {
                    return atlasSprite;
                }
            }

            // 回退尝试直接按单张 Sprite 地址加载（兼容非图集目录散图）。
            if (m_loadedSpriteHandles.TryGetValue(location, out IAssetHandle<Sprite> cachedHandle))
            {
                if (cachedHandle != null && cachedHandle.Asset != null)
                {
                    return cachedHandle.Asset;
                }

                m_loadedSpriteHandles.Remove(location);
            }

            try
            {
                IAssetHandle<Sprite> handle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                    location,
                    cancellationToken: cancellationToken);
                if (handle != null && handle.Asset != null)
                {
                    m_loadedSpriteHandles[location] = handle;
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
        /// 释放全部已缓存的图集、精灵句柄并清空缺失记录。
        /// </summary>
        public static void ReleaseAll()
        {
            foreach (KeyValuePair<string, Sprite> pair in m_clonedAtlasSprites)
            {
                if (pair.Value != null)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
            }

            m_clonedAtlasSprites.Clear();

            foreach (KeyValuePair<string, IAssetHandle<SpriteAtlas>> pair in m_loadedAtlasHandles)
            {
                pair.Value?.Dispose();
            }

            m_loadedAtlasHandles.Clear();

            foreach (KeyValuePair<string, IAssetHandle<Sprite>> pair in m_loadedSpriteHandles)
            {
                pair.Value?.Dispose();
            }

            m_loadedSpriteHandles.Clear();
            m_missingLocations.Clear();
            m_missingAtlases.Clear();
        }

        private static async UniTask<Sprite> TryLoadFromAtlasAsync(
            string atlasLocation,
            string spriteName,
            CancellationToken cancellationToken)
        {
            string cacheKey = $"{atlasLocation}:{spriteName}";
            if (m_clonedAtlasSprites.TryGetValue(cacheKey, out Sprite cachedSprite))
            {
                if (cachedSprite != null)
                {
                    return cachedSprite;
                }

                m_clonedAtlasSprites.Remove(cacheKey);
            }

            SpriteAtlas atlas = await TryLoadAtlasAsync(atlasLocation, cancellationToken);
            if (atlas == null)
            {
                return null;
            }

            // SpriteAtlas.GetSprite 每次都会克隆一份 Sprite，按图集键缓存复用避免泄漏。
            Sprite sprite = atlas.GetSprite(spriteName);
            if (sprite != null)
            {
                m_clonedAtlasSprites[cacheKey] = sprite;
            }

            return sprite;
        }

        private static async UniTask<SpriteAtlas> TryLoadAtlasAsync(
            string atlasLocation,
            CancellationToken cancellationToken)
        {
            if (m_loadedAtlasHandles.TryGetValue(atlasLocation, out IAssetHandle<SpriteAtlas> cachedHandle))
            {
                if (cachedHandle != null && cachedHandle.Asset != null)
                {
                    return cachedHandle.Asset;
                }

                m_loadedAtlasHandles.Remove(atlasLocation);
            }

            if (m_missingAtlases.Contains(atlasLocation))
            {
                return null;
            }

            try
            {
                IAssetHandle<SpriteAtlas> handle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                    atlasLocation,
                    cancellationToken: cancellationToken);
                if (handle != null && handle.Asset != null)
                {
                    m_loadedAtlasHandles[atlasLocation] = handle;
                    return handle.Asset;
                }

                handle?.Dispose();
                m_missingAtlases.Add(atlasLocation);
                return null;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                m_missingAtlases.Add(atlasLocation);
                return null;
            }
        }

        private static bool TrySplitAtlasAddress(string location, out string atlasLocation, out string spriteName)
        {
            int colonIndex = location.LastIndexOf(':');
            if (colonIndex > 0 && colonIndex < location.Length - 1)
            {
                atlasLocation = location.Substring(0, colonIndex);
                spriteName = location.Substring(colonIndex + 1);
                return true;
            }

            if (location.StartsWith(ATLASPREFIX, StringComparison.Ordinal))
            {
                int slashIndex = location.LastIndexOf('/');
                if (slashIndex > ATLASPREFIX.Length - 1 && slashIndex < location.Length - 1)
                {
                    atlasLocation = location.Substring(0, slashIndex);
                    spriteName = location.Substring(slashIndex + 1);
                    return true;
                }
            }

            atlasLocation = string.Empty;
            spriteName = string.Empty;
            return false;
        }

        private static string ResolveEquipmentIconPath(int equipmentID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return string.Empty;
            }

            EquipmentConfig config = GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(equipmentID);
            return config != null ? config.IconPath : string.Empty;
        }
    }
}
