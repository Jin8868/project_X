namespace Game.Battle
{
    /// <summary>
    /// 子弹命中判定策略接口（组合件之一，负责单体回收与穿透计数，与 OnDisable 分离）。
    /// </summary>
    public interface IBulletHitType
    {
        /// <summary>
        /// 获取单帧内允许连续穿透结算的最大上限（用于防止异常死循环）。
        /// </summary>
        int MaxHitsPerStep { get; }

        /// <summary>
        /// 判断当前子弹是否允许命中指定目标（如穿透弹跳过已命中过的同一目标）。
        /// </summary>
        /// <param name="target">候选受击单位。</param>
        /// <returns>允许命中返回 true。</returns>
        bool CanHit(CombatUnitBase target);

        /// <summary>
        /// 记录一次命中并判断子弹是否达到回收条件。
        /// </summary>
        /// <param name="target">本次命中的目标单位。</param>
        /// <returns>应标记回收返回 true，穿透后继续飞行返回 false。</returns>
        bool RegisterHitAndShouldRecycle(CombatUnitBase target);

        /// <summary>
        /// 启用与归还对象池时清空已命中记录和穿透计数。
        /// </summary>
        void Reset();
    }
}
