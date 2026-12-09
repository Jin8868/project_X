using AlloyFramework;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 波次战斗进行状态：承载刷怪与攻防逻辑挂点，收到本波清空或失败结果后转入波次结束状态。
    /// </summary>
    public sealed class BattleWaveFightState : BattleStateBase
    {
        /// <inheritdoc/>
        protected override bool UsesBattleClock => true;

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            WaveConfig wave = Context.CurrentWave;
            int waveID = wave != null ? wave.Id : 0;
            float interval = wave != null ? wave.SpawnInterval : 0f;

            // 从暂停恢复时直接解除战场暂停，不重置刷怪与场上实体状态。
            if (Context.IsResumingFromPause)
            {
                // TODO：在此解除战场暂停，继续波次刷怪、怪物 AI 与子弹模拟。
                AlloyDebug.Log($"[BattleFSM] 暂停恢复继续战斗：波次 ID={waveID}。");
                Context.ClearResumeFromPauseFlag();
                return;
            }

            // 原地复活返回时，保留场上所有怪物血量、位置与本波刷怪进度，仅恢复己方状态并解除暂停续战。
            if (Context.IsRevivingInPlace)
            {
                // TODO：在此原地复活（仅恢复己方/城墙血量并解除暂停，保留所有怪物当前血量、位置与刷怪进度）。
                AlloyDebug.Log($"[BattleFSM] 原地复活继续战斗：波次 ID={waveID}。");
                Context.ClearReviveFlag();
                return;
            }

            // TODO：正常新开本波，按 WaveConfig.Monsters 与 SpawnInterval 从头驱动刷怪与战斗循环。
            AlloyDebug.Log($"[BattleFSM] 波次开战：ID={waveID}，刷怪间隔={interval:F2}s。");
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            // 暂停或防守失败离开时只暂停战场现场而不销毁实体，便于继续游戏或原地复活直接续战。
            if (Context.PauseReturnTarget == EBattlePauseReturnTarget.WaveFight ||
                Context.WaveEndReason == EBattleWaveEndReason.Defeat)
            {
                // TODO：在此暂停刷怪、怪物 AI 与子弹逻辑，保留当前战场所有实体状态。
                AlloyDebug.Log("[BattleFSM] 已暂停战场现场，保留所有实体当前状态。");
            }
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            // 战斗中响应暂停请求，保留现场切入暂停状态。
            if (Context.IsPauseRequested)
            {
                Context.EnterPause(EBattlePauseReturnTarget.WaveFight);
                ChangeState<BattlePauseState>();
                return;
            }

            // 高倍速（如 GM 8 倍速）时按安全子步长拆分推进战斗模拟，避免穿墙或漏刷怪。
            int subStepCount = Context.Clock.ComputeSubStepCount(battleDeltaTime);
            if (subStepCount > 0)
            {
                float stepDelta = battleDeltaTime / subStepCount;
                for (int stepIndex = 0; stepIndex < subStepCount; stepIndex++)
                {
                    StepBattleSimulation(stepDelta);
                    if (Context.WaveEndReason != EBattleWaveEndReason.None)
                    {
                        break;
                    }
                }
            }

            // 等待战斗逻辑或外部调用 BattleFlowManager.CompleteCurrentWave / FailBattle 写入结束原因。
            if (Context.WaveEndReason != EBattleWaveEndReason.None)
            {
                ChangeState<BattleWaveEndState>();
            }
        }

        private void StepBattleSimulation(float stepDelta)
        {
            // 按安全子步长推进纯 C# 战斗世界（单位行为、移动、临时弹丸与帧末 mark & sweep 清扫）。
            Context.Simulation?.Step(stepDelta);
        }
    }
}
