using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using Luban;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 提供游戏启动阶段 Luban 配置的唯一加载入口。
    /// </summary>
    public static class GameConfig
    {
        private const string CONFIGLOCATIONPREFIX = "Config/Luban/"; // Luban 二进制配置资源地址前缀。

        // 启动阶段加载的 Luban 配置表文件名列表。
        private static readonly string[] m_startupTableNames =
        {
            "uijumpconfigtable",
            "itemconfigtable",
            "monsterconfigtable",
            "waveconfigtable",
            "levelconfigtable",
            "artconfigtable",
            "behaviorconfigtable",
            "behaviorconditionconfigtable",
            "behaviorstepconfigtable",
            "unitconfigtable",
            "buffconfigtable",
            "skillconfigtable",
            "bulleteffectconfigtable",
            "bulletconfigtable",
            "weaponconfigtable",
            "equipmentconfigtable",
            "equipmentqualityruleconfigtable",
            "gachabannerconfigtable",
            "gachapoolconfigtable",
            "wheelconfigtable",
            "sevendayconfigtable",
            "gamebalanceconfigtable",
            "systempowerbudgetconfigtable",
            "currencysupplyconfigtable",
        };

        // 启动配置资源句柄列表。
        private static readonly List<IAssetHandle<TextAsset>> m_startupConfigHandles =
            new List<IAssetHandle<TextAsset>>();

        // 表名到二进制数据的映射。
        private static readonly Dictionary<string, byte[]> m_startupTableBytes =
            new Dictionary<string, byte[]>(StringComparer.Ordinal);

        /// <summary>
        /// 获取已加载的启动配置表集合。
        /// </summary>
        public static Tables StartupTables { get; private set; }

        /// <summary>
        /// 获取启动配置是否已完成加载。
        /// </summary>
        public static bool IsStartupLoaded => StartupTables != null;

        /// <summary>
        /// 加载并构造启动阶段所需的全部配置表。
        /// </summary>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>表示异步加载过程的任务。</returns>
        public static async UniTask LoadStartupAsync(CancellationToken cancellationToken)
        {
            if (StartupTables != null)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            List<IAssetHandle<TextAsset>> loadedHandles = new List<IAssetHandle<TextAsset>>(m_startupTableNames.Length);

            try
            {
                // 逐个加载启动阶段配置二进制资源，并保留句柄确保数据有效。
                m_startupTableBytes.Clear();
                for (int index = 0; index < m_startupTableNames.Length; index++)
                {
                    string tableName = m_startupTableNames[index];
                    string location = CONFIGLOCATIONPREFIX + tableName;
                    IAssetHandle<TextAsset> configHandle = await ResourceManager.Instance.LoadAssetAsync<TextAsset>(
                        location,
                        cancellationToken: cancellationToken);
                    loadedHandles.Add(configHandle);
                    m_startupTableBytes[tableName] = configHandle.Asset.bytes;
                }

                // 构造 Luban 表集合并提交已加载的资源句柄。
                StartupTables = new Tables(LoadTable);
                m_startupConfigHandles.AddRange(loadedHandles);
            }
            catch
            {
                // 构造失败时释放本次取得的资源，保持未加载状态。
                DisposeHandles(loadedHandles);
                m_startupTableBytes.Clear();
                StartupTables = null;
                throw;
            }
        }

        /// <summary>
        /// 释放启动配置占用的资源。
        /// </summary>
        public static void UnloadStartup()
        {
            // 清理表实例和资源句柄，为后续重新初始化保留入口。
            StartupTables = null;
            m_startupTableBytes.Clear();
            DisposeHandles(m_startupConfigHandles);
            m_startupConfigHandles.Clear();
        }

        private static ByteBuf LoadTable(string tableName)
        {
            byte[] tableBytes;
            if (!m_startupTableBytes.TryGetValue(tableName, out tableBytes) || tableBytes == null)
            {
                throw new InvalidOperationException($"未注册或尚未加载的启动配置表：{tableName}。");
            }

            return ByteBuf.Wrap(tableBytes);
        }

        private static void DisposeHandles(List<IAssetHandle<TextAsset>> handles)
        {
            for (int index = 0; index < handles.Count; index++)
            {
                handles[index]?.Dispose();
            }
        }
    }
}
