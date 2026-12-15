using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.UI
{
    /// <summary>
    /// 局内三选一技能展示文案目录：将 SkillConfig 的名称键与描述键映射为玩家可读的中文标题、效果描述与品质标签。
    /// </summary>
    public static class SkillDisplayCatalog
    {
        private readonly struct SkillTextEntry
        {
            public readonly string Title; // 技能中文显示名。
            public readonly string Description; // 技能中文效果描述。

            public SkillTextEntry(string title, string description)
            {
                Title = title;
                Description = description;
            }
        }

        private static readonly Dictionary<string, SkillTextEntry> m_entries =
            new Dictionary<string, SkillTextEntry>(StringComparer.Ordinal)
            {
                { "skill_throw_bomb", new SkillTextEntry("高爆玩具炸弹", "周期向怪堆投掷玩具炸弹，造成范围爆裂伤害") },
                { "skill_slow_field", new SkillTextEntry("粘液减速场", "在战场布置玩具粘液场，持续减速范围内敌人") },
                { "skill_auto_turret", new SkillTextEntry("自动玩具炮台", "定时部署自动索敌的玩具炮台协助射击，持续 10 秒") },
                { "skill_summon_haste", new SkillTextEntry("炮台超频", "所有召唤炮台与辅助装置攻击速度大幅提升") },
                { "skill_enemy_vuln", new SkillTextEntry("全体易伤", "削弱全场敌方玩具护体，使其受到额外伤害") },
                { "skill_self_haste", new SkillTextEntry("疾风装填", "永久提升玩具士兵自身射击速度") },
                { "skill_power_ammo", new SkillTextEntry("强力弹药", "主武器基础攻击力提升 18%") },
                { "skill_brutal_boost", new SkillTextEntry("暴力增幅", "全部伤害输出提升 25%") },
                { "skill_rapid_trigger", new SkillTextEntry("超频扳机", "主武器射速提升 18%") },
                { "skill_crit_aim", new SkillTextEntry("致命瞄准", "暴击率 +10%，暴击伤害 +30%") },
                { "skill_multi_shot", new SkillTextEntry("多重连射", "单次射击额外发射 +1 发子弹") },
                { "skill_fortify_wall", new SkillTextEntry("加固城墙", "积木城墙最大生命值提升 25%") },
                { "skill_repair_wall", new SkillTextEntry("紧急维修", "城墙防御提升 15%，并立即修复部分生命") },
                { "skill_burn_ammo", new SkillTextEntry("烈焰燃烧", "子弹命中附加灼烧，每秒造成 20% 攻击伤害") },
                { "skill_acid_armor", new SkillTextEntry("破甲酸液", "子弹命中腐蚀护甲，大幅降低目标防御") },
                { "skill_weak_spot", new SkillTextEntry("弱点易伤", "子弹命中标记弱点，目标承伤提升 20%") },
                { "skill_slime_slow", new SkillTextEntry("粘液迟缓", "子弹命中附着粘液，降低目标移速 20%") },
                { "skill_fuel_ignite", new SkillTextEntry("燃油助燃", "对处于灼烧状态的敌人额外造成 30% 伤害") },
                { "skill_plague_weak", new SkillTextEntry("瘟疫弱化", "削弱全场敌人攻击力 15%，保护积木城墙") },
                { "skill_explosive_ammo", new SkillTextEntry("高爆弹头", "子弹命中触发范围爆炸，溅射 50% 弹体伤害") },
                { "skill_chain_lightning", new SkillTextEntry("连锁闪电", "命中后释放电弧弹射 3~5 名附近敌人") },
                { "skill_frost_freeze", new SkillTextEntry("极寒冰冻", "子弹命中概率冰冻敌人，阻断其前进") },
                { "skill_pierce_core", new SkillTextEntry("贯穿弹芯", "主武器子弹额外获得 +1 次穿透能力") },
                { "skill_trial_em", new SkillTextEntry("体验·电磁脉冲炮", "本局切换为紫色电磁脉冲炮，贯穿并释放连锁电弧") },
                { "skill_trial_flame", new SkillTextEntry("体验·烈焰榴弹炮", "本局切换为紫色烈焰榴弹炮，大范围爆炸并灼烧") },
                { "skill_trial_frost", new SkillTextEntry("体验·寒霜水晶炮", "本局切换为紫色寒霜水晶炮，三连穿透冰晶并概率冰冻") },
                { "skill_burn_detonate", new SkillTextEntry("连环殉爆", "处于灼烧状态的敌人死亡时引发范围爆炸，清屏利器") },
                { "skill_frost_shatter", new SkillTextEntry("寒冰碎裂", "对冰冻或减速状态的敌人额外造成 25% 伤害（可叠加）") },
                { "skill_frost_spread", new SkillTextEntry("霜寒蔓延", "冰冻概率提升 8%，触发冰冻时向周围扩散霜寒减速") },
                { "skill_lightning_arc", new SkillTextEntry("高压传导", "连锁闪电额外弹射 +2 个目标，并扩大电弧跳跃范围") },
                { "skill_lightning_vuln", new SkillTextEntry("感电易伤", "连锁闪电命中的敌人附加易伤状态，受到额外伤害") },
            }; // 技能多语言键到中文展示文案的静态映射。

        /// <summary>
        /// 获取指定技能配置的中文标题。
        /// </summary>
        /// <param name="config">技能配置记录。</param>
        /// <returns>玩家可读的中文技能名称。</returns>
        public static string GetTitle(SkillConfig config)
        {
            if (config == null)
            {
                return "未知强化";
            }

            SkillTextEntry entry;
            if (!string.IsNullOrEmpty(config.NameKey) && m_entries.TryGetValue(config.NameKey, out entry))
            {
                return entry.Title;
            }

            return !string.IsNullOrEmpty(config.NameKey) ? config.NameKey : $"强化 #{config.Id}";
        }

        /// <summary>
        /// 获取指定技能配置的中文效果描述。
        /// </summary>
        /// <param name="config">技能配置记录。</param>
        /// <returns>玩家可读的中文技能描述。</returns>
        public static string GetDescription(SkillConfig config)
        {
            if (config == null)
            {
                return string.Empty;
            }

            SkillTextEntry entry;
            if (!string.IsNullOrEmpty(config.NameKey) && m_entries.TryGetValue(config.NameKey, out entry))
            {
                return entry.Description;
            }

            return !string.IsNullOrEmpty(config.DescKey) ? config.DescKey : "获得一项局内战斗强化效果";
        }

        /// <summary>
        /// 获取品质对应的中文品质标签。
        /// </summary>
        /// <param name="rarity">技能品质分色。</param>
        /// <returns>中文品质名称。</returns>
        public static string GetRarityDisplayName(ESkillRarity rarity)
        {
            switch (rarity)
            {
                case ESkillRarity.Blue:
                    return "精良";
                case ESkillRarity.Purple:
                    return "史诗";
                case ESkillRarity.Mythic:
                    return "传说";
                default:
                    return "普通";
            }
        }

        /// <summary>
        /// 获取品质对应的技能卡片底框精灵名称（位于 Atlas/UI/SkillChoiceUI 图集）。
        /// </summary>
        /// <param name="rarity">技能品质分色。</param>
        /// <returns>卡片底框精灵名称。</returns>
        public static string GetCardFrameSpriteName(ESkillRarity rarity)
        {
            switch (rarity)
            {
                case ESkillRarity.Blue:
                    return "SkillCard_Blue";
                case ESkillRarity.Purple:
                    return "SkillCard_Purple";
                case ESkillRarity.Mythic:
                    return "SkillCard_Mythic";
                default:
                    return "SkillCard_Green";
            }
        }
    }
}
