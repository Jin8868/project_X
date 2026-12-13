using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 资源卸载和回收状态：关闭结算弹窗、解绑并卸载战斗场景、释放本关资源句柄并恢复首页界面。
    /// </summary>
    public sealed class BattleCleanupState : BattleStateBase
    {
        private bool m_isCleanupFinished; // 异步卸载回收流程是否已经结束。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_isCleanupFinished = false;
            CleanupAsync(StateCancellationToken).Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (!m_isCleanupFinished)
            {
                return;
            }

            m_isCleanupFinished = false;
            Context.NotifyCleanupCompleted();
        }

        private async UniTaskVoid CleanupAsync(CancellationToken cancellationToken)
        {
            try
            {
                // 1. 先打开全屏首页 HomeUI（位于 WINDOW 层，静默铺底于结算弹窗之下），
                //    彻底避免卸载战斗场景与关闭结算弹窗期间出现无 UI 蓝屏空帧。
                if (UIManager.Instance != null && !UIManager.Instance.IsOpen(GameUI.HomeUI))
                {
                    await UIManager.Instance.OpenAsync(GameUI.HomeUI, cancellationToken);
                }

                // 2. 首页已就绪遮盖画面后，再关闭全部战斗与结算界面。
                await CloseResultUIAsync();

                // 3. 解绑场景与表现层绑定器并清理纯 C# 战斗世界实体。
                Context.DisposeViewBinders();
                Context.Simulation?.Clear();

                // 4. 在首页全屏遮挡下卸载 Additive 战斗场景并释放资源句柄。
                ISceneHandle sceneHandle = Context.BattleSceneHandle;
                Context.BattleSceneHandle = null;
                if (sceneHandle != null && !sceneHandle.IsUnloaded)
                {
                    await sceneHandle.UnloadAsync();
                }

                Context.ResourceCache.ReleaseAll();
                if (ResourceManager.Instance.IsReady)
                {
                    await ResourceManager.Instance.UnloadUnusedAsync(cancellationToken: cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();

                AlloyDebug.Log($"[BattleFSM] 关卡 {Context.LevelID} 资源卸载与回收完成。");
            }
            catch (OperationCanceledException)
            {
                // 流程被外部强制终止时仍确保标记完成。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 关卡 {Context.LevelID} 资源回收异常：{exception}");
            }
            finally
            {
                m_isCleanupFinished = true;
            }
        }

        private static async UniTask CloseResultUIAsync()
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            if (UIManager.Instance.IsOpen(GameUI.BattlePauseUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.BattlePauseUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.BattleBossWarningUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.BattleBossWarningUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.SkillChoiceUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.SkillChoiceUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.BattleHudUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.BattleHudUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.VictoryUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.VictoryUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.DefeatUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.DefeatUI);
            }
        }
    }
}
