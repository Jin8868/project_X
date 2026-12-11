using System;

namespace Game.Battle
{
    /// <summary>
    /// 集中注册全部内置多态触发器与动作工厂构建器（仅在工厂装配边界绑定 Luban 多态类型，零闭包）。
    /// </summary>
    public static class BattleBehaviorBootstrap
    {
        /// <summary>
        /// 向指定触发器工厂与动作工厂注册全部内置触发器、动作及组合器构建器。
        /// </summary>
        /// <param name="triggerFactory">目标触发器工厂。</param>
        /// <param name="actionFactory">目标动作工厂。</param>
        /// <exception cref="ArgumentNullException">任一工厂为空时抛出。</exception>
        public static void RegisterAllBuiltins(TriggerFactory triggerFactory, ActionFactory actionFactory)
        {
            if (triggerFactory == null)
            {
                throw new ArgumentNullException(nameof(triggerFactory));
            }

            if (actionFactory == null)
            {
                throw new ArgumentNullException(nameof(actionFactory));
            }

            // 1. 注册全部普通触发器原子。
            triggerFactory.Register(new AlwaysTriggerBuilder());
            triggerFactory.Register(new InRangeTriggerBuilder());
            triggerFactory.Register(new IntervalTriggerBuilder());
            triggerFactory.Register(new HpBelowTriggerBuilder());
            triggerFactory.Register(new OnEventTriggerBuilder());

            // 2. 注册全部触发器组合器（深度限制 <= 1）。
            triggerFactory.Register(new AllOfTriggerBuilder(triggerFactory), isCombinator: true);
            triggerFactory.Register(new AnyOfTriggerBuilder(triggerFactory), isCombinator: true);
            triggerFactory.Register(new NotTriggerBuilder(triggerFactory), isCombinator: true);

            // 3. 注册全部普通与扩展动作原子。
            actionFactory.Register(new MoveForwardActionBuilder());
            actionFactory.Register(new StopActionBuilder());
            actionFactory.Register(new MeleeAttackActionBuilder());
            actionFactory.Register(new ShootActionBuilder());
            actionFactory.Register(new AoeActionBuilder());
            actionFactory.Register(new NotifyDisplayActionBuilder());
            actionFactory.Register(new CastDisplayActionBuilder());
            actionFactory.Register(new DashActionBuilder());
            actionFactory.Register(new SpawnActionBuilder());
            actionFactory.Register(new ApplyBuffActionBuilder());
            actionFactory.Register(new EquipTempWeaponActionBuilder());

            // 4. 注册全部动作组合器（深度限制 <= 1）。
            actionFactory.Register(new SequenceActionBuilder(actionFactory), isCombinator: true);
            actionFactory.Register(new RandomOneActionBuilder(actionFactory), isCombinator: true);
        }
    }
}
