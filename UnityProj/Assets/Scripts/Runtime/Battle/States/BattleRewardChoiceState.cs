using AlloyFramework;

namespace Game.Battle
{
    /// <summary>
    /// 波间三选一状态：当前未实现，直接跳过并推进到下一波次倒计时。
    /// </summary>
    public sealed class BattleRewardChoiceState : BattleStateBase
    {
        private bool m_shouldSkip; // 是否在下一帧自动跳过三选一阶段。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            // TODO：三选一界面实装后，改为打开选卡界面并在玩家选择完毕后再推进波次。
            m_shouldSkip = true;
            AlloyDebug.Log("[BattleFSM] 三选一功能尚未实现，自动跳过并进入下一波。");
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (!m_shouldSkip)
            {
                return;
            }

            m_shouldSkip = false;
            Context.AdvanceToNextWave();
            ChangeState<BattleWaveCountdownState>();
        }
    }
}
