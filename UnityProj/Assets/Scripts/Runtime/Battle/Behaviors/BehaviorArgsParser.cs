using System;
using System.Collections.Generic;
using System.Globalization;

namespace Game.Battle
{
    /// <summary>
    /// 配置表 key=value 参数格子的强类型解析器，解析失败时抛出带行号/来源信息的异常。
    /// </summary>
    public sealed class BehaviorArgsMap
    {
        private readonly Dictionary<string, string> m_values; // 键到原始值文本的映射。
        private readonly string m_sourceContext; // 所属配置表与行定位标识。

        /// <summary>
        /// 将形如 "range=3.5;tagFilter=elite" 或 "bulletId=101,strategy=nearest" 的参数串解析为字典。
        /// </summary>
        /// <param name="rawText">原始参数字符串。</param>
        /// <param name="sourceContext">报错定位来源（如 "behaviors#2001"）。</param>
        /// <exception cref="FormatException">存在缺少 '=' 或重复键的非法参数项。</exception>
        public BehaviorArgsMap(string rawText, string sourceContext)
        {
            m_sourceContext = string.IsNullOrWhiteSpace(sourceContext) ? "UnknownRow" : sourceContext;
            m_values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ParseRawText(rawText);
        }

        /// <summary>获取所属配置来源标识。</summary>
        public string SourceContext => m_sourceContext;

        /// <summary>获取参数键值对数量。</summary>
        public int Count => m_values.Count;

        /// <summary>
        /// 判断是否包含指定参数键。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <returns>存在该键返回 true。</returns>
        public bool ContainsKey(string key)
        {
            return m_values.ContainsKey(key);
        }

        /// <summary>
        /// 读取必填字符串参数；缺失或为空时抛出带行号的异常。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <returns>非空参数文本。</returns>
        public string GetRequiredString(string key)
        {
            string value;
            if (!m_values.TryGetValue(key, out value) || string.IsNullOrWhiteSpace(value))
            {
                throw new FormatException($"[BehaviorArgs] {m_sourceContext} 缺少必填参数 '{key}'。");
            }

            return value;
        }

        /// <summary>
        /// 读取可选字符串参数。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <param name="defaultValue">缺失时的默认值。</param>
        /// <returns>参数文本或默认值。</returns>
        public string GetOptionalString(string key, string defaultValue = "")
        {
            string value;
            if (m_values.TryGetValue(key, out value))
            {
                return value;
            }

            return defaultValue;
        }

        /// <summary>
        /// 读取必填浮点参数。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <returns>解析后的浮点值。</returns>
        public float GetRequiredFloat(string key)
        {
            string raw = GetRequiredString(key);
            float parsed;
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException($"[BehaviorArgs] {m_sourceContext} 参数 '{key}'='{raw}' 不是有效浮点数。");
            }

            return parsed;
        }

        /// <summary>
        /// 读取可选浮点参数。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <param name="defaultValue">缺失时的默认值。</param>
        /// <returns>解析后的浮点值或默认值。</returns>
        public float GetOptionalFloat(string key, float defaultValue)
        {
            string raw;
            if (!m_values.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw))
            {
                return defaultValue;
            }

            float parsed;
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException($"[BehaviorArgs] {m_sourceContext} 参数 '{key}'='{raw}' 不是有效浮点数。");
            }

            return parsed;
        }

        /// <summary>
        /// 读取必填整数参数。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <returns>解析后的整数值。</returns>
        public int GetRequiredInt(string key)
        {
            string raw = GetRequiredString(key);
            int parsed;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException($"[BehaviorArgs] {m_sourceContext} 参数 '{key}'='{raw}' 不是有效整数。");
            }

            return parsed;
        }

        /// <summary>
        /// 读取可选整数参数。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <param name="defaultValue">缺失时的默认值。</param>
        /// <returns>解析后的整数值或默认值。</returns>
        public int GetOptionalInt(string key, int defaultValue)
        {
            string raw;
            if (!m_values.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw))
            {
                return defaultValue;
            }

            int parsed;
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException($"[BehaviorArgs] {m_sourceContext} 参数 '{key}'='{raw}' 不是有效整数。");
            }

            return parsed;
        }

        /// <summary>
        /// 读取可选布尔参数（支持 true/false/1/0）。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <param name="defaultValue">缺失时的默认值。</param>
        /// <returns>解析后的布尔值。</returns>
        public bool GetOptionalBool(string key, bool defaultValue)
        {
            string raw;
            if (!m_values.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw))
            {
                return defaultValue;
            }

            if (string.Equals(raw, "1", StringComparison.Ordinal) ||
                string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(raw, "0", StringComparison.Ordinal) ||
                string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            throw new FormatException($"[BehaviorArgs] {m_sourceContext} 参数 '{key}'='{raw}' 不是有效布尔值。");
        }

        /// <summary>
        /// 读取可选整数列表参数（逗号分隔，如 "101,102,103"）。
        /// </summary>
        /// <param name="key">参数名。</param>
        /// <returns>整数列表（缺失时返回空列表）。</returns>
        public List<int> GetOptionalIntList(string key)
        {
            List<int> list = new List<int>();
            string raw;
            if (!m_values.TryGetValue(key, out raw) || string.IsNullOrWhiteSpace(raw))
            {
                return list;
            }

            string[] parts = raw.Split(new[] { ',', '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < parts.Length; index++)
            {
                string item = parts[index].Trim();
                int parsed;
                if (!int.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    throw new FormatException(
                        $"[BehaviorArgs] {m_sourceContext} 列表参数 '{key}' 包含非整数项 '{item}'。");
                }

                list.Add(parsed);
            }

            return list;
        }

        /// <summary>
        /// 将可读字符串（兼容小写下划线，如 on_hurt / lowest_hp）解析为强类型枚举；失败时抛带行号异常。
        /// </summary>
        /// <typeparam name="TEnum">目标枚举类型。</typeparam>
        /// <param name="rawValue">配置中的枚举名称文本。</param>
        /// <param name="fieldName">报错显示的字段名。</param>
        /// <returns>解析后的枚举值。</returns>
        /// <exception cref="FormatException">枚举名称不合法时抛出。</exception>
        public TEnum ParseEnum<TEnum>(string rawValue, string fieldName) where TEnum : struct, Enum
        {
            return ParseEnumStatic<TEnum>(rawValue, m_sourceContext, fieldName);
        }

        /// <summary>
        /// 静态工具方法：兼容 PascalCase 与 snake_case 名称解析枚举，非法值抛带上下文异常。
        /// </summary>
        /// <typeparam name="TEnum">目标枚举类型。</typeparam>
        /// <param name="rawValue">原始字符串。</param>
        /// <param name="sourceContext">报错来源定位。</param>
        /// <param name="fieldName">报错字段名。</param>
        /// <returns>解析后的枚举值。</returns>
        public static TEnum ParseEnumStatic<TEnum>(
            string rawValue,
            string sourceContext,
            string fieldName) where TEnum : struct, Enum
        {
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                throw new FormatException(
                    $"[BehaviorArgs] {sourceContext} 枚举字段 '{fieldName}' 不能为空。");
            }

            // 去掉下划线后忽略大小写比对，同时支持 on_hurt / OnHurt / lowest_hp / lowestHp。
            string normalized = rawValue.Trim().Replace("_", string.Empty);
            TEnum parsed;
            if (Enum.TryParse(normalized, ignoreCase: true, out parsed))
            {
                return parsed;
            }

            string validNames = string.Join(", ", Enum.GetNames(typeof(TEnum)));
            throw new FormatException(
                $"[BehaviorArgs] {sourceContext} 字段 '{fieldName}' 的值 '{rawValue}' 非法，合法枚举：{validNames}。");
        }

        /// <summary>
        /// 解析 key=value 映射串为只读字典（供 art 表 animMap 使用，如 "skill1=attack;roar=hit"）。
        /// </summary>
        /// <param name="rawMap">原始映射串。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>解析后的键值字典。</returns>
        public static Dictionary<string, string> ParseKeyValueDictionary(string rawMap, string sourceContext)
        {
            BehaviorArgsMap map = new BehaviorArgsMap(rawMap, sourceContext);
            return new Dictionary<string, string>(map.m_values, StringComparer.OrdinalIgnoreCase);
        }

        private void ParseRawText(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return;
            }

            // 使用分号分隔多个参数项，避免列表值内部逗号（如 ids=1,2,3）冲突。
            string[] segments = rawText.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int index = 0; index < segments.Length; index++)
            {
                string segment = segments[index].Trim();
                if (segment.Length == 0)
                {
                    continue;
                }

                int eqIndex = segment.IndexOf('=');
                if (eqIndex <= 0)
                {
                    throw new FormatException(
                        $"[BehaviorArgs] {m_sourceContext} 参数项 '{segment}' 缺少 '='（正确格式：key=value）。");
                }

                string key = segment.Substring(0, eqIndex).Trim();
                string value = segment.Substring(eqIndex + 1).Trim();
                if (m_values.ContainsKey(key))
                {
                    throw new FormatException($"[BehaviorArgs] {m_sourceContext} 存在重复参数键 '{key}'。");
                }

                m_values.Add(key, value);
            }
        }
    }
}
