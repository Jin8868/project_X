using System;
using System.Collections.Generic;

namespace Game.Battle
{
    /// <summary>
    /// 合法单位语义标签枚举（仅登记存在配置过滤引用方的标签，用于子集过滤而非分类学）。
    /// </summary>
    [Flags]
    public enum EUnitTag
    {
        /// <summary>无标签。</summary>
        None = 0,

        /// <summary>首领单位（如 AOE 不伤 Boss 或特殊索敌过滤）。</summary>
        Boss = 1 << 0,

        /// <summary>精英单位（如炮台只打精英）。</summary>
        Elite = 1 << 1,

        /// <summary>召唤物单位（区分本体与召唤小怪）。</summary>
        Summon = 1 << 2,

        /// <summary>免疫眩晕单位（供后续控制类过滤）。</summary>
        StunImmune = 1 << 3,

        /// <summary>空中单位（如滑翔怪，供对空/对地过滤）。</summary>
        Air = 1 << 4,
    }

    /// <summary>
    /// 单位 Tag 合法词表注册与解析器（统一收口全小写下划线命名）。
    /// </summary>
    public static class UnitTagRegistry
    {
        // 配置字符串（全小写下划线）到标签位掩码的映射。
        private static readonly Dictionary<string, EUnitTag> m_nameToTag =
            new Dictionary<string, EUnitTag>(StringComparer.Ordinal)
            {
                { "boss", EUnitTag.Boss },
                { "elite", EUnitTag.Elite },
                { "summon", EUnitTag.Summon },
                { "stun_immune", EUnitTag.StunImmune },
                { "air", EUnitTag.Air },
            };

        /// <summary>
        /// 获取全部合法配置 Tag 名称集合（供配置校验工具比对）。
        /// </summary>
        public static IReadOnlyCollection<string> ValidTagNames => m_nameToTag.Keys;

        /// <summary>
        /// 尝试将配置中的单个小写下划线 Tag 字符串解析为 EUnitTag。
        /// </summary>
        /// <param name="tagName">配置表中的标签名称。</param>
        /// <param name="tag">成功时返回对应标签枚举。</param>
        /// <returns>标签合法时返回 true，否则返回 false。</returns>
        public static bool TryParseTag(string tagName, out EUnitTag tag)
        {
            if (string.IsNullOrWhiteSpace(tagName))
            {
                tag = EUnitTag.None;
                return false;
            }

            return m_nameToTag.TryGetValue(tagName.Trim(), out tag);
        }

        /// <summary>
        /// 解析逗号或竖线分隔的 Tag 列表为位掩码；遇到非法 Tag 时抛出带上下文信息的异常。
        /// </summary>
        /// <param name="rawTags">原始标签列表文本（空串返回 None）。</param>
        /// <param name="sourceContext">用于报错定位的配置来源（如表名与行 ID）。</param>
        /// <returns>合并后的标签位掩码。</returns>
        /// <exception cref="FormatException">存在未在词表登记的 Tag。</exception>
        public static EUnitTag ParseTags(string rawTags, string sourceContext)
        {
            if (string.IsNullOrWhiteSpace(rawTags))
            {
                return EUnitTag.None;
            }

            EUnitTag result = EUnitTag.None;
            string[] parts = rawTags.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < parts.Length; index++)
            {
                string trimmed = parts[index].Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                EUnitTag singleTag;
                if (!m_nameToTag.TryGetValue(trimmed, out singleTag))
                {
                    string validTags = string.Join(", ", m_nameToTag.Keys);
                    throw new FormatException(
                        $"[TagRegistry] {sourceContext} 包含非法 tag '{trimmed}'，合法值：{validTags}。");
                }

                result |= singleTag;
            }

            return result;
        }

        /// <summary>
        /// 判断目标单位的标签位掩码是否满足过滤条件（支持以 '!' 前缀表示排除某标签，如 "!boss"）。
        /// </summary>
        /// <param name="unitTags">目标单位持有的标签位掩码。</param>
        /// <param name="requiredTags">要求必须包含的标签掩码。</param>
        /// <param name="excludedTags">要求必须排除的标签掩码。</param>
        /// <returns>满足过滤条件时返回 true，否则返回 false。</returns>
        public static bool Matches(EUnitTag unitTags, EUnitTag requiredTags, EUnitTag excludedTags)
        {
            if (requiredTags != EUnitTag.None && (unitTags & requiredTags) != requiredTags)
            {
                return false;
            }

            if (excludedTags != EUnitTag.None && (unitTags & excludedTags) != EUnitTag.None)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// 解析 tagFilter 表达式（支持逗号分隔的包含与 '!' 排除，如 "elite" 或 "!boss"）。
        /// </summary>
        /// <param name="rawFilter">原始过滤文本（为空表示不过滤）。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="requiredTags">输出要求包含的标签位掩码。</param>
        /// <param name="excludedTags">输出要求排除的标签位掩码。</param>
        /// <exception cref="FormatException">存在非法标签名时抛出。</exception>
        public static void ParseTagFilter(
            string rawFilter,
            string sourceContext,
            out EUnitTag requiredTags,
            out EUnitTag excludedTags)
        {
            requiredTags = EUnitTag.None;
            excludedTags = EUnitTag.None;

            if (string.IsNullOrWhiteSpace(rawFilter))
            {
                return;
            }

            string[] parts = rawFilter.Split(new[] { ',', '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < parts.Length; index++)
            {
                string token = parts[index].Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                bool isExcluded = token[0] == '!';
                string tagName = isExcluded ? token.Substring(1).Trim() : token;
                EUnitTag parsedTag;
                if (!TryParseTag(tagName, out parsedTag))
                {
                    throw new FormatException(
                        $"[TagRegistry] {sourceContext} 的 tagFilter 包含非法 tag '{tagName}'。");
                }

                if (isExcluded)
                {
                    excludedTags |= parsedTag;
                }
                else
                {
                    requiredTags |= parsedTag;
                }
            }
        }
    }
}
