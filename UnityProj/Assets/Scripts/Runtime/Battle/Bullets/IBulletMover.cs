namespace Game.Battle
{
    /// <summary>
    /// 子弹飞行轨迹组件接口（组合件之一，无子弹子类）。
    /// </summary>
    public interface IBulletMover
    {
        /// <summary>
        /// 获取该轨迹是否在飞行过程中执行扫掠线段碰撞检测（抛物线落地结算时返回 false）。
        /// </summary>
        bool UsesCollisionSweep { get; }

        /// <summary>
        /// 获取轨迹自然到达终点时是否触发落地结算（如抛物线炸弹落地触发 AOE）。
        /// </summary>
        bool TriggerImpactOnFinish { get; }

        /// <summary>
        /// 每次从对象池取出启用时重置轨迹状态。
        /// </summary>
        /// <param name="bullet">所属子弹实例。</param>
        void Reset(Bullet bullet);

        /// <summary>
        /// 按步长推进子弹位置与朝向。
        /// </summary>
        /// <param name="bullet">所属子弹实例。</param>
        /// <param name="deltaTime">本步战斗逻辑增量时间（秒）。</param>
        /// <returns>轨迹已结束（超射程、失目标消失或到达落点）时返回 true。</returns>
        bool Move(Bullet bullet, float deltaTime);

        /// <summary>
        /// 归还对象池时清空内部临时状态与引用，防止脏状态残留。
        /// </summary>
        void Clear();
    }
}
