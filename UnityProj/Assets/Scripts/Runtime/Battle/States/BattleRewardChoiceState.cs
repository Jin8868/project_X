using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 波间三选一状态：从 SkillSelector 抽取 3 个候选，打开 SkillChoiceUI 等待玩家确认挂载技能或刷新重抽。
    /// </summary>
    public sealed class BattleRewardChoiceState : BattleStateBase
    {
        private const int CANDIDATECOUNT = 3; // 三选一默认抽取数量。
        private const int DEFAULTREROLLCOUNT = 1; // 每波三选一默认允许看视频刷新的次数。

        private bool m_shouldSkip; // 无三选一界面/监听器或候选池为空时自动跳过。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_shouldSkip = false;
            Context.IsClaimAllSkillsRequested = false;
            Context.SkillRerollRemaining = DEFAULTREROLLCOUNT;
            int rolled = Context.RollSkillCandidates(CANDIDATECOUNT);

            // 仅在无 UIManager 且无外部三选一监听器（如纯逻辑单测）或候选池为空时自动跳过。
            bool hasUIManager = UIManager.Instance != null;
            if ((!hasUIManager && !Context.HasSkillChoiceUIListener) ||
                rolled == 0 ||
                Context.PlayerUnit == null)
            {
                m_shouldSkip = true;
                AlloyDebug.Log("[BattleFSM] 三选一界面未接入或候选为空，自动跳过并进入下一波。");
                return;
            }

            BattleFlowManager.Instance.NotifySkillChoiceOpened(Context.CurrentSkillCandidates);
            if (hasUIManager)
            {
                OpenSkillChoiceUIAsync(StateCancellationToken).Forget();
            }

            AlloyDebug.Log($"[BattleFSM] 波间三选一开启，已抽取 {rolled} 个候选技能，等待玩家确认。");
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            CloseSkillChoiceUIAsync().Forget();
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
                CompleteChoiceAndTransition();
                return;
            }

            if (Context.IsClaimAllSkillsRequested)
            {
                // 看视频全部获得：依次挂载/升级当前所有有效候选技能，随后按来源恢复战斗或切波。
                Context.IsClaimAllSkillsRequested = false;
                Context.PendingSelectedSkillID = 0;
                ApplyAllCandidateSkills();
                CompleteChoiceAndTransition();
                return;
            }

            if (Context.PendingSelectedSkillID <= 0)
            {
                return;
            }

            // 玩家确认选择后，挂载/升级技能行为并派发 OnPickup，随后无倒计时原地恢复战斗或切波。
            int selectedSkillID = Context.PendingSelectedSkillID;
            Context.PendingSelectedSkillID = 0;
            Context.SkillSelector?.ApplySkill(Context.PlayerUnit, selectedSkillID);
            CompleteChoiceAndTransition();
        }

        private void CompleteChoiceAndTransition()
        {
            if (!Context.IsLevelUpRewardChoice)
            {
                Context.AdvanceToNextWave();
                ChangeState<BattleWaveCountdownState>();
                return;
            }

            Context.ConsumePendingLevelUpChoice();
            if (Context.PendingLevelUpChoices > 0 && TryRollNextQueuedLevelUp())
            {
                return;
            }

            Context.MarkResumingFromLevelUp();
            ChangeState<BattleWaveFightState>();
        }

        private bool TryRollNextQueuedLevelUp()
        {
            Context.IsClaimAllSkillsRequested = false;
            Context.SkillRerollRemaining = DEFAULTREROLLCOUNT;
            int rolled = Context.RollSkillCandidates(CANDIDATECOUNT);
            if (rolled <= 0)
            {
                return false;
            }

            BattleFlowManager.Instance.NotifySkillChoiceOpened(Context.CurrentSkillCandidates);
            AlloyDebug.Log(
                $"[BattleFSM] 连升多级接续三选一：剩余待选 {Context.PendingLevelUpChoices} 次，已重抽 {rolled} 项。");
            return true;
        }

        private void ApplyAllCandidateSkills()
        {
            if (Context.SkillSelector == null || Context.PlayerUnit == null || Context.CurrentSkillCandidates == null)
            {
                return;
            }

            int candidateCount = Context.CurrentSkillCandidates.Count;
            for (int index = 0; index < candidateCount; index++)
            {
                SkillCandidate candidate = Context.CurrentSkillCandidates[index];
                if (candidate.Config == null || candidate.Config.Id <= 0)
                {
                    continue;
                }

                Context.SkillSelector.ApplySkill(Context.PlayerUnit, candidate.Config.Id);
            }
        }

        private static async UniTaskVoid OpenSkillChoiceUIAsync(CancellationToken cancellationToken)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(GameUI.SkillChoiceUI, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 状态提前切换取消打开时静默忽略。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 打开三选一界面失败：{exception}");
            }
        }

        private static async UniTaskVoid CloseSkillChoiceUIAsync()
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                if (UIManager.Instance.IsOpen(GameUI.SkillChoiceUI))
                {
                    await UIManager.Instance.CloseAsync(GameUI.SkillChoiceUI);
                }
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 关闭三选一界面失败：{exception}");
            }
        }
    }
}
