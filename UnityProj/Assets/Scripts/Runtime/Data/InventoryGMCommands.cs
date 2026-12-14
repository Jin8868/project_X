using System;
using System.Collections.Generic;
using System.Globalization;
using AlloyFramework;
using AlloyFramework.Ads;
using AlloyFramework.GM;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Config;
using Game.UI;
using UnityEngine.Scripting;

namespace Game.Data
{
    /// <summary>
    /// 道具与货币调试 GM 命令集合，支持按道具 ID 指定数量发放以及抽卡快捷补给。
    /// </summary>
    [Preserve]
    public sealed class InventoryGMCommands
    {
        private const long QUICKGACHATICKETCOUNT = 10; // 快捷发放盲盒券的默认张数。
        private const long QUICKGEMCOUNT = 1000; // 快捷发放钻石的默认数量。

        private static readonly char[] m_argumentSeparators =
            { ' ', ',', '，', ':', '：', ';', '；', '*', 'x', 'X' }; // 命令行参数分隔符集合。

        /// <summary>
        /// 按“道具ID 数量”格式发放指定道具或货币（支持空格、逗号或冒号分隔，如 1004 10 或 1002,900）。
        /// </summary>
        /// <param name="argsText">包含道具 ID 与数量的参数文本。</param>
        [Preserve]
        [GMCommand("道具/按ID添加(ID 数量)")]
        public void AddItemByIDAndCount(string argsText)
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法发放道具。");
                return;
            }

            if (!TryParseItemArguments(argsText, out int itemID, out long count))
            {
                AlloyDebug.Warning(
                    $"[InventoryGM] 参数格式无效：{argsText}。请输入“道具ID 数量”，" +
                    "例如 1004 10（盲盒券）或 1002 900（钻石）。");
                return;
            }

            if (count <= 0)
            {
                AlloyDebug.Warning($"[InventoryGM] 添加数量必须大于 0，当前输入：{count}。");
                return;
            }

            // 若启动配置已就绪，则校验道具 ID 是否存在于 ItemConfigTable。
            if (GameConfig.IsStartupLoaded && GameConfig.StartupTables != null)
            {
                ItemConfig config = GameConfig.StartupTables.ItemConfigTable.GetOrDefault(itemID);
                if (config == null)
                {
                    AlloyDebug.Warning(
                        $"[InventoryGM] 未找到道具配置 ID={itemID}。" +
                        "常用ID：1001金币 1002钻石 1003强化零件 1004盲盒券 1005体力电池 1006紫装碎片 1007体力。");
                    return;
                }
            }

            AddAndLog(itemID, count);
        }

        /// <summary>
        /// 快捷添加 10 张盲盒抽卡券，便于直接测试券十连抽流程。
        /// </summary>
        [Preserve]
        [GMCommand("道具/快捷+10盲盒券")]
        public void AddQuickGachaTickets()
        {
            AddAndLog(GameDefine.ItemID.GACHATICKET, QUICKGACHATICKETCOUNT);
        }

        /// <summary>
        /// 快捷添加 1000 钻石，便于直接测试钻石十连抽流程。
        /// </summary>
        [Preserve]
        [GMCommand("道具/快捷+1000钻石")]
        public void AddQuickGems()
        {
            AddAndLog(GameDefine.ItemID.GEM, QUICKGEMCOUNT);
        }

        /// <summary>
        /// 快捷发放一套测试装备（含重复紫武、蓝装与绿装）及强化材料，便于直接验收装备养成全流程。
        /// </summary>
        [Preserve]
        [GMCommand("装备/测试发放一套养成装备+材料")]
        public void AddTestEquipmentSet()
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法发放测试装备。");
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            equipmentModel.AddEquipment(10301, 2);
            equipmentModel.AddEquipment(10201, 1);
            equipmentModel.AddEquipment(20201, 1);
            equipmentModel.AddEquipment(30301, 1);
            equipmentModel.AddEquipment(40201, 1);
            equipmentModel.AddEquipment(50101, 2);
            equipmentModel.AddEquipment(60201, 1);
            AddAndLog(GameDefine.ItemID.GOLD, 10000);
            AddAndLog(GameDefine.ItemID.GEARPART, 120);
            AlloyDebug.Log("[InventoryGM] 已发放测试装备（含同名紫电磁炮×2、绿头盔×2）及强化材料。");
        }

        /// <summary>
        /// 按当前装备配置表一键发放全部武器与防具各一件，便于快速体验全武器手感与装备界面。
        /// </summary>
        [Preserve]
        [GMCommand("装备/一键获取所有装备")]
        public void GrantAllEquipments()
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法发放全部装备。");
                return;
            }

            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                AlloyDebug.Warning("[InventoryGM] 配置表尚未加载完成，无法读取全量装备列表。");
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            IReadOnlyList<EquipmentConfig> allEquipments = GameConfig.StartupTables.EquipmentConfigTable.DataList;
            int grantedCount = 0;
            for (int index = 0; index < allEquipments.Count; index++)
            {
                EquipmentConfig config = allEquipments[index];
                if (config == null || config.Id <= 0 || !config.IsOnline)
                {
                    continue;
                }

                if (equipmentModel.AddEquipment(config.Id, 1) > 0)
                {
                    grantedCount++;
                }
            }

            AlloyDebug.Log($"[InventoryGM] 已一键发放配置表中全部装备，共 {grantedCount} 件。");
        }

        /// <summary>
        /// 将当前身上已穿戴的全部紫色装备一键升至 3 阶觉醒，便于直接进局验收紫武 1/2/3 阶机制与全套觉醒特效。
        /// </summary>
        [Preserve]
        [GMCommand("装备/穿戴紫装一键3阶觉醒")]
        public void MaxAscendEquippedPurpleGear()
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法升阶穿戴紫装。");
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            int updatedCount = equipmentModel.MaxAscendEquippedPurpleGearForDebug();
            AlloyDebug.Log(
                updatedCount > 0
                    ? $"[InventoryGM] 已将当前穿戴中的 {updatedCount} 件紫装升至 3 阶觉醒。"
                    : "[InventoryGM] 当前穿戴槽位中没有未满 3 阶的紫色装备（请先穿戴紫武/紫防具）。");
        }

        /// <summary>
        /// 一键发放配置表中全部武器各一件，并自动拉满至各品质最高等级与最高星阶（紫武直接满级 3 阶觉醒）。
        /// </summary>
        [Preserve]
        [GMCommand("装备/一键发放全部满级满阶武器")]
        public void GrantAllMaxLevelWeapons()
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法发放满级武器。");
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            int grantedCount = equipmentModel.GrantAllMaxLevelWeaponsForDebug();
            AlloyDebug.Log($"[InventoryGM] 已一键发放全部满级满阶武器，共 {grantedCount} 把。");
        }

        /// <summary>
        /// 快捷执行紫装碎片 20 合 1（碎片不足时自动补足至 20 片），并弹出通用恭喜获得弹窗。
        /// </summary>
        [Preserve]
        [GMCommand("道具/测试紫装碎片20合1")]
        public void TestPurpleFragmentSynthesis()
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法测试碎片合成。");
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            int cost = inventoryModel.PurpleFragmentSynthesisCost;
            long owned = inventoryModel.GetCount(GameDefine.ItemID.PURPLEFRAGMENT);
            if (owned < cost)
            {
                inventoryModel.AddItem(GameDefine.ItemID.PURPLEFRAGMENT, cost - owned);
            }

            PurpleFragmentSynthesisResult result = inventoryModel.TrySynthesizePurpleFragment();
            if (!result.Succeeded)
            {
                AlloyDebug.Warning($"[InventoryGM] 紫装碎片合成失败：{result.Message}");
                return;
            }

            AlloyDebug.Log($"[InventoryGM] {result.Message}");
            if (UIManager.Instance != null)
            {
                RewardPopupUIData popupData = RewardPopupUIData.CreateSingleEquipment(
                    result.EquipmentID,
                    EEquipmentQuality.Purple,
                    "碎片合成成功",
                    $"消耗 {result.ConsumedFragments} 片紫装碎片");
                UIManager.Instance.OpenAsync(GameUI.RewardPopupUI, popupData).Forget();
            }
        }

        /// <summary>
        /// 打开通用恭喜获得弹窗预览多物品与紫色装备混排展示效果。
        /// </summary>
        [Preserve]
        [GMCommand("界面/预览恭喜获得弹窗")]
        public void PreviewRewardPopup()
        {
            if (UIManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] UIManager 尚未就绪，无法预览恭喜获得弹窗。");
                return;
            }

            List<RewardPopupEntry> entries = new List<RewardPopupEntry>(4)
            {
                new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GOLD, 1200),
                new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GEM, 150),
                new RewardPopupEntry(ERewardDisplayKind.Item, GameDefine.ItemID.GEARPART, 25),
                new RewardPopupEntry(ERewardDisplayKind.Equipment, 10301, 1, true, EEquipmentQuality.Purple),
            };
            RewardPopupUIData popupData = new RewardPopupUIData(entries, "恭喜获得", "测试活动奖励发放");
            UIManager.Instance.OpenAsync(GameUI.RewardPopupUI, popupData).Forget();
        }

        /// <summary>
        /// 立即重置今日幸运转盘的免费次数与看视频抽奖次数，便于反复验收转盘动效与音效。
        /// </summary>
        [Preserve]
        [GMCommand("活动/重置转盘今日次数")]
        public void ResetWheelToday()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<WheelModel>().ResetTodayForDebug();
            AlloyDebug.Log("[InventoryGM] 已重置今日幸运转盘次数（免费 1 次 + 看视频 1 次）。");
        }

        /// <summary>
        /// 将七日签到累计登录天数向前推进 1 天（最高 7 天），便于快速验收 7 天全部奖励。
        /// </summary>
        [Preserve]
        [GMCommand("活动/推进七日签到+1天")]
        public void AdvanceSevenDayLogin()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            int days = ModelManager.Instance.Get<SevenDayModel>().AdvanceOneDayForDebug();
            AlloyDebug.Log($"[InventoryGM] 七日签到已推进至第 {days} 天。");
        }

        /// <summary>
        /// 重置七日签到进度回到第 1 天未领取状态。
        /// </summary>
        [Preserve]
        [GMCommand("活动/重置七日签到")]
        public void ResetSevenDayLogin()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            ModelManager.Instance.Get<SevenDayModel>().ResetForDebug();
            AlloyDebug.Log("[InventoryGM] 七日签到已重置至第 1 天未领取状态。");
        }

        /// <summary>
        /// 切换全局激励视频按钮显示开关，关闭时自动隐藏全项目所有统一视频按钮。
        /// </summary>
        [Preserve]
        [GMCommand("广告/切换全局视频按钮开关")]
        public void ToggleRewardVideoSwitch()
        {
            bool enabled = !AdManager.IsRewardedVideoEnabled;
            AdManager.SetRewardedVideoEnabled(enabled);
            AlloyDebug.Log($"[InventoryGM] 全局激励视频按钮开关已切换为：{(enabled ? "开启" : "关闭（隐藏）")}。");
        }

        private static void AddAndLog(int itemID, long count)
        {
            if (ModelManager.Instance == null)
            {
                AlloyDebug.Warning("[InventoryGM] ModelManager 尚未就绪，无法发放道具。");
                return;
            }

            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();
            if (!inventoryModel.AddItem(itemID, count))
            {
                AlloyDebug.Warning($"[InventoryGM] 发放道具失败：ID={itemID}，Count={count}。");
                return;
            }

            string displayName = inventoryModel.GetDisplayName(itemID);
            long currentCount = inventoryModel.GetCount(itemID);
            AlloyDebug.Log($"[InventoryGM] 已添加 {displayName}({itemID}) +{count}，当前持有：{currentCount}。");
        }

        private static bool TryParseItemArguments(string argsText, out int itemID, out long count)
        {
            itemID = 0;
            count = 0;
            if (string.IsNullOrWhiteSpace(argsText))
            {
                return false;
            }

            string[] parts = argsText.Split(m_argumentSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return false;
            }

            bool parsedID = int.TryParse(
                parts[0].Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out itemID);
            bool parsedCount = long.TryParse(
                parts[1].Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out count);
            return parsedID && parsedCount && itemID > 0;
        }
    }
}
