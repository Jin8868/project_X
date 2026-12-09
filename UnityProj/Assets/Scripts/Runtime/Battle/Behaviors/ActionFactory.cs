using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 动作工厂构建上下文，携带当前行定位、配置仓库与组合器嵌套深度（仅限工厂装配边界使用）。
    /// </summary>
    public sealed class ActionBuildContext
    {
        /// <summary>
        /// 构造动作装配上下文。
        /// </summary>
        /// <param name="sourceContext">报错定位文本（表名与 ID）。</param>
        /// <param name="depth">当前递归深度（顶层为 0，组合器子项为 1）。</param>
        /// <param name="repository">配置仓库（用于组合器按 ID 查询子动作，可为空）。</param>
        public ActionBuildContext(
            string sourceContext,
            int depth,
            BattleConfigRepository repository)
        {
            SourceContext = sourceContext;
            Depth = depth;
            Repository = repository;
        }

        /// <summary>获取报错定位信息。</summary>
        public string SourceContext { get; }

        /// <summary>获取当前组合器嵌套深度。</summary>
        public int Depth { get; }

        /// <summary>获取配置仓库引用。</summary>
        public BattleConfigRepository Repository { get; }
    }

    /// <summary>
    /// 强类型多态动作构建器接口（仅在工厂边界消费 Luban 多态配置，翻译为纯运行时 IAction）。
    /// </summary>
    /// <typeparam name="TConfig">Luban 多态动作配置子类型。</typeparam>
    public interface IActionBuilder<TConfig> where TConfig : BehaviorStepConfig
    {
        /// <summary>
        /// 将多态动作配置翻译并构造为纯运行时动作实例。
        /// </summary>
        /// <param name="config">强类型多态动作配置。</param>
        /// <param name="context">动作装配上下文。</param>
        /// <returns>纯运行时动作实例。</returns>
        IAction Build(TConfig config, ActionBuildContext context);
    }

    /// <summary>
    /// 动作工厂：按 Luban 多态 BehaviorStepConfig 子类型注册并构造纯运行时 IAction（零闭包、零字符串解析）。
    /// </summary>
    public sealed class ActionFactory
    {
        /// <summary>动作组合器允许的最大嵌套深度。</summary>
        public const int MAXCOMBINATORDEPTH = 1;

        private readonly Dictionary<Type, IActionFactoryEntry> m_entries =
            new Dictionary<Type, IActionFactoryEntry>(); // 多态配置类型到构建器映射。

        /// <summary>获取已注册的全部多态动作配置类型集合。</summary>
        public IReadOnlyCollection<Type> RegisteredConfigTypes => m_entries.Keys;

        /// <summary>
        /// 按多态动作配置子类型注册一个强类型构建器。
        /// </summary>
        /// <typeparam name="TConfig">Luban 多态动作配置子类型。</typeparam>
        /// <param name="builder">强类型构建器实现。</param>
        /// <param name="isCombinator">是否为动作组合器。</param>
        public void Register<TConfig>(IActionBuilder<TConfig> builder, bool isCombinator = false)
            where TConfig : BehaviorStepConfig
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_entries[typeof(TConfig)] = new TypedActionFactoryEntry<TConfig>(builder, isCombinator);
        }

        /// <summary>
        /// 判断指定多态动作配置是否为组合器。
        /// </summary>
        /// <param name="config">多态动作配置实例。</param>
        /// <returns>是已注册的组合器时返回 true。</returns>
        public bool IsCombinator(BehaviorStepConfig config)
        {
            if (config == null)
            {
                return false;
            }

            IActionFactoryEntry entry;
            return m_entries.TryGetValue(config.GetType(), out entry) && entry.IsCombinator;
        }

        /// <summary>
        /// 按动作配置 ID 从配置仓库创建纯运行时动作实例。
        /// </summary>
        /// <param name="stepID">动作配置 ID。</param>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="callerContext">调用方定位来源。</param>
        /// <returns>纯运行时动作实例。</returns>
        public IAction CreateByID(
            int stepID,
            BattleConfigRepository repository,
            int depth = 0,
            string callerContext = "")
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            BehaviorStepConfig config;
            if (!repository.TryGetStep(stepID, out config))
            {
                throw new KeyNotFoundException(
                    $"[ActionFactory] {callerContext} 引用了不存在的 behavior_steps ID={stepID}。");
            }

            return Create(config, depth, repository);
        }

        /// <summary>
        /// 根据多态动作配置对象直接创建纯运行时动作实例；未注册或深度越界时抛出异常。
        /// </summary>
        /// <param name="config">Luban 多态动作配置行。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <param name="repository">配置仓库引用（组合器递归时必需）。</param>
        /// <returns>构建完成的纯运行时动作实例。</returns>
        public IAction Create(
            BehaviorStepConfig config,
            int depth = 0,
            BattleConfigRepository repository = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string source = $"behavior_steps#{config.Id}";
            Type configType = config.GetType();
            IActionFactoryEntry entry;
            if (!m_entries.TryGetValue(configType, out entry))
            {
                throw new FormatException(
                    $"[ActionFactory] {source} 引用了未注册的多态动作类型 '{configType.Name}'。");
            }

            if (entry.IsCombinator && depth >= MAXCOMBINATORDEPTH)
            {
                throw new FormatException(
                    $"[ActionFactory] {source} 动作组合器 '{configType.Name}' 嵌套深度超过上限 {MAXCOMBINATORDEPTH}。");
            }

            ActionBuildContext context = new ActionBuildContext(source, depth, repository);
            return entry.Create(config, context);
        }

        private interface IActionFactoryEntry
        {
            bool IsCombinator { get; }
            IAction Create(BehaviorStepConfig config, ActionBuildContext context);
        }

        private sealed class TypedActionFactoryEntry<TConfig> : IActionFactoryEntry
            where TConfig : BehaviorStepConfig
        {
            private readonly IActionBuilder<TConfig> m_builder; // 强类型动作构建器。
            private readonly bool m_isCombinator; // 是否为组合器类型。

            public TypedActionFactoryEntry(IActionBuilder<TConfig> builder, bool isCombinator)
            {
                m_builder = builder;
                m_isCombinator = isCombinator;
            }

            public bool IsCombinator => m_isCombinator;

            public IAction Create(BehaviorStepConfig config, ActionBuildContext context)
            {
                return m_builder.Build((TConfig)config, context);
            }
        }
    }
}
