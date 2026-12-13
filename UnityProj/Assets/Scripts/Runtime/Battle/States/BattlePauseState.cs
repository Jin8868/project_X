using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 暂停状态：冻结倒计时与战斗现场，打开暂停弹窗并等待玩家选择继续游戏或放弃退出关卡。
    /// </summary>
    public sealed class BattlePauseState : BattleStateBase
    {
        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            Context.IsResumeRequested = false;
            Context.IsQuitRequested = false;

            OpenPauseUIAsync(StateCancellationToken).Forget();
            AlloyDebug.Log($"[BattleFSM] 游戏已暂停，恢复目标={Context.PauseReturnTarget}。");
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            ClosePauseUIAsync().Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            // 玩家在暂停界面点击退出时，直接按失败结果切入结算状态复用后续流程。
            if (Context.IsQuitRequested)
            {
                Context.ConsumeQuitAsDefeat();
                ChangeState<BattleResultState>();
                return;
            }

            if (!Context.IsResumeRequested)
            {
                return;
            }

            // 消费恢复标记并按进入暂停前的来源状态原路返回。
            EBattlePauseReturnTarget returnTarget = Context.ConsumeResumeFromPause();
            if (returnTarget == EBattlePauseReturnTarget.WaveCountdown)
            {
                ChangeState<BattleWaveCountdownState>();
                return;
            }

            if (returnTarget == EBattlePauseReturnTarget.WaveFight)
            {
                ChangeState<BattleWaveFightState>();
                return;
            }

            // 兜底保护：无有效恢复目标时进入资源回收，避免卡死在暂停状态。
            Context.Result = EBattleResult.Aborted;
            ChangeState<BattleCleanupState>();
        }

        private static async UniTaskVoid OpenPauseUIAsync(CancellationToken cancellationToken)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(GameUI.BattlePauseUI, cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleFSM] 打开暂停界面失败：{exception.Message}");
            }
        }

        private static async UniTaskVoid ClosePauseUIAsync()
        {
            if (UIManager.Instance == null || !UIManager.Instance.IsOpen(GameUI.BattlePauseUI))
            {
                return;
            }

            try
            {
                await UIManager.Instance.CloseAsync(GameUI.BattlePauseUI);
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleFSM] 关闭暂停界面失败：{exception.Message}");
            }
        }
    }
}
