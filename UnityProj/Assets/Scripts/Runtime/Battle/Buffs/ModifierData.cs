using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// Buff 修正唯一形态三元组：(attr, op, value)，不设额外 mod 类型词。
    /// </summary>
    public readonly struct ModifierData
    {
        /// <summary>
        /// 构造一条不可变属性修正数据。
        /// </summary>
        /// <param name="attr">目标属性枚举。</param>
        /// <param name="op">运算类型（Add 加算 / Mul 乘算）。</param>
        /// <param name="value">修正数值。</param>
        public ModifierData(EBuffAttr attr, EBuffModifierOp op, float value)
        {
            Attr = attr;
            Op = op;
            Value = value;
        }

        /// <summary>获取目标属性枚举。</summary>
        public EBuffAttr Attr { get; }

        /// <summary>获取修正运算类型。</summary>
        public EBuffModifierOp Op { get; }

        /// <summary>获取单层修正值。</summary>
        public float Value { get; }
    }
}
