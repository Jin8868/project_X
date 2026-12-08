using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class MonsterConfigTableProvider : IAlloyConfigTable<MonsterConfig>
    {
        private readonly MonsterConfigTable m_table; // Luban 生成的怪物配置表。

        public MonsterConfigTableProvider(MonsterConfigTable table)
        {
            m_table = table;
        }

        /// <summary>
        /// 尝试按怪物 ID 获取怪物配置。
        /// </summary>
        /// <param name="configID">怪物配置的唯一标识。</param>
        /// <param name="config">成功时返回怪物配置。</param>
        /// <returns>找到配置记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out MonsterConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
