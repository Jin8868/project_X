using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 子弹命中效果组件接口（组合件之一，支持伤害、范围递归、击退与挂 Buff）。
    /// </summary>
    public interface IBulletEffect
    {
        /// <summary>
        /// 获取该效果绑定的特效美术配置 ID（命中/爆炸特效跟效果走，0 表示无特效）。
        /// </summary>
        int ArtID { get; }

        /// <summary>
        /// 在命中或落点触发效果结算（伤害永远走目标 TakeDamage 流水线）。
        /// </summary>
        /// <param name="bullet">触发效果的子弹实例。</param>
        /// <param name="hitTarget">直接命中的目标单位（抛物线落地范围结算时可为 null）。</param>
        /// <param name="impactPoint">命中或落地世界逻辑坐标。</param>
        void Apply(Bullet bullet, CombatUnitBase hitTarget, Vector2 impactPoint);
    }
}
