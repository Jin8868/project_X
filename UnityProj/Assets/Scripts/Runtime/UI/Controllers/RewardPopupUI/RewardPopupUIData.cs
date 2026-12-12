using System.Collections.Generic;
using Game.Config;

namespace Game.UI
{
    /// <summary>
    /// 通用恭喜获得弹窗中单条奖励的展示类型。
    /// </summary>
    public enum ERewardDisplayKind
    {
        /// <summary>货币或基础道具。</summary>
        Item = 0,

        /// <summary>装备实例。</summary>
        Equipment = 1,
    }

    /// <summary>
    /// 通用恭喜获得弹窗中单张奖励卡片的领域展示数据。
    /// </summary>
    public readonly struct RewardPopupEntry
    {
        /// <summary>奖励类型（道具或装备）。</summary>
        public readonly ERewardDisplayKind Kind;

        /// <summary>道具配置 ID 或装备配置 ID。</summary>
        public readonly int TargetID;

        /// <summary>本次获得的数量。</summary>
        public readonly long Count;

        /// <summary>是否显式指定了品质底框（装备默认按自身品质染色）。</summary>
        public readonly bool HasQualityFrame;

        /// <summary>卡片展示品质档位。</summary>
        public readonly EEquipmentQuality Quality;

        /// <summary>可选自定义名称（为空时自动按道具/装备配置解析中文名）。</summary>
        public readonly string CustomName;

        /// <summary>
        /// 构造一条通用奖励展示项。
        /// </summary>
        /// <param name="kind">奖励大类。</param>
        /// <param name="targetID">目标道具或装备 ID。</param>
        /// <param name="count">获得数量。</param>
        /// <param name="hasQualityFrame">是否启用绿/蓝/紫品质底框。</param>
        /// <param name="quality">品质档位。</param>
        /// <param name="customName">可选自定义显示名称。</param>
        public RewardPopupEntry(
            ERewardDisplayKind kind,
            int targetID,
            long count,
            bool hasQualityFrame = false,
            EEquipmentQuality quality = EEquipmentQuality.Green,
            string customName = null)
        {
            Kind = kind;
            TargetID = targetID;
            Count = count > 0 ? count : 1;
            HasQualityFrame = hasQualityFrame;
            Quality = quality;
            CustomName = customName;
        }
    }

    /// <summary>
    /// 打开通用恭喜获得弹窗（RewardPopupUI）时传入的数据参数。
    /// </summary>
    public sealed class RewardPopupUIData
    {
        /// <summary>弹窗顶部标题（默认为“恭喜获得”）。</summary>
        public string Title { get; }

        /// <summary>弹窗副标题或来源说明（可为空）。</summary>
        public string Subtitle { get; }

        /// <summary>确认按钮文案（默认为“收入囊中”）。</summary>
        public string ConfirmLabel { get; }

        /// <summary>需要展示的奖励卡片列表。</summary>
        public IReadOnlyList<RewardPopupEntry> Entries { get; }

        /// <summary>
        /// 构造通用恭喜获得弹窗参数。
        /// </summary>
        /// <param name="entries">奖励条目列表。</param>
        /// <param name="title">顶部标题，留空使用“恭喜获得”。</param>
        /// <param name="subtitle">来源副标题说明。</param>
        /// <param name="confirmLabel">确认按钮文案，留空使用“收入囊中”。</param>
        public RewardPopupUIData(
            IReadOnlyList<RewardPopupEntry> entries,
            string title = "恭喜获得",
            string subtitle = "",
            string confirmLabel = "收入囊中")
        {
            Entries = entries ?? new List<RewardPopupEntry>();
            Title = string.IsNullOrEmpty(title) ? "恭喜获得" : title;
            Subtitle = subtitle ?? string.Empty;
            ConfirmLabel = string.IsNullOrEmpty(confirmLabel) ? "收入囊中" : confirmLabel;
        }

        /// <summary>
        /// 创建展示单件装备奖励的弹窗参数。
        /// </summary>
        /// <param name="equipmentID">装备配置 ID。</param>
        /// <param name="quality">装备品质。</param>
        /// <param name="title">顶部标题。</param>
        /// <param name="subtitle">副标题说明。</param>
        /// <returns>可直接用于 UIManager.OpenAsync 的弹窗参数。</returns>
        public static RewardPopupUIData CreateSingleEquipment(
            int equipmentID,
            EEquipmentQuality quality,
            string title = "恭喜获得",
            string subtitle = "")
        {
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(1)
            {
                new RewardPopupEntry(ERewardDisplayKind.Equipment, equipmentID, 1, true, quality),
            };
            return new RewardPopupUIData(entries, title, subtitle);
        }

        /// <summary>
        /// 创建展示单个道具或货币奖励的弹窗参数。
        /// </summary>
        /// <param name="itemID">道具或货币 ID。</param>
        /// <param name="count">获得数量。</param>
        /// <param name="title">顶部标题。</param>
        /// <param name="subtitle">副标题说明。</param>
        /// <returns>可直接用于 UIManager.OpenAsync 的弹窗参数。</returns>
        public static RewardPopupUIData CreateSingleItem(
            int itemID,
            long count,
            string title = "恭喜获得",
            string subtitle = "")
        {
            bool isPurpleFragment = itemID == GameDefine.ItemID.PURPLEFRAGMENT;
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(1)
            {
                new RewardPopupEntry(
                    ERewardDisplayKind.Item,
                    itemID,
                    count,
                    isPurpleFragment,
                    isPurpleFragment ? EEquipmentQuality.Purple : EEquipmentQuality.Green),
            };
            return new RewardPopupUIData(entries, title, subtitle);
        }

        /// <summary>
        /// 将 Luban 配置的 ItemReward 列表转换为通用恭喜获得弹窗参数。
        /// </summary>
        /// <param name="rewards">Luban 道具奖励列表。</param>
        /// <param name="title">顶部标题。</param>
        /// <param name="subtitle">副标题说明。</param>
        /// <returns>可直接用于 UIManager.OpenAsync 的弹窗参数。</returns>
        public static RewardPopupUIData FromItemRewards(
            IReadOnlyList<ItemReward> rewards,
            string title = "恭喜获得",
            string subtitle = "")
        {
            List<RewardPopupEntry> entries = new List<RewardPopupEntry>();
            if (rewards != null)
            {
                for (int index = 0; index < rewards.Count; index++)
                {
                    ItemReward reward = rewards[index];
                    if (reward == null || reward.ItemId <= 0 || reward.Count <= 0)
                    {
                        continue;
                    }

                    bool isPurpleFragment = reward.ItemId == GameDefine.ItemID.PURPLEFRAGMENT;
                    entries.Add(new RewardPopupEntry(
                        ERewardDisplayKind.Item,
                        reward.ItemId,
                        reward.Count,
                        isPurpleFragment,
                        isPurpleFragment ? EEquipmentQuality.Purple : EEquipmentQuality.Green));
                }
            }

            return new RewardPopupUIData(entries, title, subtitle);
        }
    }
}
