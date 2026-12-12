using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Data;

namespace Game
{
    internal sealed class LoadPlayerSaveStep : IGameStartupStep
    {
        /// <summary>当前步骤的日志名称。</summary>
        public string Name => "加载玩家本地存档";

        /// <summary>
        /// 读取玩家本地存档并结算离线体力恢复，确保进入首个界面前数据就绪。
        /// </summary>
        /// <param name="loadingSession">共享的 Loading 会话；无展示时可为空。</param>
        /// <param name="cancellationToken">用于取消启动流程的令牌。</param>
        /// <returns>表示存档加载完成的异步任务。</returns>
        public async UniTask ExecuteAsync(
            IStartupLoadingSession loadingSession,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            loadingSession?.BeginStep(EStartupLoadingStage.InitializingBusiness, Name);
            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            await saveModel.LoadAsync(cancellationToken);

            // 存档就绪后立即补算离线体力并应用本地音频与帧率设置。
            ModelManager.Instance.Get<StaminaModel>().SyncRegen();
            ModelManager.Instance.Get<SettingsModel>().ApplySavedSettings();
            cancellationToken.ThrowIfCancellationRequested();
            loadingSession?.CompleteStep();
        }
    }
}
