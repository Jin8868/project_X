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
        private const float DEFAULTSPAWNINTERVAL = 0.55f; // 波次未配置间隔时的默认刷怪间隔（秒）。
        private const float REVIVEPUSHBACKY = 3.5f; // 原地复活时将存活怪物向后击退的纵向距离。
        private const float DOORWAYWIDTHRATIO = 0.90f; // 怪物在宽双开门处的横向展开系数。
        private const int MAXALIVEENEMIES = 42; // 同屏存活敌方怪物上限，保证高密度割草同时稳定帧率。
        private const float WAVEOVERLAPDELAY = 3.2f; // 本波刷完后衔接下一波怪潮的重叠等待秒数。
        private const int WAVEOVERLAPMAXALIVE = 28; // 触发波次无缝叠加时允许的场上存活怪物上限。
        private const int FODDERCLUSTERMAX = 4; // 单次自然怪群最多同时涌出的炮灰数量。
        private const float SPAWNHALFWIDTHX = 2.05f; // 门口横向随机刷怪半宽。
        private const float CLUSTERCLOUDRADIUSX = 0.72f; // 同簇怪群横向随机散落半宽。
        private const float CLUSTERCLOUDDEPTHY = 0.95f; // 同簇怪群纵向随机散落纵深。
        private const float MINCLUSTERMEMBERDIST = 0.42f; // 同簇怪群成员间的最小防重叠间距。
        private const int SANDBOXDUMMYCOUNT = 5; // 木桩测试关固定同屏怪物数量。
        private const float SANDBOXRESPAWNDELAY = 0.50f; // 木桩怪物击杀后自动复活的延迟秒数。
        private const int BOSSTESTUNITID = 1006; // Boss 技能验收关固定刷出的齿轮霸王龙配置 ID。
        private const float BOSSTESTHPSCALE = 20f; // Boss 技能验收关血量倍率（避免被秒同时可打至残血触发狂暴）。
        private const float BOSSTESTRESPAWNDELAY = 0.80f; // Boss 验收关被击杀后自动重刷一只新 Boss 的间隔秒数。

        private static readonly Vector2 m_bossTestSpawnPosition =
            new Vector2(0f, 3.4f); // 单 Boss 技能验收关霸王龙出场坐标（中上方开阔区域便于完整观察走位与技能）。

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
        private readonly List<int> m_bossMonsterIds = new List<int>(); // 队列洗牌时临时分离的 Boss 单位缓冲。
        private readonly List<Vector2> m_clusterOffsetsBuffer =
            new List<Vector2>(FODDERCLUSTERMAX); // 单簇怪群成员的防重叠相对偏移复用缓冲。
        private readonly CombatUnitBase[] m_sandboxDummies =
            new CombatUnitBase[SANDBOXDUMMYCOUNT]; // 木桩测试关各点位当前存活怪物引用。
        private readonly float[] m_sandboxRespawnTimers =
            new float[SANDBOXDUMMYCOUNT]; // 木桩测试关各点位击杀后的复活倒计时。
        private CombatUnitBase m_bossTestUnit; // 单 Boss 技能验收关当前活跃的霸王龙引用。
        private float m_bossTestRespawnTimer; // 单 Boss 技能验收关 Boss 阵亡后的重刷倒计时（秒）。
        private int m_spawnCursor; // 当前刷怪队列已执行到的索引。
        private float m_spawnTimer; // 距离下一次刷怪的剩余计时（秒）。
        private float m_spawnInterval; // 本波平均单怪刷怪间隔（秒）。
        private float m_waveOverlapTimer; // 当前波次全部刷出后的累计等待秒数（用于无缝衔接下一波）。
        private float m_lastClusterCenterX; // 上一簇怪群的横向中心坐标（用于防连续同点扎堆）。

        /// <inheritdoc/>
        protected override bool UsesBattleClock => true;

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            WaveConfig wave = Context.CurrentWave;
            int waveID = wave != null ? wave.Id : 0;

            // 从暂停恢复或升级三选一返回时直接解除战场冻结，不重置刷怪队列与场上实体状态。
            if (Context.IsResumingFromPause)
            {
                AlloyDebug.Log($"[BattleFSM] 暂停恢复继续战斗：波次 ID={waveID}。");
                Context.ClearResumeFromPauseFlag();
                return;
            }

            if (Context.IsResumingFromLevelUp)
            {
                AlloyDebug.Log(
                    $"[BattleFSM] 升级强化完成原地解冻续战：当前 Lv.{Context.BattleLevel}，波次 ID={waveID}。");
                Context.ClearResumeFromLevelUpFlag();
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

            // 单 Boss 技能预览验收关：不刷任何小怪，仅在场中上方刷出 1 只齿轮霸王龙完整走其远程与近战技能流程。
            if (Context.IsBossTestSandbox)
            {
                m_pendingMonsterIds.Clear();
                m_spawnCursor = 0;
                Context.HasCurrentWaveBoss = true;
                Context.CurrentBossDisplayName = "齿轮霸王龙";
                Context.CurrentWaveTotalEnemyCount = 1;
                Context.CurrentWavePendingSpawnCount = 0;
                InitializeBossTestSandbox();
                AlloyDebug.Log("[BattleFSM] 单 Boss 技能验收关开战：仅刷出 1 只齿轮霸王龙，完整展示远程蓄力火球与近战爪击。");
                return;
            }

            // 正常新开本波，按 WaveConfig.Monsters 展开并自然打散刷怪队列，立即刷出首簇怪群。
            m_lastClusterCenterX = 0f;
            LoadWaveSpawnQueue(wave, isInitialWave: true);
        }

        /// <inheritdoc/>
        protected override void OnBattleLeave()
        {
            // 暂停、升级三选一或防守失败离开时保留战场现场，便于直接原地续战或复活。
            if (Context.PauseReturnTarget == EBattlePauseReturnTarget.WaveFight ||
                Context.IsLevelUpRewardChoice ||
                Context.WaveEndReason == EBattleWaveEndReason.Defeat)
            {
                AlloyDebug.Log("[BattleFSM] 已冻结战场现场，保留所有怪物、子弹与刷怪进度。");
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
                return;
            }

            // 局内击杀经验满条触发升级：立即冻结现场切入三选一，不清除怪物与在途子弹。
            if (Context.PendingLevelUpChoices > 0 && !Context.IsTrainingSandbox)
            {
                Context.EnterLevelUpChoice();
                ChangeState<BattleRewardChoiceState>();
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

            if (Context.IsBossTestSandbox)
            {
                TickBossTestSandbox(stepDelta);
                simulation.Step(stepDelta);
                ClampEnemiesAboveWall(simulation);
                return;
            }

            // 1. 按波次刷怪间隔逐只生成怪物并指定朝向城墙的推进方向。
            TickWaveSpawner(stepDelta);

            // 2. 按安全子步长推进纯 C# 战斗世界（单位行为、移动、子弹与帧末 mark & sweep 清扫）。
            simulation.Step(stepDelta);

            // 3. 限制怪物纵向位置不得穿透城墙接触线。
            ClampEnemiesAboveWall(simulation);

            // 4. 判定本波胜负与无缝波次衔接：主控死亡即失败；非末波刷完后无缝叠加下一波，末波全清即整关胜利。
            if (Context.PlayerUnit != null && !Context.PlayerUnit.IsAlive)
            {
                Context.WaveEndReason = EBattleWaveEndReason.Defeat;
                return;
            }

            if (m_spawnCursor >= m_pendingMonsterIds.Count)
            {
                int aliveEnemies = simulation.UnitManager.CountAlive(EBattleFaction.Enemy);
                if (Context.HasNextWave)
                {
                    m_waveOverlapTimer += stepDelta;
                    if (aliveEnemies == 0 ||
                        (m_waveOverlapTimer >= WAVEOVERLAPDELAY && aliveEnemies <= WAVEOVERLAPMAXALIVE))
                    {
                        AdvanceToNextWaveContinuously();
                    }
                }
                else if (aliveEnemies == 0)
                {
                    Context.WaveEndReason = EBattleWaveEndReason.WaveCleared;
                }
            }
        }

        private void LoadWaveSpawnQueue(WaveConfig wave, bool isInitialWave)
        {
            int waveID = wave != null ? wave.Id : 0;
            float interval = wave != null && wave.SpawnInterval > 0f
                ? wave.SpawnInterval
                : DEFAULTSPAWNINTERVAL;
            BuildSpawnQueue(wave);
            m_spawnCursor = 0;
            m_spawnTimer = isInitialWave ? 0.15f : 0f;
            m_spawnInterval = interval;
            m_waveOverlapTimer = 0f;
            Context.CurrentWaveTotalEnemyCount = m_pendingMonsterIds.Count;
            Context.CurrentWavePendingSpawnCount = m_pendingMonsterIds.Count;
            DetectAndTriggerBossWarning();
            AlloyDebug.Log(
                $"[BattleFSM] 波次开战：第 {Context.CurrentWaveIndex + 1}/{Context.TotalWaveCount} 波 " +
                $"(ID={waveID})，待刷怪物数={m_pendingMonsterIds.Count}，基准间隔={m_spawnInterval:F2}s。");
        }

        private void AdvanceToNextWaveContinuously()
        {
            ApplySpringWaveHeal();
            Context.AdvanceToNextWaveSeamless();
            LoadWaveSpawnQueue(Context.CurrentWave, isInitialWave: false);
        }

        private void ApplySpringWaveHeal()
        {
            if (Context.PlayerUnit == null || !Context.PlayerUnit.IsAlive)
            {
                return;
            }

            float totalHealRatio = Context.PlayerUnit.WaveHealRatio;
            if (Context.PlayerUnit.HasAwakening(EEquipmentAwakeningFlags.SpringWaveBoost))
            {
                totalHealRatio += 0.06f;
            }

            if (totalHealRatio <= 0f)
            {
                return;
            }

            float healAmount = Context.PlayerUnit.Attr.Get(EAttrType.MaxHp) * totalHealRatio;
            if (Context.PlayerUnit.Heal(healAmount) > 0f)
            {
                Context.SceneController?.RefreshWallHealth();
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

        private void InitializeBossTestSandbox()
        {
            if (m_bossTestUnit != null && m_bossTestUnit.IsAlive)
            {
                m_bossTestUnit.MarkForRemoval();
            }

            m_bossTestUnit = null;
            m_bossTestRespawnTimer = 0f;
            Context.Simulation?.UnitManager.SweepMarkedUnits();
            SpawnBossTestUnit();
        }

        private void TickBossTestSandbox(float stepDelta)
        {
            if (m_bossTestUnit != null && m_bossTestUnit.IsAlive)
            {
                m_bossTestRespawnTimer = 0f;
                return;
            }

            m_bossTestUnit = null;
            m_bossTestRespawnTimer += stepDelta;
            if (m_bossTestRespawnTimer >= BOSSTESTRESPAWNDELAY)
            {
                m_bossTestRespawnTimer = 0f;
                SpawnBossTestUnit();
            }
        }

        private void SpawnBossTestUnit()
        {
            if (Context.UnitFactory == null)
            {
                return;
            }

            // 保留 Boss 全部移动、远程火球、近战爪击与狂暴行为，方便完整预览与验收 Boss 技能。
            CombatUnitBase boss = Context.UnitFactory.SpawnUnit(
                BOSSTESTUNITID,
                m_bossTestSpawnPosition,
                hpScale: BOSSTESTHPSCALE,
                atkScale: 1f,
                defScale: 1f,
                moveSpeedScale: 1f);
            if (boss == null)
            {
                return;
            }

            boss.ForwardDirection = Vector2.down;
            boss.Position = m_bossTestSpawnPosition;
            m_bossTestUnit = boss;
        }

        private void BuildSpawnQueue(WaveConfig wave)
        {
            m_pendingMonsterIds.Clear();
            m_bossMonsterIds.Clear();
            if (wave == null || wave.Monsters == null)
            {
                return;
            }

            // 按波次配置展开刷怪队列，跳过未上线的怪物或单位配置，并将 Boss 单独抽离到波次后段出场。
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

                bool isBoss = IsBossMonster(entry.MonsterId);
                for (int countIndex = 0; countIndex < entry.Count; countIndex++)
                {
                    if (isBoss)
                    {
                        m_bossMonsterIds.Add(entry.MonsterId);
                    }
                    else
                    {
                        m_pendingMonsterIds.Add(entry.MonsterId);
                    }
                }
            }

            // 对普通/精英怪队列执行 Fisher-Yates 洗牌，使各兵种自然混编出现而不是机械按种排队。
            for (int index = m_pendingMonsterIds.Count - 1; index > 0; index--)
            {
                int swapIndex = Mathf.FloorToInt(NextSpawnRandom() * (index + 1));
                if (swapIndex > index)
                {
                    swapIndex = index;
                }

                int swappedID = m_pendingMonsterIds[index];
                m_pendingMonsterIds[index] = m_pendingMonsterIds[swapIndex];
                m_pendingMonsterIds[swapIndex] = swappedID;
            }

            // 将 Boss 插入本波后 15% 位置，保证首领夹在怪潮中压轴进场。
            if (m_bossMonsterIds.Count > 0)
            {
                int insertIndex = Mathf.Clamp(
                    Mathf.RoundToInt(m_pendingMonsterIds.Count * 0.85f),
                    0,
                    m_pendingMonsterIds.Count);
                for (int index = 0; index < m_bossMonsterIds.Count; index++)
                {
                    m_pendingMonsterIds.Insert(insertIndex + index, m_bossMonsterIds[index]);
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

            // 同屏存活怪物达到上限时暂停吐怪，等击杀腾出空位后再立即继续，保障可读性与帧率。
            int aliveEnemies = Context.Simulation != null
                ? Context.Simulation.UnitManager.CountAlive(EBattleFaction.Enemy)
                : 0;
            if (aliveEnemies >= MAXALIVEENEMIES)
            {
                m_spawnTimer = Mathf.Min(m_spawnTimer, 0f);
                return;
            }

            m_spawnTimer -= stepDelta;
            while (m_spawnCursor < m_pendingMonsterIds.Count &&
                m_spawnTimer <= 0f &&
                aliveEnemies < MAXALIVEENEMIES)
            {
                int firstID = m_pendingMonsterIds[m_spawnCursor];
                int desiredCluster = IsClusterableFodder(firstID) ? RollOrganicClusterSize() : 1;
                int maxBurst = Math.Min(desiredCluster, MAXALIVEENEMIES - aliveEnemies);
                float clusterCenterX = PickOrganicClusterCenterX();
                m_clusterOffsetsBuffer.Clear();
                int burstCount = 0;

                while (burstCount < maxBurst && m_spawnCursor < m_pendingMonsterIds.Count)
                {
                    int candidateID = m_pendingMonsterIds[m_spawnCursor];
                    if (burstCount > 0 && !IsClusterableFodder(candidateID))
                    {
                        break;
                    }

                    Vector2 localOffset = PickOrganicClusterMemberOffset(burstCount > 0);
                    m_clusterOffsetsBuffer.Add(localOffset);
                    SpawnMonsterAtEntrance(candidateID, clusterCenterX, localOffset);
                    m_spawnCursor++;
                    burstCount++;
                    aliveEnemies++;
                }

                Context.CurrentWavePendingSpawnCount = Math.Max(0, m_pendingMonsterIds.Count - m_spawnCursor);
                // 叠加 ±25% 随机节奏抖动，打破节拍器式的机械刷怪规律。
                float rhythmJitter = 0.75f + NextSpawnRandom() * 0.50f;
                m_spawnTimer += m_spawnInterval * Math.Max(1, burstCount) * rhythmJitter;
            }
        }

        private float NextSpawnRandom()
        {
            return Context.Simulation != null
                ? Context.Simulation.NextRandomFloat()
                : UnityEngine.Random.value;
        }

        private int RollOrganicClusterSize()
        {
            float roll = NextSpawnRandom();
            if (roll < 0.16f)
            {
                return 1;
            }

            if (roll < 0.56f)
            {
                return 2;
            }

            if (roll < 0.88f)
            {
                return 3;
            }

            return FODDERCLUSTERMAX;
        }

        private float PickOrganicClusterCenterX()
        {
            float candidateX = (NextSpawnRandom() * 2f - 1f) * SPAWNHALFWIDTHX;
            // 若与上一簇距离过近则重摇一次，使怪潮在宽门口自然左右铺开。
            if (Mathf.Abs(candidateX - m_lastClusterCenterX) < 0.70f)
            {
                candidateX = (NextSpawnRandom() * 2f - 1f) * SPAWNHALFWIDTHX;
            }

            m_lastClusterCenterX = candidateX;
            return candidateX;
        }

        private Vector2 PickOrganicClusterMemberOffset(bool avoidOverlap)
        {
            Vector2 bestOffset = Vector2.zero;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float angle = NextSpawnRandom() * Mathf.PI * 2f;
                float radiusNorm = Mathf.Sqrt(NextSpawnRandom());
                float offsetX = Mathf.Cos(angle) * radiusNorm * CLUSTERCLOUDRADIUSX;
                float offsetY = NextSpawnRandom() * CLUSTERCLOUDDEPTHY;
                bestOffset = new Vector2(offsetX, offsetY);
                if (!avoidOverlap || IsFarFromClusterMembers(bestOffset))
                {
                    return bestOffset;
                }
            }

            return bestOffset;
        }

        private bool IsFarFromClusterMembers(Vector2 candidate)
        {
            float minDistSq = MINCLUSTERMEMBERDIST * MINCLUSTERMEMBERDIST;
            for (int index = 0; index < m_clusterOffsetsBuffer.Count; index++)
            {
                if ((m_clusterOffsetsBuffer[index] - candidate).sqrMagnitude < minDistSq)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsBossMonster(int monsterID)
        {
            if (Context.ConfigRepository != null &&
                Context.ConfigRepository.TryGetUnit(monsterID, out UnitConfig unitConfig))
            {
                return HasBossTag(unitConfig);
            }

            return monsterID == 1006 || monsterID == 1008;
        }

        private bool IsClusterableFodder(int monsterID)
        {
            if (Context.ConfigRepository != null &&
                Context.ConfigRepository.TryGetUnit(monsterID, out UnitConfig unitConfig) &&
                unitConfig != null &&
                unitConfig.Tags != null)
            {
                for (int index = 0; index < unitConfig.Tags.Count; index++)
                {
                    string tag = unitConfig.Tags[index];
                    if (string.Equals(tag, "elite", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(tag, "boss", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            return true;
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

        private void SpawnMonsterAtEntrance(int monsterID, float clusterCenterX, Vector2 clusterOffset)
        {
            Vector2 spawnAnchor = Context.SceneController != null
                ? Context.SceneController.SpawnPosition
                : new Vector2(0f, 6.45f);
            Vector2 wallContact = Context.SceneController != null
                ? Context.SceneController.WallContactPosition
                : new Vector2(0f, -5.95f);

            // 以不规则椭圆散点在门口自然成群涌出，并赋予轻微独立横向行进偏移，消除斜线排队的机械感。
            float spawnX = Mathf.Clamp(clusterCenterX + clusterOffset.x, -2.25f, 2.25f);
            float targetDriftX = (NextSpawnRandom() * 2f - 1f) * 0.45f;
            float targetLaneX = Mathf.Clamp(spawnX + targetDriftX, -2.30f, 2.30f);
            Vector2 spawnPosition = new Vector2(
                spawnAnchor.x + spawnX * DOORWAYWIDTHRATIO,
                spawnAnchor.y + clusterOffset.y);
            Vector2 targetPoint = new Vector2(targetLaneX, wallContact.y);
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

                float stopY = enemy.HasTag(EUnitTag.Boss) ? wallY + 0.08f : wallY;
                if (enemy.Position.y <= stopY + 0.005f)
                {
                    if (enemy.Position.y < stopY)
                    {
                        enemy.Position = new Vector2(enemy.Position.x, stopY);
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
