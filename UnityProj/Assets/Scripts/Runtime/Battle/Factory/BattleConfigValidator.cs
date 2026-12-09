using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 战斗配置静态校验器：验证引用完整性、枚举合法值、Tag 词表、组合器深度 &lt;= 1 及参数可装配性。
    /// </summary>
    public static class BattleConfigValidator
    {
        /// <summary>
        /// 对配置仓库中的全部 5 张战斗表执行完整校验，返回发现的全部错误列表（为空表示全部通过）。
        /// </summary>
        /// <param name="repository">待校验的配置仓库。</param>
        /// <param name="triggerFactory">已注册全部内置触发器的工厂。</param>
        /// <param name="actionFactory">已注册全部内置动作的工厂。</param>
        /// <returns>校验错误消息列表；数量为 0 时代表全部通过。</returns>
        public static List<string> ValidateAll(
            BattleConfigRepository repository,
            TriggerFactory triggerFactory,
            ActionFactory actionFactory)
        {
            List<string> errors = new List<string>();
            if (repository == null)
            {
                errors.Add("BattleConfigRepository 不能为空。");
                return errors;
            }

            // 1. 校验子表（深度严格 <= 1，子表只允许普通原子，不得出现组合器）。
            ValidateConditionSubTable(repository, triggerFactory, errors);
            ValidateStepSubTable(repository, actionFactory, errors);

            // 2. 校验 Buff 表（属性枚举、Tag 合法值与同 ID 多行基础字段一致性）。
            ValidateBuffTable(repository, errors);

            // 3. 校验行为主表（枚举合法性、参数解析、组合器非空、apply_buff 引用完整性与递归试装配）。
            ValidateBehaviorMainTable(repository, triggerFactory, actionFactory, errors);

            // 4. 校验单位表（artId / behaviorId 引用完整性、阵营枚举、Tag 合法值与行为顺序日志）。
            ValidateUnitTable(repository, errors);

            // 5. 校验技能表（behaviorId / levelUpBehaviorId 存在性、权重、上限与互斥组）。
            ValidateSkillTable(repository, errors);

            return errors;
        }

        private static void ValidateConditionSubTable(
            BattleConfigRepository repository,
            TriggerFactory triggerFactory,
            List<string> errors)
        {
            foreach (KeyValuePair<int, BehaviorConditionConfig> pair in repository.Conditions)
            {
                BehaviorConditionConfig row = pair.Value;
                string source = $"behavior_conditions#{row.Id}";

                if (!repository.TryGetBehavior(row.BehaviorId, out _))
                {
                    errors.Add($"{source}: behavior_id={row.BehaviorId} 在 behaviors 表中不存在。");
                }

                if (!Enum.IsDefined(typeof(ETriggerType), row.Trigger))
                {
                    errors.Add($"{source}: trigger={row.Trigger} 不是合法 ETriggerType 枚举。");
                    continue;
                }

                if (triggerFactory.IsCombinator(row.Trigger))
                {
                    errors.Add($"{source}: 子表禁止嵌套触发器组合器 '{row.Trigger}'（嵌套深度上限为 1）。");
                    continue;
                }

                try
                {
                    triggerFactory.Create(row.Trigger, row.TriggerArgs, row.BehaviorId, source, 1, repository);
                }
                catch (Exception exception)
                {
                    errors.Add($"{source}: {exception.Message}");
                }
            }
        }

        private static void ValidateStepSubTable(
            BattleConfigRepository repository,
            ActionFactory actionFactory,
            List<string> errors)
        {
            foreach (KeyValuePair<int, BehaviorStepConfig> pair in repository.Steps)
            {
                BehaviorStepConfig row = pair.Value;
                string source = $"behavior_steps#{row.Id}";

                if (!repository.TryGetBehavior(row.BehaviorId, out _))
                {
                    errors.Add($"{source}: behavior_id={row.BehaviorId} 在 behaviors 表中不存在。");
                }

                if (!Enum.IsDefined(typeof(EActionType), row.Action))
                {
                    errors.Add($"{source}: action={row.Action} 不是合法 EActionType 枚举。");
                    continue;
                }

                if (actionFactory.IsCombinator(row.Action))
                {
                    errors.Add($"{source}: 子表禁止嵌套动作组合器 '{row.Action}'（嵌套深度上限为 1）。");
                    continue;
                }

                if (row.Delay < 0f)
                {
                    errors.Add($"{source}: delay={row.Delay} 不能为负数。");
                }

                try
                {
                    actionFactory.Create(row.Action, row.ActionArgs, row.BehaviorId, source, 1, repository);
                }
                catch (Exception exception)
                {
                    errors.Add($"{source}: {exception.Message}");
                }
            }
        }

        private static void ValidateBehaviorMainTable(
            BattleConfigRepository repository,
            TriggerFactory triggerFactory,
            ActionFactory actionFactory,
            List<string> errors)
        {
            foreach (KeyValuePair<int, BehaviorConfig> pair in repository.Behaviors)
            {
                BehaviorConfig row = pair.Value;
                string source = $"behaviors#{row.Id}";

                if (!Enum.IsDefined(typeof(ETriggerType), row.Trigger))
                {
                    errors.Add($"{source}: trigger={row.Trigger} 不是合法 ETriggerType 枚举。");
                }
                else
                {
                    try
                    {
                        triggerFactory.Create(row.Trigger, row.TriggerArgs, row.Id, source, 0, repository);
                    }
                    catch (Exception exception)
                    {
                        errors.Add($"{source}: {exception.Message}");
                    }
                }

                if (!Enum.IsDefined(typeof(EActionType), row.Action))
                {
                    errors.Add($"{source}: action={row.Action} 不是合法 EActionType 枚举。");
                }
                else
                {
                    try
                    {
                        actionFactory.Create(row.Action, row.ActionArgs, row.Id, source, 0, repository);
                    }
                    catch (Exception exception)
                    {
                        errors.Add($"{source}: {exception.Message}");
                    }
                }

                if (row.Cooldown < 0f)
                {
                    errors.Add($"{source}: cooldown={row.Cooldown} 不能为负数。");
                }

                if (row.Chance < 0f || row.Chance > 1f)
                {
                    errors.Add($"{source}: chance={row.Chance} 必须在 [0, 1] 范围内。");
                }
            }
        }

        private static void ValidateUnitTable(BattleConfigRepository repository, List<string> errors)
        {
            foreach (KeyValuePair<int, UnitConfig> pair in repository.Units)
            {
                UnitConfig unit = pair.Value;
                string source = $"units#{unit.Id}";

                if (!Enum.IsDefined(typeof(EBattleFaction), unit.Faction))
                {
                    errors.Add($"{source}: faction={unit.Faction} 不是合法 EBattleFaction 枚举。");
                }

                if (!repository.TryGetArt(unit.ArtId, out _))
                {
                    errors.Add($"{source}: art_id={unit.ArtId} 在 art 表中不存在。");
                }

                if (unit.Tags != null)
                {
                    for (int index = 0; index < unit.Tags.Count; index++)
                    {
                        string tagName = unit.Tags[index];
                        if (string.IsNullOrWhiteSpace(tagName))
                        {
                            continue;
                        }

                        EUnitTag parsedTag;
                        if (!UnitTagRegistry.TryParseTag(tagName, out parsedTag))
                        {
                            errors.Add(
                                $"{source}: 包含未登记的非法 tag '{tagName}'，" +
                                $"合法值：{string.Join(", ", UnitTagRegistry.ValidTagNames)}。");
                        }
                    }
                }

                if (unit.Behaviors != null)
                {
                    for (int index = 0; index < unit.Behaviors.Count; index++)
                    {
                        int behaviorID = unit.Behaviors[index];
                        if (!repository.TryGetBehavior(behaviorID, out _))
                        {
                            errors.Add($"{source}: behaviors 引用了不存在的行为 ID={behaviorID}。");
                        }
                    }

                    // 校验通过阶段同步打印单位行为严格顺序日志，格式如 "1006: [3001, 3002, ...]"。
                    AlloyDebug.Log(
                        $"[BattleConfigValidator] 单位行为顺序 {unit.Id}: [{string.Join(", ", unit.Behaviors)}]");
                }
            }
        }

        private static void ValidateBuffTable(BattleConfigRepository repository, List<string> errors)
        {
            Dictionary<int, BuffConfig> firstRowByID = new Dictionary<int, BuffConfig>();
            IReadOnlyList<BuffConfig> rows = repository.RawBuffRows;

            for (int index = 0; index < rows.Count; index++)
            {
                BuffConfig row = rows[index];
                string source = $"buffs#{row.Id}[row={index + 1}]";

                if (!Enum.IsDefined(typeof(EBuffAttr), row.Attr))
                {
                    errors.Add($"{source}: attr={row.Attr} 不是合法 EBuffAttr 枚举。");
                }

                if (!Enum.IsDefined(typeof(EBuffModifierOp), row.Op))
                {
                    errors.Add($"{source}: op={row.Op} 不是合法 EBuffModifierOp 枚举。");
                }

                if (!Enum.IsDefined(typeof(EBuffStackRule), row.StackRule))
                {
                    errors.Add($"{source}: stack_rule={row.StackRule} 不是合法 EBuffStackRule 枚举。");
                }

                ValidateTagList(row.AffectTags, $"{source}.affect_tags", errors);
                ValidateTagList(row.ImmuneTags, $"{source}.immune_tags", errors);

                // 同 ID 多行必须保持 duration / stack_rule / max_stack / tick 一致。
                BuffConfig firstRow;
                if (!firstRowByID.TryGetValue(row.Id, out firstRow))
                {
                    firstRowByID.Add(row.Id, row);
                }
                else
                {
                    if (!UnityEngine.Mathf.Approximately(firstRow.Duration, row.Duration) ||
                        firstRow.StackRule != row.StackRule ||
                        firstRow.MaxStack != row.MaxStack ||
                        !UnityEngine.Mathf.Approximately(firstRow.TickInterval, row.TickInterval) ||
                        !UnityEngine.Mathf.Approximately(firstRow.TickValue, row.TickValue))
                    {
                        errors.Add($"{source}: 同 ID 多行的 duration / stack_rule / max_stack / tick 字段不一致。");
                    }
                }
            }
        }

        private static void ValidateSkillTable(BattleConfigRepository repository, List<string> errors)
        {
            foreach (KeyValuePair<int, SkillConfig> pair in repository.Skills)
            {
                SkillConfig skill = pair.Value;
                string source = $"skills#{skill.Id}";

                if (!repository.TryGetBehavior(skill.BehaviorId, out _))
                {
                    errors.Add($"{source}: behavior_id={skill.BehaviorId} 在 behaviors 表中不存在。");
                }

                if (skill.LevelUpBehaviorId > 0 && !repository.TryGetBehavior(skill.LevelUpBehaviorId, out _))
                {
                    errors.Add($"{source}: level_up_behavior_id={skill.LevelUpBehaviorId} 在 behaviors 表中不存在。");
                }

                if (skill.Weight <= 0)
                {
                    errors.Add($"{source}: weight={skill.Weight} 必须大于 0。");
                }

                if (skill.MaxLevel <= 0)
                {
                    errors.Add($"{source}: max_level={skill.MaxLevel} 必须大于 0。");
                }

                if (skill.MutexGroup < 0)
                {
                    errors.Add($"{source}: mutex_group={skill.MutexGroup} 不能为负数。");
                }
            }
        }

        private static void ValidateTagList(IReadOnlyList<string> tags, string source, List<string> errors)
        {
            if (tags == null)
            {
                return;
            }

            for (int index = 0; index < tags.Count; index++)
            {
                string tagName = tags[index];
                if (string.IsNullOrWhiteSpace(tagName))
                {
                    continue;
                }

                if (!UnitTagRegistry.TryParseTag(tagName, out _))
                {
                    errors.Add($"{source}: 包含非法 tag '{tagName}'。");
                }
            }
        }
    }
}
