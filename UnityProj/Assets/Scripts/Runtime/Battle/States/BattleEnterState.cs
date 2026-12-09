using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 进入关卡状态：关闭首页并完成战场初始化挂点，随后进入首波倒计时。
    /// </summary>
    public sealed class BattleEnterState : BattleStateBase
    {
        private bool m_isEnterCompleted; // 关卡入场准备是否已完成。
        private bool m_isEnterFailed; // 关卡入场是否发生异常。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_isEnterCompleted = false;
            m_isEnterFailed = false;
            EnterLevelAsync(StateCancellationToken).Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (m_isEnterFailed)
            {
                Context.Result = EBattleResult.Aborted;
                ChangeState<BattleCleanupState>();
                return;
            }

            if (m_isEnterCompleted)
            {
                ChangeState<BattleWaveCountdownState>();
            }
        }

        private async UniTaskVoid EnterLevelAsync(CancellationToken cancellationToken)
        {
            try
            {
                // 若首页当前处于打开状态，先关闭首页再呈现战斗界面/场景。
                if (UIManager.Instance != null && UIManager.Instance.IsOpen(GameUI.HomeUI))
                {
                    await UIManager.Instance.CloseAsync(GameUI.HomeUI);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 初始化本局纯 C# 战斗世界与单位装配工厂，供波次刷怪与战斗模拟使用。
                if (GameConfig.StartupTables != null)
                {
                    Context.InitializeSimulation(GameConfig.StartupTables);
                }

                Context.ResetWaveRuntimeState();
                m_isEnterCompleted = true;
            }
            catch (OperationCanceledException)
            {
                // 状态提前离开或取消时静默退出。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 进入关卡 {Context.LevelID} 失败：{exception}");
                m_isEnterFailed = true;
            }
        }
    }
}
