using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;

namespace Game.UI
{
    /// <summary>
    /// 主界面控制器，负责首页入口按钮交互与启动第一关战斗流程。
    /// </summary>
    public sealed class HomeUIController : UIController<HomeUIView>
    {
        private bool m_isSwitchingTab; // 是否正处于底部页签切换过程中，防止重复点击。
        private CurrencyHeaderWidget m_currencyHeader; // 首页顶部通用货币栏组件引用。

        /// <summary>
        /// 响应首页开始按钮点击，启动目标关卡战斗状态机流程。
        /// </summary>
        /// <param name="levelID">目标关卡 ID，默认进入配置表首个关卡。</param>
        /// <param name="isFirstClear">是否按首次通关结算奖励。</param>
        public void StartBattle(int levelID = GameDefine.LevelID.FIRST, bool isFirstClear = true)
        {
            // 进入关卡状态机后，由 BattleEnterState 负责关闭首页界面。
            BattleFlowManager.Instance.StartLevel(levelID, isFirstClear);
        }

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            // 绑定首页主入口按钮、底部页签切换监听及顶部货币栏组件。
            m_currencyHeader = View.GoCurrencyHeader != null
                ? View.GoCurrencyHeader.GetComponent<CurrencyHeaderWidget>()
                : null;
            View.BtnStart?.onClick.AddListener(HandleStartClicked);
            View.BtnTabDraw?.onClick.AddListener(HandleTabDrawClicked);
            View.BtnTabEquipment?.onClick.AddListener(HandleTabEquipmentClicked);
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
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Home);
            RefreshLevelLabel();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            m_isSwitchingTab = false;
            m_currencyHeader?.Show(GameDefine.CurrencyPresets.Home);
            RefreshLevelLabel();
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
            View.BtnStart?.onClick.RemoveListener(HandleStartClicked);
            View.BtnTabDraw?.onClick.RemoveListener(HandleTabDrawClicked);
            View.BtnTabEquipment?.onClick.RemoveListener(HandleTabEquipmentClicked);
        }

        private void RefreshLevelLabel()
        {
            if (View.TmpLevel != null)
            {
                View.TmpLevel.text = "第1关";
            }
        }

        private void HandleStartClicked()
        {
            StartBattle(GameDefine.LevelID.FIRST, true);
        }

        private void HandleTabDrawClicked()
        {
            SwitchToDrawAsync().Forget();
        }

        private void HandleTabEquipmentClicked()
        {
            SwitchToEquipmentAsync().Forget();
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
            catch (System.Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 切换抽卡界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }

        private async UniTaskVoid SwitchToEquipmentAsync()
        {
            if (m_isSwitchingTab || UIManager.Instance == null)
            {
                return;
            }

            m_isSwitchingTab = true;
            try
            {
                await UIManager.Instance.OpenAsync(GameUI.EquipmentUI);
                await CloseAsync();
            }
            catch (System.Exception exception)
            {
                AlloyDebug.Error($"[HomeUI] 切换装备界面失败：{exception}");
            }
            finally
            {
                m_isSwitchingTab = false;
            }
        }
    }
}
