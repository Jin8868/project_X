using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.UI;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 波次战斗进行状态：按 WaveConfig 定时刷怪、推进纯逻辑战斗模拟并判定波次清空或防守失败。
    /// </summary>
    public sealed class BattleWaveFightState : BattleStateBase
    {
        private const float DEFAULTSPAWNINTERVAL = 1.5f; // 波次未配置间隔时的默认刷怪间隔（秒）。
        private const float REVIVEPUSHBACKY = 3.5f; // 原地复活时将存活怪物向后击退的纵向距离。
        private const float DOORWAYWIDTHRATIO = 0.90f; // 怪物在宽双开门处的横向展开系数。
        private const float DOORWAYDEPTHSTEPY = 0.16f; // 门内纵深错位步长（避免同行重叠）。
        private const int SANDBOXDUMMYCOUNT = 5; // 木桩测试关固定同屏怪物数量。
        private const float SANDBOXRESPAWNDELAY = 0.50f; // 木桩怪物击杀后自动复活的延迟秒数。

        private static readonly float[] m_laneOffsets =
            new float[] { 0f, -1.50f, 1.50f, -0.75f, 0.75f, -2.10f, 2.10f }; // 怪物从宽双开门横向铺开的 7 路分道偏移。
        private static readonly Vector2[] m_sandboxPositions = new Vector2[]
        {
            new Vector2(-2.1f, -0.4f),
            new Vector2(2.1f, -0.4f),
            new Vector2(0.0f, 0.8f),
            new Vector2(-1.3f, 2.3f),
            new Vector2(1.3f, 2.3f),
        }; // 木桩测试关 5 只静止怪物的五点菱形站位（兼顾穿透、闪电链、范围爆裂与全屏冰环测试）。
        private static readonly int[] m_sandboxMonsterIDs =
            new int[] { 1001, 1001, 1005, 1001, 1001 }; // 木桩测试关 5 个点位的怪物配置 ID（中间为精英怪）。
        private static readonly float[] m_sandboxHpScales =
            new float[] { 6f, 6f, 3f, 6f, 6f }; // 木桩测试关 5 个点位的血量倍率（承伤清晰且击杀节奏明快）。

        private readonly List<int> m_pendingMonsterIds = new List<int>(); // 当前波次待刷出的怪物 ID 队列。
        private readonly CombatUnitBase[] m_sandboxDummies =
            new CombatUnitBase[SANDBOXDUMMYCOUNT]; // 木桩测试关各点位当前存活怪物引用。
        private readonly float[] m_sandboxRespawnTimers =
            new float[SANDBOXDUMMYCOUNT]; // 木桩测试关各点位击杀后的复活倒计时。
        private int m_spawnCursor; // 当前刷怪队列已执行到的索引。
        private float m_spawnTimer; // 距离下一次刷怪的剩余计时（秒）。
        private float m_spawnInterval; // 本波刷怪时间间隔（秒）。

        /// <inheritdoc/>
        protected override bool UsesBattleClock => true;

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            WaveConfig wave = Context.CurrentWave;
            int waveID = wave != null ? wave.Id : 0;
            float interval = wave != null && wave.SpawnInterval > 0f
                ? wave.SpawnInterval
                : DEFAULTSPAWNINTERVAL;

            // 从暂停恢复时直接解除战场暂停，不重置刷怪队列与场上实体状态。
            if (Context.IsResumingFromPause)
            {
                AlloyDebug.Log($"[BattleFSM] 暂停恢复继续战斗：波次 ID={waveID}。");
                Context.ClearResumeFromPauseFlag();
                return;
            }

            // 原地复活返回时，保留场上所有怪物血量与本波刷怪进度，仅恢复己方满血并稍作击退续战。
            if (Context.IsRevivingInPlace)
            {
                RestorePlayerForRevive();
                AlloyDebug.Log($"[BattleFSM] 原地复活继续战斗：波次 ID={waveID}。");
                Context.ClearReviveFlag();
                return;
            }

            // 木桩测试关：清掉常规刷怪队列，立即在 5 个固定点位生成静止且击杀无限复活的测试怪物。
            if (Context.IsTrainingSandbox)
            {
                m_pendingMonsterIds.Clear();
                m_spawnCursor = 0;
                Context.HasCurrentWaveBoss = false;
                Context.CurrentBossDisplayName = string.Empty;
                Context.CurrentWaveTotalEnemyCount = SANDBOXDUMMYCOUNT;
                Context.CurrentWavePendingSpawnCount = 0;
                InitializeSandboxDummies();
                AlloyDebug.Log("[BattleFSM] 木桩测试关开战：5 只静止测试怪物已就位（击杀后 0.5 秒自动无限复活）。");
                return;
            }

            // 正常新开本波，按 WaveConfig.Monsters 展开刷怪队列并立即刷出首只怪物。
            BuildSpawnQueue(wave);
            m_spawnCursor = 0;
            m_spawnTimer = 0f;
            m_spawnInterval = interval;
            Context.CurrentWaveTotalEnemyCount = m_pendingMonsterIds.Count;
            Context.CurrentWavePendingSpawnCount = m_pendingMonsterIds.Count;
            DetectAndTriggerBossWarning();
            AlloyDebug.Log(
                $"[BattleFSM] 波次开战：ID={waveID}，待刷怪物数={m_pendingMonsterIds.Count}，" +
                $"刷怪间隔={m_spawnInterval:F2}s。");
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            // 暂停或防守失败离开时保留战场现场，便于继续游戏或原地复活直接续战。
            if (Context.PauseReturnTarget == EBattlePauseReturnTarget.WaveFight ||
                Context.WaveEndReason == EBattleWaveEndReason.Defeat)
            {
                AlloyDebug.Log("[BattleFSM] 已暂停战场现场，保留所有实体当前状态。");
            }
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            // 战斗中响应暂停请求，保留现场切入暂停状态。
            if (Context.IsPauseRequested)
            {
                Context.EnterPause(EBattlePauseReturnTarget.WaveFight);
                ChangeState<BattlePauseState>();
                return;
            }

            // 高倍速（如 GM 8 倍速）时按安全子步长拆分推进战斗模拟，避免穿墙或漏刷怪。
            int subStepCount = Context.Clock.ComputeSubStepCount(battleDeltaTime);
            if (subStepCount > 0)
            {
                float stepDelta = battleDeltaTime / subStepCount;
                for (int stepIndex = 0; stepIndex < subStepCount; stepIndex++)
                {
                    StepBattleSimulation(stepDelta);
                    if (Context.WaveEndReason != EBattleWaveEndReason.None)
                    {
                        break;
                    }
                }
            }

            // 等待战斗逻辑或外部调用 BattleFlowManager.CompleteCurrentWave / FailBattle 写入结束原因。
            if (Context.WaveEndReason != EBattleWaveEndReason.None)
            {
                ChangeState<BattleWaveEndState>();
            }
        }

        private void StepBattleSimulation(float stepDelta)
        {
            BattleSimulation simulation = Context.Simulation;
            if (simulation == null)
            {
                return;
            }

            if (Context.IsTrainingSandbox)
            {
                TickSandboxDummies(stepDelta);
                simulation.Step(stepDelta);
                PinSandboxDummiesToSlots();
                return;
            }

            // 1. 按波次刷怪间隔逐只生成怪物并指定朝向城墙的推进方向。
            TickWaveSpawner(stepDelta);

            // 2. 按安全子步长推进纯 C# 战斗世界（单位行为、移动、子弹与帧末 mark & sweep 清扫）。
            simulation.Step(stepDelta);

            // 3. 限制怪物纵向位置不得穿透城墙接触线。
            ClampEnemiesAboveWall(simulation);

            // 4. 判定本波胜负：己方主控单位死亡即失败，全部刷完且敌方清空即本波胜利。
            if (Context.PlayerUnit != null && !Context.PlayerUnit.IsAlive)
            {
                Context.WaveEndReason = EBattleWaveEndReason.Defeat;
                return;
            }

            if (m_spawnCursor >= m_pendingMonsterIds.Count &&
                simulation.UnitManager.CountAlive(EBattleFaction.Enemy) == 0)
            {
                Context.WaveEndReason = EBattleWaveEndReason.WaveCleared;
            }
        }

        private void InitializeSandboxDummies()
        {
            // 若上一波残留测试怪先清理再按 5 点位重新补齐。
            for (int index = 0; index < SANDBOXDUMMYCOUNT; index++)
            {
                CombatUnitBase existing = m_sandboxDummies[index];
                if (existing != null && existing.IsAlive)
                {
                    existing.MarkForRemoval();
                }

                m_sandboxDummies[index] = null;
                m_sandboxRespawnTimers[index] = 0f;
            }

            Context.Simulation?.UnitManager.SweepMarkedUnits();

            for (int index = 0; index < SANDBOXDUMMYCOUNT; index++)
            {
                SpawnSandboxDummyAtSlot(index);
            }
        }

        private void TickSandboxDummies(float stepDelta)
        {
            for (int index = 0; index < SANDBOXDUMMYCOUNT; index++)
            {
                CombatUnitBase dummy = m_sandboxDummies[index];
                if (dummy != null && dummy.IsAlive)
                {
                    m_sandboxRespawnTimers[index] = 0f;
                    continue;
                }

                m_sandboxDummies[index] = null;
                m_sandboxRespawnTimers[index] += stepDelta;
                if (m_sandboxRespawnTimers[index] >= SANDBOXRESPAWNDELAY)
                {
                    m_sandboxRespawnTimers[index] = 0f;
                    SpawnSandboxDummyAtSlot(index);
                }
            }
        }

        private void PinSandboxDummiesToSlots()
        {
            for (int index = 0; index < SANDBOXDUMMYCOUNT; index++)
            {
                CombatUnitBase dummy = m_sandboxDummies[index];
                if (dummy == null || !dummy.IsAlive)
                {
                    continue;
                }

                // 锁定静止木桩坐标与移动意图，确保受击退/冰冻后不会漂离测试视野。
                dummy.Position = m_sandboxPositions[index];
                dummy.MarkMovementBlocked();
            }
        }

        private void SpawnSandboxDummyAtSlot(int slotIndex)
        {
            if (Context.UnitFactory == null || slotIndex < 0 || slotIndex >= SANDBOXDUMMYCOUNT)
            {
                return;
            }

            Vector2 slotPos = m_sandboxPositions[slotIndex];
            CombatUnitBase dummy = Context.UnitFactory.SpawnUnit(
                m_sandboxMonsterIDs[slotIndex],
                slotPos,
                hpScale: m_sandboxHpScales[slotIndex],
                atkScale: 0f,
                defScale: 1f,
                moveSpeedScale: 0f);
            if (dummy == null)
            {
                return;
            }

            // 移除移动与攻击行为，让测试木桩原地静止承伤，同时保留全部受击、暴击与 Debuff 效果。
            dummy.ClearBehaviors();
            dummy.Attr.SetBaseValue(EAttrType.MoveSpeed, 0f);
            dummy.ForwardDirection = Vector2.down;
            dummy.Position = slotPos;
            dummy.MarkMovementBlocked();
            m_sandboxDummies[slotIndex] = dummy;
        }

        private void BuildSpawnQueue(WaveConfig wave)
        {
            m_pendingMonsterIds.Clear();
            if (wave == null || wave.Monsters == null)
            {
                return;
            }

            // 按波次配置展开刷怪队列，跳过未上线的怪物或单位配置。
            for (int entryIndex = 0; entryIndex < wave.Monsters.Count; entryIndex++)
            {
                WaveMonsterEntry entry = wave.Monsters[entryIndex];
                if (entry == null || entry.MonsterId <= 0 || entry.Count <= 0)
                {
                    continue;
                }

                if (!IsMonsterOnline(entry))
                {
                    AlloyDebug.Warning(
                        $"[BattleWaveFightState] 怪物或单位未上线(is_online=false)，已跳过刷怪: MonsterId={entry.MonsterId}");
                    continue;
                }

                for (int countIndex = 0; countIndex < entry.Count; countIndex++)
                {
                    m_pendingMonsterIds.Add(entry.MonsterId);
                }
            }
        }

        private bool IsMonsterOnline(WaveMonsterEntry entry)
        {
            MonsterConfig monsterConfig = entry.MonsterId_Ref;
            if (monsterConfig == null && AlloyConfig.Instance != null)
            {
                AlloyConfig.Instance.TryGet(entry.MonsterId, out monsterConfig);
            }

            if (monsterConfig != null && !monsterConfig.IsOnline)
            {
                return false;
            }

            if (Context.ConfigRepository != null &&
                Context.ConfigRepository.TryGetUnit(entry.MonsterId, out UnitConfig unitConfig) &&
                unitConfig != null &&
                !unitConfig.IsOnline)
            {
                return false;
            }

            return true;
        }

        private void TickWaveSpawner(float stepDelta)
        {
            if (Context.UnitFactory == null || m_spawnCursor >= m_pendingMonsterIds.Count)
            {
                return;
            }

            m_spawnTimer -= stepDelta;
            while (m_spawnCursor < m_pendingMonsterIds.Count && m_spawnTimer <= 0f)
            {
                int monsterID = m_pendingMonsterIds[m_spawnCursor];
                SpawnMonsterAtEntrance(monsterID, m_spawnCursor);
                m_spawnCursor++;
                Context.CurrentWavePendingSpawnCount = Math.Max(0, m_pendingMonsterIds.Count - m_spawnCursor);
                m_spawnTimer += m_spawnInterval;
            }
        }

        private void DetectAndTriggerBossWarning()
        {
            Context.HasCurrentWaveBoss = false;
            Context.CurrentBossDisplayName = string.Empty;

            BattleConfigRepository repo = Context.ConfigRepository;
            if (repo == null)
            {
                return;
            }

            int bossUnitID = 0;
            for (int index = 0; index < m_pendingMonsterIds.Count; index++)
            {
                int candidateID = m_pendingMonsterIds[index];
                UnitConfig unitConfig;
                if (repo.TryGetUnit(candidateID, out unitConfig) && HasBossTag(unitConfig))
                {
                    bossUnitID = candidateID;
                    break;
                }
            }

            if (bossUnitID <= 0)
            {
                return;
            }

            Context.HasCurrentWaveBoss = true;
            Context.CurrentBossDisplayName = ResolveBossDisplayName(bossUnitID);
            OpenBossWarningUIAsync(StateCancellationToken).Forget();
        }

        private static bool HasBossTag(UnitConfig unitConfig)
        {
            if (unitConfig == null || unitConfig.Tags == null)
            {
                return false;
            }

            for (int index = 0; index < unitConfig.Tags.Count; index++)
            {
                if (string.Equals(unitConfig.Tags[index], "boss", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ResolveBossDisplayName(int bossUnitID)
        {
            switch (bossUnitID)
            {
                case 1006:
                    return "齿轮霸王龙";
                case 1008:
                    return "齿轮暴龙幼体";
                default:
                    return "巨型玩具首领";
            }
        }

        private static async UniTaskVoid OpenBossWarningUIAsync(CancellationToken cancellationToken)
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            try
            {
                await UIManager.Instance.OpenAsync(GameUI.BattleBossWarningUI, cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                AlloyDebug.Warning($"[BattleFSM] 打开首领来袭预警界面失败：{exception.Message}");
            }
        }

        private void SpawnMonsterAtEntrance(int monsterID, int spawnOrder)
        {
            Vector2 spawnAnchor = Context.SceneController != null
                ? Context.SceneController.SpawnPosition
                : new Vector2(0f, 6.45f);
            Vector2 wallContact = Context.SceneController != null
                ? Context.SceneController.WallContactPosition
                : new Vector2(0f, -5.95f);

            // 在宽敞双开木门内按多路分道横向展开并带轻微纵深错位走出，抵达城墙前自然铺开成阵型。
            float laneOffset = m_laneOffsets[spawnOrder % m_laneOffsets.Length];
            float depthOffsetY = (spawnOrder % 3) * DOORWAYDEPTHSTEPY;
            Vector2 spawnPosition = new Vector2(
                spawnAnchor.x + laneOffset * DOORWAYWIDTHRATIO,
                spawnAnchor.y + depthOffsetY);
            Vector2 targetPoint = new Vector2(laneOffset, wallContact.y);
            Vector2 marchDirection = (targetPoint - spawnPosition).normalized;

            // 读取当前关卡配置的三倍率缩放系数（血量/攻击/防御与受控移速）动态装配怪物。
            LevelConfig levelConfig = Context.LevelConfig;
            float hpScale = levelConfig != null && levelConfig.MonsterHpScale > 0f
                ? levelConfig.MonsterHpScale
                : 1f;
            float atkScale = levelConfig != null && levelConfig.MonsterAtkScale > 0f
                ? levelConfig.MonsterAtkScale
                : 1f;
            float defScale = levelConfig != null && levelConfig.MonsterDefScale >= 0f
                ? levelConfig.MonsterDefScale
                : 1f;
            float moveScale = levelConfig != null && levelConfig.MonsterMoveSpeedScale > 0f
                ? levelConfig.MonsterMoveSpeedScale
                : 1f;

            CombatUnitBase monster = Context.UnitFactory.SpawnUnit(
                monsterID,
                spawnPosition,
                hpScale,
                atkScale,
                defScale,
                moveScale);
            if (monster != null && marchDirection.sqrMagnitude > 0.0001f)
            {
                monster.ForwardDirection = marchDirection;
            }
        }

        private void ClampEnemiesAboveWall(BattleSimulation simulation)
        {
            float wallY = Context.SceneController != null
                ? Context.SceneController.WallContactPosition.y
                : -5.95f;
            IReadOnlyList<CombatUnitBase> enemies =
                simulation.UnitManager.GetFactionBucket(EBattleFaction.Enemy);
            if (enemies == null)
            {
                return;
            }

            for (int index = 0; index < enemies.Count; index++)
            {
                CombatUnitBase enemy = enemies[index];
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                if (enemy.Position.y <= wallY + 0.005f)
                {
                    if (enemy.Position.y < wallY)
                    {
                        enemy.Position = new Vector2(enemy.Position.x, wallY);
                    }

                    enemy.MarkMovementBlocked();
                }
            }
        }

        private void RestorePlayerForRevive()
        {
            BattleSimulation simulation = Context.Simulation;
            PlayerUnit playerUnit = Context.PlayerUnit;
            if (simulation == null || playerUnit == null)
            {
                return;
            }

            // 玩家阵亡并被帧末清扫停用后，通过重新注册触发 OnEnable 恢复满血并保留已装备武器与技能。
            if (!playerUnit.IsEnabled)
            {
                simulation.RegisterUnit(playerUnit);
            }
            else
            {
                playerUnit.Attr.Reset();
            }

            // 将场上存活怪物向宽门方向击退一段距离，避免复活瞬间立即再次暴毙。
            float maxY = Context.SceneController != null
                ? Context.SceneController.SpawnPosition.y
                : 6.45f;
            IReadOnlyList<CombatUnitBase> enemies =
                simulation.UnitManager.GetFactionBucket(EBattleFaction.Enemy);
            if (enemies != null)
            {
                for (int index = 0; index < enemies.Count; index++)
                {
                    CombatUnitBase enemy = enemies[index];
                    if (enemy != null && enemy.IsAlive)
                    {
                        float pushedY = Mathf.Min(maxY, enemy.Position.y + REVIVEPUSHBACKY);
                        enemy.Position = new Vector2(enemy.Position.x, pushedY);
                    }
                }
            }

            Context.SceneController?.RefreshWallHealth();
        }
    }
}
