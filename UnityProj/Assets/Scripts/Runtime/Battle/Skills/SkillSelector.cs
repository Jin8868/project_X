using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 三选一界面展示的单张技能候选项数据（供表现层展示图标、名称与升级角标）。
    /// </summary>
    public readonly struct SkillCandidate
    {
        /// <summary>
        /// 构造技能候选项。
        /// </summary>
        /// <param name="config">技能配置。</param>
        /// <param name="currentLevel">玩家当前已拥有等级（0 表示首次获得）。</param>
        public SkillCandidate(SkillConfig config, int currentLevel)
        {
            Config = config;
            CurrentLevel = currentLevel;
        }

        /// <summary>获取技能配置引用。</summary>
        public SkillConfig Config { get; }

        /// <summary>获取技能 ID。</summary>
        public int SkillID => Config != null ? Config.Id : 0;

        /// <summary>获取玩家当前已拥有等级（0 表示新技能）。</summary>
        public int CurrentLevel { get; }

        /// <summary>获取选中后的目标等级。</summary>
        public int NextLevel => CurrentLevel + 1;

        /// <summary>获取本次选中是否为升级现有技能。</summary>
        public bool IsUpgrade => CurrentLevel > 0;
    }

    /// <summary>
    /// 三选一技能选择器：按权重抽取候选（排除满级与互斥组冲突），选中后经 AddBehavior/RemoveBehavior 挂载并分发 OnPickup。
    /// </summary>
    public sealed class SkillSelector
    {
        private const int MAXELEMENTALARCHETYPES = 2; // 单局允许锁定的元素/机制流派上限（主武器线+生存线不占槽）。
        private const int WEAPONEMID = 5; // 紫·电磁脉冲炮武器 ID（原生解锁雷电流前置）。
        private const int WEAPONFLAMEID = 6; // 紫·烈焰榴弹炮武器 ID（原生解锁烈焰流前置）。
        private const int WEAPONFROSTID = 7; // 紫·寒霜水晶炮武器 ID（原生解锁冰霜流前置）。
        private const int WEAPONFROSTCROSSBOWID = 8; // 蓝·冰霜十字弩武器 ID（原生解锁冰霜流前置）。

        private readonly BattleConfigRepository m_repository; // 技能与行为配置仓库。
        private readonly UnitFactory m_unitFactory; // 行为装配工厂。
        private readonly BattleSimulation m_simulation; // 随机数源所属战斗世界。
        private readonly Dictionary<int, int> m_acquiredLevels =
            new Dictionary<int, int>(); // 玩家已获得技能 ID -> 当前等级。
        private readonly Dictionary<int, BehaviorEntry> m_mountedBehaviors =
            new Dictionary<int, BehaviorEntry>(); // 技能 ID -> 挂在玩家身上的行为实例。
        private readonly HashSet<int> m_activeMutexGroups =
            new HashSet<int>(); // 玩家已占用的互斥组集合。
        private readonly HashSet<ESkillArchetype> m_activeArchetypes =
            new HashSet<ESkillArchetype>(); // 本局已激活的元素/机制流派集合（超出上限后收敛抽取）。
        private readonly List<SkillConfig> m_poolBuffer =
            new List<SkillConfig>(); // 抽取阶段复用的候选池缓冲区。

        /// <summary>
        /// 构造三选一技能选择器。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="unitFactory">行为装配工厂。</param>
        /// <param name="simulation">战斗模拟世界。</param>
        public SkillSelector(
            BattleConfigRepository repository,
            UnitFactory unitFactory,
            BattleSimulation simulation)
        {
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_unitFactory = unitFactory ?? throw new ArgumentNullException(nameof(unitFactory));
            m_simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        /// <summary>
        /// 获取指定技能当前的已拥有等级（未拥有返回 0）。
        /// </summary>
        /// <param name="skillID">技能 ID。</param>
        /// <returns>当前等级。</returns>
        public int GetSkillLevel(int skillID)
        {
            int level;
            return m_acquiredLevels.TryGetValue(skillID, out level) ? level : 0;
        }

        /// <summary>
        /// 收集本局已获得的全部强化技能及当前等级（按技能 ID 升序排列，供暂停界面展示）。
        /// </summary>
        /// <param name="results">用于接收结果的目标列表（调用前自动清空）。</param>
        public void CollectAcquiredSkills(List<SkillCandidate> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            foreach (KeyValuePair<int, int> pair in m_acquiredLevels)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                SkillConfig config;
                if (m_repository.Skills.TryGetValue(pair.Key, out config) && config != null)
                {
                    results.Add(new SkillCandidate(config, pair.Value));
                }
            }

            results.Sort(SkillCandidateComparer.Instance);
        }

        private sealed class SkillCandidateComparer : IComparer<SkillCandidate>
        {
            /// <summary>全局唯一比较器实例。</summary>
            public static readonly SkillCandidateComparer Instance = new SkillCandidateComparer();

            public int Compare(SkillCandidate left, SkillCandidate right)
            {
                return left.SkillID.CompareTo(right.SkillID);
            }
        }

        /// <summary>
        /// 按 weight 权重从 skills 表抽取不重复的候选技能（自动排除未上线、满级、互斥组、前置未满足、超流派槽位及已拥有紫武体验卡）。
        /// </summary>
        /// <param name="count">期望抽取数量（默认 3）。</param>
        /// <param name="results">外部传入的结果接收列表（调用前自动清空）。</param>
        /// <param name="levelID">当前关卡 ID（0 表示不校验 min_level_id / max_level_id）。</param>
        /// <param name="waveNumber">当前波次编号（1 基，0 表示不校验 min_wave）。</param>
        /// <param name="ownedWeaponIDs">玩家已拥有的武器 ID 集合（用于自动排除对应紫武体验卡）。</param>
        /// <param name="equippedWeaponID">玩家当前装备的战斗武器 ID（元素紫武/蓝武可原生解锁对应流派前置）。</param>
        /// <returns>实际抽到的候选项数量。</returns>
        public int RollCandidates(
            int count,
            List<SkillCandidate> results,
            int levelID = 0,
            int waveNumber = 0,
            ISet<int> ownedWeaponIDs = null,
            int equippedWeaponID = 0)
        {
            results.Clear();
            if (count <= 0)
            {
                return 0;
            }

            // 1. 统计本局已锁定的元素流派（含当前手持元素武器对应的原生流派），防止 10 级抽满导致局局趋同。
            CollectActiveElementalArchetypes(equippedWeaponID);
            bool archetypeSlotsFull = m_activeArchetypes.Count >= MAXELEMENTALARCHETYPES;

            // 2. 过滤出已上线、未满级、不互斥、前置与流派合法且未拥有体验紫武的候选池。
            m_poolBuffer.Clear();
            foreach (KeyValuePair<int, SkillConfig> pair in m_repository.Skills)
            {
                SkillConfig skill = pair.Value;
                if (skill == null || !skill.IsOnline || skill.Weight <= 0)
                {
                    continue;
                }

                if (skill.MinLevelId > 0 && levelID > 0 && levelID < skill.MinLevelId)
                {
                    continue;
                }

                if (skill.MaxLevelId > 0 && levelID > 0 && levelID > skill.MaxLevelId)
                {
                    continue;
                }

                if (skill.MinWave > 0 && waveNumber > 0 && waveNumber < skill.MinWave)
                {
                    continue;
                }

                if (skill.TrialWeaponId > 0 && ownedWeaponIDs != null && ownedWeaponIDs.Contains(skill.TrialWeaponId))
                {
                    continue;
                }

                if (IsRedundantOrIncompatibleForWeapon(skill.Id, equippedWeaponID))
                {
                    continue;
                }

                if (skill.PrereqSkillId > 0 &&
                    GetSkillLevel(skill.PrereqSkillId) <= 0 &&
                    !IsPrereqSatisfiedByWeapon(skill.PrereqSkillId, equippedWeaponID))
                {
                    continue;
                }

                // 流派槽位满后不再引入未激活的新元素流派，收敛到主武器线 + 生存线 + 已选流派深度升级。
                if (archetypeSlotsFull &&
                    skill.TrialWeaponId <= 0 &&
                    IsElementalArchetype(skill.Archetype) &&
                    !m_activeArchetypes.Contains(skill.Archetype))
                {
                    continue;
                }

                int currentLevel = GetSkillLevel(skill.Id);
                int maxLevel = skill.MaxLevel > 0 ? skill.MaxLevel : 1;
                if (currentLevel >= maxLevel)
                {
                    continue;
                }

                // 未拥有该技能且所属互斥组已被其他技能占用时排除。
                if (currentLevel == 0 && skill.MutexGroup > 0 && m_activeMutexGroups.Contains(skill.MutexGroup))
                {
                    continue;
                }

                m_poolBuffer.Add(skill);
            }

            // 3. 无放回加权随机抽取最多 count 个技能（同一批候选内亦不重复同互斥组）。
            int pickCount = Math.Min(count, m_poolBuffer.Count);
            for (int pickIndex = 0; pickIndex < pickCount && m_poolBuffer.Count > 0; pickIndex++)
            {
                int pickedPoolIndex = PickWeightedIndex(m_poolBuffer);
                SkillConfig chosen = m_poolBuffer[pickedPoolIndex];
                m_poolBuffer.RemoveAt(pickedPoolIndex);

                results.Add(new SkillCandidate(chosen, GetSkillLevel(chosen.Id)));

                if (chosen.MutexGroup > 0)
                {
                    RemoveMutexGroupFromPool(chosen.MutexGroup);
                }
            }

            m_poolBuffer.Clear();
            return results.Count;
        }

        private void CollectActiveElementalArchetypes(int equippedWeaponID)
        {
            m_activeArchetypes.Clear();
            ESkillArchetype weaponArchetype = ResolveWeaponArchetype(equippedWeaponID);
            if (IsElementalArchetype(weaponArchetype))
            {
                m_activeArchetypes.Add(weaponArchetype);
            }

            foreach (KeyValuePair<int, int> pair in m_acquiredLevels)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                SkillConfig config;
                if (m_repository.Skills.TryGetValue(pair.Key, out config) &&
                    config != null &&
                    IsElementalArchetype(config.Archetype))
                {
                    m_activeArchetypes.Add(config.Archetype);
                }
            }
        }

        private static bool IsElementalArchetype(ESkillArchetype archetype)
        {
            return archetype == ESkillArchetype.Flame ||
                archetype == ESkillArchetype.Frost ||
                archetype == ESkillArchetype.Lightning ||
                archetype == ESkillArchetype.Corrosion;
        }

        private static ESkillArchetype ResolveWeaponArchetype(int weaponID)
        {
            switch (weaponID)
            {
                case WEAPONEMID:
                    return ESkillArchetype.Lightning;
                case WEAPONFLAMEID:
                    return ESkillArchetype.Flame;
                case WEAPONFROSTID:
                case WEAPONFROSTCROSSBOWID:
                    return ESkillArchetype.Frost;
                default:
                    return ESkillArchetype.Weapon;
            }
        }

        private static bool IsPrereqSatisfiedByWeapon(int prereqSkillID, int equippedWeaponID)
        {
            switch (prereqSkillID)
            {
                case 608:
                    return equippedWeaponID == WEAPONFLAMEID;
                case 615:
                    return equippedWeaponID == WEAPONEMID;
                case 616:
                    return equippedWeaponID == WEAPONFROSTID || equippedWeaponID == WEAPONFROSTCROSSBOWID;
                default:
                    return false;
            }
        }

        private static bool IsRedundantOrIncompatibleForWeapon(int skillID, int equippedWeaponID)
        {
            if (equippedWeaponID == WEAPONFLAMEID)
            {
                // 紫·烈焰榴弹炮为抛物线范围弹且自带灼烧：排除无效的贯穿弹芯(617)与重复基础灼烧(608)。
                return skillID == 617 || skillID == 608;
            }

            if (equippedWeaponID == WEAPONEMID)
            {
                // 紫·电磁脉冲炮自带武器连锁电弧：排除重复闪电链(615)，直通高压传导与感电易伤强化自带电弧。
                return skillID == 615;
            }

            return false;
        }

        /// <summary>
        /// 玩家确认选择指定技能后，按等级成长通道挂载/升级行为并对玩家分发 OnPickup 事件。
        /// </summary>
        /// <param name="player">目标玩家单位。</param>
        /// <param name="skillID">玩家选中的技能 ID。</param>
        /// <returns>成功应用返回 true，不存在或已满级返回 false。</returns>
        public bool ApplySkill(PlayerUnit player, int skillID)
        {
            if (player == null || !player.IsAlive)
            {
                return false;
            }

            SkillConfig config;
            if (!m_repository.TryGetSkill(skillID, out config) || config == null)
            {
                return false;
            }

            int currentLevel = GetSkillLevel(skillID);
            int maxLevel = config.MaxLevel > 0 ? config.MaxLevel : 1;
            if (currentLevel >= maxLevel)
            {
                return false;
            }

            int nextLevel = currentLevel + 1;
            m_acquiredLevels[skillID] = nextLevel;
            if (config.MutexGroup > 0)
            {
                m_activeMutexGroups.Add(config.MutexGroup);
            }

            BehaviorEntry existingEntry;
            if (!m_mountedBehaviors.TryGetValue(skillID, out existingEntry))
            {
                // 首次获得：装配行为挂载到玩家并派发 OnPickup（仅触发本技能或全部 OnPickup 行为）。
                BehaviorEntry newEntry = m_unitFactory.AssembleBehavior(config.BehaviorId, $"skills#{config.Id}");
                player.AddBehavior(newEntry);
                m_mountedBehaviors[skillID] = newEntry;
                newEntry.NotifyEvent(EGameEvent.OnPickup, player);
                return true;
            }

            // 升级通道 A（质变/改参数）：配置了 level_up_behavior_id 时摘除旧级行为、换挂新级行为。
            if (config.LevelUpBehaviorId > 0)
            {
                player.RemoveBehavior(existingEntry);
                BehaviorEntry upgradedEntry = m_unitFactory.AssembleBehavior(
                    config.LevelUpBehaviorId,
                    $"skills#{config.Id}.levelUp");
                player.AddBehavior(upgradedEntry);
                m_mountedBehaviors[skillID] = upgradedEntry;
                upgradedEntry.NotifyEvent(EGameEvent.OnPickup, player);
                return true;
            }

            // 升级通道 B（改数值总量/层数方案）：对已挂载的技能行为再次派发 OnPickup，由 Stack Buff 自动叠层。
            existingEntry.NotifyEvent(EGameEvent.OnPickup, player);
            return true;
        }

        /// <summary>
        /// 从玩家身上摘除指定技能行为（用于测试或重随）。
        /// </summary>
        /// <param name="player">玩家单位。</param>
        /// <param name="skillID">要移除的技能 ID。</param>
        /// <returns>成功摘除返回 true。</returns>
        public bool RemoveSkill(PlayerUnit player, int skillID)
        {
            BehaviorEntry entry;
            if (player == null || !m_mountedBehaviors.TryGetValue(skillID, out entry))
            {
                return false;
            }

            player.RemoveBehavior(entry);
            m_mountedBehaviors.Remove(skillID);
            m_acquiredLevels.Remove(skillID);
            return true;
        }

        /// <summary>
        /// 清空单局已选技能记录。
        /// </summary>
        public void Clear()
        {
            m_acquiredLevels.Clear();
            m_mountedBehaviors.Clear();
            m_activeMutexGroups.Clear();
            m_poolBuffer.Clear();
        }

        private int PickWeightedIndex(List<SkillConfig> pool)
        {
            int totalWeight = 0;
            for (int index = 0; index < pool.Count; index++)
            {
                totalWeight += pool[index].Weight;
            }

            float roll = m_simulation.NextRandomFloat() * totalWeight;
            float cumulative = 0f;
            for (int index = 0; index < pool.Count; index++)
            {
                cumulative += pool[index].Weight;
                if (roll <= cumulative)
                {
                    return index;
                }
            }

            return pool.Count - 1;
        }

        private void RemoveMutexGroupFromPool(int mutexGroup)
        {
            for (int index = m_poolBuffer.Count - 1; index >= 0; index--)
            {
                if (m_poolBuffer[index].MutexGroup == mutexGroup)
                {
                    m_poolBuffer.RemoveAt(index);
                }
            }
        }
    }
}
