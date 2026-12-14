using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.Data;
using Game.UI;

namespace Game.Battle
{
    /// <summary>
    /// 胜利/失败结算状态：打开胜利或失败结算界面，失败时支持看视频原地复活直接续战，确认退出后进入资源回收。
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
                // 根据是否首通确定本次应发放的关卡奖励列表，立即记录通关进度并落盘基础奖励，防止中途杀进程丢奖。
                IReadOnlyList<ItemReward> rewards = ResolveVictoryRewards();
                Context.PendingRewards = rewards;
                GrantVictoryBaseRewardsIfNeeded(rewards);
                int rewardCount = rewards != null ? rewards.Count : 0;

                AlloyDebug.Log(
                    $"[BattleFSM] 关卡 {Context.LevelID} 胜利（首通={Context.IsFirstClear}），" +
                    $"已发放基础奖励种类数={rewardCount}，等待玩家确认双倍或退出。");
                OpenVictoryUIAsync(StateCancellationToken).Forget();
                return;
            }

            Context.PendingRewards = null;

            // 打开失败结算弹窗，由 DefeatUIController 按 Context.CanRevive 控制复活按钮显示。
            AlloyDebug.Log(
                $"[BattleFSM] 关卡 {Context.LevelID} 失败（已复活={Context.ReviveCount}/{Context.MaxReviveCount}，" +
                $"可看视频复活={Context.CanRevive}），等待玩家选择复活或退出。");
            OpenDefeatUIAsync(StateCancellationToken).Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            // 原地复活续战时立刻关闭失败弹窗；正常退出关卡时交由 BattleCleanupState 在打开 HomeUI 之后再关闭，避免出现蓝屏空帧。
            if (Context.IsRevivingInPlace)
            {
                CloseResultUIAsync().Forget();
            }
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

        private void GrantVictoryBaseRewardsIfNeeded(IReadOnlyList<ItemReward> rewards)
        {
            if (Context.HasGrantedVictoryRewards || Context.IsTrainingSandbox || ModelManager.Instance == null)
            {
                return;
            }

            Context.HasGrantedVictoryRewards = true;
            ModelManager.Instance.Get<PlayerSaveModel>().RecordClearedLevel(Context.LevelID);

            if (rewards == null || rewards.Count == 0)
            {
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            for (int index = 0; index < rewards.Count; index++)
            {
                ItemReward reward = rewards[index];
                if (reward != null && reward.ItemId > 0 && reward.Count > 0)
                {
                    inventoryModel.AddItem(reward.ItemId, reward.Count);
                }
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

        private static async UniTaskVoid OpenVictoryUIAsync(CancellationToken cancellationToken)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(GameUI.VictoryUI, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 状态切换取消打开时静默忽略。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 打开胜利结算界面失败：{exception}");
            }
        }

        private static async UniTaskVoid OpenDefeatUIAsync(CancellationToken cancellationToken)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(GameUI.DefeatUI, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // 状态切换取消打开时静默忽略。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 打开失败结算界面失败：{exception}");
            }
        }

        private static async UniTaskVoid CloseResultUIAsync()
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                if (UIManager.Instance.IsOpen(GameUI.VictoryUI))
                {
                    await UIManager.Instance.CloseAsync(GameUI.VictoryUI);
                }

                if (UIManager.Instance.IsOpen(GameUI.DefeatUI))
                {
                    await UIManager.Instance.CloseAsync(GameUI.DefeatUI);
                }
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 关闭结算界面失败：{exception}");
            }
        }
    }
}
