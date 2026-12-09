using System;
using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 集中注册全部内置触发器与动作构建器到工厂（枚举键强类型注册，零闭包）。
    /// </summary>
    public static class BattleBehaviorBootstrap
    {
        /// <summary>
        /// 向指定触发器工厂与动作工厂注册全部 P0 / P1 / 组合器 / 扩展动作 / 施法表现原子。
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

            // 1. 注册全部普通触发器原子（阶段 4.1 + 阶段 6.1）。
            triggerFactory.Register(ETriggerType.Always, new AlwaysTriggerBuilder());
            triggerFactory.Register(ETriggerType.InRange, new InRangeTriggerBuilder());
            triggerFactory.Register(ETriggerType.Interval, new IntervalTriggerBuilder());
            triggerFactory.Register(ETriggerType.HpBelow, new HpBelowTriggerBuilder());
            triggerFactory.Register(ETriggerType.OnEvent, new OnEventTriggerBuilder());

            // 2. 注册全部触发器组合器（阶段 7.1，深度限制 <= 1）。
            triggerFactory.Register(
                ETriggerType.AllOf,
                TriggerCombinatorBuilder.CreateAllOf(triggerFactory),
                isCombinator: true);
            triggerFactory.Register(
                ETriggerType.AnyOf,
                TriggerCombinatorBuilder.CreateAnyOf(triggerFactory),
                isCombinator: true);
            triggerFactory.Register(
                ETriggerType.Not,
                TriggerCombinatorBuilder.CreateNot(triggerFactory),
                isCombinator: true);

            // 3. 注册全部普通与扩展动作原子（阶段 4.2 + 6.2 + 8 + 10.2）。
            actionFactory.Register(EActionType.MoveForward, new MoveForwardActionBuilder());
            actionFactory.Register(EActionType.Stop, new StopActionBuilder());
            actionFactory.Register(EActionType.MeleeAttack, new MeleeAttackActionBuilder());
            actionFactory.Register(EActionType.Shoot, new ShootActionBuilder());
            actionFactory.Register(EActionType.Aoe, new AoeActionBuilder());
            actionFactory.Register(EActionType.NotifyDisplay, new NotifyDisplayActionBuilder());
            actionFactory.Register(EActionType.CastDisplay, new CastDisplayActionBuilder());
            actionFactory.Register(EActionType.Dash, new DashActionBuilder());
            actionFactory.Register(EActionType.Spawn, new SpawnActionBuilder());
            actionFactory.Register(EActionType.ApplyBuff, new ApplyBuffActionBuilder());

            // 4. 注册全部动作组合器（阶段 7.2 + 10.3，深度限制 <= 1）。
            actionFactory.Register(
                EActionType.Sequence,
                new SequenceActionBuilder(actionFactory),
                isCombinator: true);
            actionFactory.Register(
                EActionType.RandomOne,
                new RandomOneActionBuilder(actionFactory),
                isCombinator: true);
        }
    }
}
