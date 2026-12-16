using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 贯穿单局关卡状态机各阶段的共享上下文数据。
    /// </summary>
    public sealed class BattleContext
    {
        private const float DEFAULTWAVECOUNTDOWNSECONDS = 3f; // 默认每波开战前倒计时秒数。
        private const int DEFAULTMAXREVIVECOUNT = 1; // 默认单局允许看广告复活的最大次数。
        private const int MINLEVELUPXP = 40; // 单级升级所需的最低保底经验值。

        /// <summary>
        /// 单局战斗局内等级上限（Lv.1 起步，最高升至 Lv.10）。
        /// </summary>
        public const int MAXBATTLELEVEL = 10;

        private static readonly float[] m_levelXpWeights =
            new float[] { 4f, 6f, 8f, 10f, 12f, 14f, 16f, 18f, 22f }; // Lv.1->10 前快后稳的 9 级经验权重。

        private readonly List<WaveConfig> m_waves = new List<WaveConfig>(); // 当前关卡按顺序排列的波次配置。
        private readonly BattleResourceCache m_resourceCache = new BattleResourceCache(); // 当前关卡资源缓存。
        private readonly BattleClock m_clock = new BattleClock(); // 独立战斗逻辑倍速时钟。
        private readonly List<SkillCandidate> m_skillCandidates =
            new List<SkillCandidate>(); // 本次三选一抽取的候选技能列表。
        private readonly HashSet<int> m_ownedWeaponIDs =
            new HashSet<int>(); // 玩家已拥有的武器 ID 集合（用于三选一排除已拥有紫武体验卡）。
        private readonly int[] m_levelXpThresholds = new int[MAXBATTLELEVEL - 1]; // 按本关总经验动态校准的各升级门槛。
        private BattleSimulation m_simulation; // 本局纯 C# 战斗逻辑世界。
        private BattleConfigRepository m_configRepository; // 本局单位/行为配置仓库。
        private UnitFactory m_unitFactory; // 本局战斗单位装配工厂。
        private SkillSelector m_skillSelector; // 本局三选一技能选择器。
        private PlayerUnit m_playerUnit; // 本局玩家主控单位引用（用于三选一挂载技能行为）。
        private ISceneHandle m_battleSceneHandle; // 当前加载的战斗场景句柄。
        private BattleSceneController m_sceneController; // 当前战斗场景控制器实例。
        private BattleUnitViewBinder m_unitViewBinder; // 本局战斗单位表现层绑定器。
        private BattleBulletViewBinder m_bulletViewBinder; // 本局子弹与特效表现层绑定器。
        private Action m_onCleanupCompleted; // 清理状态完成后通知流程管理器的回调。

        /// <summary>
        /// 获取当前目标关卡 ID。
        /// </summary>
        public int LevelID { get; private set; }

        /// <summary>
        /// 获取当前是否为首次通关挑战。
        /// </summary>
        public bool IsFirstClear { get; private set; }

        /// <summary>
        /// 获取当前是否为 5 怪静止无限复活的木桩测试沙盒关。
        /// </summary>
        public bool IsTrainingSandbox { get; private set; }

        /// <summary>
        /// 获取当前是否为单 Boss 技能预览验收沙盒关（不刷小怪，仅刷 1 只霸王龙完整走技能流程）。
        /// </summary>
        public bool IsBossTestSandbox { get; private set; }

        /// <summary>
        /// 获取当前局是否从最后一波（Boss 波）直接开战（供 GM 快速测试 Boss 表现使用）。
        /// </summary>
        public bool StartAtFinalWave { get; private set; }

        /// <summary>
        /// 获取当前加载的关卡配置。
        /// </summary>
        public LevelConfig LevelConfig { get; private set; }

        /// <summary>
        /// 获取当前关卡解析出的只读波次列表。
        /// </summary>
        public IReadOnlyList<WaveConfig> Waves => m_waves;

        /// <summary>
        /// 获取当前波次索引（从 0 开始）。
        /// </summary>
        public int CurrentWaveIndex { get; private set; }

        /// <summary>
        /// 获取当前波次配置；索引越界时返回 null。
        /// </summary>
        public WaveConfig CurrentWave =>
            CurrentWaveIndex >= 0 && CurrentWaveIndex < m_waves.Count ? m_waves[CurrentWaveIndex] : null;

        /// <summary>
        /// 获取是否还存在下一波次。
        /// </summary>
        public bool HasNextWave => CurrentWaveIndex + 1 < m_waves.Count;

        /// <summary>
        /// 获取当前波次总数量。
        /// </summary>
        public int TotalWaveCount => m_waves.Count;

        /// <summary>
        /// 获取或设置波次倒计时默认时长（秒）。
        /// </summary>
        public float WaveCountdownDuration { get; set; } = DEFAULTWAVECOUNTDOWNSECONDS;

        /// <summary>
        /// 获取或设置当前波次剩余倒计时（秒）。
        /// </summary>
        public float WaveCountdownRemaining { get; internal set; }

        /// <summary>
        /// 获取或设置当前波次怪物总数（用于 HUD 进度条计算）。
        /// </summary>
        public int CurrentWaveTotalEnemyCount { get; internal set; }

        /// <summary>
        /// 获取或设置当前波次尚未刷出的怪物数量。
        /// </summary>
        public int CurrentWavePendingSpawnCount { get; internal set; }

        /// <summary>
        /// 获取当前波次剩余怪物总数（待刷出 + 场上存活敌军）。
        /// </summary>
        public int CurrentWaveRemainingEnemyCount
        {
            get
            {
                int alive = m_simulation != null
                    ? m_simulation.UnitManager.CountAlive(EBattleFaction.Enemy)
                    : 0;
                return Math.Max(0, CurrentWavePendingSpawnCount) + alive;
            }
        }

        /// <summary>
        /// 获取本局当前局内等级（Lv.1 ~ MAXBATTLELEVEL）。
        /// </summary>
        public int BattleLevel { get; private set; } = 1;

        /// <summary>
        /// 获取当前局内等级已累计的经验值。
        /// </summary>
        public int BattleXp { get; private set; }

        /// <summary>
        /// 获取当前局内等级升到下一级所需的总经验值（满级时为 0）。
        /// </summary>
        public int BattleXpToNextLevel { get; private set; }

        /// <summary>
        /// 获取当前局内等级经验条归一化进度（0 ~ 1，满级时恒为 1）。
        /// </summary>
        public float BattleXpProgress
        {
            get
            {
                if (BattleLevel >= MAXBATTLELEVEL)
                {
                    return 1f;
                }

                if (BattleXpToNextLevel <= 0)
                {
                    return 0f;
                }

                float ratio = (float)BattleXp / BattleXpToNextLevel;
                return ratio < 0f ? 0f : (ratio > 1f ? 1f : ratio);
            }
        }

        /// <summary>
        /// 获取当前待弹出的升级三选一队列次数（同帧击杀连升多级时逐次弹出）。
        /// </summary>
        public int PendingLevelUpChoices { get; private set; }

        /// <summary>
        /// 获取当前三选一界面是否由局内升级原地暂停触发（选完直接原位续战，不清场无倒计时）。
        /// </summary>
        public bool IsLevelUpRewardChoice { get; private set; }

        /// <summary>
        /// 获取当前是否正从局内升级三选一返回战斗（保留所有存活怪、子弹与刷怪游标）。
        /// </summary>
        public bool IsResumingFromLevelUp { get; private set; }

        /// <summary>
        /// 获取或设置当前波次是否包含首领怪物。
        /// </summary>
        public bool HasCurrentWaveBoss { get; internal set; }

        /// <summary>
        /// 获取或设置当前波次首领中文名称（供首领预警界面展示）。
        /// </summary>
        public string CurrentBossDisplayName { get; internal set; }

        /// <summary>
        /// 获取或设置当前波次结束原因。
        /// </summary>
        public EBattleWaveEndReason WaveEndReason { get; internal set; }

        /// <summary>
        /// 获取或设置整局关卡的最终战斗结果。
        /// </summary>
        public EBattleResult Result { get; internal set; }

        /// <summary>
        /// 获取结算阶段计算出的奖励列表（胜利时有效）。
        /// </summary>
        public IReadOnlyList<ItemReward> PendingRewards { get; internal set; }

        /// <summary>
        /// 获取本局胜利基础奖励是否已发放进玩家背包（防重复发放）。
        /// </summary>
        public bool HasGrantedVictoryRewards { get; internal set; }

        /// <summary>
        /// 获取本局胜利是否已通过看视频领取过双倍奖励。
        /// </summary>
        public bool HasClaimedDoubleVictoryRewards { get; internal set; }

        /// <summary>
        /// 获取或设置玩家是否已确认离开结算界面。
        /// </summary>
        public bool IsExitConfirmed { get; internal set; }

        /// <summary>
        /// 获取或设置单局允许复活的最大次数。
        /// </summary>
        public int MaxReviveCount { get; set; } = DEFAULTMAXREVIVECOUNT;

        /// <summary>
        /// 获取本局已消耗的复活次数。
        /// </summary>
        public int ReviveCount { get; private set; }

        /// <summary>
        /// 获取当前失败结算是否允许看视频复活（主动退出投降或已达复活上限时不允许）。
        /// </summary>
        public bool CanRevive =>
            Result == EBattleResult.Defeat && !IsSurrendered && ReviveCount < MaxReviveCount;

        /// <summary>
        /// 获取玩家是否在暂停界面主动选择了退出/投降。
        /// </summary>
        public bool IsSurrendered { get; private set; }

        /// <summary>
        /// 获取或设置玩家是否已通过看视频确认复活。
        /// </summary>
        public bool IsReviveConfirmed { get; internal set; }

        /// <summary>
        /// 获取当前是否通过看视频原地复活回到战斗，便于战斗层恢复血量并续接原刷怪进度。
        /// </summary>
        public bool IsRevivingInPlace { get; private set; }

        /// <summary>
        /// 获取或设置是否收到暂停请求。
        /// </summary>
        public bool IsPauseRequested { get; internal set; }

        /// <summary>
        /// 获取或设置暂停状态下是否收到继续游戏请求。
        /// </summary>
        public bool IsResumeRequested { get; internal set; }

        /// <summary>
        /// 获取或设置暂停状态下是否收到主动退出关卡请求。
        /// </summary>
        public bool IsQuitRequested { get; internal set; }

        /// <summary>
        /// 获取当前暂停结束后应恢复的目标状态。
        /// </summary>
        public EBattlePauseReturnTarget PauseReturnTarget { get; private set; }

        /// <summary>
        /// 获取当前是否正从暂停状态恢复返回原状态，避免重复重置倒计时或波次进度。
        /// </summary>
        public bool IsResumingFromPause { get; private set; }

        /// <summary>
        /// 获取当前关卡的资源预加载与回收缓存。
        /// </summary>
        public BattleResourceCache ResourceCache => m_resourceCache;

        /// <summary>
        /// 获取当前关卡的独立战斗倍速时钟。
        /// </summary>
        public BattleClock Clock => m_clock;

        /// <summary>
        /// 获取本局纯 C# 战斗逻辑世界（进入关卡状态初始化，回收状态释放）。
        /// </summary>
        public BattleSimulation Simulation => m_simulation;

        /// <summary>
        /// 获取本局战斗配置仓库。
        /// </summary>
        public BattleConfigRepository ConfigRepository => m_configRepository;

        /// <summary>
        /// 获取本局战斗单位装配工厂。
        /// </summary>
        public UnitFactory UnitFactory => m_unitFactory;

        /// <summary>
        /// 获取本局三选一技能选择器。
        /// </summary>
        public SkillSelector SkillSelector => m_skillSelector;

        /// <summary>
        /// 获取或设置本局玩家主控单位引用。
        /// </summary>
        public PlayerUnit PlayerUnit
        {
            get => m_playerUnit;
            set => m_playerUnit = value;
        }

        /// <summary>
        /// 获取或设置当前已加载的战斗场景句柄。
        /// </summary>
        public ISceneHandle BattleSceneHandle
        {
            get => m_battleSceneHandle;
            internal set => m_battleSceneHandle = value;
        }

        /// <summary>
        /// 获取当前战斗场景控制器引用。
        /// </summary>
        public BattleSceneController SceneController => m_sceneController;

        /// <summary>
        /// 获取当前单位表现层绑定器。
        /// </summary>
        public BattleUnitViewBinder UnitViewBinder => m_unitViewBinder;

        /// <summary>
        /// 获取当前子弹表现层绑定器。
        /// </summary>
        public BattleBulletViewBinder BulletViewBinder => m_bulletViewBinder;

        /// <summary>
        /// 获取当前波间三选一抽取出的候选技能只读列表。
        /// </summary>
        public IReadOnlyList<SkillCandidate> CurrentSkillCandidates => m_skillCandidates;

        /// <summary>
        /// 获取或设置玩家在三选一界面已确认选择的技能 ID（0 表示尚未选择）。
        /// </summary>
        public int PendingSelectedSkillID { get; internal set; }

        /// <summary>
        /// 获取或设置玩家是否已通过激励视频确认领取当前全部候选技能。
        /// </summary>
        public bool IsClaimAllSkillsRequested { get; internal set; }

        /// <summary>
        /// 获取或设置当前是否有三选一 UI 监听器（为 false 且无 UIManager 时波间三选一自动跳过，不卡住流程）。
        /// </summary>
        public bool HasSkillChoiceUIListener { get; internal set; }

        /// <summary>
        /// 获取或设置当前波间三选一剩余的可刷新次数。
        /// </summary>
        public int SkillRerollRemaining { get; internal set; }

        /// <summary>
        /// 为新一局关卡重置上下文状态。
        /// </summary>
        /// <param name="levelID">要进入的关卡 ID。</param>
        /// <param name="isFirstClear">是否按首次通关计算奖励。</param>
        /// <param name="onCleanupCompleted">资源回收完成后执行的回调。</param>
        /// <param name="isTrainingSandbox">是否为木桩测试沙盒关。</param>
        /// <param name="startAtFinalWave">是否从最后一波（Boss 波）直接开战。</param>
        /// <param name="isBossTestSandbox">是否为单 Boss 技能预览验收沙盒关。</param>
        public void BeginSession(
            int levelID,
            bool isFirstClear,
            Action onCleanupCompleted,
            bool isTrainingSandbox = false,
            bool startAtFinalWave = false,
            bool isBossTestSandbox = false)
        {
            // 清空上一局可能残留的波次、结果与标志位。
            LevelID = levelID;
            IsFirstClear = isFirstClear;
            IsTrainingSandbox = isTrainingSandbox;
            IsBossTestSandbox = isBossTestSandbox;
            StartAtFinalWave = startAtFinalWave;
            m_onCleanupCompleted = onCleanupCompleted;
            LevelConfig = null;
            m_waves.Clear();
            CurrentWaveIndex = 0;
            WaveCountdownRemaining = 0f;
            CurrentWaveTotalEnemyCount = 0;
            CurrentWavePendingSpawnCount = 0;
            HasCurrentWaveBoss = false;
            CurrentBossDisplayName = string.Empty;
            WaveEndReason = EBattleWaveEndReason.None;
            Result = EBattleResult.None;
            PendingRewards = null;
            HasGrantedVictoryRewards = false;
            HasClaimedDoubleVictoryRewards = false;
            IsExitConfirmed = false;
            ReviveCount = 0;
            IsSurrendered = false;
            IsReviveConfirmed = false;
            IsRevivingInPlace = false;
            IsPauseRequested = false;
            IsResumeRequested = false;
            IsQuitRequested = false;
            PauseReturnTarget = EBattlePauseReturnTarget.None;
            IsResumingFromPause = false;
            IsClaimAllSkillsRequested = false;
            ResetBattleProgression();
            m_clock.ResetForNewSession(keepCurrentSpeed: true);
        }

        /// <summary>
        /// 写入准备阶段解析完成的关卡与波次配置。
        /// </summary>
        /// <param name="levelConfig">关卡配置。</param>
        /// <param name="waves">本关按顺序解析出的波次列表。</param>
        public void SetLevelData(LevelConfig levelConfig, List<WaveConfig> waves)
        {
            LevelConfig = levelConfig;
            m_waves.Clear();
            if (waves != null)
            {
                m_waves.AddRange(waves);
            }

            CurrentWaveIndex = StartAtFinalWave && m_waves.Count > 0
                ? m_waves.Count - 1
                : 0;
        }

        /// <summary>
        /// 重置单波运行时标记，准备进入新一波倒计时与战斗。
        /// </summary>
        public void ResetWaveRuntimeState()
        {
            WaveEndReason = EBattleWaveEndReason.None;
            WaveCountdownRemaining = WaveCountdownDuration;
            CurrentWaveTotalEnemyCount = 0;
            CurrentWavePendingSpawnCount = 0;
            HasCurrentWaveBoss = false;
            CurrentBossDisplayName = string.Empty;
        }

        /// <summary>
        /// 将波次索引推进到下一波。
        /// </summary>
        public void AdvanceToNextWave()
        {
            CurrentWaveIndex++;
            IsRevivingInPlace = false;
            ResetWaveRuntimeState();
        }

        /// <summary>
        /// 无缝连续推进到下一波（不清空当前存活怪物、子弹与局内升级进度）。
        /// </summary>
        public void AdvanceToNextWaveSeamless()
        {
            CurrentWaveIndex++;
            HasCurrentWaveBoss = false;
            CurrentBossDisplayName = string.Empty;
        }

        /// <summary>
        /// 按本关全部波次的预期怪物总经验动态校准 Lv.1 ~ Lv.10 的局内升级曲线（前快后稳）。
        /// </summary>
        public void InitializeBattleProgression()
        {
            ResetBattleProgression();
            int totalStageXp = EstimateTotalStageXp();
            // 目标：击杀全关约 88% 怪物即可升至满级 Lv.10，前 2 级在开场前 20 秒内快速触发。
            float usableXp = Math.Max(450f, totalStageXp * 0.88f);
            float totalWeight = 0f;
            for (int index = 0; index < m_levelXpWeights.Length; index++)
            {
                totalWeight += m_levelXpWeights[index];
            }

            for (int index = 0; index < m_levelXpThresholds.Length; index++)
            {
                int rawThreshold = (int)Math.Round(usableXp * (m_levelXpWeights[index] / totalWeight));
                m_levelXpThresholds[index] = Math.Max(MINLEVELUPXP, rawThreshold);
            }

            BattleXpToNextLevel = m_levelXpThresholds[0];
        }

        /// <summary>
        /// 击杀敌方单位时立即入账局内经验，满条自动升级并累计待弹出的三选一队列。
        /// </summary>
        /// <param name="victim">被击杀的敌方单位。</param>
        /// <returns>本次击杀触发的新增升级次数。</returns>
        public int GrantKillXp(CombatUnitBase victim)
        {
            if (victim == null || IsTrainingSandbox || BattleLevel >= MAXBATTLELEVEL)
            {
                return 0;
            }

            int xpGain = ResolveKillXp(victim);
            if (xpGain <= 0)
            {
                return 0;
            }

            BattleXp += xpGain;
            int gainedLevels = 0;
            while (BattleLevel < MAXBATTLELEVEL &&
                BattleXpToNextLevel > 0 &&
                BattleXp >= BattleXpToNextLevel)
            {
                BattleXp -= BattleXpToNextLevel;
                BattleLevel++;
                PendingLevelUpChoices++;
                gainedLevels++;
                BattleXpToNextLevel = BattleLevel < MAXBATTLELEVEL
                    ? m_levelXpThresholds[BattleLevel - 1]
                    : 0;
            }

            if (BattleLevel >= MAXBATTLELEVEL)
            {
                BattleXp = 0;
                BattleXpToNextLevel = 0;
            }

            return gainedLevels;
        }

        /// <summary>
        /// 标记即将因局内升级冻结战场进入三选一状态。
        /// </summary>
        public void EnterLevelUpChoice()
        {
            IsLevelUpRewardChoice = true;
            IsResumingFromLevelUp = false;
        }

        /// <summary>
        /// 消费一次待处理的局内升级三选一队列计数。
        /// </summary>
        public void ConsumePendingLevelUpChoice()
        {
            if (PendingLevelUpChoices > 0)
            {
                PendingLevelUpChoices--;
            }
        }

        /// <summary>
        /// 标记升级选卡完成，即将无损解冻返回战斗现场。
        /// </summary>
        public void MarkResumingFromLevelUp()
        {
            IsLevelUpRewardChoice = false;
            IsResumingFromLevelUp = true;
        }

        /// <summary>
        /// 清除从升级三选一恢复的标记。
        /// </summary>
        public void ClearResumeFromLevelUpFlag()
        {
            IsResumingFromLevelUp = false;
        }

        /// <summary>
        /// 消耗一次复活机会，保留当前波次与刷怪进度，准备原地复活继续战斗。
        /// </summary>
        public void ConsumeRevive()
        {
            ReviveCount++;
            Result = EBattleResult.None;
            WaveEndReason = EBattleWaveEndReason.None;
            PendingRewards = null;
            HasGrantedVictoryRewards = false;
            HasClaimedDoubleVictoryRewards = false;
            IsExitConfirmed = false;
            IsReviveConfirmed = false;
            IsRevivingInPlace = true;
        }

        /// <summary>
        /// 清除原地复活进入标记（战斗现场完成复活恢复后调用）。
        /// </summary>
        public void ClearReviveFlag()
        {
            IsRevivingInPlace = false;
        }

        /// <summary>
        /// 记录暂停来源状态并消费暂停请求标记。
        /// </summary>
        /// <param name="returnTarget">恢复后需要返回的状态。</param>
        public void EnterPause(EBattlePauseReturnTarget returnTarget)
        {
            IsPauseRequested = false;
            IsResumeRequested = false;
            IsQuitRequested = false;
            PauseReturnTarget = returnTarget;
        }

        /// <summary>
        /// 消费暂停中的主动退出请求，按失败结算进入结算状态。
        /// </summary>
        public void ConsumeQuitAsDefeat()
        {
            IsQuitRequested = false;
            IsResumeRequested = false;
            PauseReturnTarget = EBattlePauseReturnTarget.None;
            IsResumingFromPause = false;
            IsSurrendered = true;
            Result = EBattleResult.Defeat;
        }

        /// <summary>
        /// 消费继续游戏请求，标记即将从暂停状态无损恢复原状态。
        /// </summary>
        /// <returns>需要返回的目标状态。</returns>
        public EBattlePauseReturnTarget ConsumeResumeFromPause()
        {
            EBattlePauseReturnTarget target = PauseReturnTarget;
            IsResumeRequested = false;
            PauseReturnTarget = EBattlePauseReturnTarget.None;
            IsResumingFromPause = target != EBattlePauseReturnTarget.None;
            return target;
        }

        /// <summary>
        /// 清除从暂停恢复的标记（原状态恢复执行后调用）。
        /// </summary>
        public void ClearResumeFromPauseFlag()
        {
            IsResumingFromPause = false;
        }

        /// <summary>
        /// 通知流程管理器资源卸载与回收阶段已执行完毕。
        /// </summary>
        internal void NotifyCleanupCompleted()
        {
            Action callback = m_onCleanupCompleted;
            m_onCleanupCompleted = null;
            callback?.Invoke();
        }

        /// <summary>
        /// 初始化本局纯 C# 战斗逻辑世界、行为工厂与单位装配工厂。
        /// </summary>
        /// <param name="tables">已加载的 Luban 配置表集合。</param>
        public void InitializeSimulation(Tables tables)
        {
            m_simulation?.Clear();
            m_configRepository = BattleConfigRepository.FromTables(tables);
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);

            m_simulation = new BattleSimulation(m_clock);
            m_simulation.SetConfigRepository(m_configRepository);
            m_simulation.EnemyDied += HandleSimulationEnemyDied;
            m_unitFactory = new UnitFactory(m_configRepository, triggerFactory, actionFactory, m_simulation);
            m_simulation.SetUnitSpawner(m_unitFactory);
            m_skillSelector = new SkillSelector(m_configRepository, m_unitFactory, m_simulation);
        }

        /// <summary>
        /// 获取玩家已拥有的武器 ID 集合（由外围装备系统入局前填充，三选一据此排除重复紫武体验卡）。
        /// </summary>
        public ISet<int> OwnedWeaponIDs => m_ownedWeaponIDs;

        /// <summary>
        /// 抽取本次波间三选一候选技能（最多 3 项，自动传入当前关卡 ID、波次与已拥有武器集合）。
        /// </summary>
        /// <param name="count">期望抽取数量。</param>
        /// <returns>实际抽到的候选数量。</returns>
        public int RollSkillCandidates(int count = 3)
        {
            PendingSelectedSkillID = 0;
            if (m_skillSelector == null)
            {
                m_skillCandidates.Clear();
                return 0;
            }

            int equippedWeaponID = m_playerUnit != null && m_playerUnit.EquippedWeapon != null
                ? m_playerUnit.EquippedWeapon.Id
                : 0;
            return m_skillSelector.RollCandidates(
                count,
                m_skillCandidates,
                LevelID,
                CurrentWaveIndex + 1,
                m_ownedWeaponIDs,
                equippedWeaponID);
        }

        /// <summary>
        /// 清空当前三选一候选缓存。
        /// </summary>
        public void ClearSkillCandidates()
        {
            m_skillCandidates.Clear();
            PendingSelectedSkillID = 0;
            IsClaimAllSkillsRequested = false;
            SkillRerollRemaining = 0;
        }

        /// <summary>
        /// 挂载战斗场景控制器并初始化单位与子弹表现层绑定器。
        /// </summary>
        /// <param name="sceneController">已加载战斗场景的控制器组件。</param>
        public void AttachSceneView(BattleSceneController sceneController)
        {
            DisposeViewBinders();
            m_sceneController = sceneController;
            if (m_simulation == null || m_configRepository == null || m_sceneController == null)
            {
                return;
            }

            m_unitViewBinder = new BattleUnitViewBinder(
                m_simulation,
                m_configRepository,
                m_clock,
                m_sceneController.UnitRoot,
                m_resourceCache,
                skipPlayerUnitView: true);
            m_bulletViewBinder = new BattleBulletViewBinder(
                m_simulation,
                m_configRepository,
                m_clock,
                m_sceneController.BulletRoot);
            m_sceneController.BindSession(this, m_unitViewBinder, m_bulletViewBinder);
        }

        /// <summary>
        /// 解绑并释放当前战斗场景与表现层绑定器。
        /// </summary>
        public void DisposeViewBinders()
        {
            if (m_sceneController != null)
            {
                m_sceneController.UnbindSession();
                m_sceneController = null;
            }

            m_unitViewBinder?.Dispose();
            m_unitViewBinder = null;
            m_bulletViewBinder?.Dispose();
            m_bulletViewBinder = null;
        }

        /// <summary>
        /// 清理本局运行时引用与资源句柄，并冻结时钟（保留外部对时钟倍速的持久订阅）。
        /// </summary>
        public void ClearSession()
        {
            DisposeViewBinders();
            m_battleSceneHandle = null;
            m_skillSelector?.Clear();
            m_skillSelector = null;
            m_playerUnit = null;
            m_skillCandidates.Clear();
            PendingSelectedSkillID = 0;
            m_simulation?.Clear();
            m_simulation = null;
            m_unitFactory = null;
            m_configRepository = null;
            m_resourceCache.ReleaseAll();
            m_clock.SetPaused(true);
            LevelConfig = null;
            m_waves.Clear();
            CurrentWaveIndex = 0;
            WaveCountdownRemaining = 0f;
            CurrentWaveTotalEnemyCount = 0;
            CurrentWavePendingSpawnCount = 0;
            HasCurrentWaveBoss = false;
            CurrentBossDisplayName = string.Empty;
            WaveEndReason = EBattleWaveEndReason.None;
            Result = EBattleResult.None;
            PendingRewards = null;
            HasGrantedVictoryRewards = false;
            HasClaimedDoubleVictoryRewards = false;
            IsExitConfirmed = false;
            ReviveCount = 0;
            IsSurrendered = false;
            IsReviveConfirmed = false;
            IsRevivingInPlace = false;
            IsPauseRequested = false;
            IsResumeRequested = false;
            IsQuitRequested = false;
            PauseReturnTarget = EBattlePauseReturnTarget.None;
            IsResumingFromPause = false;
            ResetBattleProgression();
            m_onCleanupCompleted = null;
        }

        private void HandleSimulationEnemyDied(CombatUnitBase victim, CombatUnitBase killer)
        {
            GrantKillXp(victim);
        }

        private void ResetBattleProgression()
        {
            BattleLevel = 1;
            BattleXp = 0;
            BattleXpToNextLevel = MINLEVELUPXP;
            PendingLevelUpChoices = 0;
            IsLevelUpRewardChoice = false;
            IsResumingFromLevelUp = false;
            for (int index = 0; index < m_levelXpThresholds.Length; index++)
            {
                m_levelXpThresholds[index] = MINLEVELUPXP;
            }
        }

        private int EstimateTotalStageXp()
        {
            int totalXp = 0;
            for (int waveIndex = 0; waveIndex < m_waves.Count; waveIndex++)
            {
                WaveConfig wave = m_waves[waveIndex];
                if (wave == null || wave.Monsters == null)
                {
                    continue;
                }

                for (int entryIndex = 0; entryIndex < wave.Monsters.Count; entryIndex++)
                {
                    WaveMonsterEntry entry = wave.Monsters[entryIndex];
                    if (entry == null || entry.Count <= 0)
                    {
                        continue;
                    }

                    totalXp += entry.Count * ResolveUnitConfigKillXp(entry.MonsterId);
                }
            }

            return totalXp;
        }

        private static int ResolveKillXp(CombatUnitBase victim)
        {
            if (victim == null)
            {
                return 0;
            }

            if (victim.HasTag(EUnitTag.Boss))
            {
                return victim.UnitConfigID == 1008 ? 120 : 200;
            }

            if (victim.HasTag(EUnitTag.Elite))
            {
                return 40;
            }

            return victim.UnitConfigID == 1007 ? 15 : 10;
        }

        private static int ResolveUnitConfigKillXp(int monsterID)
        {
            switch (monsterID)
            {
                case 1006:
                    return 200;
                case 1008:
                    return 120;
                case 1005:
                    return 40;
                case 1007:
                    return 15;
                default:
                    return 10;
            }
        }

        /// <summary>
        /// 彻底清理上下文引用、资源句柄与时钟事件订阅（仅在系统关闭时调用）。
        /// </summary>
        public void Clear()
        {
            ClearSession();
            m_clock.Clear();
        }
    }
}
