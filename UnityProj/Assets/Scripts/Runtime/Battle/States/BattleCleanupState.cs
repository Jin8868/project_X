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
                // 确保结算界面已关闭后再卸载战斗场景与返回首页。
                await CloseResultUIAsync();

                // 先解绑场景与表现层绑定器，再清理纯 C# 战斗世界实体。
                Context.DisposeViewBinders();
                Context.Simulation?.Clear();

                // 卸载 Additive 加载的战斗场景。
                ISceneHandle sceneHandle = Context.BattleSceneHandle;
                Context.BattleSceneHandle = null;
                if (sceneHandle != null && !sceneHandle.IsUnloaded)
                {
                    await sceneHandle.UnloadAsync();
                }

                // 释放全部预加载资源句柄，并触发 YooAsset 闲置资源卸载。
                Context.ResourceCache.ReleaseAll();
                if (ResourceManager.Instance.IsReady)
                {
                    await ResourceManager.Instance.UnloadUnusedAsync(cancellationToken: cancellationToken);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 关卡清理完成后重新打开首页界面。
                if (UIManager.Instance != null && !UIManager.Instance.IsOpen(GameUI.HomeUI))
                {
                    await UIManager.Instance.OpenAsync(GameUI.HomeUI, cancellationToken);
                }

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
