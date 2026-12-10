using Spine.Unity;

namespace Game.Battle
{
    /// <summary>
    /// 战斗单位受击视觉反馈策略接口（可替换为闪红、闪白 Shader、受击缩放或混合受击表现）。
    /// </summary>
    public interface IUnitHitFeedback
    {
        /// <summary>
        /// 在目标单位受击时触发一次受击视觉反馈。
        /// </summary>
        /// <param name="spine">目标单位的 Spine 骨架动画组件。</param>
        /// <param name="unit">受击的逻辑战斗单位。</param>
        /// <param name="damage">本次最终结算伤害。</param>
        /// <param name="isCrit">本次命中是否为暴击。</param>
        void TriggerHit(SkeletonAnimation spine, CombatUnitBase unit, float damage, bool isCrit);

        /// <summary>
        /// 按战斗时间源缩放后的帧间隔推进受击反馈并逐步还原默认表现。
        /// </summary>
        /// <param name="scaledDeltaTime">受战斗时间缩放的帧间隔（秒）。</param>
        void Tick(float scaledDeltaTime);

        /// <summary>
        /// 在单位视图释放或回收前移除其残留的受击反馈并还原默认状态。
        /// </summary>
        /// <param name="spine">即将释放的 Spine 骨架组件。</param>
        void Remove(SkeletonAnimation spine);

        /// <summary>
        /// 清空全部活跃的受击反馈并还原状态。
        /// </summary>
        void Clear();
    }
}
