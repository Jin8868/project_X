namespace Game.Battle
{
    /// <summary>
    /// 战斗单位核心属性类型枚举。
    /// </summary>
    public enum EAttrType
    {
        /// <summary>最大生命值。</summary>
        MaxHp = 0,

        /// <summary>攻击力。</summary>
        Atk = 1,

        /// <summary>攻击速度（次/秒）。</summary>
        AttackSpeed = 2,

        /// <summary>防御力。</summary>
        Defense = 3,

        /// <summary>移动速度（单位/秒）。</summary>
        MoveSpeed = 4,

        /// <summary>暴击率（0~1，默认 0）。</summary>
        CritRate = 5,

        /// <summary>暴击伤害倍率（默认 1.5）。</summary>
        CritDamage = 6,
    }
}
