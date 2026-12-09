using System;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 独立于全局 Time.timeScale 的战斗逻辑时钟，支持玩家 1~3 倍速、GM 最高 8 倍速与暂停冻结。
    /// </summary>
    public sealed class BattleClock : IBattleTimeSource
    {
        /// <summary>战斗允许的最低倍速。</summary>
        public const float MINBATTLESPEED = 1f;

        /// <summary>战斗默认倍速。</summary>
        public const float DEFAULTBATTLESPEED = 1f;

        /// <summary>常规玩家可切换的最高倍速。</summary>
        public const float MAXPLAYERBATTLESPEED = 3f;

        /// <summary>GM 调试允许设置的最高倍速。</summary>
        public const float MAXGMBATTLESPEED = 8f;

        /// <summary>单帧原始帧间隔上限，防止切后台卡顿产生巨型时间跳跃。</summary>
        public const float MAXRAWFRAMEDELTA = 0.1f;

        /// <summary>高倍速下的单次战斗逻辑子步长上限，避免 8 倍速穿墙或漏刷怪。</summary>
        public const float MAXSIMULATIONSTEP = 0.05f;

        // 常规玩家倍速档位循环表。
        private static readonly float[] m_playerSpeedPresets =
        {
            1f,
            2f,
            3f,
        };

        private float m_currentSpeed = DEFAULTBATTLESPEED; // 当前设定的战斗倍速。
        private bool m_isPaused = true; // 战斗时钟是否处于冻结状态。
        private float m_lastEffectiveTimeScale; // 上一次对外通知的有效倍速，用于去重通知。

        /// <summary>
        /// 当设定的战斗倍速档位发生变化时触发（参数为新的设定倍速）。
        /// </summary>
        public event Action<float> SpeedChanged;

        /// <summary>
        /// 当实际生效的战斗倍速变化时触发（暂停/结算时为 0，战斗中为当前设定倍速；供 Spine 等表现层同步）。
        /// </summary>
        public event Action<float> EffectiveTimeScaleChanged;

        /// <summary>
        /// 获取当前设定的战斗倍速（不受暂停影响）。
        /// </summary>
        public float CurrentSpeed => m_currentSpeed;

        /// <summary>
        /// 获取战斗时钟当前是否被冻结。
        /// </summary>
        public bool IsPaused => m_isPaused;

        /// <summary>
        /// 获取当前实际生效的战斗时间倍率（冻结时为 0，否则为 CurrentSpeed）。
        /// </summary>
        public float EffectiveTimeScale => m_isPaused ? 0f : m_currentSpeed;

        /// <summary>
        /// 获取本局累计经过的战斗逻辑总时长（秒）。
        /// </summary>
        public float TotalBattleTime { get; private set; }

        /// <summary>
        /// 设置常规玩家倍速，自动限制在 1~3 倍速范围内。
        /// </summary>
        /// <param name="speed">目标倍速。</param>
        /// <returns>实际生效的设定倍速。</returns>
        public float SetPlayerSpeed(float speed)
        {
            return ApplySpeed(Mathf.Clamp(speed, MINBATTLESPEED, MAXPLAYERBATTLESPEED));
        }

        /// <summary>
        /// 按 1x -> 2x -> 3x -> 1x 顺序循环切换常规玩家倍速。
        /// </summary>
        /// <returns>切换后的设定倍速。</returns>
        public float CyclePlayerSpeed()
        {
            for (int index = 0; index < m_playerSpeedPresets.Length; index++)
            {
                if (m_currentSpeed < m_playerSpeedPresets[index] - 0.01f)
                {
                    return ApplySpeed(m_playerSpeedPresets[index]);
                }
            }

            return ApplySpeed(m_playerSpeedPresets[0]);
        }

        /// <summary>
        /// 通过 GM 接口设置战斗倍速，最高支持 8 倍速。
        /// </summary>
        /// <param name="speed">目标 GM 倍速（范围 1~8）。</param>
        /// <returns>实际生效的设定倍速。</returns>
        public float SetGMSpeed(float speed)
        {
            return ApplySpeed(Mathf.Clamp(speed, MINBATTLESPEED, MAXGMBATTLESPEED));
        }

        /// <summary>
        /// 冻结或恢复战斗时钟（由状态机根据当前状态自动切换）。
        /// </summary>
        /// <param name="paused">true 表示冻结时钟，false 表示按当前倍速推进。</param>
        public void SetPaused(bool paused)
        {
            if (m_isPaused == paused)
            {
                return;
            }

            m_isPaused = paused;
            NotifyEffectiveTimeScaleIfChanged();
        }

        /// <summary>
        /// 根据原始帧间隔推进一帧战斗逻辑时钟并返回缩放后的战斗增量时间。
        /// </summary>
        /// <param name="rawDeltaTime">引擎本帧原始 deltaTime。</param>
        /// <returns>应用暂停与倍速后的战斗 deltaTime。</returns>
        public float Advance(float rawDeltaTime)
        {
            if (m_isPaused || rawDeltaTime <= 0f)
            {
                return 0f;
            }

            // 钳制单帧原始时间后再乘以战斗倍速，避免切后台卡顿产生巨幅跳帧。
            float clampedRaw = Mathf.Min(rawDeltaTime, MAXRAWFRAMEDELTA);
            float battleDeltaTime = clampedRaw * m_currentSpeed;
            TotalBattleTime += battleDeltaTime;
            return battleDeltaTime;
        }

        /// <summary>
        /// 计算当前帧战斗增量时间需要拆分的安全逻辑子步数，确保高倍速（如 8 倍速）单步不超限。
        /// </summary>
        /// <param name="battleDeltaTime">本帧缩放后的战斗增量时间。</param>
        /// <returns>子步数（无时间推进时返回 0，否则至少返回 1）。</returns>
        public int ComputeSubStepCount(float battleDeltaTime)
        {
            if (battleDeltaTime <= 0f)
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.CeilToInt(battleDeltaTime / MAXSIMULATIONSTEP));
        }

        /// <summary>
        /// 为新一局关卡重置战斗时钟状态。
        /// </summary>
        /// <param name="keepCurrentSpeed">是否保留玩家上局选择的倍速。</param>
        public void ResetForNewSession(bool keepCurrentSpeed = true)
        {
            TotalBattleTime = 0f;
            m_isPaused = true;
            if (!keepCurrentSpeed)
            {
                ApplySpeed(DEFAULTBATTLESPEED);
            }

            NotifyEffectiveTimeScaleIfChanged();
        }

        /// <summary>
        /// 释放事件订阅并恢复初始时钟状态。
        /// </summary>
        public void Clear()
        {
            TotalBattleTime = 0f;
            m_isPaused = true;
            m_lastEffectiveTimeScale = 0f;
            SpeedChanged = null;
            EffectiveTimeScaleChanged = null;
        }

        private float ApplySpeed(float targetSpeed)
        {
            if (Mathf.Approximately(m_currentSpeed, targetSpeed))
            {
                return m_currentSpeed;
            }

            m_currentSpeed = targetSpeed;
            SpeedChanged?.Invoke(m_currentSpeed);
            NotifyEffectiveTimeScaleIfChanged();
            return m_currentSpeed;
        }

        private void NotifyEffectiveTimeScaleIfChanged()
        {
            float currentEffective = EffectiveTimeScale;
            if (Mathf.Approximately(m_lastEffectiveTimeScale, currentEffective))
            {
                return;
            }

            m_lastEffectiveTimeScale = currentEffective;
            EffectiveTimeScaleChanged?.Invoke(currentEffective);
        }
    }
}
