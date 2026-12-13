using AlloyFramework;

namespace Game.Battle
{
    /// <summary>
    /// 波次战斗结束状态：根据波次结果决定进入结算（胜利/失败）还是进入三选一阶段。
    /// </summary>
    public sealed class BattleWaveEndState : BattleStateBase
    {
        private enum EWaveEndTransition
        {
            None,
            GoToResult,
            GoToRewardChoice,
        }

        private EWaveEndTransition m_nextTransition; // 下一帧待执行的跳转分支。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_nextTransition = EWaveEndTransition.None;

            // 防守失败直接进入胜利/失败结算状态（支持在失败页选择看视频复活或退出）。
            if (Context.WaveEndReason == EBattleWaveEndReason.Defeat)
            {
                Context.Result = EBattleResult.Defeat;
                m_nextTransition = EWaveEndTransition.GoToResult;
                AlloyDebug.Log("[BattleFSM] 本波防守失败，准备进入结算状态。");
                return;
            }

            // 本波清空后立即回收全部在途子弹，并清场残留的伤害飘字与受击火花，避免波间定格或跨波重现。
            Context.Simulation?.BulletManager.RecycleAllActiveBullets();
            Context.SceneController?.ClearWaveVisualResidue();

            // 本波清空且没有下一波时，判定整关胜利。
            if (!Context.HasNextWave)
            {
                Context.Result = EBattleResult.Victory;
                m_nextTransition = EWaveEndTransition.GoToResult;
                AlloyDebug.Log($"[BattleFSM] 全部 {Context.TotalWaveCount} 波已通关，准备进入胜利结算。");
                return;
            }

            // 仍有后续波次：若弹簧槽升阶或紫·超导弹簧 3 阶觉醒提供波间城墙回血则先恢复城墙血量，再进入波间三选一阶段。
            if (Context.PlayerUnit != null && Context.PlayerUnit.IsAlive)
            {
                float totalHealRatio = Context.PlayerUnit.WaveHealRatio;
                if (Context.PlayerUnit.HasAwakening(EEquipmentAwakeningFlags.SpringWaveBoost))
                {
                    totalHealRatio += 0.06f;
                }

                if (totalHealRatio > 0f)
                {
                    float healAmount = Context.PlayerUnit.Attr.Get(EAttrType.MaxHp) * totalHealRatio;
                    if (Context.PlayerUnit.Heal(healAmount) > 0f)
                    {
                        Context.SceneController?.RefreshWallHealth();
                    }
                }
            }

            m_nextTransition = EWaveEndTransition.GoToRewardChoice;
            AlloyDebug.Log(
                $"[BattleFSM] 第 {Context.CurrentWaveIndex + 1}/{Context.TotalWaveCount} 波清空，准备进入三选一。");
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (m_nextTransition == EWaveEndTransition.GoToResult)
            {
                ChangeState<BattleResultState>();
                return;
            }

            if (m_nextTransition == EWaveEndTransition.GoToRewardChoice)
            {
                ChangeState<BattleRewardChoiceState>();
            }
        }
    }
}
