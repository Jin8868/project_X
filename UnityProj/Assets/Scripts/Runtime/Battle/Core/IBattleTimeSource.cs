using System;

namespace Game.Battle
{
    /// <summary>
    /// 战斗统一时间源接口，调度器、动画、补间、音频与定时器均从该单一时间源读取倍速与时间推进。
    /// </summary>
    public interface IBattleTimeSource
    {
        /// <summary>
        /// 当实际生效的时间倍率发生变化时触发（暂停时为 0，正常/倍速时为对应倍率）。
        /// </summary>
        event Action<float> EffectiveTimeScaleChanged;

        /// <summary>
        /// 获取当前设定的倍速值。
        /// </summary>
        float CurrentSpeed { get; }

        /// <summary>
        /// 获取当前时间源是否处于暂停冻结状态。
        /// </summary>
        bool IsPaused { get; }

        /// <summary>
        /// 获取当前实际生效的时间倍率（暂停时为 0，否则等于 CurrentSpeed）。
        /// </summary>
        float EffectiveTimeScale { get; }

        /// <summary>
        /// 获取累计推进的战斗逻辑总时长（秒）。
        /// </summary>
        float TotalBattleTime { get; }

        /// <summary>
        /// 推进一帧原始时间并返回缩放后的战斗增量时间。
        /// </summary>
        /// <param name="rawDeltaTime">引擎原始帧间隔。</param>
        /// <returns>应用暂停与倍速后的战斗增量时间。</returns>
        float Advance(float rawDeltaTime);
    }
}
