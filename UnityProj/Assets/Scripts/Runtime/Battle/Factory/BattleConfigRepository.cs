using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位与行为配置仓库：索引 Luban 导出的 5 张表，维护子表按 behavior_id 分组及 art.animMap 缓存。
    /// </summary>
    public sealed class BattleConfigRepository
    {
        private readonly Dictionary<int, UnitConfig> m_units = new Dictionary<int, UnitConfig>(); // 单位配置表。
        private readonly Dictionary<int, ArtConfig> m_arts = new Dictionary<int, ArtConfig>(); // 美术配置表。
        private readonly Dictionary<int, BehaviorConfig> m_behaviors =
            new Dictionary<int, BehaviorConfig>(); // 行为主表。
        private readonly Dictionary<int, BehaviorConditionConfig> m_conditions =
            new Dictionary<int, BehaviorConditionConfig>(); // 子条件表按 ID 索引。
        private readonly Dictionary<int, List<BehaviorConditionConfig>> m_conditionsByBehavior =
            new Dictionary<int, List<BehaviorConditionConfig>>(); // 子条件表按主行为 ID 保序分组。
        private readonly Dictionary<int, BehaviorStepConfig> m_steps =
            new Dictionary<int, BehaviorStepConfig>(); // 子步骤表按 ID 索引。
        private readonly Dictionary<int, List<BehaviorStepConfig>> m_stepsByBehavior =
            new Dictionary<int, List<BehaviorStepConfig>>(); // 子步骤表按主行为 ID 保序分组。
        private readonly Dictionary<int, Dictionary<string, string>> m_animMapCache =
            new Dictionary<int, Dictionary<string, string>>(); // artId 到语义动画映射字典的缓存。

        /// <summary>获取全部单位配置只读集合。</summary>
        public IReadOnlyDictionary<int, UnitConfig> Units => m_units;

        /// <summary>获取全部美术配置只读集合。</summary>
        public IReadOnlyDictionary<int, ArtConfig> Arts => m_arts;

        /// <summary>获取全部行为主表配置只读集合。</summary>
        public IReadOnlyDictionary<int, BehaviorConfig> Behaviors => m_behaviors;

        /// <summary>获取全部触发器子表记录只读集合。</summary>
        public IReadOnlyDictionary<int, BehaviorConditionConfig> Conditions => m_conditions;

        /// <summary>获取全部动作子表记录只读集合。</summary>
        public IReadOnlyDictionary<int, BehaviorStepConfig> Steps => m_steps;

        /// <summary>
        /// 从已加载的 Luban Tables 集合构建战斗配置仓库。
        /// </summary>
        /// <param name="tables">Luban 生成的总表集合。</param>
        /// <returns>构建完成的战斗配置仓库。</returns>
        /// <exception cref="ArgumentNullException">表集合为空时抛出。</exception>
        public static BattleConfigRepository FromTables(Tables tables)
        {
            if (tables == null)
            {
                throw new ArgumentNullException(nameof(tables));
            }

            BattleConfigRepository repository = new BattleConfigRepository();
            repository.LoadFromLists(
                tables.UnitConfigTable.DataList,
                tables.ArtConfigTable.DataList,
                tables.BehaviorConfigTable.DataList,
                tables.BehaviorConditionConfigTable.DataList,
                tables.BehaviorStepConfigTable.DataList);
            return repository;
        }

        /// <summary>
        /// 从只读配置列表装载全部 5 张表并建立子表索引与 animMap 缓存。
        /// </summary>
        /// <param name="units">单位配置列表。</param>
        /// <param name="arts">美术配置列表。</param>
        /// <param name="behaviors">行为主表列表。</param>
        /// <param name="conditions">触发器子表列表。</param>
        /// <param name="steps">动作子表列表。</param>
        public void LoadFromLists(
            IReadOnlyList<UnitConfig> units,
            IReadOnlyList<ArtConfig> arts,
            IReadOnlyList<BehaviorConfig> behaviors,
            IReadOnlyList<BehaviorConditionConfig> conditions,
            IReadOnlyList<BehaviorStepConfig> steps)
        {
            Clear();

            if (arts != null)
            {
                for (int index = 0; index < arts.Count; index++)
                {
                    ArtConfig art = arts[index];
                    m_arts[art.Id] = art;
                    m_animMapCache[art.Id] = BehaviorArgsMap.ParseKeyValueDictionary(
                        art.AnimMap,
                        $"art#{art.Id}.anim_map");
                }
            }

            if (behaviors != null)
            {
                for (int index = 0; index < behaviors.Count; index++)
                {
                    BehaviorConfig behavior = behaviors[index];
                    m_behaviors[behavior.Id] = behavior;
                }
            }

            if (conditions != null)
            {
                for (int index = 0; index < conditions.Count; index++)
                {
                    BehaviorConditionConfig cond = conditions[index];
                    m_conditions[cond.Id] = cond;
                    List<BehaviorConditionConfig> list;
                    if (!m_conditionsByBehavior.TryGetValue(cond.BehaviorId, out list))
                    {
                        list = new List<BehaviorConditionConfig>();
                        m_conditionsByBehavior.Add(cond.BehaviorId, list);
                    }

                    list.Add(cond);
                }
            }

            if (steps != null)
            {
                for (int index = 0; index < steps.Count; index++)
                {
                    BehaviorStepConfig step = steps[index];
                    m_steps[step.Id] = step;
                    List<BehaviorStepConfig> list;
                    if (!m_stepsByBehavior.TryGetValue(step.BehaviorId, out list))
                    {
                        list = new List<BehaviorStepConfig>();
                        m_stepsByBehavior.Add(step.BehaviorId, list);
                    }

                    list.Add(step);
                }
            }

            if (units != null)
            {
                for (int index = 0; index < units.Count; index++)
                {
                    UnitConfig unit = units[index];
                    m_units[unit.Id] = unit;
                }
            }
        }

        /// <summary>尝试按 ID 获取单位配置。</summary>
        /// <param name="unitID">单位 ID。</param>
        /// <param name="config">输出单位配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetUnit(int unitID, out UnitConfig config)
        {
            return m_units.TryGetValue(unitID, out config);
        }

        /// <summary>尝试按 ID 获取美术配置。</summary>
        /// <param name="artID">美术 ID。</param>
        /// <param name="config">输出美术配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetArt(int artID, out ArtConfig config)
        {
            return m_arts.TryGetValue(artID, out config);
        }

        /// <summary>尝试按 ID 获取行为配置。</summary>
        /// <param name="behaviorID">行为 ID。</param>
        /// <param name="config">输出行为配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetBehavior(int behaviorID, out BehaviorConfig config)
        {
            return m_behaviors.TryGetValue(behaviorID, out config);
        }

        /// <summary>获取归属指定主行为 ID 的全部触发器子表记录（严格保持表内顺序）。</summary>
        /// <param name="behaviorID">主行为 ID。</param>
        /// <returns>有序子条件列表。</returns>
        public List<BehaviorConditionConfig> GetConditionConfigsByBehavior(int behaviorID)
        {
            List<BehaviorConditionConfig> list;
            if (m_conditionsByBehavior.TryGetValue(behaviorID, out list))
            {
                return list;
            }

            return new List<BehaviorConditionConfig>();
        }

        /// <summary>按指定 ID 列表保序查询触发器子表记录；任意 ID 缺失时抛出异常。</summary>
        /// <param name="ids">子条件 ID 列表。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>按输入顺序排列的子条件列表。</returns>
        public List<BehaviorConditionConfig> GetConditionConfigsByIds(List<int> ids, string sourceContext)
        {
            List<BehaviorConditionConfig> result = new List<BehaviorConditionConfig>(ids.Count);
            for (int index = 0; index < ids.Count; index++)
            {
                BehaviorConditionConfig row;
                if (!m_conditions.TryGetValue(ids[index], out row))
                {
                    throw new KeyNotFoundException(
                        $"[BattleConfig] {sourceContext} 引用了不存在的 behavior_conditions ID={ids[index]}。");
                }

                result.Add(row);
            }

            return result;
        }

        /// <summary>获取归属指定主行为 ID 的全部动作子表记录（严格保持表内顺序）。</summary>
        /// <param name="behaviorID">主行为 ID。</param>
        /// <returns>有序子步骤列表。</returns>
        public List<BehaviorStepConfig> GetStepConfigsByBehavior(int behaviorID)
        {
            List<BehaviorStepConfig> list;
            if (m_stepsByBehavior.TryGetValue(behaviorID, out list))
            {
                return list;
            }

            return new List<BehaviorStepConfig>();
        }

        /// <summary>按指定 ID 列表保序查询动作子表记录；任意 ID 缺失时抛出异常。</summary>
        /// <param name="ids">子步骤 ID 列表。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>按输入顺序排列的子步骤列表。</returns>
        public List<BehaviorStepConfig> GetStepConfigsByIds(List<int> ids, string sourceContext)
        {
            List<BehaviorStepConfig> result = new List<BehaviorStepConfig>(ids.Count);
            for (int index = 0; index < ids.Count; index++)
            {
                BehaviorStepConfig row;
                if (!m_steps.TryGetValue(ids[index], out row))
                {
                    throw new KeyNotFoundException(
                        $"[BattleConfig] {sourceContext} 引用了不存在的 behavior_steps ID={ids[index]}。");
                }

                result.Add(row);
            }

            return result;
        }

        /// <summary>
        /// 将行为层发出的语义动画名通过 art 表 animMap 映射为真实 Spine 动画名。
        /// </summary>
        /// <param name="artID">美术配置 ID。</param>
        /// <param name="semanticAnimKey">行为配置的语义名（如 skill1）。</param>
        /// <returns>真实 Spine 动画名；若未配置映射则回退返回语义名本身。</returns>
        public string ResolveSpineAnimationName(int artID, string semanticAnimKey)
        {
            if (string.IsNullOrWhiteSpace(semanticAnimKey))
            {
                return string.Empty;
            }

            Dictionary<string, string> map;
            string realName;
            if (m_animMapCache.TryGetValue(artID, out map) &&
                map.TryGetValue(semanticAnimKey, out realName) &&
                !string.IsNullOrWhiteSpace(realName))
            {
                return realName;
            }

            return semanticAnimKey;
        }

        /// <summary>清空仓库全部内存索引。</summary>
        public void Clear()
        {
            m_units.Clear();
            m_arts.Clear();
            m_behaviors.Clear();
            m_conditions.Clear();
            m_conditionsByBehavior.Clear();
            m_steps.Clear();
            m_stepsByBehavior.Clear();
            m_animMapCache.Clear();
        }
    }
}
