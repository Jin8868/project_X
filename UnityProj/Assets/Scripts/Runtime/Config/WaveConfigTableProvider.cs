using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class WaveConfigTableProvider : IAlloyConfigTable<WaveConfig>
    {
        private readonly WaveConfigTable m_table; // Luban 生成的波次配置表。

        public WaveConfigTableProvider(WaveConfigTable table)
        {
            m_table = table;
        }

        /// <summary>
        /// 尝试按波次 ID 获取波次配置。
        /// </summary>
        /// <param name="configID">波次配置的唯一标识。</param>
        /// <param name="config">成功时返回波次配置。</param>
        /// <returns>找到配置记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out WaveConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
