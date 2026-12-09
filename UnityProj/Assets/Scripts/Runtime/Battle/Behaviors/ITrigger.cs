using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 行为触发器接口：负责在轮询阶段推进内部状态并判断条件是否成立（遵循闩锁只读不消费契约）。
    /// </summary>
    public interface ITrigger
    {
        /// <summary>
        /// 推进触发器计时并检查条件是否满足（瞬时型触发器成立后置位闩锁，只读不消费）。
        /// </summary>
        /// <param name="unit">所属战斗单位。</param>
        /// <param name="state">当前触发器绑定的状态槽。</param>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        /// <returns>条件成立时返回 true，否则返回 false。</returns>
        bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime);

        /// <summary>
        /// 当最外层行为执行壳正式消费本次触发时调用，清除瞬时型触发器的闩锁标志。
        /// </summary>
        /// <param name="state">当前触发器绑定的状态槽。</param>
        void Consume(BehaviorState state);
    }

    /// <summary>
    /// 事件型触发器接口：装配时自动分拣到单位对应的事件字典桶中，事件发生时直达触发。
    /// </summary>
    public interface IEventTrigger : ITrigger
    {
        /// <summary>
        /// 收集该触发器（含组合器内部子触发器）订阅的全部事件类型。
        /// </summary>
        /// <param name="events">用于接收事件类型的目标列表。</param>
        void CollectSubscribedEvents(System.Collections.Generic.List<EGameEvent> events);

        /// <summary>
        /// 当监听事件发生时置位内部事件闩锁。
        /// </summary>
        /// <param name="gameEvent">实际发生的战斗事件。</param>
        /// <param name="unit">所属战斗单位。</param>
        /// <param name="state">当前触发器绑定的状态槽。</param>
        void OnEvent(EGameEvent gameEvent, CombatUnitBase unit, BehaviorState state);
    }
}
