using System.Threading;
using AlloyFramework;

namespace Game.Battle
{
    /// <summary>
    /// 关卡状态机所有业务状态的公共基类，复用框架 State 并管理单状态生命周期取消令牌。
    /// </summary>
    public abstract class BattleStateBase : State<BattleContext>
    {
        private CancellationTokenSource m_stateCancellation; // 当前状态激活期间的异步取消源。

        /// <summary>
        /// 获取当前状态激活期间有效的取消令牌；离开或销毁状态时自动取消。
        /// </summary>
        protected CancellationToken StateCancellationToken =>
            m_stateCancellation != null ? m_stateCancellation.Token : CancellationToken.None;

        /// <summary>
        /// 获取当前状态是否推进战斗逻辑时钟；非战斗态默认冻结时钟（EffectiveTimeScale = 0）。
        /// </summary>
        protected virtual bool UsesBattleClock => false;

        /// <summary>
        /// 进入状态时创建状态级取消令牌、同步战斗时钟冻结态并执行子类逻辑。
        /// </summary>
        protected sealed override void OnEnter()
        {
            CancelAndDisposeToken();
            m_stateCancellation = new CancellationTokenSource();
            Context.Clock.SetPaused(!UsesBattleClock);
            AlloyDebug.Log(
                $"[BattleFSM] 进入状态：{GetType().Name}（关卡 {Context.LevelID}，" +
                $"波次 {Context.CurrentWaveIndex + 1}/{Context.TotalWaveCount}）");
            OnBattleEnter();
        }

        /// <summary>
        /// 每帧统一通过 BattleClock 计算倍速缩放后的战斗增量时间，再派发给子类更新逻辑。
        /// </summary>
        protected sealed override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            float battleDeltaTime = UsesBattleClock ? Context.Clock.Advance(deltaTime) : 0f;
            OnBattleUpdate(battleDeltaTime, deltaTime, unscaledDeltaTime);
        }

        /// <summary>
        /// 离开状态时取消在途异步任务并执行子类清理。
        /// </summary>
        protected sealed override void OnLeave()
        {
            try
            {
                OnBattleLeave();
            }
            finally
            {
                CancelAndDisposeToken();
            }
        }

        /// <summary>
        /// 状态永久销毁时确保取消源已释放。
        /// </summary>
        protected sealed override void OnDispose()
        {
            try
            {
                OnBattleDispose();
            }
            finally
            {
                CancelAndDisposeToken();
            }
        }

        /// <summary>
        /// 子类重写以处理进入状态逻辑；注意框架禁止在 OnEnter 内同步调用 ChangeState。
        /// </summary>
        protected virtual void OnBattleEnter()
        {
        }

        /// <summary>
        /// 子类重写以处理每帧更新。
        /// </summary>
        /// <param name="battleDeltaTime">已应用战斗倍速与暂停冻结的战斗增量时间。</param>
        /// <param name="rawDeltaTime">引擎原始 deltaTime。</param>
        /// <param name="unscaledDeltaTime">引擎未缩放的 unscaledDeltaTime。</param>
        protected virtual void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
        }

        /// <summary>
        /// 子类重写以处理离开状态逻辑。
        /// </summary>
        protected virtual void OnBattleLeave()
        {
        }

        /// <summary>
        /// 子类重写以处理状态永久销毁清理。
        /// </summary>
        protected virtual void OnBattleDispose()
        {
        }

        private void CancelAndDisposeToken()
        {
            if (m_stateCancellation == null)
            {
                return;
            }

            try
            {
                if (!m_stateCancellation.IsCancellationRequested)
                {
                    m_stateCancellation.Cancel();
                }
            }
            finally
            {
                m_stateCancellation.Dispose();
                m_stateCancellation = null;
            }
        }
    }
}
