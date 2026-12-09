using System;
using System.Collections.Generic;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 行为统一执行壳：封装 Trigger + Action + BehaviorState，统一处理冷却、次数上限、概率与施法时间轴。
    /// </summary>
    public sealed class BehaviorEntry
    {
        private const int UNLIMITEDTRIGGERCOUNT = -1; // 配置 -1 表示不限制触发次数。

        private readonly int m_behaviorID; // 配置表中的行为 ID（手工构造时可为 0）。
        private readonly ITrigger m_trigger; // 绑定的触发器原子或组合器。
        private readonly IAction m_action; // 绑定的动作原子或组合器。
        private readonly float m_cooldownDuration; // 公共冷却时间（秒）。
        private readonly int m_triggerLimit; // 触发次数上限（-1 表示不限制）。
        private readonly float m_chance; // 触发概率（0~1）。
        private readonly BehaviorState m_state = new BehaviorState(); // 本行为独立状态槽。
        private readonly List<EGameEvent> m_subscribedEvents = new List<EGameEvent>(); // 装配期收集的事件列表。

        private bool m_isCasting; // 当前行为是否正在执行带 delay 的施法时间轴。
        private int m_castStepIndex; // 当前待执行的施法时间轴步骤索引。
        private float m_castStepElapsed; // 当前施法步骤已累计的等待秒数。

        /// <summary>
        /// 构造一条已装配的行为条目。
        /// </summary>
        /// <param name="behaviorID">行为配置 ID。</param>
        /// <param name="trigger">触发器实例。</param>
        /// <param name="action">动作实例。</param>
        /// <param name="cooldown">公共冷却秒数。</param>
        /// <param name="limit">最大触发次数，-1 表示无限制。</param>
        /// <param name="chance">触发概率（0~1，默认 1）。</param>
        /// <exception cref="ArgumentNullException">触发器或动作为空时抛出。</exception>
        public BehaviorEntry(
            int behaviorID,
            ITrigger trigger,
            IAction action,
            float cooldown = 0f,
            int limit = UNLIMITEDTRIGGERCOUNT,
            float chance = 1f)
        {
            m_behaviorID = behaviorID;
            m_trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
            m_action = action ?? throw new ArgumentNullException(nameof(action));
            m_cooldownDuration = Mathf.Max(0f, cooldown);
            m_triggerLimit = limit;
            m_chance = Mathf.Clamp01(chance);

            if (m_trigger is IEventTrigger eventTrigger)
            {
                eventTrigger.CollectSubscribedEvents(m_subscribedEvents);
            }
        }

        /// <summary>获取行为配置 ID。</summary>
        public int BehaviorID => m_behaviorID;

        /// <summary>获取关联的触发器。</summary>
        public ITrigger Trigger => m_trigger;

        /// <summary>获取关联的动作。</summary>
        public IAction Action => m_action;

        /// <summary>获取本行为独立状态槽。</summary>
        public BehaviorState State => m_state;

        /// <summary>获取当前行为是否正在施法时间轴中。</summary>
        public bool IsCasting => m_isCasting;

        /// <summary>获取该行为是否订阅了至少一个战斗事件。</summary>
        public bool IsEventDriven => m_subscribedEvents.Count > 0;

        /// <summary>获取该行为订阅的事件列表。</summary>
        public IReadOnlyList<EGameEvent> SubscribedEvents => m_subscribedEvents;

        /// <summary>
        /// 推进冷却与轮询条件；若满足条件则经统一壳执行动作（或进入施法时间轴）。
        /// </summary>
        /// <param name="unit">所属战斗单位。</param>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void Tick(CombatUnitBase unit, float deltaTime)
        {
            TickTimers(deltaTime);

            if (m_isCasting)
            {
                TickCastTimeline(unit, deltaTime);
                return;
            }

            // 单位处于其他行为的施法中时，由执行壳跳过本行为，防止技能互踩或移动打断施法姿势。
            if (unit.IsCasting)
            {
                return;
            }

            if (!CanAttemptTrigger())
            {
                return;
            }

            if (m_trigger.Check(unit, m_state, deltaTime))
            {
                ExecuteTriggered(unit);
            }
        }

        /// <summary>
        /// 仅推进本行为冷却与内部动作冷却（例如单位正在施法其他技能期间，其余技能仍正常走 CD）。
        /// </summary>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        public void TickCooldownOnly(float deltaTime)
        {
            TickTimers(deltaTime);
        }

        /// <summary>
        /// 响应事件总线直达通知：置位事件触发器闩锁并在满足执行壳条件时立刻评估执行。
        /// </summary>
        /// <param name="gameEvent">发生的战斗事件。</param>
        /// <param name="unit">所属战斗单位。</param>
        public void NotifyEvent(EGameEvent gameEvent, CombatUnitBase unit)
        {
            IEventTrigger eventTrigger = m_trigger as IEventTrigger;
            if (eventTrigger == null)
            {
                return;
            }

            eventTrigger.OnEvent(gameEvent, unit, m_state);

            // OnDeath 事件允许在单位已打死亡标记且未施法时立刻触发（如死亡自爆）。
            if (unit.IsCasting && !ReferenceEquals(unit.ActiveCastBehavior, this))
            {
                return;
            }

            if (!CanAttemptTrigger())
            {
                return;
            }

            if (m_trigger.Check(unit, m_state, 0f))
            {
                ExecuteTriggered(unit);
            }
        }

        /// <summary>
        /// 主动打断当前施法时间轴（为后续控制/打断规则预留入口）。
        /// </summary>
        /// <param name="unit">所属战斗单位。</param>
        public void InterruptCast(CombatUnitBase unit)
        {
            if (!m_isCasting)
            {
                return;
            }

            m_isCasting = false;
            m_castStepIndex = 0;
            m_castStepElapsed = 0f;
            unit.EndCasting(this);
        }

        /// <summary>
        /// 完整重置本行为状态槽与施法进度（供对象池复用）。
        /// </summary>
        public void Reset()
        {
            m_isCasting = false;
            m_castStepIndex = 0;
            m_castStepElapsed = 0f;
            m_state.Reset();
        }

        private void TickTimers(float deltaTime)
        {
            if (m_state.Cooldown > 0f)
            {
                m_state.Cooldown = Mathf.Max(0f, m_state.Cooldown - deltaTime);
            }

            if (m_state.ActionCooldown > 0f)
            {
                m_state.ActionCooldown = Mathf.Max(0f, m_state.ActionCooldown - deltaTime);
            }
        }

        private bool CanAttemptTrigger()
        {
            if (m_state.Cooldown > 0f)
            {
                return false;
            }

            if (m_triggerLimit != UNLIMITEDTRIGGERCOUNT && m_state.TriggeredCount >= m_triggerLimit)
            {
                return false;
            }

            return true;
        }

        private void ExecuteTriggered(CombatUnitBase unit)
        {
            // 最外层统一消费触发器闩锁，确保组合器只读不消费的契约成立。
            m_trigger.Consume(m_state);

            // 统一概率判定（未命中也进入冷却，避免每帧重复抽签）。
            if (m_chance < 1f)
            {
                float roll = unit.Simulation != null ? unit.Simulation.NextRandomFloat() : UnityEngine.Random.value;
                if (roll > m_chance)
                {
                    m_state.Cooldown = m_cooldownDuration;
                    return;
                }
            }

            m_state.TriggeredCount++;
            m_state.Cooldown = m_cooldownDuration;

            // 若动作为带 delay 的时间轴动作，进入 casting 施法态并立刻执行 delay == 0 的前导步骤。
            ITimelineAction timelineAction = m_action as ITimelineAction;
            if (timelineAction != null && timelineAction.HasDelayedSteps)
            {
                StartCastTimeline(unit, timelineAction);
                return;
            }

            m_action.Execute(unit, m_state);
        }

        private void StartCastTimeline(CombatUnitBase unit, ITimelineAction timelineAction)
        {
            m_isCasting = true;
            m_castStepIndex = 0;
            m_castStepElapsed = 0f;
            unit.BeginCasting(this);

            // 立刻执行开头 delay == 0 的步骤（如前摇 cast_display），遇到第一个 delay > 0 步骤即挂起等待。
            AdvanceCastSteps(unit, timelineAction, 0f);
        }

        private void TickCastTimeline(CombatUnitBase unit, float deltaTime)
        {
            ITimelineAction timelineAction = m_action as ITimelineAction;
            if (timelineAction == null)
            {
                InterruptCast(unit);
                return;
            }

            AdvanceCastSteps(unit, timelineAction, deltaTime);
        }

        private void AdvanceCastSteps(CombatUnitBase unit, ITimelineAction timelineAction, float deltaTime)
        {
            IReadOnlyList<BehaviorTimelineStep> steps = timelineAction.Steps;
            float remainingDelta = deltaTime;

            while (m_castStepIndex < steps.Count)
            {
                BehaviorTimelineStep step = steps[m_castStepIndex];
                if (step.Delay > 0f)
                {
                    m_castStepElapsed += remainingDelta;
                    remainingDelta = 0f;
                    if (m_castStepElapsed + 0.00001f < step.Delay)
                    {
                        return;
                    }

                    // 保留超出的残余时间给后续步骤，确保高倍速下时间轴累积无漂移。
                    remainingDelta = Mathf.Max(0f, m_castStepElapsed - step.Delay);
                    m_castStepElapsed = 0f;
                }

                step.Action.Execute(unit, m_state);
                m_castStepIndex++;

                // 若在执行某步期间触发打断或单位死亡停用，停止后续步骤。
                if (!m_isCasting || !unit.IsEnabled)
                {
                    return;
                }
            }

            // 全部步骤执行完毕，退出施法态。
            m_isCasting = false;
            m_castStepIndex = 0;
            m_castStepElapsed = 0f;
            unit.EndCasting(this);
        }
    }
}
