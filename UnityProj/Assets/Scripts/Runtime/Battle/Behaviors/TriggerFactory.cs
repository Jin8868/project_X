using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 触发器工厂构建上下文，携带当前行定位、强类型参数表、子条件查询与递归深度限制。
    /// </summary>
    public sealed class TriggerBuildContext
    {
        /// <summary>
        /// 构造触发器装配上下文。
        /// </summary>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="args">已解析的强类型参数表。</param>
        /// <param name="sourceContext">报错定位文本（表名与行号/ID）。</param>
        /// <param name="depth">当前递归深度（顶层为 0，组合器子项为 1）。</param>
        /// <param name="repository">配置仓库（用于组合器查询 behavior_conditions 子表，可为空）。</param>
        public TriggerBuildContext(
            int behaviorID,
            BehaviorArgsMap args,
            string sourceContext,
            int depth,
            BattleConfigRepository repository)
        {
            BehaviorID = behaviorID;
            Args = args;
            SourceContext = sourceContext;
            Depth = depth;
            Repository = repository;
        }

        /// <summary>获取所属主行为 ID。</summary>
        public int BehaviorID { get; }

        /// <summary>获取当前行参数表。</summary>
        public BehaviorArgsMap Args { get; }

        /// <summary>获取报错定位信息。</summary>
        public string SourceContext { get; }

        /// <summary>获取当前组合器嵌套深度。</summary>
        public int Depth { get; }

        /// <summary>获取配置仓库引用。</summary>
        public BattleConfigRepository Repository { get; }
    }

    /// <summary>
    /// 强类型触发器构建器接口（杜绝 object[] 装箱与运行时闭包）。
    /// </summary>
    /// <typeparam name="TArgs">强类型参数结构或类。</typeparam>
    public interface ITriggerBuilder<TArgs>
    {
        /// <summary>
        /// 将配置参数表解析为强类型参数对象。
        /// </summary>
        /// <param name="context">触发器装配上下文。</param>
        /// <returns>强类型参数对象。</returns>
        TArgs ParseArgs(TriggerBuildContext context);

        /// <summary>
        /// 根据强类型参数构造触发器实例。
        /// </summary>
        /// <param name="args">已解析的强类型参数。</param>
        /// <returns>触发器实例。</returns>
        ITrigger Build(TArgs args);
    }

    /// <summary>
    /// 触发器工厂：以 ETriggerType 枚举为键注册强类型构建器，装配期将配置可读字符串解析为枚举。
    /// </summary>
    public sealed class TriggerFactory
    {
        /// <summary>组合器允许的最大嵌套深度（子表只能放普通触发器，不允许嵌套组合器）。</summary>
        public const int MAXCOMBINATORDEPTH = 1;

        private readonly Dictionary<ETriggerType, ITriggerFactoryEntry> m_entries =
            new Dictionary<ETriggerType, ITriggerFactoryEntry>(); // 触发器枚举到构建器映射。

        /// <summary>获取已注册的全部触发器枚举集合。</summary>
        public IReadOnlyCollection<ETriggerType> RegisteredTypes => m_entries.Keys;

        /// <summary>
        /// 以强类型参数方式按 ETriggerType 枚举注册一个触发器构建器。
        /// </summary>
        /// <typeparam name="TArgs">强类型参数类型。</typeparam>
        /// <param name="triggerType">触发器枚举类型。</param>
        /// <param name="builder">强类型构建器实现。</param>
        /// <param name="isCombinator">是否为组合器（子表深度 > 0 时禁止嵌套组合器）。</param>
        /// <exception cref="ArgumentNullException">构建器为空时抛出。</exception>
        public void Register<TArgs>(ETriggerType triggerType, ITriggerBuilder<TArgs> builder, bool isCombinator = false)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_entries[triggerType] = new TypedTriggerFactoryEntry<TArgs>(builder, isCombinator);
        }

        /// <summary>
        /// 判断指定触发器枚举是否已注册。
        /// </summary>
        /// <param name="triggerType">触发器枚举。</param>
        /// <returns>已注册返回 true。</returns>
        public bool IsRegistered(ETriggerType triggerType)
        {
            return m_entries.ContainsKey(triggerType);
        }

        /// <summary>
        /// 判断指定触发器枚举是否为组合器。
        /// </summary>
        /// <param name="triggerType">触发器枚举。</param>
        /// <returns>是已注册的组合器时返回 true。</returns>
        public bool IsCombinator(ETriggerType triggerType)
        {
            ITriggerFactoryEntry entry;
            if (m_entries.TryGetValue(triggerType, out entry))
            {
                return entry.IsCombinator;
            }

            return false;
        }

        /// <summary>
        /// 将配置表可读字符串解析为 ETriggerType 枚举，失败时抛带行号异常。
        /// </summary>
        /// <param name="rawTypeName">配置表中的触发器名称（如 always / in_range / all_of）。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>解析后的触发器枚举。</returns>
        public static ETriggerType ParseTriggerType(string rawTypeName, string sourceContext)
        {
            return BehaviorArgsMap.ParseEnumStatic<ETriggerType>(rawTypeName, sourceContext, "trigger");
        }

        /// <summary>
        /// 根据配置表可读字符串与参数创建触发器实例；非法枚举、未注册或深度越界时抛带行号异常。
        /// </summary>
        /// <param name="rawTypeName">配置表触发器类型名。</param>
        /// <param name="rawArgs">参数字符串（key=value;...）。</param>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="repository">配置仓库引用（可为空）。</param>
        /// <returns>构建完成的触发器实例。</returns>
        public ITrigger Create(
            string rawTypeName,
            string rawArgs,
            int behaviorID,
            string sourceContext,
            int depth = 0,
            BattleConfigRepository repository = null)
        {
            ETriggerType triggerType = ParseTriggerType(rawTypeName, sourceContext);
            return Create(triggerType, rawArgs, behaviorID, sourceContext, depth, repository);
        }

        /// <summary>
        /// 根据强类型枚举与参数字符串创建触发器实例。
        /// </summary>
        /// <param name="triggerType">触发器枚举。</param>
        /// <param name="rawArgs">参数字符串（key=value;...）。</param>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="repository">配置仓库引用（可为空）。</param>
        /// <returns>构建完成的触发器实例。</returns>
        public ITrigger Create(
            ETriggerType triggerType,
            string rawArgs,
            int behaviorID,
            string sourceContext,
            int depth = 0,
            BattleConfigRepository repository = null)
        {
            ITriggerFactoryEntry entry;
            if (!m_entries.TryGetValue(triggerType, out entry))
            {
                throw new FormatException(
                    $"[TriggerFactory] {sourceContext} 引用了未注册的触发器枚举 '{triggerType}'。");
            }

            if (entry.IsCombinator && depth >= MAXCOMBINATORDEPTH)
            {
                throw new FormatException(
                    $"[TriggerFactory] {sourceContext} 触发器组合器 '{triggerType}' 嵌套深度超过上限 {MAXCOMBINATORDEPTH}。");
            }

            BehaviorArgsMap argsMap = new BehaviorArgsMap(rawArgs, sourceContext);
            TriggerBuildContext context = new TriggerBuildContext(
                behaviorID,
                argsMap,
                sourceContext,
                depth,
                repository);
            return entry.Create(context);
        }

        private interface ITriggerFactoryEntry
        {
            bool IsCombinator { get; }
            ITrigger Create(TriggerBuildContext context);
        }

        private sealed class TypedTriggerFactoryEntry<TArgs> : ITriggerFactoryEntry
        {
            private readonly ITriggerBuilder<TArgs> m_builder; // 强类型触发器构建器。
            private readonly bool m_isCombinator; // 是否为组合器类型。

            public TypedTriggerFactoryEntry(ITriggerBuilder<TArgs> builder, bool isCombinator)
            {
                m_builder = builder;
                m_isCombinator = isCombinator;
            }

            public bool IsCombinator => m_isCombinator;

            public ITrigger Create(TriggerBuildContext context)
            {
                TArgs parsedArgs = m_builder.ParseArgs(context);
                return m_builder.Build(parsedArgs);
            }
        }
    }
}
