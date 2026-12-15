namespace Game.RedDot
{
    /// <summary>
    /// 通用红点视觉样式枚举，每种样式对应 Assets/Res/Prefabs/UIWidgets/Common/RedDot/ 下的独立预制体。
    /// </summary>
    public enum ERedDotStyle
    {
        /// <summary>纯小红点样式（RedDot_Dot）。</summary>
        Dot = 0,

        /// <summary>红底感叹号样式（RedDot_Exclamation）。</summary>
        Exclamation = 1,

        /// <summary>红底数字角标样式（RedDot_Number，超出 99 显示 99+）。</summary>
        Number = 2,

        /// <summary>红底 NEW 角标样式（RedDot_New）。</summary>
        New = 3,
    }
}
