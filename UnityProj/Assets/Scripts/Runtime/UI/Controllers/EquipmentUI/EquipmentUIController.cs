using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;

namespace Game.UI
{
    /// <summary>
    /// 装备界面控制器，负责装备栏切换与底部主导航页签跳转。
    /// </summary>
    public sealed class EquipmentUIController : UIController<EquipmentUIView>
    {
        private bool m_isSwitchingTab; // 是否正处于底部页签切换过程中。
        private CurrencyHeaderWidget m_currencyHeader; // 装备界面顶部通用货币栏组件引用。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            m_currencyHeader = View.GoCurrencyHeader != null
                ? View.GoCurrencyHeader.GetComponent<CurrencyHeaderWidget>()
                : null;
            View.BtnTabHome?.onClick.AddListener(HandleTabHomeClicked);
            View.BtnTabDraw?.onClick.AddListener(HandleTabDrawClicked);
        }

        // 每次打开前调用，可以异步准备数据和资源。
        protected override UniTask OnPrepareAsync(
            UIEmptyData data, CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 每次打开时初始化界面数据。
        protected override void OnInitData(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Equipment);
        }

        // 开始播放打开动画前调用。
        protected override void OnStartOpenAnimation()
        {
        }

        // 返回打开动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnOpenAnimationAsync(
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 打开动画执行完成后调用。
        protected override void OnEndOpenAnimation()
        {
        }

        // 界面完成打开并可以交互后调用。
        protected override void OnOpen()
        {
        }

        // 界面被更高层界面暂停时调用。
        protected override void OnPause()
        {
        }

        // 界面从暂停状态恢复时调用。
        protected override void OnResume()
        {
        }

        // 界面开始关闭时调用。
        protected override void OnClose()
        {
        }

        // 开始播放关闭动画前调用。
        protected override void OnStartCloseAnimation()
        {
        }

        // 返回关闭动画任务；没有动画时直接返回已完成任务。
        protected override UniTask OnCloseAnimationAsync(
            CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }

        // 关闭动画执行完成后调用。
        protected override void OnEndCloseAnimation()
        {
        }

        // Controller 被彻底释放时调用。
        protected override void OnDispose()
        {
            View.BtnTabHome?.onClick.RemoveListener(HandleTabHomeClicked);
            View.BtnTabDraw?.onClick.RemoveListener(HandleTabDrawClicked);
        }

        private void HandleTabHomeClicked()
        {
            SwitchToHomeAsync().Forget();
        }

        private void HandleTabDrawClicked()
        {
            SwitchToDrawAsync().Forget();
        }

        private async UniTaskVoid SwitchToHomeAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.HomeUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUI] 切换首页失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }

        private async UniTaskVoid SwitchToDrawAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.DrawUI);
                await CloseAsync();
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[EquipmentUI] 切换抽卡界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }
    }
}
