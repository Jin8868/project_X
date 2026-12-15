using System;

namespace Game.RedDot
{
    /// <summary>
    /// 红点视图不透明句柄：由 CreateRedDotView 返回并在 DeleteRedDotView 时传回，业务层不直接接触内部视图对象与资源句柄。
    /// </summary>
    public readonly struct RedDotViewHandle : IEquatable<RedDotViewHandle>
    {
        /// <summary>
        /// 无效的空红点视图句柄。
        /// </summary>
        public static readonly RedDotViewHandle Invalid = default;

        private readonly int m_id; // 视图管理器分配的全局唯一递增标识（0 表示无效）。
        private readonly string m_path; // 绑定的红点路径只读快照。
        private readonly ERedDotStyle m_style; // 使用的红点样式只读快照。

        /// <summary>
        /// 构造一个有效的红点视图句柄（仅由 RedDotViewManager 内部创建）。
        /// </summary>
        /// <param name="id">视图唯一标识。</param>
        /// <param name="path">绑定的红点路径。</param>
        /// <param name="style">通用红点样式枚举。</param>
        internal RedDotViewHandle(int id, string path, ERedDotStyle style)
        {
            m_id = id;
            m_path = path ?? string.Empty;
            m_style = style;
        }

        /// <summary>
        /// 获取当前句柄内部唯一标识（0 表示无效句柄）。
        /// </summary>
        internal int Id => m_id;

        /// <summary>
        /// 获取当前句柄是否有效（不代表底层视图尚未被删除，重复删除仍安全幂等）。
        /// </summary>
        public bool IsValid => m_id > 0;

        /// <summary>
        /// 获取当前句柄关联的红点路径。
        /// </summary>
        public string Path => m_path ?? string.Empty;

        /// <summary>
        /// 获取当前句柄关联的红点样式枚举。
        /// </summary>
        public ERedDotStyle Style => m_style;

        /// <summary>
        /// 判断两个红点视图句柄是否指向同一视图实例。
        /// </summary>
        /// <param name="other">待比较的另一句柄。</param>
        /// <returns>标识一致时返回 true。</returns>
        public bool Equals(RedDotViewHandle other)
        {
            return m_id == other.m_id;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return obj is RedDotViewHandle other && Equals(other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return m_id;
        }

        /// <summary>
        /// 判断两个红点视图句柄是否相等。
        /// </summary>
        /// <param name="left">左侧句柄。</param>
        /// <param name="right">右侧句柄。</param>
        /// <returns>相等时返回 true。</returns>
        public static bool operator ==(RedDotViewHandle left, RedDotViewHandle right)
        {
            return left.m_id == right.m_id;
        }

        /// <summary>
        /// 判断两个红点视图句柄是否不等。
        /// </summary>
        /// <param name="left">左侧句柄。</param>
        /// <param name="right">右侧句柄。</param>
        /// <returns>不等时返回 true。</returns>
        public static bool operator !=(RedDotViewHandle left, RedDotViewHandle right)
        {
            return left.m_id != right.m_id;
        }
    }
}
