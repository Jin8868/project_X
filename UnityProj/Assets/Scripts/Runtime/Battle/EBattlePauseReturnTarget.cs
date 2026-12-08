namespace Game.Battle
{
    /// <summary>
    /// 暂停结束后需要恢复返回的目标战斗状态。
    /// </summary>
    public enum EBattlePauseReturnTarget
    {
        /// <summary>无恢复目标。</summary>
        None,

        /// <summary>恢复回波次倒计时状态。</summary>
        WaveCountdown,

        /// <summary>恢复回波次战斗状态。</summary>
        WaveFight,
    }
}
