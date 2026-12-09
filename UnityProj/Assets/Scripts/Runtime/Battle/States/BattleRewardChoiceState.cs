using AlloyFramework;

namespace Game.Battle
{
    /// <summary>
    /// 波间三选一状态：从 SkillSelector 抽取 3 个候选，有 UI 监听时等待玩家确认挂载技能，否则自动跳过。
    /// </summary>
    public sealed class BattleRewardChoiceState : BattleStateBase
    {
        private const int CANDIDATECOUNT = 3; // 三选一默认抽取数量。

        private bool m_shouldSkip; // 无三选一 UI 监听或候选池为空时自动跳过。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_shouldSkip = false;
            int rolled = Context.RollSkillCandidates(CANDIDATECOUNT);

            // 未挂载三选一 UI 监听器、无可选候选或缺少玩家单位时直接自动跳过，确保状态机不卡死。
            if (!Context.HasSkillChoiceUIListener || rolled == 0 || Context.PlayerUnit == null)
            {
                m_shouldSkip = true;
                AlloyDebug.Log("[BattleFSM] 三选一界面未接入或候选为空，自动跳过并进入下一波。");
                return;
            }

            BattleFlowManager.Instance.NotifySkillChoiceOpened(Context.CurrentSkillCandidates);
            AlloyDebug.Log($"[BattleFSM] 波间三选一开启，已抽取 {rolled} 个候选技能，等待玩家确认。");
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            Context.ClearSkillCandidates();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (m_shouldSkip)
            {
                m_shouldSkip = false;
                Context.AdvanceToNextWave();
                ChangeState<BattleWaveCountdownState>();
                return;
            }

            if (Context.PendingSelectedSkillID <= 0)
            {
                return;
            }

            // 玩家确认选择后，挂载/升级技能行为并派发 OnPickup，随后关闭选择进入下一波倒计时。
            int selectedSkillID = Context.PendingSelectedSkillID;
            Context.PendingSelectedSkillID = 0;
            Context.SkillSelector?.ApplySkill(Context.PlayerUnit, selectedSkillID);
            Context.AdvanceToNextWave();
            ChangeState<BattleWaveCountdownState>();
        }
    }
}
