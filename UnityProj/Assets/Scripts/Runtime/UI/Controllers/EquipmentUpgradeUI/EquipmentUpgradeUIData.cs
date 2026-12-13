namespace Game.UI
{
    /// <summary>
    /// 独立提升装备界面入参数据，指定目标装备的实例 Uid。
    /// </summary>
    public sealed class EquipmentUpgradeUIData
    {
        /// <summary>
        /// 获取目标装备在背包中的唯一实例 Uid。
        /// </summary>
        public int EquipmentUid { get; }

        /// <summary>
        /// 构造提升装备界面入参。
        /// </summary>
        /// <param name="equipmentUid">装备实例 Uid。</param>
        public EquipmentUpgradeUIData(int equipmentUid)
        {
            EquipmentUid = equipmentUid;
        }
    }
}
