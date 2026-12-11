using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 强类型多态子弹轨迹构建器接口（仅在工厂边界消费 Luban 多态子类，翻译为纯运行时 IBulletMover）。
    /// </summary>
    /// <typeparam name="TConfig">Luban 多态子弹配置子类型。</typeparam>
    public interface IBulletMoverBuilder<TConfig> where TConfig : BulletConfig
    {
        /// <summary>由强类型多态配置构造运行时轨迹组件。</summary>
        /// <param name="config">多态子弹配置。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>纯运行时轨迹组件实例。</returns>
        IBulletMover Build(TConfig config, string sourceContext);
    }

    /// <summary>
    /// 子弹命中类型构建器接口（仅在工厂边界消费 BulletConfig，翻译为纯运行时 IBulletHitType）。
    /// </summary>
    public interface IBulletHitTypeBuilder
    {
        /// <summary>由子弹配置构造运行时命中判定组件。</summary>
        /// <param name="config">子弹配置。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>纯运行时命中判定组件实例。</returns>
        IBulletHitType Build(BulletConfig config, string sourceContext);
    }

    /// <summary>
    /// 子弹效果构建上下文（携带配置仓库、报错来源与递归深度）。
    /// </summary>
    public readonly struct BulletEffectBuildContext
    {
        /// <summary>构造效果构建上下文。</summary>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">递归嵌套深度（顶层为 0，AOE 子效果为 1）。</param>
        /// <param name="repository">战斗配置仓库。</param>
        public BulletEffectBuildContext(
            string sourceContext,
            int depth,
            BattleConfigRepository repository)
        {
            SourceContext = sourceContext;
            Depth = depth;
            Repository = repository;
        }

        /// <summary>获取配置行报错定位来源。</summary>
        public string SourceContext { get; }

        /// <summary>获取当前递归嵌套深度。</summary>
        public int Depth { get; }

        /// <summary>获取战斗配置仓库。</summary>
        public BattleConfigRepository Repository { get; }
    }

    /// <summary>
    /// 强类型多态子弹效果构建器接口（仅在工厂边界消费 Luban 多态效果子类，翻译为纯运行时 IBulletEffect）。
    /// </summary>
    /// <typeparam name="TConfig">Luban 多态子弹效果子类型。</typeparam>
    public interface IBulletEffectBuilder<TConfig> where TConfig : BulletEffectConfig
    {
        /// <summary>由强类型多态配置构造运行时效果组件实例。</summary>
        /// <param name="config">强类型多态效果配置。</param>
        /// <param name="context">效果构建上下文。</param>
        /// <returns>纯运行时效果组件实例。</returns>
        IBulletEffect Build(TConfig config, BulletEffectBuildContext context);
    }

    /// <summary>
    /// 子弹轨迹工厂：按 Luban 多态 BulletConfig 子类型注册并构造纯运行时 IBulletMover（零闭包、零字符串解析）。
    /// </summary>
    public sealed class BulletMoverFactory
    {
        private interface IRegistration
        {
            IBulletMover Create(BulletConfig config, string sourceContext);
        }

        private sealed class TypedRegistration<TConfig> : IRegistration where TConfig : BulletConfig
        {
            private readonly IBulletMoverBuilder<TConfig> m_builder; // 强类型多态轨迹构建器。

            public TypedRegistration(IBulletMoverBuilder<TConfig> builder)
            {
                m_builder = builder;
            }

            public IBulletMover Create(BulletConfig config, string sourceContext)
            {
                return m_builder.Build((TConfig)config, sourceContext);
            }
        }

        private readonly Dictionary<Type, IRegistration> m_registrations =
            new Dictionary<Type, IRegistration>(); // 多态子弹配置类型到轨迹构建器的映射。

        /// <summary>按多态配置子类型注册一个轨迹构建器。</summary>
        /// <typeparam name="TConfig">Luban 多态子弹配置子类型。</typeparam>
        /// <param name="builder">轨迹构建器。</param>
        public void Register<TConfig>(IBulletMoverBuilder<TConfig> builder) where TConfig : BulletConfig
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_registrations[typeof(TConfig)] = new TypedRegistration<TConfig>(builder);
        }

        /// <summary>按多态子弹配置行直接构造纯运行时轨迹组件。</summary>
        /// <param name="config">多态子弹配置行。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>轨迹组件实例。</returns>
        public IBulletMover Create(BulletConfig config, string sourceContext)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            Type configType = config.GetType();
            IRegistration registration;
            if (!m_registrations.TryGetValue(configType, out registration))
            {
                throw new KeyNotFoundException(
                    $"[BulletMoverFactory] {sourceContext} 未注册多态轨迹配置类型 '{configType.Name}'。");
            }

            return registration.Create(config, sourceContext);
        }
    }

    /// <summary>
    /// 子弹命中类型工厂：按 EBulletHitType 枚举键注册并构造纯运行时 IBulletHitType（零闭包、零字符串解析）。
    /// </summary>
    public sealed class BulletHitTypeFactory
    {
        private readonly Dictionary<EBulletHitType, IBulletHitTypeBuilder> m_builders =
            new Dictionary<EBulletHitType, IBulletHitTypeBuilder>(); // 枚举到命中构建器的映射。

        /// <summary>注册一个命中类型构建器。</summary>
        /// <param name="hitType">命中类型枚举键。</param>
        /// <param name="builder">命中构建器。</param>
        public void Register(EBulletHitType hitType, IBulletHitTypeBuilder builder)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_builders[hitType] = builder;
        }

        /// <summary>按子弹配置行直接构造纯运行时命中判定组件。</summary>
        /// <param name="config">子弹配置行。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>命中判定组件实例。</returns>
        public IBulletHitType Create(BulletConfig config, string sourceContext)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            IBulletHitTypeBuilder builder;
            if (!m_builders.TryGetValue(config.HitType, out builder))
            {
                throw new KeyNotFoundException(
                    $"[BulletHitTypeFactory] {sourceContext} 未注册命中类型 '{config.HitType}'。");
            }

            return builder.Build(config, sourceContext);
        }
    }

    /// <summary>
    /// 子弹效果工厂：按 Luban 多态配置子类型注册并递归装配纯运行时 IBulletEffect（支持 AOE 嵌套，零闭包）。
    /// </summary>
    public sealed class BulletEffectFactory
    {
        private interface IRegistration
        {
            IBulletEffect Create(BulletEffectConfig config, BulletEffectBuildContext context);
        }

        private sealed class TypedRegistration<TConfig> : IRegistration where TConfig : BulletEffectConfig
        {
            private readonly IBulletEffectBuilder<TConfig> m_builder; // 强类型多态效果构建器。

            public TypedRegistration(IBulletEffectBuilder<TConfig> builder)
            {
                m_builder = builder;
            }

            public IBulletEffect Create(BulletEffectConfig config, BulletEffectBuildContext context)
            {
                return m_builder.Build((TConfig)config, context);
            }
        }

        private readonly Dictionary<Type, IRegistration> m_registrations =
            new Dictionary<Type, IRegistration>(); // 多态配置类型到构建器的注册映射。

        /// <summary>按多态配置子类型注册一个强类型子弹效果构建器。</summary>
        /// <typeparam name="TConfig">Luban 多态效果子类型。</typeparam>
        /// <param name="builder">效果构建器。</param>
        public void Register<TConfig>(IBulletEffectBuilder<TConfig> builder) where TConfig : BulletEffectConfig
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_registrations[typeof(TConfig)] = new TypedRegistration<TConfig>(builder);
        }

        /// <summary>按效果配置 ID 从配置仓库递归构造纯运行时 IBulletEffect 实例。</summary>
        /// <param name="effectID">效果配置 ID。</param>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="depth">当前递归深度（顶层为 0）。</param>
        /// <param name="callerContext">调用方定位来源。</param>
        /// <returns>装配完成的效果组件。</returns>
        public IBulletEffect CreateByID(
            int effectID,
            BattleConfigRepository repository,
            int depth,
            string callerContext)
        {
            if (repository == null)
            {
                throw new ArgumentNullException(nameof(repository));
            }

            BulletEffectConfig config;
            if (!repository.TryGetBulletEffect(effectID, out config))
            {
                throw new KeyNotFoundException(
                    $"[BulletEffectFactory] {callerContext} 引用了不存在的子弹效果 ID={effectID}。");
            }

            return Create(config, repository, depth);
        }

        /// <summary>按多态效果配置行直接构造纯运行时 IBulletEffect 实例。</summary>
        /// <param name="config">多态效果配置行。</param>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="depth">当前递归深度。</param>
        /// <returns>装配完成的效果组件。</returns>
        public IBulletEffect Create(BulletEffectConfig config, BattleConfigRepository repository, int depth)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string source = $"bullet_effects#{config.Id}";
            Type configType = config.GetType();
            IRegistration registration;
            if (!m_registrations.TryGetValue(configType, out registration))
            {
                throw new KeyNotFoundException(
                    $"[BulletEffectFactory] {source} 未注册多态效果配置类型 '{configType.Name}'。");
            }

            BulletEffectBuildContext context = new BulletEffectBuildContext(source, depth, repository);
            return registration.Create(config, context);
        }
    }

    /// <summary>
    /// 集中注册全部内置子弹轨迹、命中类型与效果原子构建器（零闭包）。
    /// </summary>
    public static class BulletBootstrap
    {
        /// <summary>
        /// 注册全部内置 Mover / HitType / Effect 原子构建器。
        /// </summary>
        /// <param name="moverFactory">轨迹工厂。</param>
        /// <param name="hitTypeFactory">命中类型工厂。</param>
        /// <param name="effectFactory">效果工厂。</param>
        public static void RegisterAllBuiltins(
            BulletMoverFactory moverFactory,
            BulletHitTypeFactory hitTypeFactory,
            BulletEffectFactory effectFactory)
        {
            if (moverFactory == null)
            {
                throw new ArgumentNullException(nameof(moverFactory));
            }

            if (hitTypeFactory == null)
            {
                throw new ArgumentNullException(nameof(hitTypeFactory));
            }

            if (effectFactory == null)
            {
                throw new ArgumentNullException(nameof(effectFactory));
            }

            // 1. 注册全部多态轨迹原子：直线、追踪、抛物线。
            moverFactory.Register(new LineMoverBuilder());
            moverFactory.Register(new HomingMoverBuilder());
            moverFactory.Register(new ParabolaMoverBuilder());

            // 2. 注册全部命中类型原子：单体、穿透。
            hitTypeFactory.Register(EBulletHitType.Single, new SingleHitTypeBuilder());
            hitTypeFactory.Register(EBulletHitType.Pierce, new PierceHitTypeBuilder());

            // 3. 注册全部多态效果原子：单体伤害、范围递归、击退、挂 Buff、连锁闪电。
            effectFactory.Register(new DamageEffectBuilder());
            effectFactory.Register(new AoeEffectBuilder(effectFactory));
            effectFactory.Register(new KnockbackEffectBuilder());
            effectFactory.Register(new ApplyBuffEffectBuilder());
            effectFactory.Register(new ChainLightningEffectBuilder());
        }
    }

    /// <summary>
    /// 配置驱动子弹总装工厂：在工厂边界消费多态 BulletConfig 并翻译为纯运行时 Bullet 实例（无子弹子类）。
    /// </summary>
    public sealed class BulletFactory
    {
        private readonly BattleConfigRepository m_repository; // 战斗配置仓库。
        private readonly BulletMoverFactory m_moverFactory; // 轨迹工厂。
        private readonly BulletHitTypeFactory m_hitTypeFactory; // 命中类型工厂。
        private readonly BulletEffectFactory m_effectFactory; // 效果工厂。

        /// <summary>
        /// 使用默认全套内置原子构造子弹总装工厂。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        public BulletFactory(BattleConfigRepository repository)
        {
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_moverFactory = new BulletMoverFactory();
            m_hitTypeFactory = new BulletHitTypeFactory();
            m_effectFactory = new BulletEffectFactory();
            BulletBootstrap.RegisterAllBuiltins(m_moverFactory, m_hitTypeFactory, m_effectFactory);
        }

        /// <summary>
        /// 使用外部自定义原子工厂构造子弹总装工厂。
        /// </summary>
        /// <param name="repository">战斗配置仓库。</param>
        /// <param name="moverFactory">轨迹工厂。</param>
        /// <param name="hitTypeFactory">命中类型工厂。</param>
        /// <param name="effectFactory">效果工厂。</param>
        public BulletFactory(
            BattleConfigRepository repository,
            BulletMoverFactory moverFactory,
            BulletHitTypeFactory hitTypeFactory,
            BulletEffectFactory effectFactory)
        {
            m_repository = repository ?? throw new ArgumentNullException(nameof(repository));
            m_moverFactory = moverFactory ?? throw new ArgumentNullException(nameof(moverFactory));
            m_hitTypeFactory = hitTypeFactory ?? throw new ArgumentNullException(nameof(hitTypeFactory));
            m_effectFactory = effectFactory ?? throw new ArgumentNullException(nameof(effectFactory));
        }

        /// <summary>获取内部轨迹工厂（供配置校验工具复用）。</summary>
        public BulletMoverFactory MoverFactory => m_moverFactory;

        /// <summary>获取内部命中类型工厂（供配置校验工具复用）。</summary>
        public BulletHitTypeFactory HitTypeFactory => m_hitTypeFactory;

        /// <summary>获取内部效果工厂（供配置校验工具复用）。</summary>
        public BulletEffectFactory EffectFactory => m_effectFactory;

        /// <summary>
        /// 判断指定子弹配置 ID 是否存在于配置仓库中。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <returns>存在返回 true。</returns>
        public bool CanCreate(int bulletID)
        {
            return m_repository.TryGetBullet(bulletID, out _);
        }

        /// <summary>
        /// 按 bulletId 从配置表递归装配一枚全新的纯 C# 子弹实例（无子弹子类）。
        /// </summary>
        /// <param name="bulletID">子弹配置 ID。</param>
        /// <returns>装配完成的 Bullet 实例。</returns>
        /// <exception cref="KeyNotFoundException">子弹 ID 不存在时抛出。</exception>
        public Bullet CreateBullet(int bulletID)
        {
            BulletConfig config;
            if (!m_repository.TryGetBullet(bulletID, out config))
            {
                throw new KeyNotFoundException($"[BulletFactory] 找不到子弹配置 ID={bulletID}。");
            }

            string source = $"bullets#{config.Id}";
            IBulletMover mover = m_moverFactory.Create(config, source);
            IBulletHitType hitType = m_hitTypeFactory.Create(config, source);

            int effectCount = config.Effects != null ? config.Effects.Count : 0;
            IBulletEffect[] effects = effectCount > 0
                ? new IBulletEffect[effectCount]
                : Array.Empty<IBulletEffect>();

            for (int index = 0; index < effectCount; index++)
            {
                effects[index] = m_effectFactory.CreateByID(config.Effects[index], m_repository, 0, source);
            }

            Bullet bullet = new Bullet();
            bullet.InitBlueprint(config.Id, config.ArtId, config.Radius, mover, hitType, effects);
            return bullet;
        }
    }
}
