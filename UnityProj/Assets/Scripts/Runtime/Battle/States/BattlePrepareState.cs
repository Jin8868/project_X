using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 准备状态：校验关卡与波次配置，并预加载本关背景图、战斗图集和怪物 Spine 资源。
    /// </summary>
    public sealed class BattlePrepareState : BattleStateBase
    {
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

                AlloyDebug.Log(
                    $"[BattleFSM] 关卡 {Context.LevelID} 预加载完成，波次数={waves.Count}，" +
                    $"怪物 Spine 数={Context.ResourceCache.PreloadedMonsterSpineCount}。");
                m_status = EPrepareStatus.Succeeded;
            }
            catch (OperationCanceledException)
            {
                // 状态提前离开或中断时静默退出，不覆盖后续流程。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 关卡 {Context.LevelID} 资源预加载异常：{exception}");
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
