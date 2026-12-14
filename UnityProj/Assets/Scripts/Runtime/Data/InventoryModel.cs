using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 紫装碎片 20 合 1 合成操作的结算结果。
    /// </summary>
    public readonly struct PurpleFragmentSynthesisResult
    {
        /// <summary>是否合成成功。</summary>
        public readonly bool Succeeded;

        /// <summary>合成产出的紫色装备配置 ID（失败时为 0）。</summary>
        public readonly int EquipmentID;

        /// <summary>合成产出的紫色装备中文名称。</summary>
        public readonly string EquipmentName;

        /// <summary>本次消耗的紫装碎片数量。</summary>
        public readonly int ConsumedFragments;

        /// <summary>面向界面的结果反馈文案。</summary>
        public readonly string Message;

        /// <summary>
        /// 构造紫装碎片合成结果。
        /// </summary>
        /// <param name="succeeded">是否合成成功。</param>
        /// <param name="equipmentID">合成得到的紫色装备配置 ID。</param>
        /// <param name="equipmentName">紫色装备中文展示名。</param>
        /// <param name="consumedFragments">消耗碎片数量。</param>
        /// <param name="message">结果提示文案。</param>
        public PurpleFragmentSynthesisResult(
            bool succeeded,
            int equipmentID,
            string equipmentName,
            int consumedFragments,
            string message)
        {
            Succeeded = succeeded;
            EquipmentID = equipmentID;
            EquipmentName = equipmentName;
            ConsumedFragments = consumedFragments;
            Message = message;
        }
    }

    /// <summary>
    /// 货币与道具背包模型，统一管理全部货币、基础消耗品增删查及紫装碎片 20 合 1 合成。
    /// </summary>
    public sealed class InventoryModel : ModelBase
    {
        private const int DEFAULTPURPLEFRAGMENTCOST = 20; // 平衡配置缺失时的默认紫装碎片合成数量。

        private readonly Random m_random = new Random(); // 紫装碎片随机合成使用的随机源。
        private readonly List<EquipmentConfig> m_purpleEquipmentBuffer =
            new List<EquipmentConfig>(); // 紫装候选筛选复用缓冲。

        /// <summary>
        /// 任意货币或道具数量发生变化时触发（参数：道具 ID、变化前数量、变化后数量）。
        /// </summary>
        public event Action<int, long, long> ItemChanged;

        /// <summary>
        /// 获取合成 1 件随机紫色装备所需的紫装碎片数量。
        /// </summary>
        public int PurpleFragmentSynthesisCost
        {
            get
            {
                GameBalanceConfig balance = ResolveBalanceConfig();
                return balance != null && balance.PurpleFragmentCost > 0
                    ? balance.PurpleFragmentCost
                    : DEFAULTPURPLEFRAGMENTCOST;
            }
        }

        /// <summary>
        /// 获取当前紫装碎片数量是否已满足合成 1 件随机紫色装备的条件。
        /// </summary>
        public bool CanSynthesizePurpleFragment =>
            HasEnough(GameDefine.ItemID.PURPLEFRAGMENT, PurpleFragmentSynthesisCost);

        /// <summary>
        /// 获取指定货币或道具的当前持有数量（传入体力 ID 时自动桥接至 StaminaModel）。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>当前持有数量。</returns>
        public long GetCount(int itemID)
        {
            if (itemID == GameDefine.ItemID.STAMINA)
            {
                return ModelManager.Instance.Get<StaminaModel>().CurrentStamina;
            }

            return ModelManager.Instance.Get<PlayerSaveModel>().GetStoredItemCount(itemID);
        }

        /// <summary>
        /// 检查指定货币或道具是否满足所需数量。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <param name="requiredCount">所需数量。</param>
        /// <returns>持有数量大于等于所需数量时返回 true。</returns>
        public bool HasEnough(int itemID, long requiredCount)
        {
            if (requiredCount <= 0)
            {
                return true;
            }

            return GetCount(itemID) >= requiredCount;
        }

        /// <summary>
        /// 增加指定货币或道具数量并触发变更事件与存档写入。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <param name="deltaCount">增加的正数数量。</param>
        /// <returns>成功发放时返回 true。</returns>
        public bool AddItem(int itemID, long deltaCount)
        {
            if (deltaCount <= 0)
            {
                return false;
            }

            if (itemID == GameDefine.ItemID.STAMINA)
            {
                StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
                long beforeStamina = staminaModel.CurrentStamina;
                staminaModel.AddStamina((int)Math.Min(deltaCount, int.MaxValue), true);
                long afterStamina = staminaModel.CurrentStamina;
                if (afterStamina != beforeStamina)
                {
                    ItemChanged?.Invoke(itemID, beforeStamina, afterStamina);
                }

                return true;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            long before = saveModel.GetStoredItemCount(itemID);
            long after = before + deltaCount;
            saveModel.SetStoredItemCount(itemID, after);
            saveModel.RequestSave();
            ItemChanged?.Invoke(itemID, before, after);
            return true;
        }

        /// <summary>
        /// 尝试扣除指定数量的货币或道具。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <param name="costCount">需要扣除的数量。</param>
        /// <returns>余额充足并扣除成功时返回 true，否则返回 false。</returns>
        public bool TryConsume(int itemID, long costCount)
        {
            if (costCount <= 0)
            {
                return true;
            }

            if (itemID == GameDefine.ItemID.STAMINA)
            {
                StaminaModel staminaModel = ModelManager.Instance.Get<StaminaModel>();
                long beforeStamina = staminaModel.CurrentStamina;
                if (!staminaModel.TryConsume((int)Math.Min(costCount, int.MaxValue)))
                {
                    return false;
                }

                ItemChanged?.Invoke(itemID, beforeStamina, staminaModel.CurrentStamina);
                return true;
            }

            PlayerSaveModel saveModel = ModelManager.Instance.Get<PlayerSaveModel>();
            long before = saveModel.GetStoredItemCount(itemID);
            if (before < costCount)
            {
                return false;
            }

            long after = before - costCount;
            saveModel.SetStoredItemCount(itemID, after);
            saveModel.RequestSave();
            ItemChanged?.Invoke(itemID, before, after);
            return true;
        }

        /// <summary>
        /// 消耗配置数量的紫装碎片（默认 20 片），随机合成 1 件紫色装备并落盘存档。
        /// </summary>
        /// <returns>包含合成结果与产出紫色装备信息的只读结构体。</returns>
        public PurpleFragmentSynthesisResult TrySynthesizePurpleFragment()
        {
            int requiredCost = PurpleFragmentSynthesisCost;
            long owned = GetCount(GameDefine.ItemID.PURPLEFRAGMENT);
            if (owned < requiredCost)
            {
                return new PurpleFragmentSynthesisResult(
                    false,
                    0,
                    string.Empty,
                    0,
                    $"紫装碎片不足（当前 {owned}/{requiredCost}）");
            }

            // 收集配置表中全部紫色品质装备作为等权随机池。
            CollectPurpleEquipments(m_purpleEquipmentBuffer);
            if (m_purpleEquipmentBuffer.Count == 0)
            {
                return new PurpleFragmentSynthesisResult(
                    false,
                    0,
                    string.Empty,
                    0,
                    "装备配置未就绪，暂时无法合成紫装");
            }

            if (!TryConsume(GameDefine.ItemID.PURPLEFRAGMENT, requiredCost))
            {
                return new PurpleFragmentSynthesisResult(
                    false,
                    0,
                    string.Empty,
                    0,
                    "扣除紫装碎片失败");
            }

            int pickIndex = m_random.Next(m_purpleEquipmentBuffer.Count);
            EquipmentConfig chosen = m_purpleEquipmentBuffer[pickIndex];
            ModelManager.Instance.Get<EquipmentModel>().AddEquipment(chosen.Id, 1);

            string equipmentName = GetEquipmentDisplayName(chosen.Id);
            return new PurpleFragmentSynthesisResult(
                true,
                chosen.Id,
                equipmentName,
                requiredCost,
                $"成功合成紫色装备：{equipmentName}");
        }

        /// <summary>
        /// 获取指定道具配置的图标地址；若配置不存在则返回空字符串。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>YooAsset 精灵资源地址。</returns>
        public string GetIconPath(int itemID)
        {
            ItemConfig config = GetItemConfig(itemID);
            return config != null ? config.IconPath : string.Empty;
        }

        /// <summary>
        /// 获取道具的中文显示名称。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>适合界面展示的名称文本。</returns>
        public string GetDisplayName(int itemID)
        {
            switch (itemID)
            {
                case GameDefine.ItemID.GOLD:
                    return "金币";
                case GameDefine.ItemID.GEM:
                    return "钻石";
                case GameDefine.ItemID.GEARPART:
                    return "强化零件";
                case GameDefine.ItemID.GACHATICKET:
                    return "盲盒券";
                case GameDefine.ItemID.STAMINABATTERY:
                    return "体力电池";
                case GameDefine.ItemID.PURPLEFRAGMENT:
                    return "紫装碎片";
                case GameDefine.ItemID.STAMINA:
                    return "体力";
                default:
                    ItemConfig config = GetItemConfig(itemID);
                    return config != null && !string.IsNullOrEmpty(config.NameKey) ? config.NameKey : $"道具{itemID}";
            }
        }

        /// <summary>
        /// 获取装备的中文显示名称。
        /// </summary>
        /// <param name="equipmentID">装备配置 ID。</param>
        /// <returns>适合弹窗与装备界面展示的中文名称。</returns>
        public string GetEquipmentDisplayName(int equipmentID)
        {
            switch (equipmentID)
            {
                case 10101: return "玩具水枪";
                case 10102: return "弹弓连发枪";
                case 10201: return "泡泡枪";
                case 10202: return "积木精准步枪";
                case 10203: return "冰霜十字弓";
                case 10301: return "电磁脉冲炮";
                case 10302: return "烈焰榴弹炮";
                case 10303: return "寒霜水晶炮";
                case 20101: return "发条手套";
                case 20201: return "战术手套";
                case 20301: return "雷电手套";
                case 30101: return "五号电池";
                case 30201: return "聚能电池";
                case 30301: return "核能电池";
                case 40101: return "帆布背心";
                case 40201: return "防弹背心";
                case 40301: return "合金战甲";
                case 50101: return "塑料头盔";
                case 50201: return "防爆头盔";
                case 50301: return "星际头盔";
                case 60101: return "发条弹簧";
                case 60201: return "液压弹簧";
                case 60301: return "超导弹簧";
                default:
                    EquipmentConfig config = GetEquipmentConfig(equipmentID);
                    return config != null && !string.IsNullOrEmpty(config.NameKey)
                        ? config.NameKey
                        : $"装备{equipmentID}";
            }
        }

        /// <summary>
        /// 获取指定装备配置的品质档位；若配置缺失则默认返回绿色品质。
        /// </summary>
        /// <param name="equipmentID">装备配置 ID。</param>
        /// <returns>装备品质枚举。</returns>
        public EEquipmentQuality GetEquipmentQuality(int equipmentID)
        {
            EquipmentConfig config = GetEquipmentConfig(equipmentID);
            return config != null ? config.Quality : EEquipmentQuality.Green;
        }

        /// <summary>
        /// 获取道具的中文功能描述文案（供通用物品详情弹窗展示）。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>面向玩家展示的功能描述。</returns>
        public string GetItemDescription(int itemID)
        {
            switch (itemID)
            {
                case GameDefine.ItemID.GOLD:
                    return "玩具房通用货币，用于装备强化、升阶突破以及各项成长养成。";
                case GameDefine.ItemID.GEM:
                    return "珍稀高级货币，可用于开启玩具盲盒、补充体力以及兑换补给礼包。";
                case GameDefine.ItemID.GEARPART:
                    return "精密玩具强化零件，是提升装备等级与完成升阶突破的核心材料。";
                case GameDefine.ItemID.GACHATICKET:
                    return "玩具盲盒抽奖凭证，消耗 1 张即可开启一次盲盒，抽取强力装备与碎片。";
                case GameDefine.ItemID.STAMINABATTERY:
                    return "高能备用电池，可在体力不足时迅速恢复体力，继续挑战更多关卡。";
                case GameDefine.ItemID.PURPLEFRAGMENT:
                    return $"蕴含史诗能量的神秘碎片，集齐 {PurpleFragmentSynthesisCost} 片可直接合成随机史诗装备。";
                case GameDefine.ItemID.STAMINA:
                    return "进入战斗关卡所需的行动体力，随时间自动恢复，也可通过补给补充。";
                default:
                    return "可在玩具房冒险与养成中使用的实用道具。";
            }
        }

        /// <summary>
        /// 获取道具的简短获取途径说明文案。
        /// </summary>
        /// <param name="itemID">道具或货币配置 ID。</param>
        /// <returns>来源提示文案。</returns>
        public string GetSourceTip(int itemID)
        {
            switch (itemID)
            {
                case GameDefine.ItemID.GEARPART:
                    return "通关关卡、每日转盘与分解装备可获得强化零件";
                case GameDefine.ItemID.PURPLEFRAGMENT:
                    return $"集齐{PurpleFragmentSynthesisCost}片紫装碎片可合成随机紫色装备";
                case GameDefine.ItemID.STAMINABATTERY:
                    return "7天登录与转盘可获得体力电池，每颗恢复10点体力";
                default:
                    return "参与关卡战斗或日常活动可获得该资源";
            }
        }

        protected override void OnDispose()
        {
            ItemChanged = null;
            m_purpleEquipmentBuffer.Clear();
        }

        private static void CollectPurpleEquipments(List<EquipmentConfig> results)
        {
            results.Clear();
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return;
            }

            IReadOnlyList<EquipmentConfig> allConfigs = GameConfig.StartupTables.EquipmentConfigTable.DataList;
            for (int index = 0; index < allConfigs.Count; index++)
            {
                EquipmentConfig config = allConfigs[index];
                if (config != null && config.IsOnline && config.Quality == EEquipmentQuality.Purple)
                {
                    results.Add(config);
                }
            }
        }

        private static ItemConfig GetItemConfig(int itemID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.ItemConfigTable.GetOrDefault(itemID);
        }

        private static EquipmentConfig GetEquipmentConfig(int equipmentID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(equipmentID);
        }

        private static GameBalanceConfig ResolveBalanceConfig()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.GameBalanceConfigTable.GetOrDefault(GameDefine.BalanceID.DEFAULT);
        }
    }
}
