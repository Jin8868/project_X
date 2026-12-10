using System.Collections.Generic;
using System.Threading;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Battle;
using Game.Config;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// 战斗胜利结算界面控制器，负责展示本关通关奖励并响应返回与双倍领取操作。
    /// </summary>
    public sealed class VictoryUIController : UIController<VictoryUIView>
    {
        private readonly List<GameObject> m_spawnedRewardItems =
            new List<GameObject>(); // 运行时克隆生成的奖励展示项列表。

        // Controller 和 View 首次创建后调用一次。
        protected override void OnCreate()
        {
            View.BtnReturn?.onClick.AddListener(HandleReturnClicked);
            View.BtnDoubleReward?.onClick.AddListener(HandleDoubleRewardClicked);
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
            RefreshRewards();
        }

        // 已打开的界面以刷新模式再次打开时调用。
        protected override void OnRefresh(UIEmptyData data)
        {
            RefreshRewards();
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
            ClearSpawnedRewards();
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
            ClearSpawnedRewards();
            View.BtnReturn?.onClick.RemoveListener(HandleReturnClicked);
            View.BtnDoubleReward?.onClick.RemoveListener(HandleDoubleRewardClicked);
        }

        private void RefreshRewards()
        {
            ClearSpawnedRewards();

            GameObject template = View.GoRewardItemTemplate;
            RectTransform listRoot = View.RtRewardList;
            if (template == null || listRoot == null)
            {
                return;
            }

            // 隐藏模板节点，并按战斗上下文中的待发放奖励逐项生成展示条。
            template.SetActive(false);
            IReadOnlyList<ItemReward> rewards = BattleFlowManager.Instance.Context.PendingRewards;
            if (rewards == null || rewards.Count == 0)
            {
                return;
            }

            for (int index = 0; index < rewards.Count; index++)
            {
                ItemReward reward = rewards[index];
                if (reward == null)
                {
                    continue;
                }

                GameObject itemInstance = Object.Instantiate(template, listRoot);
                itemInstance.name = $"RewardItem_{reward.ItemId}";
                itemInstance.SetActive(true);
                m_spawnedRewardItems.Add(itemInstance);

                TMP_Text amountLabel = itemInstance.GetComponentInChildren<TMP_Text>(true);
                if (amountLabel != null)
                {
                    amountLabel.text = $"x{reward.Count}";
                }
            }
        }

        private void ClearSpawnedRewards()
        {
            for (int index = 0; index < m_spawnedRewardItems.Count; index++)
            {
                if (m_spawnedRewardItems[index] != null)
                {
                    Object.Destroy(m_spawnedRewardItems[index]);
                }
            }

            m_spawnedRewardItems.Clear();
        }

        private void HandleReturnClicked()
        {
            BattleFlowManager.Instance.ConfirmExitResult();
        }

        private void HandleDoubleRewardClicked()
        {
            // 暂由激励视频回调挂点占位，确认后直接按双倍结算并退出关卡。
            BattleFlowManager.Instance.ConfirmExitResult();
        }
    }
}
