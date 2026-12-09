namespace Game.Battle
{
    /// <summary>
    /// 属性修正合成提供者接口（为后续 Buff 系统预留扩展口）。
    /// </summary>
    public interface IAttrModifierProvider
    {
        /// <summary>
        /// 获取指定属性的加值修正总量。
        /// </summary>
        /// <param name="attrType">目标属性类型。</param>
        /// <returns>加值修正（可正可负）。</returns>
        float GetAdditiveBonus(EAttrType attrType);

        /// <summary>
        /// 获取指定属性的累乘总倍率因子（1 表示无乘算修正；多条 Buff 间互相累乘，同 Buff 层数线性增量）。
        /// </summary>
        /// <param name="attrType">目标属性类型。</param>
        /// <returns>最终乘算总因子（大于等于 0）。</returns>
        float GetMultiplierFactor(EAttrType attrType);
    }

    /// <summary>
    /// 受击伤害修正接口（为后续 Buff 护盾/减伤/易伤系统预留扩展口）。
    /// </summary>
    public interface IDamageModifier
    {
        /// <summary>
        /// 在扣除血量前修正本次伤害值。
        /// </summary>
        /// <param name="target">受击单位。</param>
        /// <param name="attacker">攻击来源单位（环境伤害时可为空）。</param>
        /// <param name="damage">当前待结算伤害。</param>
        /// <returns>修正后的伤害值。</returns>
        float ModifyIncomingDamage(CombatUnitBase target, CombatUnitBase attacker, float damage);
    }

    /// <summary>
    /// 玩家武器预留接口（支持自定义武器扩展，默认武器直接走 WeaponConfig）。
    /// </summary>
    public interface IWeapon
    {
        /// <summary>获取武器默认子弹配置 ID。</summary>
        int DefaultBulletID { get; }

        /// <summary>获取武器基础攻击倍率。</summary>
        float DamageMultiplier { get; }
    }
}
