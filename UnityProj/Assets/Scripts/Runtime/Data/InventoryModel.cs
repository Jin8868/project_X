using System;
using AlloyFramework;
using Game.Config;

namespace Game.Data
{
    /// <summary>
    /// 货币与道具背包模型，统一管理全部货币与基础消耗品的增删查及变更通知。
    /// </summary>
    public sealed class InventoryModel : ModelBase
    {
        /// <summary>
        /// 任意货币或道具数量发生变化时触发（参数：道具 ID、变化前数量、变化后数量）。
        /// </summary>
        public event Action<int, long, long> ItemChanged;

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
                    return "集齐20片紫装碎片可合成随机紫色装备";
                case GameDefine.ItemID.STAMINABATTERY:
                    return "7天登录与转盘可获得体力电池，每颗恢复10点体力";
                default:
                    return "参与关卡战斗或日常活动可获得该资源";
            }
        }

        protected override void OnDispose()
        {
            ItemChanged = null;
        }

        private static ItemConfig GetItemConfig(int itemID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.ItemConfigTable.GetOrDefault(itemID);
        }
    }
}
