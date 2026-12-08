using System.Collections.Generic;
using AlloyFramework;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 胜利/失败结算状态：展示关卡结算结果，失败时支持看视频原地复活直接续战，确认退出后进入资源回收。
    /// </summary>
    public sealed class BattleResultState : BattleStateBase
    {
        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            Context.IsExitConfirmed = false;
            Context.IsReviveConfirmed = false;

            if (Context.Result == EBattleResult.Victory)
            {
                // 根据是否首通确定本次应发放的关卡奖励列表。
                IReadOnlyList<ItemReward> rewards = ResolveVictoryRewards();
                Context.PendingRewards = rewards;
                int rewardCount = rewards != null ? rewards.Count : 0;

                // TODO：在此打开胜利结算界面并接入奖励发放逻辑。
                AlloyDebug.Log(
                    $"[BattleFSM] 关卡 {Context.LevelID} 胜利（首通={Context.IsFirstClear}），" +
                    $"待发放奖励种类数={rewardCount}，等待玩家确认退出。");
                return;
            }

            Context.PendingRewards = null;

            // TODO：在此打开失败结算界面；当 Context.CanRevive 为 true 时展示“看视频复活”按钮。
            AlloyDebug.Log(
                $"[BattleFSM] 关卡 {Context.LevelID} 失败（已复活={Context.ReviveCount}/{Context.MaxReviveCount}，" +
                $"可看视频复活={Context.CanRevive}），等待玩家选择复活或退出。");
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            // 失败且通过激励视频确认原地复活时，直接跳回波次战斗状态续接现场。
            if (Context.IsReviveConfirmed)
            {
                if (Context.CanRevive)
                {
                    Context.ConsumeRevive();
                    ChangeState<BattleWaveFightState>();
                    return;
                }

                Context.IsReviveConfirmed = false;
            }

            // 玩家确认离开结算界面后，进入资源卸载与回收状态。
            if (Context.IsExitConfirmed)
            {
                ChangeState<BattleCleanupState>();
            }
        }

        private IReadOnlyList<ItemReward> ResolveVictoryRewards()
        {
            LevelConfig levelConfig = Context.LevelConfig;
            if (levelConfig == null)
            {
                return null;
            }

            return Context.IsFirstClear
                ? levelConfig.FirstClearRewards
                : levelConfig.RepeatClearRewards;
        }
    }
}
