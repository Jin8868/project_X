using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 资源卸载和回收状态：释放本关全部预加载资源句柄、触发闲置资源卸载并恢复首页界面。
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
                // TODO：在此回收战场对象池实体、销毁战斗场景节点并关闭战斗 HUD/结算弹窗。
                Context.ResourceCache.ReleaseAll();

                // 释放 YooAsset 闲置资源包与未被引用的纹理/骨骼资产。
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
    }
}
