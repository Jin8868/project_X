namespace Game.Battle
{
    /// <summary>
    /// 当前波次战斗结束的原因。
    /// </summary>
    public enum EBattleWaveEndReason
    {
        /// <summary>当前波次尚未结束。</summary>
        None,

        /// <summary>当前波次怪物已全部消灭。</summary>
        WaveCleared,

        /// <summary>战斗失败导致波次提前结束。</summary>
        Defeat,
    }
}
