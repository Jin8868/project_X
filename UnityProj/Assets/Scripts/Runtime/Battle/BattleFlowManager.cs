using System;
using AlloyFramework;

namespace Game.Battle
{
    /// <summary>
    /// 关卡流程总控：负责创建并驱动战斗状态机，向界面与玩法层提供统一的状态操作入口。
    /// </summary>
    public sealed class BattleFlowManager
    {
        private static readonly BattleFlowManager m_instance = new BattleFlowManager(); // 全局唯一实例。

        private readonly BattleContext m_context = new BattleContext(); // 单局共享的战斗上下文。
        private StateMachine<BattleContext> m_stateMachine; // 复用框架的泛型状态机实例。
        private bool m_isRunning; // 当前是否正处于一局关卡流程中。
        private bool m_isWallInvincible; // 是否开启城墙无敌调试开关（供测试 Boss 攻击表现使用）。

        private BattleFlowManager()
        {
            m_context.Clock.SpeedChanged += HandleBattleSpeedChanged;
            m_context.Clock.EffectiveTimeScaleChanged += HandleEffectiveTimeScaleChanged;
        }

        /// <summary>
        /// 获取关卡流程管理器的全局单例。
        /// </summary>
        public static BattleFlowManager Instance => m_instance;

        /// <summary>
        /// 当战斗状态发生切换时触发（参数依次为前一状态类型、新状态类型）。
        /// </summary>
        public event Action<Type, Type> StateChanged;

        /// <summary>
        /// 当设定的战斗倍速变化时触发（参数为新的设定倍速）。
        /// </summary>
        public event Action<float> BattleSpeedChanged;

        /// <summary>
        /// 当实际生效的战斗时间倍率变化时触发（暂停/结算为 0，战斗中为当前倍速，可供 Spine 动画直接同步）。
        /// </summary>
        public event Action<float> EffectiveTimeScaleChanged;

        /// <summary>
        /// 当波间三选一抽取完成并需要 UI 展示候选技能时触发（有订阅者时自动等待 UI 确认选卡）。
        /// </summary>
        public event Action<System.Collections.Generic.IReadOnlyList<SkillCandidate>> SkillChoiceOpened;

        /// <summary>
        /// 获取当前是否正处于关卡战斗流程中。
        /// </summary>
        public bool IsRunning => m_isRunning;

        /// <summary>
        /// 获取当前是否已开启城墙无敌调试开关（开启后城墙受击不扣血，但保留完整受击表现与伤害飘字）。
        /// </summary>
        public bool IsWallInvincible => m_isWallInvincible;

        /// <summary>
        /// 获取当前设定的战斗倍速（1~3 常规，最高 8 GM）。
        /// </summary>
        public float BattleSpeed => m_context.Clock.CurrentSpeed;

        /// <summary>
        /// 获取当前实际生效的战斗时间倍率（暂停/非战斗态为 0，否则等于 BattleSpeed）。
        /// </summary>
        public float EffectiveBattleTimeScale => m_context.Clock.EffectiveTimeScale;

        /// <summary>
        /// 获取当前关卡流程上下文。
        /// </summary>
        public BattleContext Context => m_context;

        /// <summary>
        /// 获取当前激活的状态类型；未运行时返回 null。
        /// </summary>
        public Type CurrentStateType => m_stateMachine != null ? m_stateMachine.CurrentStateType : null;

        /// <summary>
        /// 启动指定关卡的完整战斗状态机流程（通常由首页点击开始按钮调用）。
        /// </summary>
        /// <param name="levelID">Luban 关卡表中的关卡 ID。</param>
        /// <param name="isFirstClear">是否按首次通关结算奖励。</param>
        /// <returns>成功启动流程时返回 true；若已有流程运行中则返回 false。</returns>
        public bool StartLevel(int levelID, bool isFirstClear = true)
        {
            if (m_isRunning)
            {
                AlloyDebug.Warning($"[BattleFlow] 关卡流程已在运行中，忽略重复启动请求：levelID={levelID}。");
                return false;
            }

            // 懒初始化状态机并注册全部流程状态，随后挂入框架主循环。
            EnsureStateMachine();
            m_context.BeginSession(levelID, isFirstClear, HandleCleanupCompleted, isTrainingSandbox: false);
            m_context.HasSkillChoiceUIListener = SkillChoiceOpened != null;
            m_isRunning = true;
            GameLoop.Register(m_stateMachine);
            m_stateMachine.ChangeState<BattlePrepareState>();
            return true;
        }

        /// <summary>
        /// 启动 5 怪静止无限复活的木桩测试关（跳过倒计时、不耗体力，专用于测试武器/Buff/3 阶觉醒特效）。
        /// </summary>
        /// <returns>成功启动返回 true；若已有战斗流程运行中则返回 false。</returns>
        public bool StartTrainingSandbox()
        {
            if (m_isRunning)
            {
                AlloyDebug.Warning("[BattleFlow] 关卡流程已在运行中，请先退出当前战斗后再进入木桩测试关。");
                return false;
            }

            // 复用 1005 关卡预加载环境（含普通怪 1001 与精英怪 1005 的 Spine 骨架）。
            EnsureStateMachine();
            m_context.BeginSession(1005, isFirstClear: false, HandleCleanupCompleted, isTrainingSandbox: true);
            m_context.HasSkillChoiceUIListener = SkillChoiceOpened != null;
            m_isRunning = true;
            GameLoop.Register(m_stateMachine);
            m_stateMachine.ChangeState<BattlePrepareState>();
            return true;
        }

        /// <summary>
        /// 设置城墙无敌调试开关状态（供测试 Boss 远程与近战攻击动作使用）。
        /// </summary>
        /// <param name="isInvincible">true 开启城墙无敌，false 恢复正常扣血。</param>
        /// <returns>设置后的城墙无敌状态。</returns>
        public bool SetWallInvincible(bool isInvincible)
        {
            m_isWallInvincible = isInvincible;
            AlloyDebug.Log($"[BattleFlow] 城墙无敌调试开关：{(m_isWallInvincible ? "已开启" : "已关闭")}。");
            return m_isWallInvincible;
        }

        /// <summary>
        /// 切换城墙无敌调试开关状态。
        /// </summary>
        /// <returns>切换后的城墙无敌状态。</returns>
        public bool ToggleWallInvincible()
        {
            return SetWallInvincible(!m_isWallInvincible);
        }

        /// <summary>
        /// 开启城墙无敌并直接从霸王龙 Boss 波开战（不耗体力，专用于快速验证 Boss 远程火球与近战爪击表现）。
        /// </summary>
        /// <param name="bossLevelID">目标 Boss 关卡 ID，默认为 1010（第 10 关 齿轮霸王龙总攻）。</param>
        /// <returns>成功启动返回 true；若已有战斗流程运行中则返回 false。</returns>
        public bool StartBossTestStage(int bossLevelID = 1010)
        {
            SetWallInvincible(true);
            if (m_isRunning)
            {
                AlloyDebug.Warning("[BattleFlow] 关卡流程已在运行中，已开启城墙无敌；如需直达霸王龙 Boss 波请先退出本局。");
                return false;
            }

            // 进入单 Boss 技能验收沙盒：复用 1010 预加载环境但不刷小怪，仅刷 1 只霸王龙完整循环技能。
            EnsureStateMachine();
            m_context.BeginSession(
                bossLevelID,
                isFirstClear: false,
                HandleCleanupCompleted,
                isTrainingSandbox: false,
                startAtFinalWave: true,
                isBossTestSandbox: true);
            m_context.HasSkillChoiceUIListener = SkillChoiceOpened != null;
            m_isRunning = true;
            GameLoop.Register(m_stateMachine);
            m_stateMachine.ChangeState<BattlePrepareState>();
            return true;
        }

        /// <summary>
        /// 设置常规玩家战斗倍速（自动限制在 1~3 倍速范围内）。
        /// </summary>
        /// <param name="speed">目标倍速。</param>
        /// <returns>实际生效的设定倍速。</returns>
        public float SetBattleSpeed(float speed)
        {
            return m_context.Clock.SetPlayerSpeed(speed);
        }

        /// <summary>
        /// 按 1x -> 2x -> 3x -> 1x 循环切换常规玩家倍速。
        /// </summary>
        /// <returns>切换后的设定倍速。</returns>
        public float CycleBattleSpeed()
        {
            return m_context.Clock.CyclePlayerSpeed();
        }

        /// <summary>
        /// 通过 GM 设置战斗倍速，最高支持 8 倍速。
        /// </summary>
        /// <param name="speed">目标倍速（1~8）。</param>
        /// <returns>实际生效的设定倍速。</returns>
        public float SetGMBattleSpeed(float speed)
        {
            float appliedSpeed = m_context.Clock.SetGMSpeed(speed);
            AlloyDebug.Log($"[BattleFlow] GM 设置战斗倍速：{appliedSpeed:F1}x。");
            return appliedSpeed;
        }

        /// <summary>
        /// 请求暂停当前关卡（在波次倒计时或波次战斗状态下生效）。
        /// </summary>
        /// <returns>状态支持暂停并成功提交请求时返回 true，否则返回 false。</returns>
        public bool PauseBattle()
        {
            if (!m_isRunning || m_stateMachine == null)
            {
                return false;
            }

            if (!m_stateMachine.IsCurrentState<BattleWaveCountdownState>() &&
                !m_stateMachine.IsCurrentState<BattleWaveFightState>())
            {
                return false;
            }

            m_context.IsPauseRequested = true;
            return true;
        }

        /// <summary>
        /// 结束暂停并恢复至暂停前的战斗状态（仅在暂停状态下生效）。
        /// </summary>
        /// <returns>处于暂停状态并成功提交恢复请求时返回 true，否则返回 false。</returns>
        public bool ResumeBattle()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattlePauseState>())
            {
                return false;
            }

            m_context.IsResumeRequested = true;
            return true;
        }

        /// <summary>
        /// 在暂停状态中点击退出关卡，直接走失败结算状态复用结算与资源回收流程。
        /// </summary>
        /// <returns>处于暂停状态并成功提交退出请求时返回 true，否则返回 false。</returns>
        public bool QuitBattle()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattlePauseState>())
            {
                return false;
            }

            m_context.IsQuitRequested = true;
            return true;
        }

        /// <summary>
        /// 在三选一状态中确认玩家选中的技能 ID，触发挂载并推进至下一波倒计时。
        /// </summary>
        /// <param name="skillID">玩家选中的技能 ID。</param>
        /// <returns>处于三选一状态且参数有效时返回 true，否则返回 false。</returns>
        public bool SelectSkill(int skillID)
        {
            if (!m_isRunning ||
                m_stateMachine == null ||
                !m_stateMachine.IsCurrentState<BattleRewardChoiceState>() ||
                m_context.IsClaimAllSkillsRequested ||
                skillID <= 0)
            {
                return false;
            }

            m_context.PendingSelectedSkillID = skillID;
            return true;
        }

        /// <summary>
        /// 在三选一状态中确认一次性领取当前全部候选技能，随后推进至下一波倒计时。
        /// </summary>
        /// <returns>处于三选一状态且存在有效候选技能时返回 true，否则返回 false。</returns>
        public bool SelectAllSkills()
        {
            if (!m_isRunning ||
                m_stateMachine == null ||
                !m_stateMachine.IsCurrentState<BattleRewardChoiceState>() ||
                m_context.CurrentSkillCandidates == null ||
                m_context.CurrentSkillCandidates.Count <= 0)
            {
                return false;
            }

            m_context.PendingSelectedSkillID = 0;
            m_context.IsClaimAllSkillsRequested = true;
            return true;
        }

        /// <summary>
        /// 在三选一状态中消耗一次刷新次数并重新抽取 3 个候选技能。
        /// </summary>
        /// <returns>成功刷新并返回新候选时返回 true，否则返回 false。</returns>
        public bool TryRerollSkillChoices()
        {
            if (!m_isRunning ||
                m_stateMachine == null ||
                !m_stateMachine.IsCurrentState<BattleRewardChoiceState>() ||
                m_context.SkillRerollRemaining <= 0)
            {
                return false;
            }

            int rolled = m_context.RollSkillCandidates(3);
            if (rolled <= 0)
            {
                return false;
            }

            m_context.SkillRerollRemaining--;
            NotifySkillChoiceOpened(m_context.CurrentSkillCandidates);
            return true;
        }

        /// <summary>
        /// 由 BattleRewardChoiceState 内部调用，通知已订阅的三选一 UI 展示候选技能。
        /// </summary>
        /// <param name="candidates">候选技能只读列表。</param>
        internal void NotifySkillChoiceOpened(
            System.Collections.Generic.IReadOnlyList<SkillCandidate> candidates)
        {
            SkillChoiceOpened?.Invoke(candidates);
        }

        /// <summary>
        /// 通知当前波次怪物已全部消灭（仅在波次战斗状态下生效）。
        /// </summary>
        /// <returns>状态匹配并成功写入信号时返回 true，否则返回 false。</returns>
        public bool CompleteCurrentWave()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattleWaveFightState>())
            {
                return false;
            }

            m_context.WaveEndReason = EBattleWaveEndReason.WaveCleared;
            return true;
        }

        /// <summary>
        /// 通知当前波次防守失败（仅在波次战斗状态下生效）。
        /// </summary>
        /// <returns>状态匹配并成功写入信号时返回 true，否则返回 false。</returns>
        public bool FailBattle()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattleWaveFightState>())
            {
                return false;
            }

            m_context.WaveEndReason = EBattleWaveEndReason.Defeat;
            return true;
        }

        /// <summary>
        /// 在失败结算状态中确认看视频原地复活，不重走倒计时直接跳回波次战斗继续现场。
        /// </summary>
        /// <returns>允许复活并成功触发跳转时返回 true，否则返回 false。</returns>
        public bool TryReviveByVideo()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattleResultState>())
            {
                return false;
            }

            if (!m_context.CanRevive)
            {
                AlloyDebug.Warning("[BattleFlow] 当前不可复活（非失败结果或已达本局复活上限）。");
                return false;
            }

            m_context.IsReviveConfirmed = true;
            return true;
        }

        /// <summary>
        /// 在胜利或失败结算状态中确认离开关卡，转入资源卸载和回收阶段。
        /// </summary>
        /// <returns>状态匹配并成功提交退出确认时返回 true，否则返回 false。</returns>
        public bool ConfirmExitResult()
        {
            if (!m_isRunning || m_stateMachine == null || !m_stateMachine.IsCurrentState<BattleResultState>())
            {
                return false;
            }

            m_context.IsExitConfirmed = true;
            return true;
        }

        /// <summary>
        /// 主动中断当前关卡并立即进入资源卸载和回收流程。
        /// </summary>
        /// <returns>成功发起中断时返回 true，未运行或已在回收中时返回 false。</returns>
        public bool AbortBattle()
        {
            if (!m_isRunning || m_stateMachine == null || m_stateMachine.IsCurrentState<BattleCleanupState>())
            {
                return false;
            }

            m_context.Result = EBattleResult.Aborted;
            m_stateMachine.ChangeState<BattleCleanupState>();
            return true;
        }

        /// <summary>
        /// 停止并销毁战斗状态机、释放全部预加载资源句柄（供游戏退出时调用）。
        /// </summary>
        public void Shutdown()
        {
            m_isRunning = false;
            if (m_stateMachine != null)
            {
                GameLoop.Unregister(m_stateMachine);
                m_stateMachine.StateChanged -= HandleStateChanged;
                m_stateMachine.Dispose();
                m_stateMachine = null;
            }

            m_context.Clear();
            m_context.Clock.SpeedChanged += HandleBattleSpeedChanged;
            m_context.Clock.EffectiveTimeScaleChanged += HandleEffectiveTimeScaleChanged;
            StateChanged = null;
            BattleSpeedChanged = null;
            EffectiveTimeScaleChanged = null;
            SkillChoiceOpened = null;
        }

        private void EnsureStateMachine()
        {
            if (m_stateMachine != null && !m_stateMachine.IsDisposed)
            {
                return;
            }

            // 创建并注册完整关卡流程状态节点。
            m_stateMachine = new StateMachine<BattleContext>(m_context);
            m_stateMachine.AddState<BattlePrepareState>();
            m_stateMachine.AddState<BattleEnterState>();
            m_stateMachine.AddState<BattleWaveCountdownState>();
            m_stateMachine.AddState<BattleWaveFightState>();
            m_stateMachine.AddState<BattlePauseState>();
            m_stateMachine.AddState<BattleWaveEndState>();
            m_stateMachine.AddState<BattleRewardChoiceState>();
            m_stateMachine.AddState<BattleResultState>();
            m_stateMachine.AddState<BattleCleanupState>();
            m_stateMachine.StateChanged += HandleStateChanged;
        }

        private void HandleCleanupCompleted()
        {
            // 回收状态在 OnUpdate 阶段触发该回调，此时可安全停止状态机并退出主循环。
            m_isRunning = false;
            if (m_stateMachine != null && !m_stateMachine.IsDisposed)
            {
                GameLoop.Unregister(m_stateMachine);
                m_stateMachine.Stop();
            }

            m_context.ClearSession();
        }

        private void HandleStateChanged(State<BattleContext> previousState, State<BattleContext> nextState)
        {
            Type previousType = previousState != null ? previousState.GetType() : null;
            Type nextType = nextState != null ? nextState.GetType() : null;
            StateChanged?.Invoke(previousType, nextType);
        }

        private void HandleBattleSpeedChanged(float speed)
        {
            BattleSpeedChanged?.Invoke(speed);
        }

        private void HandleEffectiveTimeScaleChanged(float effectiveTimeScale)
        {
            EffectiveTimeScaleChanged?.Invoke(effectiveTimeScale);
        }
    }
}
