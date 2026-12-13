using AlloyFramework;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 波次倒计时状态：负责当前波次开战前倒计时，归零后进入波次战斗状态。
    /// </summary>
    public sealed class BattleWaveCountdownState : BattleStateBase
    {
        private float m_remainingSeconds; // 当前波次剩余倒计时秒数。

        /// <inheritdoc/>
        protected override bool UsesBattleClock => true;

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            // 从暂停恢复时续接原剩余倒计时，不重置时长。
            if (Context.IsResumingFromPause)
            {
                m_remainingSeconds = Context.WaveCountdownRemaining;
                Context.ClearResumeFromPauseFlag();
                AlloyDebug.Log($"[BattleFSM] 波次倒计时恢复，剩余 {m_remainingSeconds:F1} 秒。");
                return;
            }

            Context.ResetWaveRuntimeState();
            // 兜底清场在途子弹与残留表现，保证新波倒计时开场画面干净。
            Context.Simulation?.BulletManager.RecycleAllActiveBullets();
            Context.SceneController?.ClearWaveVisualResidue();

            // 木桩测试关跳过倒计时，直接进入 5 怪静止无限复活测试态。
            if (Context.IsTrainingSandbox)
            {
                Context.CurrentWaveTotalEnemyCount = 5;
                Context.CurrentWavePendingSpawnCount = 0;
                m_remainingSeconds = 0f;
                Context.WaveCountdownRemaining = 0f;
                AlloyDebug.Log("[BattleFSM] 木桩测试关跳过倒计时，立即开战。");
                return;
            }

            // 预统计即将开战波次的怪物总数，便于 HUD 在倒计时阶段即展示准确剩余数量。
            int plannedCount = CountWaveMonsters(Context.CurrentWave);
            Context.CurrentWaveTotalEnemyCount = plannedCount;
            Context.CurrentWavePendingSpawnCount = plannedCount;

            m_remainingSeconds = Context.WaveCountdownDuration;
            Context.WaveCountdownRemaining = m_remainingSeconds;

            AlloyDebug.Log(
                $"[BattleFSM] 波次倒计时开始：" +
                $"第 {Context.CurrentWaveIndex + 1}/{Context.TotalWaveCount} 波，时长 {m_remainingSeconds:F1} 秒。");
        }

        private static int CountWaveMonsters(WaveConfig wave)
        {
            if (wave == null || wave.Monsters == null)
            {
                return 0;
            }

            int total = 0;
            for (int index = 0; index < wave.Monsters.Count; index++)
            {
                WaveMonsterEntry entry = wave.Monsters[index];
                if (entry != null && entry.MonsterId > 0 && entry.Count > 0)
                {
                    total += entry.Count;
                }
            }

            return total;
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            // 倒计时期间允许玩家暂停，保留当前剩余倒计时秒数。
            if (Context.IsPauseRequested)
            {
                Context.EnterPause(EBattlePauseReturnTarget.WaveCountdown);
                ChangeState<BattlePauseState>();
                return;
            }

            if (m_remainingSeconds > 0f)
            {
                // 使用战斗倍速增量时间递减倒计时，确保倍速下倒计时与战斗节奏一致。
                m_remainingSeconds -= battleDeltaTime;
                if (m_remainingSeconds < 0f)
                {
                    m_remainingSeconds = 0f;
                }

                Context.WaveCountdownRemaining = m_remainingSeconds;
                return;
            }

            ChangeState<BattleWaveFightState>();
        }
    }
}
