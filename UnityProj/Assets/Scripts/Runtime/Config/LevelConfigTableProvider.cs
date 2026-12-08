using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class LevelConfigTableProvider : IAlloyConfigTable<LevelConfig>
    {
        private readonly LevelConfigTable m_table; // Luban 生成的关卡配置表。

        public LevelConfigTableProvider(LevelConfigTable table)
        {
            m_table = table;
        }

        /// <summary>
        /// 尝试按关卡 ID 获取关卡配置。
        /// </summary>
        /// <param name="configID">关卡配置的唯一标识。</param>
        /// <param name="config">成功时返回关卡配置。</param>
        /// <returns>找到配置记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out LevelConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
