using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;
using Game.Data;

namespace Game.RedDot
{
    /// <summary>
    /// 业务红点汇总模型：订阅七日签到、转盘、抽卡、装备与背包变更事件，自动将各模块状态同步至前缀树红点。
    /// </summary>
    public sealed class RedDotModel : ModelBase
    {
        private static readonly EEquipmentSlot[] m_allEquipmentSlots =
        {
            EEquipmentSlot.Weapon,
            EEquipmentSlot.Gloves,
            EEquipmentSlot.Battery,
            EEquipmentSlot.Vest,
            EEquipmentSlot.Helmet,
            EEquipmentSlot.Spring,
        }; // 全部 6 个装备穿戴槽位常量数组。

        private readonly List<EquipmentItemSnapshot> m_equipmentBuffer =
            new List<EquipmentItemSnapshot>(32); // 计算装备更优穿戴与可强化状态时复用的快照缓冲。
        private readonly List<CurrencySupplyOfferSnapshot> m_supplyFreeBuffer =
            new List<CurrencySupplyOfferSnapshot>(8); // 计算每日免费补给红点时复用的快照缓冲。

        private PlayerSaveModel m_playerSaveModel; // 已订阅的玩家存档模型引用。
        private SevenDayModel m_sevenDayModel; // 已订阅的七日签到模型引用。
        private WheelModel m_wheelModel; // 已订阅的幸运转盘模型引用。
        private GachaModel m_gachaModel; // 已订阅的抽卡模型引用。
        private EquipmentModel m_equipmentModel; // 已订阅的装备模型引用。
        private InventoryModel m_inventoryModel; // 已订阅的背包货币模型引用。
        private CurrencySupplyModel m_currencySupplyModel; // 已订阅的货币补给模型引用。
        private bool m_isInitialized; // 是否已订阅业务 Model 变更事件并完成首次同步。

        /// <summary>
        /// 初始化业务红点监听并立即执行一次全量红点计算（可在启动流程中幂等调用）。
        /// </summary>
        public void InitializeAndSync()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            if (!m_isInitialized)
            {
                SubscribeModels();
                m_isInitialized = true;
            }

            RefreshAllModules();
        }

        /// <summary>
        /// 立即全量重算全部业务模块的红点叶子计数并同步至前缀树。
        /// </summary>
        public void RefreshAllModules()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            RefreshCheckInRedDot();
            RefreshWheelRedDot();
            RefreshDrawRedDot();
            RefreshEquipmentRedDot();
            RefreshSupplyRedDot();
        }

        /// <summary>
        /// 重新计算七日签到可领奖励红点。
        /// </summary>
        public void RefreshCheckInRedDot()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            SevenDayModel sevenDayModel = ModelManager.Instance.Get<SevenDayModel>();
            IReadOnlyList<SevenDayEntrySnapshot> entries = sevenDayModel.GetEntries();
            int claimableCount = 0;

            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Status == ESevenDayStatus.Claimable)
                {
                    claimableCount++;
                }
            }

            GameRedDot.Instance.SetCount(RedDotPaths.HOMECHECKINCLAIMABLE, claimableCount);
        }

        /// <summary>
        /// 重新计算首页幸运转盘免费抽奖红点。
        /// </summary>
        public void RefreshWheelRedDot()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            WheelStateSnapshot snapshot = ModelManager.Instance.Get<WheelModel>().GetSnapshot();
            int freeCount = snapshot.IsValid ? snapshot.FreeRemaining : 0;
            GameRedDot.Instance.SetCount(RedDotPaths.HOMEWHEELFREESPIN, freeCount);
        }

        /// <summary>
        /// 重新计算盲盒抽卡页签红点（盲盒券 + 今日免费看视频单抽）。
        /// </summary>
        public void RefreshDrawRedDot()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            GachaBannerSnapshot snapshot =
                ModelManager.Instance.Get<GachaModel>().GetBannerSnapshot(GameDefine.GachaBannerID.DEFAULT);
            if (!snapshot.IsValid)
            {
                GameRedDot.Instance.SetCount(RedDotPaths.DRAWTICKET, 0);
                GameRedDot.Instance.SetCount(RedDotPaths.DRAWFREEADSINGLE, 0);
                return;
            }

            int ticketCount = (int)Math.Min(Math.Max(0L, snapshot.OwnedTicketCount), int.MaxValue);
            GameRedDot.Instance.SetCount(RedDotPaths.DRAWTICKET, ticketCount);
            GameRedDot.Instance.SetCount(RedDotPaths.DRAWFREEADSINGLE, snapshot.DailyAdSingleRemaining);
        }

        /// <summary>
        /// 重新计算装备页签全部红点（更优装备、各部位可升级/升阶与紫装碎片合成）。
        /// </summary>
        public void RefreshEquipmentRedDot()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
            InventoryModel inventoryModel = ModelManager.Instance.Get<InventoryModel>();

            // 1. 紫装碎片是否达到合成数量。
            int synthCount = 0;
            int synthCost = inventoryModel.PurpleFragmentSynthesisCost;
            if (synthCost > 0 && inventoryModel.CanSynthesizePurpleFragment)
            {
                long fragments = inventoryModel.GetCount(GameDefine.ItemID.PURPLEFRAGMENT);
                synthCount = (int)Math.Min(fragments / synthCost, int.MaxValue);
            }

            GameRedDot.Instance.SetCount(RedDotPaths.EQUIPMENTPURPLEFRAGMENT, synthCount);

            // 2. 收集装备快照，评估每个槽位的可强化/升阶状态与更优穿戴状态。
            equipmentModel.CollectAllSnapshots(m_equipmentBuffer);
            int betterGearSlotCount = 0;

            for (int slotIndex = 0; slotIndex < m_allEquipmentSlots.Length; slotIndex++)
            {
                EEquipmentSlot slot = m_allEquipmentSlots[slotIndex];
                bool hasEquipped = TryFindEquippedInBuffer(slot, out EquipmentItemSnapshot equipped);

                bool canUpgradeOrAscend = hasEquipped && CanUpgradeOrAscend(equipped, inventoryModel);
                GameRedDot.Instance.SetActive(RedDotPaths.GetEquipmentSlotUpgradePath(slot), canUpgradeOrAscend);

                if (HasBetterUnequippedForSlot(slot, hasEquipped, equipped))
                {
                    betterGearSlotCount++;
                }
            }

            GameRedDot.Instance.SetCount(RedDotPaths.EQUIPMENTBETTERGEAR, betterGearSlotCount);
        }

        /// <summary>
        /// 重新计算金币、钻石等货币补给的每日免费领取红点。
        /// </summary>
        public void RefreshSupplyRedDot()
        {
            if (ModelManager.Instance == null)
            {
                return;
            }

            CurrencySupplyModel supplyModel = ModelManager.Instance.Get<CurrencySupplyModel>();
            supplyModel.CollectDailyFreeSnapshots(m_supplyFreeBuffer);

            for (int index = 0; index < m_supplyFreeBuffer.Count; index++)
            {
                CurrencySupplyOfferSnapshot snapshot = m_supplyFreeBuffer[index];
                string path = RedDotPaths.GetCurrencySupplyOfferPath(snapshot.CurrencyID, snapshot.OfferID);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }

                int availableCount = 0;
                if (snapshot.State == ECurrencySupplyOfferState.Available)
                {
                    availableCount = snapshot.DailyLimit > 0 ? snapshot.RemainingToday : 1;
                }

                GameRedDot.Instance.SetCount(path, availableCount);
            }
        }

        /// <inheritdoc/>
        protected override void OnDispose()
        {
            if (m_isInitialized)
            {
                UnsubscribeModels();
                m_isInitialized = false;
            }

            m_equipmentBuffer.Clear();
            m_supplyFreeBuffer.Clear();
            GameRedDot.Instance.ResetCounts();
        }

        private void SubscribeModels()
        {
            ModelManager models = ModelManager.Instance;
            m_playerSaveModel = models.Get<PlayerSaveModel>();
            m_sevenDayModel = models.Get<SevenDayModel>();
            m_wheelModel = models.Get<WheelModel>();
            m_gachaModel = models.Get<GachaModel>();
            m_equipmentModel = models.Get<EquipmentModel>();
            m_inventoryModel = models.Get<InventoryModel>();
            m_currencySupplyModel = models.Get<CurrencySupplyModel>();

            m_playerSaveModel.SaveReset += HandleSaveReset;
            m_sevenDayModel.StateChanged += HandleSevenDayChanged;
            m_wheelModel.StateChanged += HandleWheelChanged;
            m_gachaModel.BannerStateChanged += HandleGachaChanged;
            m_equipmentModel.EquipmentChanged += HandleEquipmentChanged;
            m_inventoryModel.ItemChanged += HandleItemChanged;
            m_currencySupplyModel.SupplyStateChanged += HandleSupplyStateChanged;
        }

        private void UnsubscribeModels()
        {
            // 释放阶段禁止再次调用 ModelManager.Get<T>()，直接从缓存的已订阅引用解绑。
            if (m_playerSaveModel != null)
            {
                m_playerSaveModel.SaveReset -= HandleSaveReset;
                m_playerSaveModel = null;
            }

            if (m_sevenDayModel != null)
            {
                m_sevenDayModel.StateChanged -= HandleSevenDayChanged;
                m_sevenDayModel = null;
            }

            if (m_wheelModel != null)
            {
                m_wheelModel.StateChanged -= HandleWheelChanged;
                m_wheelModel = null;
            }

            if (m_gachaModel != null)
            {
                m_gachaModel.BannerStateChanged -= HandleGachaChanged;
                m_gachaModel = null;
            }

            if (m_equipmentModel != null)
            {
                m_equipmentModel.EquipmentChanged -= HandleEquipmentChanged;
                m_equipmentModel = null;
            }

            if (m_inventoryModel != null)
            {
                m_inventoryModel.ItemChanged -= HandleItemChanged;
                m_inventoryModel = null;
            }

            if (m_currencySupplyModel != null)
            {
                m_currencySupplyModel.SupplyStateChanged -= HandleSupplyStateChanged;
                m_currencySupplyModel = null;
            }
        }

        private bool TryFindEquippedInBuffer(EEquipmentSlot slot, out EquipmentItemSnapshot equipped)
        {
            for (int index = 0; index < m_equipmentBuffer.Count; index++)
            {
                EquipmentItemSnapshot item = m_equipmentBuffer[index];
                if (item.IsEquipped && item.Slot == slot)
                {
                    equipped = item;
                    return true;
                }
            }

            equipped = default;
            return false;
        }

        private bool HasBetterUnequippedForSlot(
            EEquipmentSlot slot,
            bool hasEquipped,
            EquipmentItemSnapshot equipped)
        {
            for (int index = 0; index < m_equipmentBuffer.Count; index++)
            {
                EquipmentItemSnapshot candidate = m_equipmentBuffer[index];
                if (candidate.IsEquipped || candidate.Slot != slot)
                {
                    continue;
                }

                if (!hasEquipped)
                {
                    return true;
                }

                if (CompareEquipmentPower(candidate, equipped) > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static int CompareEquipmentPower(
            EquipmentItemSnapshot left,
            EquipmentItemSnapshot right)
        {
            int qualityCmp = left.Quality.CompareTo(right.Quality);
            if (qualityCmp != 0)
            {
                return qualityCmp;
            }

            int ascendCmp = left.AscendTier.CompareTo(right.AscendTier);
            if (ascendCmp != 0)
            {
                return ascendCmp;
            }

            return left.Level.CompareTo(right.Level);
        }

        private static bool CanUpgradeOrAscend(
            EquipmentItemSnapshot snapshot,
            InventoryModel inventoryModel)
        {
            if (snapshot.IsMaxed)
            {
                return false;
            }

            if (snapshot.IsBlockedByAscend)
            {
                return snapshot.DuplicateAvailableCount > 0 &&
                    inventoryModel.HasEnough(GameDefine.ItemID.GOLD, snapshot.AscendGoldCost) &&
                    inventoryModel.HasEnough(GameDefine.ItemID.GEARPART, snapshot.AscendPartCost);
            }

            return inventoryModel.HasEnough(GameDefine.ItemID.GOLD, snapshot.UpgradeGoldCost) &&
                inventoryModel.HasEnough(GameDefine.ItemID.GEARPART, snapshot.UpgradePartCost);
        }

        private void HandleSaveReset()
        {
            RefreshAllModules();
        }

        private void HandleSevenDayChanged()
        {
            RefreshCheckInRedDot();
        }

        private void HandleWheelChanged()
        {
            RefreshWheelRedDot();
        }

        private void HandleGachaChanged(int bannerID)
        {
            RefreshDrawRedDot();
        }

        private void HandleEquipmentChanged()
        {
            RefreshEquipmentRedDot();
        }

        private void HandleItemChanged(int itemID, long oldCount, long newCount)
        {
            if (itemID == GameDefine.ItemID.GACHATICKET)
            {
                RefreshDrawRedDot();
            }
            else if (itemID == GameDefine.ItemID.GOLD ||
                itemID == GameDefine.ItemID.GEARPART ||
                itemID == GameDefine.ItemID.PURPLEFRAGMENT)
            {
                RefreshEquipmentRedDot();
            }
        }

        private void HandleSupplyStateChanged(int currencyID)
        {
            RefreshSupplyRedDot();
        }
    }
}
