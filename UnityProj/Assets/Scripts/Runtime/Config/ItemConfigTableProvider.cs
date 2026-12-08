using AlloyFramework;
using Game.Config;

namespace Game
{
    internal sealed class ItemConfigTableProvider : IAlloyConfigTable<ItemConfig>
    {
        private readonly ItemConfigTable m_table; // Luban 生成的道具配置表。

        public ItemConfigTableProvider(ItemConfigTable table)
        {
            m_table = table;
        }

        /// <summary>
        /// 尝试按道具 ID 获取道具配置。
        /// </summary>
        /// <param name="configID">道具配置的唯一标识。</param>
        /// <param name="config">成功时返回道具配置。</param>
        /// <returns>找到配置记录时返回 true，否则返回 false。</returns>
        public bool TryGet(int configID, out ItemConfig config)
        {
            config = m_table.GetOrDefault(configID);
            return config != null;
        }
    }
}
