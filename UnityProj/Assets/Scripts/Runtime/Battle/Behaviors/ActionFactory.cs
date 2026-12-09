using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 动作工厂构建上下文，携带当前行定位、强类型参数表、子步骤查询与递归深度限制。
    /// </summary>
    public sealed class ActionBuildContext
    {
        /// <summary>
        /// 构造动作装配上下文。
        /// </summary>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="args">已解析的强类型参数表。</param>
        /// <param name="sourceContext">报错定位文本（表名与行号/ID）。</param>
        /// <param name="depth">当前递归深度（顶层为 0，组合器子项为 1）。</param>
        /// <param name="repository">配置仓库（用于组合器查询 behavior_steps 子表，可为空）。</param>
        public ActionBuildContext(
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
    /// 强类型动作构建器接口（杜绝 object[] 装箱与运行时闭包）。
    /// </summary>
    /// <typeparam name="TArgs">强类型参数结构或类。</typeparam>
    public interface IActionBuilder<TArgs>
    {
        /// <summary>
        /// 将配置参数表解析为强类型参数对象。
        /// </summary>
        /// <param name="context">动作装配上下文。</param>
        /// <returns>强类型参数对象。</returns>
        TArgs ParseArgs(ActionBuildContext context);

        /// <summary>
        /// 根据强类型参数构造动作实例。
        /// </summary>
        /// <param name="args">已解析的强类型参数。</param>
        /// <returns>动作实例。</returns>
        IAction Build(TArgs args);
    }

    /// <summary>
    /// 动作工厂：以 EActionType 枚举为键注册强类型构建器，装配期将配置可读字符串解析为枚举。
    /// </summary>
    public sealed class ActionFactory
    {
        /// <summary>动作组合器允许的最大嵌套深度。</summary>
        public const int MAXCOMBINATORDEPTH = 1;

        private readonly Dictionary<EActionType, IActionFactoryEntry> m_entries =
            new Dictionary<EActionType, IActionFactoryEntry>(); // 动作枚举到构建器映射。

        /// <summary>获取已注册的全部动作枚举集合。</summary>
        public IReadOnlyCollection<EActionType> RegisteredTypes => m_entries.Keys;

        /// <summary>
        /// 以强类型参数方式按 EActionType 枚举注册一个动作构建器。
        /// </summary>
        /// <typeparam name="TArgs">强类型参数类型。</typeparam>
        /// <param name="actionType">动作枚举类型。</param>
        /// <param name="builder">强类型构建器实现。</param>
        /// <param name="isCombinator">是否为动作组合器。</param>
        public void Register<TArgs>(EActionType actionType, IActionBuilder<TArgs> builder, bool isCombinator = false)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_entries[actionType] = new TypedActionFactoryEntry<TArgs>(builder, isCombinator);
        }

        /// <summary>
        /// 判断指定动作枚举是否已注册。
        /// </summary>
        /// <param name="actionType">动作枚举。</param>
        /// <returns>已注册返回 true。</returns>
        public bool IsRegistered(EActionType actionType)
        {
            return m_entries.ContainsKey(actionType);
        }

        /// <summary>
        /// 判断指定动作枚举是否为组合器。
        /// </summary>
        /// <param name="actionType">动作枚举。</param>
        /// <returns>是已注册的组合器时返回 true。</returns>
        public bool IsCombinator(EActionType actionType)
        {
            IActionFactoryEntry entry;
            if (m_entries.TryGetValue(actionType, out entry))
            {
                return entry.IsCombinator;
            }

            return false;
        }

        /// <summary>
        /// 将配置表可读字符串解析为 EActionType 枚举，失败时抛带行号异常。
        /// </summary>
        /// <param name="rawTypeName">配置表中的动作名称（如 move_forward / shoot / sequence）。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>解析后的动作枚举。</returns>
        public static EActionType ParseActionType(string rawTypeName, string sourceContext)
        {
            return BehaviorArgsMap.ParseEnumStatic<EActionType>(rawTypeName, sourceContext, "action");
        }

        /// <summary>
        /// 根据配置表可读字符串与参数创建动作实例；非法枚举、未注册或深度越界时抛带行号异常。
        /// </summary>
        /// <param name="rawTypeName">配置表动作类型名。</param>
        /// <param name="rawArgs">参数字符串（key=value;...）。</param>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="repository">配置仓库引用（可为空）。</param>
        /// <returns>构建完成的动作实例。</returns>
        public IAction Create(
            string rawTypeName,
            string rawArgs,
            int behaviorID,
            string sourceContext,
            int depth = 0,
            BattleConfigRepository repository = null)
        {
            EActionType actionType = ParseActionType(rawTypeName, sourceContext);
            return Create(actionType, rawArgs, behaviorID, sourceContext, depth, repository);
        }

        /// <summary>
        /// 根据强类型枚举与参数字符串创建动作实例。
        /// </summary>
        /// <param name="actionType">动作枚举。</param>
        /// <param name="rawArgs">参数字符串（key=value;...）。</param>
        /// <param name="behaviorID">所属主行为 ID。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="repository">配置仓库引用（可为空）。</param>
        /// <returns>构建完成的动作实例。</returns>
        public IAction Create(
            EActionType actionType,
            string rawArgs,
            int behaviorID,
            string sourceContext,
            int depth = 0,
            BattleConfigRepository repository = null)
        {
            IActionFactoryEntry entry;
            if (!m_entries.TryGetValue(actionType, out entry))
            {
                throw new FormatException(
                    $"[ActionFactory] {sourceContext} 引用了未注册的动作枚举 '{actionType}'。");
            }

            if (entry.IsCombinator && depth >= MAXCOMBINATORDEPTH)
            {
                throw new FormatException(
                    $"[ActionFactory] {sourceContext} 动作组合器 '{actionType}' 嵌套深度超过上限 {MAXCOMBINATORDEPTH}。");
            }

            BehaviorArgsMap argsMap = new BehaviorArgsMap(rawArgs, sourceContext);
            ActionBuildContext context = new ActionBuildContext(
                behaviorID,
                argsMap,
                sourceContext,
                depth,
                repository);
            return entry.Create(context);
        }

        private interface IActionFactoryEntry
        {
            bool IsCombinator { get; }
            IAction Create(ActionBuildContext context);
        }

        private sealed class TypedActionFactoryEntry<TArgs> : IActionFactoryEntry
        {
            private readonly IActionBuilder<TArgs> m_builder; // 强类型动作构建器。
            private readonly bool m_isCombinator; // 是否为组合器类型。

            public TypedActionFactoryEntry(IActionBuilder<TArgs> builder, bool isCombinator)
            {
                m_builder = builder;
                m_isCombinator = isCombinator;
            }

            public bool IsCombinator => m_isCombinator;

            public IAction Create(ActionBuildContext context)
            {
                TArgs parsedArgs = m_builder.ParseArgs(context);
                return m_builder.Build(parsedArgs);
            }
        }
    }
}
