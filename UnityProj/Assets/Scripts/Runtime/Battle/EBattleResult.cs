namespace Game.Battle
{
    /// <summary>
    /// 关卡战斗的最终结算结果。
    /// </summary>
    public enum EBattleResult
    {
        /// <summary>尚未产生战斗结果。</summary>
        None,

        /// <summary>通关胜利。</summary>
        Victory,

        /// <summary>防守失败。</summary>
        Defeat,

        /// <summary>流程异常中断或主动退出。</summary>
        Aborted,
    }
}
