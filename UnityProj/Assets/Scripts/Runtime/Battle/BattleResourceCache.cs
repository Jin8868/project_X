using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using Spine.Unity;
using UnityEngine;
using UnityEngine.U2D;

namespace Game.Battle
{
    /// <summary>
    /// 管理单局关卡预加载的资源句柄与统一释放回收。
    /// </summary>
    public sealed class BattleResourceCache
    {
        private const string DEFAULTBATTLEATLASLOCATION = "Atlas/Battle/ToyRoom"; // 默认战斗小图图集地址。

        private readonly Dictionary<string, IAssetHandle<SkeletonDataAsset>> m_monsterSpineHandles =
            new Dictionary<string, IAssetHandle<SkeletonDataAsset>>(StringComparer.Ordinal); // 怪物 Spine 句柄表。
        private readonly HashSet<string> m_uniqueSpinePaths =
            new HashSet<string>(StringComparer.Ordinal); // 预加载阶段去重用的 Spine 路径集合。
        private IAssetHandle<Sprite> m_backgroundHandle; // 关卡背景图资源句柄。
        private IAssetHandle<SpriteAtlas> m_battleAtlasHandle; // 战斗小图图集资源句柄。

        /// <summary>
        /// 获取已预加载的关卡背景图。
        /// </summary>
        public Sprite BackgroundSprite => m_backgroundHandle != null ? m_backgroundHandle.Asset : null;

        /// <summary>
        /// 获取已预加载的战斗图集。
        /// </summary>
        public SpriteAtlas BattleAtlas => m_battleAtlasHandle != null ? m_battleAtlasHandle.Asset : null;

        /// <summary>
        /// 获取当前已预加载的怪物 Spine 资源数量。
        /// </summary>
        public int PreloadedMonsterSpineCount => m_monsterSpineHandles.Count;

        /// <summary>
        /// 按关卡配置预加载背景图、战斗图集以及本关全部去重后的怪物 Spine 资源。
        /// </summary>
        /// <param name="levelConfig">目标关卡配置。</param>
        /// <param name="waves">本关按顺序解析出的波次配置列表。</param>
        /// <param name="cancellationToken">用于取消预加载的令牌。</param>
        /// <returns>全部关卡资源预加载完成的任务。</returns>
        /// <exception cref="ArgumentNullException">关卡或波次配置为空。</exception>
        public async UniTask PreloadLevelAsync(
            LevelConfig levelConfig,
            IReadOnlyList<WaveConfig> waves,
            CancellationToken cancellationToken)
        {
            if (levelConfig == null)
            {
                throw new ArgumentNullException(nameof(levelConfig));
            }

            if (waves == null)
            {
                throw new ArgumentNullException(nameof(waves));
            }

            // 预加载前先清理残留句柄，保证单局缓存状态干净。
            ReleaseAll();
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // 加载关卡背景图资源。
                if (!string.IsNullOrWhiteSpace(levelConfig.BackgroundPath))
                {
                    m_backgroundHandle = await ResourceManager.Instance.LoadAssetAsync<Sprite>(
                        levelConfig.BackgroundPath,
                        cancellationToken: cancellationToken);
                }

                // 加载战斗小图图集资源。
                m_battleAtlasHandle = await ResourceManager.Instance.LoadAssetAsync<SpriteAtlas>(
                    DEFAULTBATTLEATLASLOCATION,
                    cancellationToken: cancellationToken);

                // 收集本关全部波次涉及的怪物 Spine 路径并去重后逐一预加载。
                CollectUniqueMonsterSpinePaths(waves);
                foreach (string spinePath in m_uniqueSpinePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    IAssetHandle<SkeletonDataAsset> handle =
                        await ResourceManager.Instance.LoadAssetAsync<SkeletonDataAsset>(
                            spinePath,
                            cancellationToken: cancellationToken);
                    m_monsterSpineHandles[spinePath] = handle;
                }
            }
            catch
            {
                // 任意资源加载失败或被取消时回滚释放已取得的句柄。
                ReleaseAll();
                throw;
            }
            finally
            {
                m_uniqueSpinePaths.Clear();
            }
        }

        /// <summary>
        /// 尝试按 Spine 资源路径获取已预加载的骨骼数据资产。
        /// </summary>
        /// <param name="spinePath">怪物配置中的 Spine 逻辑地址。</param>
        /// <param name="skeletonData">成功时返回已加载的骨骼数据资产。</param>
        /// <returns>找到对应资源时返回 true，否则返回 false。</returns>
        public bool TryGetMonsterSkeletonData(string spinePath, out SkeletonDataAsset skeletonData)
        {
            IAssetHandle<SkeletonDataAsset> handle;
            if (!string.IsNullOrWhiteSpace(spinePath) &&
                m_monsterSpineHandles.TryGetValue(spinePath, out handle) &&
                handle != null)
            {
                skeletonData = handle.Asset;
                return skeletonData != null;
            }

            skeletonData = null;
            return false;
        }

        /// <summary>
        /// 释放当前关卡持有的全部资源句柄。
        /// </summary>
        public void ReleaseAll()
        {
            // 释放全部怪物 Spine 句柄。
            foreach (KeyValuePair<string, IAssetHandle<SkeletonDataAsset>> pair in m_monsterSpineHandles)
            {
                pair.Value?.Dispose();
            }

            m_monsterSpineHandles.Clear();
            m_uniqueSpinePaths.Clear();

            // 释放战斗图集与关卡背景图句柄。
            m_battleAtlasHandle?.Dispose();
            m_battleAtlasHandle = null;
            m_backgroundHandle?.Dispose();
            m_backgroundHandle = null;
        }

        private void CollectUniqueMonsterSpinePaths(IReadOnlyList<WaveConfig> waves)
        {
            m_uniqueSpinePaths.Clear();
            for (int waveIndex = 0; waveIndex < waves.Count; waveIndex++)
            {
                WaveConfig wave = waves[waveIndex];
                if (wave == null || wave.Monsters == null)
                {
                    continue;
                }

                for (int monsterIndex = 0; monsterIndex < wave.Monsters.Count; monsterIndex++)
                {
                    WaveMonsterEntry entry = wave.Monsters[monsterIndex];
                    if (entry == null)
                    {
                        continue;
                    }

                    MonsterConfig monsterConfig = entry.MonsterId_Ref;
                    if (monsterConfig == null)
                    {
                        AlloyConfig.Instance.TryGet(entry.MonsterId, out monsterConfig);
                    }

                    if (monsterConfig != null &&
                        monsterConfig.IsOnline &&
                        !string.IsNullOrWhiteSpace(monsterConfig.SpinePath))
                    {
                        m_uniqueSpinePaths.Add(monsterConfig.SpinePath);
                    }
                }
            }
        }
    }
}
