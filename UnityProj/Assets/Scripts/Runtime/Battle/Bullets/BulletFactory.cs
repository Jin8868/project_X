using System;
using System.Collections.Generic;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 强类型子弹轨迹构建器接口。
    /// </summary>
    /// <typeparam name="TArgs">轨迹强类型参数结构。</typeparam>
    public interface IBulletMoverBuilder<TArgs>
    {
        /// <summary>解析配置参数字符串为强类型轨迹参数。</summary>
        /// <param name="args">键值参数映射。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>强类型参数对象。</returns>
        TArgs ParseArgs(BehaviorArgsMap args, string sourceContext);

        /// <summary>构造轨迹组件实例。</summary>
        /// <param name="args">强类型参数对象。</param>
        /// <returns>轨迹组件实例。</returns>
        IBulletMover Build(TArgs args);
    }

    /// <summary>
    /// 强类型子弹命中类型构建器接口。
    /// </summary>
    /// <typeparam name="TArgs">命中类型强类型参数结构。</typeparam>
    public interface IBulletHitTypeBuilder<TArgs>
    {
        /// <summary>解析配置参数字符串为强类型命中参数。</summary>
        /// <param name="args">键值参数映射。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>强类型参数对象。</returns>
        TArgs ParseArgs(BehaviorArgsMap args, string sourceContext);

        /// <summary>构造命中判定组件实例。</summary>
        /// <param name="args">强类型参数对象。</param>
        /// <returns>命中判定组件实例。</returns>
        IBulletHitType Build(TArgs args);
    }

    /// <summary>
    /// 子弹效果构建上下文（携带参数映射、配置仓库、特效美术 ID 与递归深度）。
    /// </summary>
    public readonly struct BulletEffectBuildContext
    {
        /// <summary>构造效果构建上下文。</summary>
        /// <param name="args">参数映射。</param>
        /// <param name="artID">效果绑定的特效美术 ID。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <param name="depth">递归嵌套深度（顶层为 0，AOE 子效果为 1）。</param>
        /// <param name="repository">战斗配置仓库。</param>
        public BulletEffectBuildContext(
            BehaviorArgsMap args,
            int artID,
            string sourceContext,
            int depth,
            BattleConfigRepository repository)
        {
            Args = args;
            ArtID = artID;
            SourceContext = sourceContext;
            Depth = depth;
            Repository = repository;
        }

        /// <summary>获取键值参数映射。</summary>
        public BehaviorArgsMap Args { get; }

        /// <summary>获取特效美术配置 ID。</summary>
        public int ArtID { get; }

        /// <summary>获取配置行报错定位来源。</summary>
        public string SourceContext { get; }

        /// <summary>获取当前递归嵌套深度。</summary>
        public int Depth { get; }

        /// <summary>获取战斗配置仓库。</summary>
        public BattleConfigRepository Repository { get; }
    }

    /// <summary>
    /// 强类型子弹效果构建器接口。
    /// </summary>
    /// <typeparam name="TArgs">效果强类型参数结构。</typeparam>
    public interface IBulletEffectBuilder<TArgs>
    {
        /// <summary>解析配置上下文为强类型效果参数。</summary>
        /// <param name="context">效果构建上下文。</param>
        /// <returns>强类型参数对象。</returns>
        TArgs ParseArgs(BulletEffectBuildContext context);

        /// <summary>构造子弹效果组件实例。</summary>
        /// <param name="args">强类型参数对象。</param>
        /// <returns>子弹效果组件实例。</returns>
        IBulletEffect Build(TArgs args);
    }

    /// <summary>
    /// 子弹轨迹工厂：按 EBulletMoverType 枚举键注册并构造 IBulletMover（零闭包）。
    /// </summary>
    public sealed class BulletMoverFactory
    {
        private interface IRegistration
        {
            IBulletMover Create(BehaviorArgsMap args, string sourceContext);
        }

        private sealed class TypedRegistration<TArgs> : IRegistration
        {
            private readonly IBulletMoverBuilder<TArgs> m_builder; // 强类型轨迹构建器。

            public TypedRegistration(IBulletMoverBuilder<TArgs> builder)
            {
                m_builder = builder;
            }

            public IBulletMover Create(BehaviorArgsMap args, string sourceContext)
            {
                TArgs parsed = m_builder.ParseArgs(args, sourceContext);
                return m_builder.Build(parsed);
            }
        }

        private readonly Dictionary<EBulletMoverType, IRegistration> m_registrations =
            new Dictionary<EBulletMoverType, IRegistration>(); // 枚举到构建器注册映射。

        /// <summary>注册一个强类型轨迹构建器。</summary>
        /// <typeparam name="TArgs">强类型参数。</typeparam>
        /// <param name="moverType">轨迹枚举键。</param>
        /// <param name="builder">轨迹构建器。</param>
        public void Register<TArgs>(EBulletMoverType moverType, IBulletMoverBuilder<TArgs> builder)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_registrations[moverType] = new TypedRegistration<TArgs>(builder);
        }

        /// <summary>按枚举与参数串构造轨迹组件实例。</summary>
        /// <param name="moverType">轨迹枚举。</param>
        /// <param name="rawArgs">参数串。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>轨迹组件实例。</returns>
        public IBulletMover Create(EBulletMoverType moverType, string rawArgs, string sourceContext)
        {
            IRegistration registration;
            if (!m_registrations.TryGetValue(moverType, out registration))
            {
                throw new KeyNotFoundException($"[BulletMoverFactory] {sourceContext} 未注册轨迹类型 '{moverType}'。");
            }

            BehaviorArgsMap argsMap = new BehaviorArgsMap(rawArgs, sourceContext);
            return registration.Create(argsMap, sourceContext);
        }
    }

    /// <summary>
    /// 子弹命中类型工厂：按 EBulletHitType 枚举键注册并构造 IBulletHitType（零闭包）。
    /// </summary>
    public sealed class BulletHitTypeFactory
    {
        private interface IRegistration
        {
            IBulletHitType Create(BehaviorArgsMap args, string sourceContext);
        }

        private sealed class TypedRegistration<TArgs> : IRegistration
        {
            private readonly IBulletHitTypeBuilder<TArgs> m_builder; // 强类型命中构建器。

            public TypedRegistration(IBulletHitTypeBuilder<TArgs> builder)
            {
                m_builder = builder;
            }

            public IBulletHitType Create(BehaviorArgsMap args, string sourceContext)
            {
                TArgs parsed = m_builder.ParseArgs(args, sourceContext);
                return m_builder.Build(parsed);
            }
        }

        private readonly Dictionary<EBulletHitType, IRegistration> m_registrations =
            new Dictionary<EBulletHitType, IRegistration>(); // 枚举到构建器注册映射。

        /// <summary>注册一个强类型命中类型构建器。</summary>
        /// <typeparam name="TArgs">强类型参数。</typeparam>
        /// <param name="hitType">命中类型枚举键。</param>
        /// <param name="builder">命中构建器。</param>
        public void Register<TArgs>(EBulletHitType hitType, IBulletHitTypeBuilder<TArgs> builder)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_registrations[hitType] = new TypedRegistration<TArgs>(builder);
        }

        /// <summary>按枚举与参数串构造命中判定组件实例。</summary>
        /// <param name="hitType">命中类型枚举。</param>
        /// <param name="rawArgs">参数串。</param>
        /// <param name="sourceContext">报错定位来源。</param>
        /// <returns>命中判定组件实例。</returns>
        public IBulletHitType Create(EBulletHitType hitType, string rawArgs, string sourceContext)
        {
            IRegistration registration;
            if (!m_registrations.TryGetValue(hitType, out registration))
            {
                throw new KeyNotFoundException($"[BulletHitTypeFactory] {sourceContext} 未注册命中类型 '{hitType}'。");
            }

            BehaviorArgsMap argsMap = new BehaviorArgsMap(rawArgs, sourceContext);
            return registration.Create(argsMap, sourceContext);
        }
    }

    /// <summary>
    /// 子弹效果工厂：按 EBulletEffectType 枚举键注册并递归装配 IBulletEffect（支持 AOE 嵌套，零闭包）。
    /// </summary>
    public sealed class BulletEffectFactory
    {
        private interface IRegistration
        {
            IBulletEffect Create(BulletEffectBuildContext context);
        }

        private sealed class TypedRegistration<TArgs> : IRegistration
        {
            private readonly IBulletEffectBuilder<TArgs> m_builder; // 强类型效果构建器。

            public TypedRegistration(IBulletEffectBuilder<TArgs> builder)
            {
                m_builder = builder;
            }

            public IBulletEffect Create(BulletEffectBuildContext context)
            {
                TArgs parsed = m_builder.ParseArgs(context);
                return m_builder.Build(parsed);
            }
        }

        private readonly Dictionary<EBulletEffectType, IRegistration> m_registrations =
            new Dictionary<EBulletEffectType, IRegistration>(); // 枚举到效果构建器注册映射。

        /// <summary>注册一个强类型子弹效果构建器。</summary>
        /// <typeparam name="TArgs">强类型参数。</typeparam>
        /// <param name="effectType">效果类型枚举键。</param>
        /// <param name="builder">效果构建器。</param>
        public void Register<TArgs>(EBulletEffectType effectType, IBulletEffectBuilder<TArgs> builder)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            m_registrations[effectType] = new TypedRegistration<TArgs>(builder);
        }

        /// <summary>按效果配置 ID 从配置仓库递归构造 IBulletEffect 实例。</summary>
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

        /// <summary>按效果配置行构造 IBulletEffect 实例。</summary>
        /// <param name="config">效果配置行。</param>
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
            IRegistration registration;
            if (!m_registrations.TryGetValue(config.Type, out registration))
            {
                throw new KeyNotFoundException($"[BulletEffectFactory] {source} 未注册效果类型 '{config.Type}'。");
            }

            BehaviorArgsMap argsMap = new BehaviorArgsMap(config.Args, source);
            BulletEffectBuildContext context = new BulletEffectBuildContext(
                argsMap,
                config.ArtId,
                source,
                depth,
                repository);
            return registration.Create(context);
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

            // 1. 注册全部轨迹原子：直线、追踪、抛物线。
            moverFactory.Register(EBulletMoverType.Line, new LineMoverBuilder());
            moverFactory.Register(EBulletMoverType.Homing, new HomingMoverBuilder());
            moverFactory.Register(EBulletMoverType.Parabola, new ParabolaMoverBuilder());

            // 2. 注册全部命中类型原子：单体、穿透。
            hitTypeFactory.Register(EBulletHitType.Single, new SingleHitTypeBuilder());
            hitTypeFactory.Register(EBulletHitType.Pierce, new PierceHitTypeBuilder());

            // 3. 注册全部效果原子：单体伤害、范围递归、击退、挂 Buff。
            effectFactory.Register(EBulletEffectType.Damage, new DamageEffectBuilder());
            effectFactory.Register(EBulletEffectType.Aoe, new AoeEffectBuilder(effectFactory));
            effectFactory.Register(EBulletEffectType.Knockback, new KnockbackEffectBuilder());
            effectFactory.Register(EBulletEffectType.ApplyBuff, new ApplyBuffEffectBuilder());
        }
    }

    /// <summary>
    /// 配置驱动子弹总装工厂：根据 bulletId 查配置并递归装配 Mover + HitType + Effects 为纯 C# Bullet。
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
            IBulletMover mover = m_moverFactory.Create(config.Mover, config.MoverArgs, $"{source}.mover_args");
            IBulletHitType hitType = m_hitTypeFactory.Create(config.HitType, config.HitArgs, $"{source}.hit_args");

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
