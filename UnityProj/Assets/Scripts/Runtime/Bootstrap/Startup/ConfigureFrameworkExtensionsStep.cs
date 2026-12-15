using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.RedDot;
using Game.UI;

namespace Game
{
    internal sealed class ConfigureFrameworkExtensionsStep : IGameStartupStep, IDisposable
    {
        /// <summary>当前启动步骤的日志名称。</summary>
        public string Name => "配置框架业务扩展";

        /// <summary>
        /// 安装业务 UI 定义字典、Luban 导航配置适配器，并预加载通用 Tips 字体及初始化业务红点树。
        /// </summary>
        /// <param name="loadingSession">共享的 Loading 会话；无展示时可为空。</param>
        /// <param name="cancellationToken">用于取消启动流程的令牌。</param>
        /// <returns>表示扩展安装过程的任务。</returns>
        public async UniTask ExecuteAsync(
            IStartupLoadingSession loadingSession,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 由当前业务步骤报告实际执行阶段。
            loadingSession?.BeginStep(EStartupLoadingStage.InitializingBusiness, Name);

            // 安装由 UI 生成器维护的业务界面定义表，再校验全部导航配置引用。
            UIManager.Instance.SetDefinitionProvider(GameUI.DefinitionProvider);
            UIManager.Instance.ConfigureNavigation(
                new LubanUIJumpConfigProvider(GameConfig.StartupTables.UIJumpConfigTable));

            // 预加载通用上浮提示所需的 TMP 主字体与共享材质，并启动全局红点前缀树同步。
            await CommonTipsService.Instance.PreloadAsync(cancellationToken);
            if (ModelManager.Instance != null)
            {
                ModelManager.Instance.Get<RedDotModel>().InitializeAndSync();
            }

            cancellationToken.ThrowIfCancellationRequested();
            loadingSession?.CompleteStep();
        }

        /// <summary>
        /// 在业务管线关闭时释放通用上浮提示服务与全局红点树。
        /// </summary>
        public void Dispose()
        {
            CommonTipsService.Instance.Dispose();
            GameRedDot.Instance.Dispose();
        }
    }
}
