namespace Game.UI
{
    /// <summary>
    /// 通用物品/装备详情弹窗的打开模式。
    /// </summary>
    public enum EItemDetailMode
    {
        /// <summary>背包或穿戴位中的已拥有装备（展示真实养成进度及“穿戴/卸下”与“提升装备”按钮）。</summary>
        OwnedEquipment = 0,

        /// <summary>抽奖/恭喜获得弹窗中的只读装备预览（隐藏底部操作按钮）。</summary>
        PreviewEquipment = 1,

        /// <summary>通用道具或货币详情查看（隐藏底部操作按钮，展示持有数与用途说明）。</summary>
        Item = 2,
    }

    /// <summary>
    /// 通用物品/装备详情弹窗入参数据。
    /// </summary>
    public sealed class ItemDetailPopupUIData
    {
        /// <summary>
        /// 获取本次打开的展示模式。
        /// </summary>
        public EItemDetailMode Mode { get; }

        /// <summary>
        /// 获取目标标识：OwnedEquipment 为装备 Uid；PreviewEquipment 为装备配置 ID；Item 为道具配置 ID。
        /// </summary>
        public int TargetID { get; }

        /// <summary>
        /// 构造通用详情弹窗入参。
        /// </summary>
        /// <param name="mode">详情展示模式。</param>
        /// <param name="targetID">目标 Uid 或配置 ID。</param>
        public ItemDetailPopupUIData(EItemDetailMode mode, int targetID)
        {
            Mode = mode;
            TargetID = targetID;
        }

        /// <summary>
        /// 创建“已拥有装备”交互详情入参（用于装备主界面点击槽位或背包格子）。
        /// </summary>
        /// <param name="equipmentUid">装备实例唯一 Uid。</param>
        /// <returns>详情弹窗数据对象。</returns>
        public static ItemDetailPopupUIData ForOwnedEquipment(int equipmentUid)
        {
            return new ItemDetailPopupUIData(EItemDetailMode.OwnedEquipment, equipmentUid);
        }

        /// <summary>
        /// 创建“只读装备预览”详情入参（用于抽奖结果或恭喜获得弹窗点击装备卡）。
        /// </summary>
        /// <param name="equipmentConfigID">装备配置 ID。</param>
        /// <returns>详情弹窗数据对象。</returns>
        public static ItemDetailPopupUIData ForEquipmentPreview(int equipmentConfigID)
        {
            return new ItemDetailPopupUIData(EItemDetailMode.PreviewEquipment, equipmentConfigID);
        }

        /// <summary>
        /// 创建“通用道具/货币”详情入参（用于恭喜获得弹窗或背包点击道具卡）。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>详情弹窗数据对象。</returns>
        public static ItemDetailPopupUIData ForItem(int itemID)
        {
            return new ItemDetailPopupUIData(EItemDetailMode.Item, itemID);
        }
    }
}
