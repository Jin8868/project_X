using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 战斗配置仓库：索引 Luban 导出的单位、行为、Buff、技能、子弹、效果与武器配置表。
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
        private readonly List<BuffConfig> m_rawBuffRows =
            new List<BuffConfig>(); // 原始 buffs 表全部行（用于校验同 id 字段一致性）。
        private readonly Dictionary<int, BuffDefinition> m_buffDefinitions =
            new Dictionary<int, BuffDefinition>(); // 聚合后的运行时 BuffDefinition 字典。
        private readonly Dictionary<int, SkillConfig> m_skills =
            new Dictionary<int, SkillConfig>(); // 技能配置表。
        private readonly Dictionary<int, BulletEffectConfig> m_bulletEffects =
            new Dictionary<int, BulletEffectConfig>(); // 子弹效果配置表。
        private readonly Dictionary<int, BulletConfig> m_bullets =
            new Dictionary<int, BulletConfig>(); // 子弹配置表。
        private readonly Dictionary<int, WeaponConfig> m_weapons =
            new Dictionary<int, WeaponConfig>(); // 武器配置表。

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

        /// <summary>获取原始 buffs 表全部行只读列表（供校验工具检查同 id 行一致性）。</summary>
        public IReadOnlyList<BuffConfig> RawBuffRows => m_rawBuffRows;

        /// <summary>获取聚合后的全部 BuffDefinition 只读集合。</summary>
        public IReadOnlyDictionary<int, BuffDefinition> BuffDefinitions => m_buffDefinitions;

        /// <summary>获取全部技能配置只读集合。</summary>
        public IReadOnlyDictionary<int, SkillConfig> Skills => m_skills;

        /// <summary>获取全部子弹效果配置只读集合。</summary>
        public IReadOnlyDictionary<int, BulletEffectConfig> BulletEffects => m_bulletEffects;

        /// <summary>获取全部子弹配置只读集合。</summary>
        public IReadOnlyDictionary<int, BulletConfig> Bullets => m_bullets;

        /// <summary>获取全部武器配置只读集合。</summary>
        public IReadOnlyDictionary<int, WeaponConfig> Weapons => m_weapons;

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
                tables.BehaviorStepConfigTable.DataList,
                tables.BuffConfigTable.DataList,
                tables.SkillConfigTable.DataList,
                tables.BulletEffectConfigTable.DataList,
                tables.BulletConfigTable.DataList,
                tables.WeaponConfigTable.DataList);
            return repository;
        }

        /// <summary>
        /// 从只读配置列表装载全部战斗表并建立子表索引、animMap 与 BuffDefinition 聚合缓存。
        /// </summary>
        /// <param name="units">单位配置列表。</param>
        /// <param name="arts">美术配置列表。</param>
        /// <param name="behaviors">行为主表列表。</param>
        /// <param name="conditions">触发器子表列表。</param>
        /// <param name="steps">动作子表列表。</param>
        /// <param name="buffs">Buff 原始行列表（支持同 id 多行多修正）。</param>
        /// <param name="skills">技能配置列表。</param>
        /// <param name="bulletEffects">子弹效果配置列表。</param>
        /// <param name="bullets">子弹配置列表。</param>
        /// <param name="weapons">武器配置列表。</param>
        public void LoadFromLists(
            IReadOnlyList<UnitConfig> units,
            IReadOnlyList<ArtConfig> arts,
            IReadOnlyList<BehaviorConfig> behaviors,
            IReadOnlyList<BehaviorConditionConfig> conditions,
            IReadOnlyList<BehaviorStepConfig> steps,
            IReadOnlyList<BuffConfig> buffs = null,
            IReadOnlyList<SkillConfig> skills = null,
            IReadOnlyList<BulletEffectConfig> bulletEffects = null,
            IReadOnlyList<BulletConfig> bullets = null,
            IReadOnlyList<WeaponConfig> weapons = null)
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

            // 聚合 buffs 表：同 id 多行自动合并为一个 BuffDefinition 的多条 ModifierData。
            if (buffs != null)
            {
                AggregateBuffDefinitions(buffs);
            }

            if (skills != null)
            {
                for (int index = 0; index < skills.Count; index++)
                {
                    SkillConfig skill = skills[index];
                    m_skills[skill.Id] = skill;
                }
            }

            if (bulletEffects != null)
            {
                for (int index = 0; index < bulletEffects.Count; index++)
                {
                    BulletEffectConfig effect = bulletEffects[index];
                    m_bulletEffects[effect.Id] = effect;
                }
            }

            if (bullets != null)
            {
                for (int index = 0; index < bullets.Count; index++)
                {
                    BulletConfig bullet = bullets[index];
                    m_bullets[bullet.Id] = bullet;
                }
            }

            if (weapons != null)
            {
                for (int index = 0; index < weapons.Count; index++)
                {
                    WeaponConfig weapon = weapons[index];
                    m_weapons[weapon.Id] = weapon;
                }
            }
        }

        /// <summary>尝试按 ID 获取子弹效果配置。</summary>
        /// <param name="effectID">子弹效果 ID。</param>
        /// <param name="config">输出子弹效果配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetBulletEffect(int effectID, out BulletEffectConfig config)
        {
            return m_bulletEffects.TryGetValue(effectID, out config);
        }

        /// <summary>尝试按 ID 获取子弹配置。</summary>
        /// <param name="bulletID">子弹 ID。</param>
        /// <param name="config">输出子弹配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetBullet(int bulletID, out BulletConfig config)
        {
            return m_bullets.TryGetValue(bulletID, out config);
        }

        /// <summary>尝试按 ID 获取武器配置。</summary>
        /// <param name="weaponID">武器 ID。</param>
        /// <param name="config">输出武器配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetWeapon(int weaponID, out WeaponConfig config)
        {
            return m_weapons.TryGetValue(weaponID, out config);
        }

        /// <summary>尝试按 ID 获取聚合后的运行时 BuffDefinition。</summary>
        /// <param name="buffID">Buff ID。</param>
        /// <param name="definition">输出 Buff 定义。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetBuffDefinition(int buffID, out BuffDefinition definition)
        {
            return m_buffDefinitions.TryGetValue(buffID, out definition);
        }

        /// <summary>尝试按 ID 获取技能配置。</summary>
        /// <param name="skillID">技能 ID。</param>
        /// <param name="config">输出技能配置。</param>
        /// <returns>存在返回 true。</returns>
        public bool TryGetSkill(int skillID, out SkillConfig config)
        {
            return m_skills.TryGetValue(skillID, out config);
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
            m_rawBuffRows.Clear();
            m_buffDefinitions.Clear();
            m_skills.Clear();
            m_bulletEffects.Clear();
            m_bullets.Clear();
            m_weapons.Clear();
        }

        private void AggregateBuffDefinitions(IReadOnlyList<BuffConfig> buffs)
        {
            Dictionary<int, List<BuffConfig>> grouped = new Dictionary<int, List<BuffConfig>>();
            for (int index = 0; index < buffs.Count; index++)
            {
                BuffConfig row = buffs[index];
                m_rawBuffRows.Add(row);
                List<BuffConfig> rows;
                if (!grouped.TryGetValue(row.Id, out rows))
                {
                    rows = new List<BuffConfig>();
                    grouped.Add(row.Id, rows);
                }

                rows.Add(row);
            }

            foreach (KeyValuePair<int, List<BuffConfig>> pair in grouped)
            {
                List<BuffConfig> rows = pair.Value;
                BuffConfig first = rows[0];
                EUnitTag affectTags = ParseTagList(first.AffectTags, $"buffs#{first.Id}.affect_tags");
                EUnitTag immuneTags = ParseTagList(first.ImmuneTags, $"buffs#{first.Id}.immune_tags");
                List<ModifierData> modifiers = new List<ModifierData>(rows.Count);
                for (int index = 0; index < rows.Count; index++)
                {
                    BuffConfig row = rows[index];
                    modifiers.Add(new ModifierData(row.Attr, row.Op, row.Value));
                }

                m_buffDefinitions[first.Id] = new BuffDefinition(
                    first.Id,
                    first.Duration,
                    first.StackRule,
                    first.MaxStack,
                    affectTags,
                    immuneTags,
                    first.TickInterval,
                    first.TickValue,
                    modifiers);
            }
        }

        private static EUnitTag ParseTagList(IReadOnlyList<string> tags, string sourceContext)
        {
            if (tags == null || tags.Count == 0)
            {
                return EUnitTag.None;
            }

            EUnitTag result = EUnitTag.None;
            for (int index = 0; index < tags.Count; index++)
            {
                string tagName = tags[index];
                if (string.IsNullOrWhiteSpace(tagName))
                {
                    continue;
                }

                EUnitTag parsed;
                if (!UnitTagRegistry.TryParseTag(tagName, out parsed))
                {
                    throw new FormatException($"[BattleConfig] {sourceContext} 包含非法 tag '{tagName}'。");
                }

                result |= parsed;
            }

            return result;
        }
    }
}
