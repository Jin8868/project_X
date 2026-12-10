using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;
using UnityEngine.SceneManagement;

namespace Game.Battle
{
    /// <summary>
    /// 准备状态：校验关卡与波次配置，预加载本关资源并异步加载战斗场景。
    /// </summary>
    public sealed class BattlePrepareState : BattleStateBase
    {
        private const string BATTLESCENELOCATION = "Scenes/Battle"; // 战斗场景的 YooAsset 逻辑地址。

        private enum EPrepareStatus
        {
            Loading,
            Succeeded,
            Failed,
        }

        private EPrepareStatus m_status; // 当前准备阶段的异步加载状态。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_status = EPrepareStatus.Loading;
            PrepareLevelAsync(StateCancellationToken).Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (m_status == EPrepareStatus.Succeeded)
            {
                ChangeState<BattleEnterState>();
                return;
            }

            if (m_status == EPrepareStatus.Failed)
            {
                Context.Result = EBattleResult.Aborted;
                ChangeState<BattleCleanupState>();
            }
        }

        private async UniTaskVoid PrepareLevelAsync(CancellationToken cancellationToken)
        {
            ISceneHandle loadedScene = null;
            try
            {
                // 解析目标关卡配置以及本关关联的全部波次配置。
                LevelConfig levelConfig;
                if (!AlloyConfig.Instance.TryGet(Context.LevelID, out levelConfig) || levelConfig == null)
                {
                    AlloyDebug.Error($"[BattleFSM] 准备失败：未找到关卡配置 ID={Context.LevelID}。");
                    m_status = EPrepareStatus.Failed;
                    return;
                }

                List<WaveConfig> waves = ResolveLevelWaves(levelConfig);
                if (waves.Count == 0)
                {
                    AlloyDebug.Error($"[BattleFSM] 准备失败：关卡 ID={Context.LevelID} 未配置有效波次。");
                    m_status = EPrepareStatus.Failed;
                    return;
                }

                Context.SetLevelData(levelConfig, waves);

                // 异步预加载本关所需的背景图、小图图集及去重后的怪物 Spine 资源。
                await Context.ResourceCache.PreloadLevelAsync(levelConfig, waves, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                // 以 Additive 模式加载战斗场景，保留 Boot 与持久化框架根对象。
                if (ResourceManager.Instance.IsReady)
                {
                    loadedScene = await ResourceManager.Instance.LoadSceneAsync(
                        BATTLESCENELOCATION,
                        mode: LoadSceneMode.Additive,
                        cancellationToken: cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    Context.BattleSceneHandle = loadedScene;
                }

                AlloyDebug.Log(
                    $"[BattleFSM] 关卡 {Context.LevelID} 预加载完成，波次数={waves.Count}，" +
                    $"怪物 Spine 数={Context.ResourceCache.PreloadedMonsterSpineCount}。");
                m_status = EPrepareStatus.Succeeded;
            }
            catch (OperationCanceledException)
            {
                // 状态提前离开或中断时回滚本次刚加载的场景句柄。
                if (loadedScene != null && !loadedScene.IsUnloaded && Context.BattleSceneHandle == null)
                {
                    loadedScene.UnloadAsync().Forget();
                }
            }
            catch (Exception exception)
            {
                if (loadedScene != null && !loadedScene.IsUnloaded && Context.BattleSceneHandle == null)
                {
                    loadedScene.UnloadAsync().Forget();
                }

                AlloyDebug.Error($"[BattleFSM] 关卡 {Context.LevelID} 资源与场景预加载异常：{exception}");
                m_status = EPrepareStatus.Failed;
            }
        }

        private static List<WaveConfig> ResolveLevelWaves(LevelConfig levelConfig)
        {
            List<WaveConfig> waves = new List<WaveConfig>();
            if (levelConfig.WaveIds == null)
            {
                return waves;
            }

            for (int index = 0; index < levelConfig.WaveIds.Count; index++)
            {
                WaveConfig waveConfig = null;
                if (levelConfig.WaveIds_Ref != null && index < levelConfig.WaveIds_Ref.Count)
                {
                    waveConfig = levelConfig.WaveIds_Ref[index];
                }

                if (waveConfig == null)
                {
                    AlloyConfig.Instance.TryGet(levelConfig.WaveIds[index], out waveConfig);
                }

                if (waveConfig != null)
                {
                    waves.Add(waveConfig);
                }
            }

            return waves;
        }
    }
}
