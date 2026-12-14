using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Battle;
using Game.Config;
using UnityEngine;

namespace Game.Data
{
    /// <summary>
    /// 单件装备面向 UI 展示与交互的只读领域快照（屏蔽 Luban 配置表对象）。
    /// </summary>
    public readonly struct EquipmentItemSnapshot
    {
        /// <summary>装备实例唯一标识。</summary>
        public readonly int Uid;

        /// <summary>装备配置 ID。</summary>
        public readonly int ConfigID;

        /// <summary>装备中文名称。</summary>
        public readonly string DisplayName;

        /// <summary>所属部位槽位。</summary>
        public readonly EEquipmentSlot Slot;

        /// <summary>装备品质档位。</summary>
        public readonly EEquipmentQuality Quality;

        /// <summary>主属性类型（攻击或生命）。</summary>
        public readonly EEquipmentPrimaryAttr PrimaryAttr;

        /// <summary>当前强化等级。</summary>
        public readonly int Level;

        /// <summary>该品质允许的最高等级。</summary>
        public readonly int MaxLevel;

        /// <summary>当前升阶突破阶数（0~3）。</summary>
        public readonly int AscendTier;

        /// <summary>该品质允许的最高升阶数。</summary>
        public readonly int MaxAscend;

        /// <summary>当前是否穿戴在对应槽位上。</summary>
        public readonly bool IsEquipped;

        /// <summary>当前主属性数值。</summary>
        public readonly float PrimaryValue;

        /// <summary>升至下一级后的主属性预览值。</summary>
        public readonly float NextLevelPrimaryValue;

        /// <summary>升阶后的主属性预览值。</summary>
        public readonly float NextAscendPrimaryValue;

        /// <summary>升阶解锁的副属性类型。</summary>
        public readonly EEquipmentAscendAttr AscendSubAttr;

        /// <summary>当前已生效的副属性数值。</summary>
        public readonly float CurrentSubValue;

        /// <summary>下一阶解锁的副属性数值。</summary>
        public readonly float NextAscendSubValue;

        /// <summary>关联战斗武器 ID（非武器槽为 0）。</summary>
        public readonly int WeaponID;

        /// <summary>图标资源地址。</summary>
        public readonly string IconPath;

        /// <summary>紫装 3 阶觉醒中文说明（非紫武或无觉醒时为空）。</summary>
        public readonly string AwakeningDescription;

        /// <summary>当前等级是否已顶到当前阶上限、需先升阶突破。</summary>
        public readonly bool IsBlockedByAscend;

        /// <summary>当前是否已达满级满阶。</summary>
        public readonly bool IsMaxed;

        /// <summary>升下一级所需金币。</summary>
        public readonly int UpgradeGoldCost;

        /// <summary>升下一级所需强化零件。</summary>
        public readonly int UpgradePartCost;

        /// <summary>升下一阶所需金币。</summary>
        public readonly int AscendGoldCost;

        /// <summary>升下一阶所需强化零件。</summary>
        public readonly int AscendPartCost;

        /// <summary>背包中可用于本次升阶消耗的未穿戴同名同品质装备数量。</summary>
        public readonly int DuplicateAvailableCount;

        /// <summary>无损重置可 100% 返还的金币数量。</summary>
        public readonly long ResetRefundGold;

        /// <summary>无损重置可 100% 返还的强化零件数量。</summary>
        public readonly long ResetRefundParts;

        /// <summary>分解可返还的金币数量（基础分解产出 + 70% 升级/升阶投入）。</summary>
        public readonly long DismantleRefundGold;

        /// <summary>分解可返还的强化零件数量（基础分解产出 + 70% 升级/升阶投入）。</summary>
        public readonly long DismantleRefundParts;

        /// <summary>
        /// 构造单件装备只读领域快照。
        /// </summary>
        /// <param name="uid">装备唯一实例 ID。</param>
        /// <param name="configID">装备配置 ID。</param>
        /// <param name="displayName">中文名称。</param>
        /// <param name="slot">装备槽位。</param>
        /// <param name="quality">装备品质。</param>
        /// <param name="primaryAttr">主属性类型。</param>
        /// <param name="level">当前等级。</param>
        /// <param name="maxLevel">品质等级上限。</param>
        /// <param name="ascendTier">当前升阶数。</param>
        /// <param name="maxAscend">品质升阶上限。</param>
        /// <param name="isEquipped">是否已穿戴。</param>
        /// <param name="primaryValue">当前主属性值。</param>
        /// <param name="nextLevelPrimaryValue">下一级主属性预览值。</param>
        /// <param name="nextAscendPrimaryValue">下一阶主属性预览值。</param>
        /// <param name="ascendSubAttr">升阶副属性类型。</param>
        /// <param name="currentSubValue">当前副属性值。</param>
        /// <param name="nextAscendSubValue">下一阶副属性预览值。</param>
        /// <param name="weaponID">关联武器 ID。</param>
        /// <param name="iconPath">图标路径。</param>
        /// <param name="awakeningDescription">觉醒说明文本。</param>
        /// <param name="isBlockedByAscend">是否需要升阶解锁后续等级。</param>
        /// <param name="isMaxed">是否已满级满阶。</param>
        /// <param name="upgradeGoldCost">升级所需金币。</param>
        /// <param name="upgradePartCost">升级所需零件。</param>
        /// <param name="ascendGoldCost">升阶所需金币。</param>
        /// <param name="ascendPartCost">升阶所需零件。</param>
        /// <param name="duplicateAvailableCount">可用同名材料件数。</param>
        /// <param name="resetRefundGold">无损重置返还金币。</param>
        /// <param name="resetRefundParts">无损重置返还零件。</param>
        /// <param name="dismantleRefundGold">有损分解返还金币。</param>
        /// <param name="dismantleRefundParts">有损分解返还零件。</param>
        public EquipmentItemSnapshot(
            int uid,
            int configID,
            string displayName,
            EEquipmentSlot slot,
            EEquipmentQuality quality,
            EEquipmentPrimaryAttr primaryAttr,
            int level,
            int maxLevel,
            int ascendTier,
            int maxAscend,
            bool isEquipped,
            float primaryValue,
            float nextLevelPrimaryValue,
            float nextAscendPrimaryValue,
            EEquipmentAscendAttr ascendSubAttr,
            float currentSubValue,
            float nextAscendSubValue,
            int weaponID,
            string iconPath,
            string awakeningDescription,
            bool isBlockedByAscend,
            bool isMaxed,
            int upgradeGoldCost,
            int upgradePartCost,
            int ascendGoldCost,
            int ascendPartCost,
            int duplicateAvailableCount,
            long resetRefundGold,
            long resetRefundParts,
            long dismantleRefundGold,
            long dismantleRefundParts)
        {
            Uid = uid;
            ConfigID = configID;
            DisplayName = displayName;
            Slot = slot;
            Quality = quality;
            PrimaryAttr = primaryAttr;
            Level = level;
            MaxLevel = maxLevel;
            AscendTier = ascendTier;
            MaxAscend = maxAscend;
            IsEquipped = isEquipped;
            PrimaryValue = primaryValue;
            NextLevelPrimaryValue = nextLevelPrimaryValue;
            NextAscendPrimaryValue = nextAscendPrimaryValue;
            AscendSubAttr = ascendSubAttr;
            CurrentSubValue = currentSubValue;
            NextAscendSubValue = nextAscendSubValue;
            WeaponID = weaponID;
            IconPath = iconPath;
            AwakeningDescription = awakeningDescription;
            IsBlockedByAscend = isBlockedByAscend;
            IsMaxed = isMaxed;
            UpgradeGoldCost = upgradeGoldCost;
            UpgradePartCost = upgradePartCost;
            AscendGoldCost = ascendGoldCost;
            AscendPartCost = ascendPartCost;
            DuplicateAvailableCount = duplicateAvailableCount;
            ResetRefundGold = resetRefundGold;
            ResetRefundParts = resetRefundParts;
            DismantleRefundGold = dismantleRefundGold;
            DismantleRefundParts = dismantleRefundParts;
        }
    }

    /// <summary>
    /// 装备穿戴、升级、升阶、无损重置或分解操作的结果反馈。
    /// </summary>
    public readonly struct EquipmentOperationResult
    {
        /// <summary>操作是否成功。</summary>
        public readonly bool Succeeded;

        /// <summary>面向界面的反馈文案。</summary>
        public readonly string Message;

        /// <summary>本次操作返还的金币数量。</summary>
        public readonly long RefundGold;

        /// <summary>本次操作返还的强化零件数量。</summary>
        public readonly long RefundParts;

        /// <summary>受影响的装备实例 ID。</summary>
        public readonly int AffectedUid;

        /// <summary>是否因货币不足建议打开补给弹窗。</summary>
        public readonly bool NeedsSupply;

        /// <summary>缺失的目标货币 ID。</summary>
        public readonly int MissingCurrencyID;

        /// <summary>
        /// 构造装备操作反馈结果。
        /// </summary>
        /// <param name="succeeded">是否成功。</param>
        /// <param name="message">结果提示文案。</param>
        /// <param name="refundGold">返还金币。</param>
        /// <param name="refundParts">返还强化零件。</param>
        /// <param name="affectedUid">受影响装备 Uid。</param>
        /// <param name="needsSupply">是否建议打开补给弹窗。</param>
        /// <param name="missingCurrencyID">缺失货币 ID。</param>
        public EquipmentOperationResult(
            bool succeeded,
            string message,
            long refundGold = 0,
            long refundParts = 0,
            int affectedUid = 0,
            bool needsSupply = false,
            int missingCurrencyID = 0)
        {
            Succeeded = succeeded;
            Message = message;
            RefundGold = refundGold;
            RefundParts = refundParts;
            AffectedUid = affectedUid;
            NeedsSupply = needsSupply;
            MissingCurrencyID = missingCurrencyID;
        }
    }

    /// <summary>
    /// 装备背包与养成业务模型：负责装备入库、6 槽穿戴、一键最强、升级、按阶梯升阶、无损重置、有损分解及战力合成。
    /// </summary>
    public sealed class EquipmentModel : ModelBase
    {
        /// <summary>
        /// 分解时对已投入强化材料的返还比例（70% 返还，即 30% 分解损耗）。
        /// </summary>
        public const float DISMANTLEREFUNDRATIO = 0.70f;

        private const float DEFAULTBASEMAXHP = 500f; // 裸装主角默认基础血量（与 UnitConfig 100 对齐）。
        private const float DEFAULTBASEATK = 16f; // 裸装主角默认基础攻击（与 UnitConfig 100 对齐）。
        private const float DEFAULTBASEATTACKSPEED = 1f; // 裸装主角默认攻速倍率。
        private const float DEFAULTBASEDEFENSE = 2f; // 裸装主角默认防御力。
        private const float DEFAULTBASECRITRATE = 0.05f; // 裸装主角默认基础暴击率。
        private const float DEFAULTBASECRITDAMAGE = 1.8f; // 裸装主角默认基础暴击倍率（与设计方案及入局兜底对齐）。
        private const int PLAYERUNITCONFIGID = 100; // 主角基础单位配置 ID。

        private readonly EquipmentSnapshotComparer m_snapshotComparer =
            new EquipmentSnapshotComparer(); // 背包装备列表排序比较器，避免排序产生闭包。

        private readonly List<EquippedItemSnapshot> m_equippedCalcBuffer =
            new List<EquippedItemSnapshot>(6); // 合成战斗属性时复用的穿戴装备列表。

        private readonly List<StatSystemContribution> m_contributionBuffer =
            new List<StatSystemContribution>(2); // 合成战斗属性时复用的系统贡献列表。

        /// <summary>
        /// 装备背包、穿戴、等级或阶数发生任何变化时触发。
        /// </summary>
        public event Action EquipmentChanged;

        /// <summary>
        /// 向玩家背包发放指定件数的新装备实例（初始 Lv.1、0 阶、未穿戴）并持久化存档。
        /// </summary>
        /// <param name="configID">装备配置 ID。</param>
        /// <param name="count">发放件数，默认 1 件。</param>
        /// <returns>最后一件新建装备的唯一实例 Uid；失败时返回 0。</returns>
        public int AddEquipment(int configID, int count = 1)
        {
            if (configID <= 0 || count <= 0)
            {
                return 0;
            }

            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            int lastUid = 0;

            for (int index = 0; index < count; index++)
            {
                if (save.NextEquipmentUid <= 0)
                {
                    save.NextEquipmentUid = 1;
                }

                int uid = save.NextEquipmentUid++;
                save.Equipments.Add(new EquipmentSaveEntry
                {
                    Uid = uid,
                    ConfigID = configID,
                    Level = 1,
                    AscendTier = 0,
                    IsEquipped = false,
                });
                lastUid = uid;
            }

            saveModel.RequestSave();
            EquipmentChanged?.Invoke();
            return lastUid;
        }

        /// <summary>
        /// 查询指定 Uid 装备的只读领域快照。
        /// </summary>
        /// <param name="uid">装备唯一实例 ID。</param>
        /// <param name="snapshot">查询成功时输出快照。</param>
        /// <returns>找到对应装备且配置有效时返回 true。</returns>
        public bool TryGetSnapshot(int uid, out EquipmentItemSnapshot snapshot)
        {
            EquipmentSaveEntry entry = FindEntryByUid(uid);
            if (entry == null)
            {
                snapshot = default;
                return false;
            }

            return TryBuildSnapshot(entry, out snapshot);
        }

        /// <summary>
        /// 按装备配置 ID 构造一件 Lv.1、0 阶只读预览快照（供抽奖结果、奖励弹窗等通用详情查看）。
        /// </summary>
        /// <param name="configID">装备配置 ID。</param>
        /// <param name="snapshot">配置有效时输出只读预览快照。</param>
        /// <returns>找到有效配置时返回 true。</returns>
        public bool TryBuildPreviewSnapshot(int configID, out EquipmentItemSnapshot snapshot)
        {
            EquipmentConfig config = ResolveEquipmentConfig(configID);
            if (config == null)
            {
                snapshot = default;
                return false;
            }

            EquipmentSaveEntry previewEntry = new EquipmentSaveEntry
            {
                Uid = 0,
                ConfigID = configID,
                Level = 1,
                AscendTier = 0,
                IsEquipped = false,
            };
            return TryBuildSnapshot(previewEntry, out snapshot);
        }

        /// <summary>
        /// 查询武器配置的基础射速（每秒发射次数）与单次弹道数，供详情弹窗等高属性行展示。
        /// </summary>
        /// <param name="weaponID">武器配置 ID。</param>
        /// <param name="shotsPerSecond">输出每秒发射次数。</param>
        /// <param name="bulletCount">输出单次发射弹丸数。</param>
        /// <returns>找到有效武器配置时返回 true。</returns>
        public bool TryGetWeaponFireRate(int weaponID, out float shotsPerSecond, out int bulletCount)
        {
            shotsPerSecond = 0f;
            bulletCount = 0;
            if (weaponID <= 0 || !GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return false;
            }

            WeaponConfig weaponCfg = GameConfig.StartupTables.WeaponConfigTable.GetOrDefault(weaponID);
            if (weaponCfg == null || weaponCfg.FireInterval <= 0.001f)
            {
                return false;
            }

            shotsPerSecond = 1f / weaponCfg.FireInterval;
            bulletCount = Mathf.Max(1, weaponCfg.BulletCount);
            return true;
        }

        /// <summary>
        /// 查询指定部位槽位当前穿戴的装备快照。
        /// </summary>
        /// <param name="slot">目标装备部位。</param>
        /// <param name="snapshot">穿戴中时输出快照。</param>
        /// <returns>该槽位已穿戴装备时返回 true。</returns>
        public bool TryGetEquippedSnapshot(EEquipmentSlot slot, out EquipmentItemSnapshot snapshot)
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || !entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config != null && config.Slot == slot && TryBuildSnapshot(entry, out snapshot))
                {
                    return true;
                }
            }

            snapshot = default;
            return false;
        }

        /// <summary>
        /// 收集玩家背包内全部装备的只读快照并按“已穿戴 → 品质 → 阶数 → 等级 → 槽位”排序。
        /// </summary>
        /// <param name="results">用于接收结果的外部复用列表。</param>
        public void CollectAllSnapshots(List<EquipmentItemSnapshot> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry != null && TryBuildSnapshot(entry, out EquipmentItemSnapshot snapshot))
                {
                    results.Add(snapshot);
                }
            }

            results.Sort(m_snapshotComparer);
        }

        /// <summary>
        /// 穿戴指定装备（若同槽位已穿戴其他装备则自动替换卸下）。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>操作执行结果。</returns>
        public EquipmentOperationResult TryEquip(int uid)
        {
            EquipmentSaveEntry target = FindEntryByUid(uid);
            if (target == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            EquipmentConfig targetConfig = ResolveEquipmentConfig(target.ConfigID);
            if (targetConfig == null)
            {
                return new EquipmentOperationResult(false, "装备配置缺失");
            }

            if (target.IsEquipped)
            {
                return new EquipmentOperationResult(true, "已穿戴该装备", affectedUid: uid);
            }

            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry other = entries[index];
                if (other == null || !other.IsEquipped || other.Uid == uid)
                {
                    continue;
                }

                EquipmentConfig otherConfig = ResolveEquipmentConfig(other.ConfigID);
                if (otherConfig != null && otherConfig.Slot == targetConfig.Slot)
                {
                    other.IsEquipped = false;
                }
            }

            target.IsEquipped = true;
            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(true, "穿戴成功", affectedUid: uid);
        }

        /// <summary>
        /// 卸下指定已穿戴装备。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>操作执行结果。</returns>
        public EquipmentOperationResult TryUnequip(int uid)
        {
            EquipmentSaveEntry target = FindEntryByUid(uid);
            if (target == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            if (!target.IsEquipped)
            {
                return new EquipmentOperationResult(true, "该装备当前未穿戴", affectedUid: uid);
            }

            target.IsEquipped = false;
            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(true, "已卸下装备", affectedUid: uid);
        }

        /// <summary>
        /// 一键为全部 6 个槽位自动挑选并穿戴当前背包中综合战力最高的装备。
        /// </summary>
        /// <returns>操作执行结果。</returns>
        public EquipmentOperationResult TryEquipBestAll()
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            if (entries.Count == 0)
            {
                return new EquipmentOperationResult(false, "背包中暂无可穿戴装备");
            }

            bool anyChanged = false;
            EEquipmentSlot[] allSlots =
            {
                EEquipmentSlot.Weapon,
                EEquipmentSlot.Gloves,
                EEquipmentSlot.Battery,
                EEquipmentSlot.Vest,
                EEquipmentSlot.Helmet,
                EEquipmentSlot.Spring,
            };

            for (int slotIndex = 0; slotIndex < allSlots.Length; slotIndex++)
            {
                EEquipmentSlot slot = allSlots[slotIndex];
                EquipmentSaveEntry best = FindBestEntryForSlot(entries, slot);
                if (best == null)
                {
                    continue;
                }

                for (int index = 0; index < entries.Count; index++)
                {
                    EquipmentSaveEntry candidate = entries[index];
                    if (candidate == null)
                    {
                        continue;
                    }

                    EquipmentConfig cfg = ResolveEquipmentConfig(candidate.ConfigID);
                    if (cfg == null || cfg.Slot != slot)
                    {
                        continue;
                    }

                    bool shouldEquip = candidate.Uid == best.Uid;
                    if (candidate.IsEquipped != shouldEquip)
                    {
                        candidate.IsEquipped = shouldEquip;
                        anyChanged = true;
                    }
                }
            }

            if (!anyChanged)
            {
                return new EquipmentOperationResult(true, "当前已穿戴最强装备");
            }

            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(true, "已一键穿戴最强装备");
        }

        /// <summary>
        /// 消耗金币与通用强化零件将指定装备提升 1 级。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>升级结果（货币不足时标明缺失货币以便引导补给）。</returns>
        public EquipmentOperationResult TryUpgrade(int uid)
        {
            EquipmentSaveEntry entry = FindEntryByUid(uid);
            if (entry == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            if (!TryBuildSnapshot(entry, out EquipmentItemSnapshot snapshot))
            {
                return new EquipmentOperationResult(false, "装备配置缺失");
            }

            if (snapshot.IsMaxed)
            {
                return new EquipmentOperationResult(false, "该装备已达最高等级");
            }

            if (snapshot.IsBlockedByAscend)
            {
                return new EquipmentOperationResult(false, "已达当前阶数上限，请先升阶突破");
            }

            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (!inventory.HasEnough(GameDefine.ItemID.GOLD, snapshot.UpgradeGoldCost))
            {
                return new EquipmentOperationResult(
                    false,
                    $"金币不足（需要 {snapshot.UpgradeGoldCost}）",
                    affectedUid: uid,
                    needsSupply: true,
                    missingCurrencyID: GameDefine.ItemID.GOLD);
            }

            if (!inventory.HasEnough(GameDefine.ItemID.GEARPART, snapshot.UpgradePartCost))
            {
                return new EquipmentOperationResult(
                    false,
                    $"强化零件不足（需要 {snapshot.UpgradePartCost}）",
                    affectedUid: uid,
                    needsSupply: false,
                    missingCurrencyID: GameDefine.ItemID.GEARPART);
            }

            // 先校验全部余额再统一扣除，避免部分扣费。
            inventory.TryConsume(GameDefine.ItemID.GOLD, snapshot.UpgradeGoldCost);
            inventory.TryConsume(GameDefine.ItemID.GEARPART, snapshot.UpgradePartCost);
            entry.Level++;
            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(true, $"强化成功！当前 Lv.{entry.Level}", affectedUid: uid);
        }

        /// <summary>
        /// 当装备达到配置表规定的升阶等级节点（如每 30 级）时，消耗 1 件未穿戴同名同品质装备及金币/零件完成升阶突破。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>升阶执行结果。</returns>
        public EquipmentOperationResult TryAscend(int uid)
        {
            EquipmentSaveEntry entry = FindEntryByUid(uid);
            if (entry == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            if (!TryBuildSnapshot(entry, out EquipmentItemSnapshot snapshot))
            {
                return new EquipmentOperationResult(false, "装备配置缺失");
            }

            if (snapshot.AscendTier >= snapshot.MaxAscend)
            {
                return new EquipmentOperationResult(false, "该装备已达最高阶数");
            }

            if (!snapshot.IsBlockedByAscend)
            {
                return new EquipmentOperationResult(false, "尚未达到升阶等级门槛");
            }

            EquipmentSaveEntry material = FindBestDuplicateMaterial(entry);
            if (material == null)
            {
                return new EquipmentOperationResult(false, $"需要 1 件未穿戴的同名【{snapshot.DisplayName}】作为升阶材料");
            }

            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (!inventory.HasEnough(GameDefine.ItemID.GOLD, snapshot.AscendGoldCost))
            {
                return new EquipmentOperationResult(
                    false,
                    $"金币不足（升阶需要 {snapshot.AscendGoldCost}）",
                    affectedUid: uid,
                    needsSupply: true,
                    missingCurrencyID: GameDefine.ItemID.GOLD);
            }

            if (!inventory.HasEnough(GameDefine.ItemID.GEARPART, snapshot.AscendPartCost))
            {
                return new EquipmentOperationResult(
                    false,
                    $"强化零件不足（升阶需要 {snapshot.AscendPartCost}）",
                    affectedUid: uid,
                    needsSupply: false,
                    missingCurrencyID: GameDefine.ItemID.GEARPART);
            }

            // 扣除升阶费用与同名材料，若被吞噬材料本身曾强化过则按 70% 有损返还其升级投入。
            inventory.TryConsume(GameDefine.ItemID.GOLD, snapshot.AscendGoldCost);
            inventory.TryConsume(GameDefine.ItemID.GEARPART, snapshot.AscendPartCost);

            EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
            EEquipmentQuality quality = config != null ? config.Quality : EEquipmentQuality.Green;
            EquipmentQualityRuleConfig rule = ResolveQualityRule(quality);
            CalculateTotalInvestedUpgradeMaterials(
                material.Level,
                material.AscendTier,
                rule,
                out long matGold,
                out long matParts);
            long refundGold = (long)Math.Floor(matGold * DISMANTLEREFUNDRATIO);
            long refundParts = (long)Math.Floor(matParts * DISMANTLEREFUNDRATIO);

            GetSaveModel().Data.Equipments.Remove(material);
            if (refundGold > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GOLD, refundGold);
            }

            if (refundParts > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GEARPART, refundParts);
            }

            entry.AscendTier++;
            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(
                true,
                $"升阶突破成功！当前 {entry.AscendTier} 阶",
                refundGold,
                refundParts,
                uid);
        }

        /// <summary>
        /// 100% 无损重置指定装备的强化等级（降回 Lv.1，装备与升阶阶数保留，全额返还累计升级金币与强化零件）。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>包含返还金币与零件数量的执行结果。</returns>
        public EquipmentOperationResult TryResetLevel(int uid)
        {
            EquipmentSaveEntry entry = FindEntryByUid(uid);
            if (entry == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            if (entry.Level <= 1)
            {
                return new EquipmentOperationResult(false, "该装备当前为 Lv.1，无需重置");
            }

            EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
            EEquipmentQuality quality = config != null ? config.Quality : EEquipmentQuality.Green;
            EquipmentQualityRuleConfig rule = ResolveQualityRule(quality);
            CalculateLevelUpgradeInvestment(entry.Level, rule, out long refundGold, out long refundParts);

            entry.Level = 1;
            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (refundGold > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GOLD, refundGold);
            }

            if (refundParts > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GEARPART, refundParts);
            }

            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(
                true,
                $"无损重置成功，全额返还 {refundGold} 金币与 {refundParts} 零件",
                refundGold,
                refundParts,
                uid);
        }

        /// <summary>
        /// 分解指定未穿戴装备：永久销毁装备，返还品质基础分解产出 + 70% 已投入强化/升阶材料（30% 分解损耗）。
        /// </summary>
        /// <param name="uid">目标装备 Uid。</param>
        /// <returns>包含分解产出与返还材料的执行结果。</returns>
        public EquipmentOperationResult TryDismantle(int uid)
        {
            EquipmentSaveEntry entry = FindEntryByUid(uid);
            if (entry == null)
            {
                return new EquipmentOperationResult(false, "未找到目标装备");
            }

            if (entry.IsEquipped)
            {
                return new EquipmentOperationResult(false, "已穿戴装备不可分解，请先卸下");
            }

            EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
            EEquipmentQuality quality = config != null ? config.Quality : EEquipmentQuality.Green;
            EquipmentQualityRuleConfig rule = ResolveQualityRule(quality);
            CalculateDismantleRefund(entry.Level, entry.AscendTier, rule, out long refundGold, out long refundParts);

            GetSaveModel().Data.Equipments.Remove(entry);
            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (refundGold > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GOLD, refundGold);
            }

            if (refundParts > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GEARPART, refundParts);
            }

            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(
                true,
                $"分解成功，获得 {refundGold} 金币与 {refundParts} 零件",
                refundGold,
                refundParts,
                uid);
        }

        /// <summary>
        /// 统计背包中指定品质的未穿戴可分解装备件数。
        /// </summary>
        /// <param name="quality">目标装备品质。</param>
        /// <returns>该品质未穿戴装备数量。</returns>
        public int CountUnequippedByQuality(EEquipmentQuality quality)
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            int count = 0;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config != null && config.Quality == quality)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 预览按品质勾选批量分解未穿戴装备可获得的件数、金币与强化零件数量（读取配置表基础产出 + 70% 已投入养成材料）。
        /// </summary>
        /// <param name="includeGreen">是否包含绿色普通装备。</param>
        /// <param name="includeBlue">是否包含蓝色精良装备。</param>
        /// <param name="includePurple">是否包含紫色史诗装备。</param>
        /// <param name="count">输出将被分解的装备件数。</param>
        /// <param name="totalGold">输出预计返还的总金币。</param>
        /// <param name="totalParts">输出预计返还的总强化零件。</param>
        public void CalculateBatchDismantlePreview(
            bool includeGreen,
            bool includeBlue,
            bool includePurple,
            out int count,
            out long totalGold,
            out long totalParts)
        {
            count = 0;
            totalGold = 0;
            totalParts = 0;
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null || !MatchesSelectedQuality(config.Quality, includeGreen, includeBlue, includePurple))
                {
                    continue;
                }

                EquipmentQualityRuleConfig rule = ResolveQualityRule(config.Quality);
                CalculateDismantleRefund(entry.Level, entry.AscendTier, rule, out long gold, out long parts);
                count++;
                totalGold += gold;
                totalParts += parts;
            }
        }

        /// <summary>
        /// 按勾选品质批量分解所有未穿戴装备，按配置表转化为金币与强化零件（已升级装备含 30% 折损返还）。
        /// </summary>
        /// <param name="includeGreen">是否分解绿色普通装备。</param>
        /// <param name="includeBlue">是否分解蓝色精良装备。</param>
        /// <param name="includePurple">是否分解紫色史诗装备。</param>
        /// <returns>汇总分解件数与返还材料的结果。</returns>
        public EquipmentOperationResult TryBatchDismantleByQualities(
            bool includeGreen,
            bool includeBlue,
            bool includePurple)
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            long totalGold = 0;
            long totalParts = 0;
            int dismantledCount = 0;

            for (int index = entries.Count - 1; index >= 0; index--)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null || !MatchesSelectedQuality(config.Quality, includeGreen, includeBlue, includePurple))
                {
                    continue;
                }

                EquipmentQualityRuleConfig rule = ResolveQualityRule(config.Quality);
                CalculateDismantleRefund(entry.Level, entry.AscendTier, rule, out long gold, out long parts);
                entries.RemoveAt(index);
                totalGold += gold;
                totalParts += parts;
                dismantledCount++;
            }

            if (dismantledCount == 0)
            {
                return new EquipmentOperationResult(false, "所选品质下暂无可分解的未穿戴装备");
            }

            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (totalGold > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GOLD, totalGold);
            }

            if (totalParts > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GEARPART, totalParts);
            }

            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(
                true,
                $"已分解 {dismantledCount} 件装备",
                totalGold,
                totalParts);
        }

        /// <summary>
        /// 一键分解背包中所有未穿戴且未强化/未升阶的低品质闲置装备（默认绿色品质）。
        /// </summary>
        /// <param name="maxQuality">允许批量分解的最高品质档位。</param>
        /// <returns>汇总分解件数与总返还材料的结果。</returns>
        public EquipmentOperationResult TryBatchDismantleUnused(EEquipmentQuality maxQuality = EEquipmentQuality.Green)
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            long totalGold = 0;
            long totalParts = 0;
            int dismantledCount = 0;

            for (int index = entries.Count - 1; index >= 0; index--)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || entry.IsEquipped || entry.Level > 1 || entry.AscendTier > 0)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null || config.Quality > maxQuality)
                {
                    continue;
                }

                EquipmentQualityRuleConfig rule = ResolveQualityRule(config.Quality);
                CalculateDismantleRefund(entry.Level, entry.AscendTier, rule, out long gold, out long parts);
                entries.RemoveAt(index);
                totalGold += gold;
                totalParts += parts;
                dismantledCount++;
            }

            if (dismantledCount == 0)
            {
                return new EquipmentOperationResult(false, "没有可一键分解的闲置绿装");
            }

            InventoryModel inventory = ModelManager.Instance.Get<InventoryModel>();
            if (totalGold > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GOLD, totalGold);
            }

            if (totalParts > 0)
            {
                inventory.AddItem(GameDefine.ItemID.GEARPART, totalParts);
            }

            GetSaveModel().RequestSave();
            EquipmentChanged?.Invoke();
            return new EquipmentOperationResult(
                true,
                $"已分解 {dismantledCount} 件闲置绿装",
                totalGold,
                totalParts);
        }

        /// <summary>
        /// 调用 PlayerStatComposer 汇总主角裸装基线与当前全部已穿戴装备，输出实时进局属性与综合战力。
        /// </summary>
        /// <returns>受全局平衡上限保护的最终玩家属性快照。</returns>
        public ComposedPlayerStats ComposePlayerStats()
        {
            float baseMaxHp = DEFAULTBASEMAXHP;
            float baseAtk = DEFAULTBASEATK;
            float baseAtkSpeed = DEFAULTBASEATTACKSPEED;
            float baseDefense = DEFAULTBASEDEFENSE;
            CombatBalanceCaps caps = CombatBalanceCaps.Default;
            IReadOnlyList<SystemPowerBudgetConfig> budgetConfigs = null;

            if (GameConfig.IsStartupLoaded && GameConfig.StartupTables != null)
            {
                UnitConfig playerUnitCfg = GameConfig.StartupTables.UnitConfigTable.GetOrDefault(PLAYERUNITCONFIGID);
                if (playerUnitCfg != null)
                {
                    baseMaxHp = playerUnitCfg.MaxHp;
                    baseAtk = playerUnitCfg.Atk;
                    baseAtkSpeed = playerUnitCfg.AttackSpeed;
                    baseDefense = playerUnitCfg.Defense;
                }

                GameBalanceConfig balance =
                    GameConfig.StartupTables.GameBalanceConfigTable.GetOrDefault(GameDefine.BalanceID.DEFAULT);
                if (balance != null)
                {
                    caps = CombatBalanceCaps.FromConfig(balance);
                }

                budgetConfigs = GameConfig.StartupTables.SystemPowerBudgetConfigTable.DataList;
            }

            m_equippedCalcBuffer.Clear();
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || !entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config != null)
                {
                    m_equippedCalcBuffer.Add(new EquippedItemSnapshot(config, entry.Level, entry.AscendTier));
                }
            }

            m_contributionBuffer.Clear();
            m_contributionBuffer.Add(PlayerStatComposer.BuildEquipmentContribution(m_equippedCalcBuffer));

            PlayerStatComposer composer = new PlayerStatComposer(caps, budgetConfigs);
            int highestCleared = GetSaveModel().Data.HighestClearedLevelID;
            return composer.Compose(
                baseMaxHp,
                baseAtk,
                baseAtkSpeed,
                baseDefense,
                DEFAULTBASECRITRATE,
                DEFAULTBASECRITDAMAGE,
                highestCleared,
                m_contributionBuffer);
        }

        /// <summary>
        /// 获取当前武器槽穿戴装备对应的战斗武器 ID；未穿戴武器时安全回退至默认基础武器。
        /// </summary>
        /// <param name="fallbackWeaponID">未穿戴武器时的兜底武器 ID（默认 1 玩具水枪）。</param>
        /// <returns>进局应装备的 WeaponConfig ID。</returns>
        public int GetEquippedWeaponID(int fallbackWeaponID = 1)
        {
            if (TryGetEquippedSnapshot(EEquipmentSlot.Weapon, out EquipmentItemSnapshot weapon) &&
                weapon.WeaponID > 0)
            {
                return weapon.WeaponID;
            }

            return fallbackWeaponID;
        }

        /// <summary>
        /// 汇总当前 6 个穿戴槽位的武器升阶阶数与紫装 3 阶终极觉醒位掩码（供 BattleEnterState 注入 PlayerUnit）。
        /// </summary>
        /// <returns>纯值类型的玩家进局装备升阶与觉醒档案。</returns>
        public PlayerEquipmentAwakeningProfile BuildAwakeningProfile()
        {
            int ownedWeaponID = 0;
            int weaponAscendTier = 0;
            EEquipmentAwakeningFlags activeAwakenings = EEquipmentAwakeningFlags.None;

            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || !entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null)
                {
                    continue;
                }

                if (config.Slot == EEquipmentSlot.Weapon && config.WeaponId > 0)
                {
                    ownedWeaponID = config.WeaponId;
                    weaponAscendTier = Mathf.Clamp(entry.AscendTier, 0, 3);
                }

                if (config.Quality == EEquipmentQuality.Purple && entry.AscendTier >= 3)
                {
                    activeAwakenings |= ResolveAwakeningFlag(config.AwakeningDescKey);
                }
            }

            return new PlayerEquipmentAwakeningProfile(ownedWeaponID, weaponAscendTier, activeAwakenings);
        }

        /// <summary>
        /// 调试辅助方法：将当前穿戴中的全部紫色装备直接提升至 3 阶（用于实机快速验收 1/2/3 阶机制与觉醒大招）。
        /// </summary>
        /// <returns>本次被升级至 3 阶的穿戴紫装数量。</returns>
        public int MaxAscendEquippedPurpleGearForDebug()
        {
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            int updatedCount = 0;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null || !entry.IsEquipped)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null || config.Quality != EEquipmentQuality.Purple)
                {
                    continue;
                }

                if (entry.AscendTier < 3)
                {
                    entry.AscendTier = 3;
                    updatedCount++;
                }
            }

            if (updatedCount > 0)
            {
                GetSaveModel().RequestSave();
                EquipmentChanged?.Invoke();
            }

            return updatedCount;
        }

        /// <summary>
        /// 调试辅助方法：一键发放配置表中全部武器各一件，并直接拉满至该品质的最高等级与最高阶数。
        /// </summary>
        /// <returns>本次发放的满级满阶武器数量。</returns>
        public int GrantAllMaxLevelWeaponsForDebug()
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return 0;
            }

            PlayerSaveModel saveModel = GetSaveModel();
            PlayerSaveData save = saveModel.Data;
            IReadOnlyList<EquipmentConfig> allEquipments = GameConfig.StartupTables.EquipmentConfigTable.DataList;
            int grantedCount = 0;

            for (int index = 0; index < allEquipments.Count; index++)
            {
                EquipmentConfig config = allEquipments[index];
                if (config == null || config.Id <= 0 || !config.IsOnline || config.Slot != EEquipmentSlot.Weapon)
                {
                    continue;
                }

                EquipmentQualityRuleConfig rule = ResolveQualityRule(config.Quality);
                int maxLevel = rule != null && rule.MaxLevel > 0 ? rule.MaxLevel : 20;
                int maxAscend = rule != null && rule.MaxAscend >= 0 ? rule.MaxAscend : 1;

                if (save.NextEquipmentUid <= 0)
                {
                    save.NextEquipmentUid = 1;
                }

                int uid = save.NextEquipmentUid++;
                save.Equipments.Add(new EquipmentSaveEntry
                {
                    Uid = uid,
                    ConfigID = config.Id,
                    Level = maxLevel,
                    AscendTier = maxAscend,
                    IsEquipped = false,
                });
                grantedCount++;
            }

            if (grantedCount > 0)
            {
                saveModel.RequestSave();
                EquipmentChanged?.Invoke();
            }

            return grantedCount;
        }

        private static EEquipmentAwakeningFlags ResolveAwakeningFlag(string awakeningDescKey)
        {
            switch (awakeningDescKey)
            {
                case "awake_wp_em_desc":
                case "awake_em_cannon":
                    return EEquipmentAwakeningFlags.WeaponEmBeam;
                case "awake_wp_flame_desc":
                case "awake_flame_launcher":
                    return EEquipmentAwakeningFlags.WeaponFlameZone;
                case "awake_wp_frost_desc":
                case "awake_frost_gatling":
                    return EEquipmentAwakeningFlags.WeaponFrostNova;
                case "awake_gloves_desc":
                    return EEquipmentAwakeningFlags.GlovesCritSurge;
                case "awake_battery_desc":
                    return EEquipmentAwakeningFlags.BatteryOvercharge;
                case "awake_vest_desc":
                    return EEquipmentAwakeningFlags.VestThornsShield;
                case "awake_helmet_desc":
                    return EEquipmentAwakeningFlags.HelmetElitePierce;
                case "awake_spring_desc":
                    return EEquipmentAwakeningFlags.SpringWaveBoost;
                default:
                    return EEquipmentAwakeningFlags.None;
            }
        }

        /// <summary>
        /// 收集玩家背包中已拥有的全部战斗武器 ID（写入 BattleContext.OwnedWeaponIDs 供三选一排重）。
        /// </summary>
        /// <param name="results">接收武器 ID 集合的目标容器。</param>
        public void CollectOwnedWeaponIDs(ISet<int> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config != null && config.Slot == EEquipmentSlot.Weapon && config.WeaponId > 0)
                {
                    results.Add(config.WeaponId);
                }
            }
        }

        /// <summary>
        /// 获取装备部位对应的中文名称。
        /// </summary>
        /// <param name="slot">装备槽位枚举。</param>
        /// <returns>中文部位名称。</returns>
        public static string GetSlotDisplayName(EEquipmentSlot slot)
        {
            switch (slot)
            {
                case EEquipmentSlot.Weapon: return "武器";
                case EEquipmentSlot.Gloves: return "手套";
                case EEquipmentSlot.Battery: return "电池";
                case EEquipmentSlot.Vest: return "背心";
                case EEquipmentSlot.Helmet: return "头盔";
                case EEquipmentSlot.Spring: return "弹簧";
                default: return "装备";
            }
        }

        /// <summary>
        /// 获取装备品质对应的中文标签。
        /// </summary>
        /// <param name="quality">品质档位枚举。</param>
        /// <returns>中文品质名称。</returns>
        public static string GetQualityDisplayName(EEquipmentQuality quality)
        {
            switch (quality)
            {
                case EEquipmentQuality.Purple: return "史诗";
                case EEquipmentQuality.Blue: return "精良";
                default: return "普通";
            }
        }

        /// <summary>
        /// 获取武器自带的战斗机制富文本说明（使用专门高亮颜色标明多发弹道、穿透、范围爆炸与控制效果）。
        /// </summary>
        /// <param name="weaponID">关联武器配置 ID。</param>
        /// <returns>带富文本配色标签的中文武器特性描述；非武器或无特性时返回空字符串。</returns>
        public static string ResolveWeaponTraitDescription(int weaponID)
        {
            switch (weaponID)
            {
                case 1:
                    return "发射高压水弹，命中附带 <color=#6AE4FF>减速</color> 与 <color=#FFD84D>击退</color> 效果";
                case 2:
                    return "高速连射，<color=#FFD84D>单次扇形发射 3 颗泡泡弹</color>，群体清理效率极高";
                case 3:
                    return "高伤穿甲弹，<color=#6BFFB8>可穿透 3 名敌人</color>，<color=#FFD84D>优先瞄准精英目标</color>";
                case 4:
                    return "轻快连发，<color=#FFD84D>单次发射 2 颗弹丸</color>，火力覆盖范围更广";
                case 5:
                    return "高压脉冲弹，<color=#6BFFB8>穿透 2 名敌人</color> 并触发 <color=#6AE4FF>连锁电弧</color> 弹射";
                case 6:
                    return "向怪堆抛射高爆榴弹，造成 <color=#FF9E44>范围爆炸与持续灼烧</color>";
                case 7:
                    return "高速连射，<color=#FFD84D>单次扇形发射 3 颗穿透冰晶</color>，" +
                        "<color=#6AE4FF>穿透 2 名敌人并概率冰冻</color>";
                case 8:
                    return "发射寒霜冰箭，<color=#6BFFB8>穿透 2 名敌人</color>，命中附带 <color=#6AE4FF>减速与概率冰冻</color>";
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// 获取升阶副属性枚举对应的简短中文名称（供左右分栏等高属性行展示）。
        /// </summary>
        /// <param name="attr">升阶副属性枚举。</param>
        /// <returns>属性中文名称。</returns>
        public static string GetAscendSubAttrName(EEquipmentAscendAttr attr)
        {
            switch (attr)
            {
                case EEquipmentAscendAttr.WeaponPassive: return "攻击加成";
                case EEquipmentAscendAttr.CritRate: return "暴击率";
                case EEquipmentAscendAttr.CritDamage: return "暴击伤害";
                case EEquipmentAscendAttr.AttackSpeed: return "攻速";
                case EEquipmentAscendAttr.Defense: return "防御";
                case EEquipmentAscendAttr.WaveHealRatio: return "波间回血";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// 格式化升阶副属性的纯数值增幅文本（如 "+5%" 或 "+12"）。
        /// </summary>
        /// <param name="attr">升阶副属性枚举。</param>
        /// <param name="value">副属性数值。</param>
        /// <returns>格式化后的增幅数值文本。</returns>
        public static string FormatAscendSubAttrValue(EEquipmentAscendAttr attr, float value)
        {
            if (attr == EEquipmentAscendAttr.None)
            {
                return string.Empty;
            }

            if (attr == EEquipmentAscendAttr.Defense)
            {
                return $"+{Mathf.RoundToInt(value)}";
            }

            return $"+{Mathf.RoundToInt(value * 100f)}%";
        }

        /// <summary>
        /// 格式化升阶副属性的中文描述文案。
        /// </summary>
        /// <param name="attr">升阶副属性枚举。</param>
        /// <param name="value">副属性数值。</param>
        /// <returns>面向玩家展示的副词条描述。</returns>
        public static string FormatAscendSubAttr(EEquipmentAscendAttr attr, float value)
        {
            if (attr == EEquipmentAscendAttr.None || value <= 0f)
            {
                return string.Empty;
            }

            switch (attr)
            {
                case EEquipmentAscendAttr.WeaponPassive:
                    return $"攻击加成 +{Mathf.RoundToInt(value * 100f)}%";
                case EEquipmentAscendAttr.CritRate:
                    return $"暴击率 +{Mathf.RoundToInt(value * 100f)}%";
                case EEquipmentAscendAttr.CritDamage:
                    return $"暴击伤害 +{Mathf.RoundToInt(value * 100f)}%";
                case EEquipmentAscendAttr.AttackSpeed:
                    return $"攻击速度 +{Mathf.RoundToInt(value * 100f)}%";
                case EEquipmentAscendAttr.Defense:
                    return $"城墙防御 +{Mathf.RoundToInt(value)}";
                case EEquipmentAscendAttr.WaveHealRatio:
                    return $"波间回血 +{Mathf.RoundToInt(value * 100f)}%";
                default:
                    return string.Empty;
            }
        }

        protected override void OnDispose()
        {
            EquipmentChanged = null;
            m_equippedCalcBuffer.Clear();
            m_contributionBuffer.Clear();
        }

        private bool TryBuildSnapshot(EquipmentSaveEntry entry, out EquipmentItemSnapshot snapshot)
        {
            EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
            if (config == null)
            {
                snapshot = default;
                return false;
            }

            EquipmentQualityRuleConfig rule = ResolveQualityRule(config.Quality);
            int maxLevel = rule != null && rule.MaxLevel > 0 ? rule.MaxLevel : 20;
            int maxAscend = rule != null && rule.MaxAscend >= 0 ? rule.MaxAscend : 1;
            int ascendStep = rule != null && rule.AscendStepLevel > 0 ? rule.AscendStepLevel : 10;

            int level = Mathf.Clamp(entry.Level, 1, maxLevel);
            int tier = Mathf.Clamp(entry.AscendTier, 0, maxAscend);
            int currentTierCap = tier >= maxAscend ? maxLevel : Math.Min(maxLevel, (tier + 1) * ascendStep);
            bool isBlockedByAscend = level >= currentTierCap && tier < maxAscend;
            bool isMaxed = level >= maxLevel && tier >= maxAscend;

            float primaryValue = PlayerStatComposer.CalculateEquipmentPrimaryValue(config, level, tier);
            float nextLevelValue = level < maxLevel
                ? PlayerStatComposer.CalculateEquipmentPrimaryValue(config, level + 1, tier)
                : primaryValue;
            float nextAscendValue = tier < maxAscend
                ? PlayerStatComposer.CalculateEquipmentPrimaryValue(config, level, tier + 1)
                : primaryValue;
            float currentSub = PlayerStatComposer.CalculateEquipmentSubValue(config, tier);
            float nextAscendSub = tier < maxAscend
                ? PlayerStatComposer.CalculateEquipmentSubValue(config, tier + 1)
                : currentSub;

            CalculateNextUpgradeCost(level, rule, out int upgradeGold, out int upgradeParts);
            CalculateNextAscendCost(tier, rule, out int ascendGold, out int ascendParts);
            int duplicateCount = CountAvailableDuplicates(entry);
            CalculateLevelUpgradeInvestment(level, rule, out long resetGold, out long resetParts);
            CalculateDismantleRefund(level, tier, rule, out long dismantleGold, out long dismantleParts);

            InventoryModel inventory = ModelManager.Instance != null
                ? ModelManager.Instance.Get<InventoryModel>()
                : null;
            string displayName = inventory != null
                ? inventory.GetEquipmentDisplayName(config.Id)
                : config.NameKey;

            snapshot = new EquipmentItemSnapshot(
                entry.Uid,
                config.Id,
                displayName,
                config.Slot,
                config.Quality,
                config.PrimaryAttr,
                level,
                maxLevel,
                tier,
                maxAscend,
                entry.IsEquipped,
                primaryValue,
                nextLevelValue,
                nextAscendValue,
                config.AscendSubAttr,
                currentSub,
                nextAscendSub,
                config.WeaponId,
                config.IconPath,
                ResolveAwakeningDescription(config.AwakeningDescKey),
                isBlockedByAscend,
                isMaxed,
                upgradeGold,
                upgradeParts,
                ascendGold,
                ascendParts,
                duplicateCount,
                resetGold,
                resetParts,
                dismantleGold,
                dismantleParts);
            return true;
        }

        private EquipmentSaveEntry FindEntryByUid(int uid)
        {
            if (uid <= 0)
            {
                return null;
            }

            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry != null && entry.Uid == uid)
                {
                    return entry;
                }
            }

            return null;
        }

        private int CountAvailableDuplicates(EquipmentSaveEntry target)
        {
            int count = 0;
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry other = entries[index];
                if (other != null &&
                    other.Uid != target.Uid &&
                    !other.IsEquipped &&
                    other.ConfigID == target.ConfigID)
                {
                    count++;
                }
            }

            return count;
        }

        private EquipmentSaveEntry FindBestDuplicateMaterial(EquipmentSaveEntry target)
        {
            EquipmentSaveEntry best = null;
            List<EquipmentSaveEntry> entries = GetSaveModel().Data.Equipments;
            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry other = entries[index];
                if (other == null ||
                    other.Uid == target.Uid ||
                    other.IsEquipped ||
                    other.ConfigID != target.ConfigID)
                {
                    continue;
                }

                // 优先消耗未升阶、低等级的同名装备，最大程度避免误吞已培养副装备。
                if (best == null ||
                    other.AscendTier < best.AscendTier ||
                    (other.AscendTier == best.AscendTier && other.Level < best.Level))
                {
                    best = other;
                }
            }

            return best;
        }

        private static EquipmentSaveEntry FindBestEntryForSlot(
            List<EquipmentSaveEntry> entries,
            EEquipmentSlot slot)
        {
            EquipmentSaveEntry best = null;
            float bestPrimary = -1f;
            EEquipmentQuality bestQuality = EEquipmentQuality.Green;

            for (int index = 0; index < entries.Count; index++)
            {
                EquipmentSaveEntry entry = entries[index];
                if (entry == null)
                {
                    continue;
                }

                EquipmentConfig config = ResolveEquipmentConfig(entry.ConfigID);
                if (config == null || config.Slot != slot)
                {
                    continue;
                }

                float primary = PlayerStatComposer.CalculateEquipmentPrimaryValue(
                    config,
                    entry.Level,
                    entry.AscendTier);
                bool isBetter = best == null ||
                    primary > bestPrimary + 0.01f ||
                    (Mathf.Abs(primary - bestPrimary) <= 0.01f && config.Quality > bestQuality) ||
                    (Mathf.Abs(primary - bestPrimary) <= 0.01f &&
                        config.Quality == bestQuality &&
                        entry.AscendTier > best.AscendTier);
                if (isBetter)
                {
                    best = entry;
                    bestPrimary = primary;
                    bestQuality = config.Quality;
                }
            }

            return best;
        }

        private static void CalculateNextUpgradeCost(
            int currentLevel,
            EquipmentQualityRuleConfig rule,
            out int goldCost,
            out int partCost)
        {
            int goldBase = rule != null ? rule.UpgradeGoldBase : 100;
            int goldStep = rule != null ? rule.UpgradeGoldStep : 40;
            int partBase = rule != null ? rule.UpgradePartBase : 1;
            int partInterval = rule != null && rule.UpgradePartInterval > 0 ? rule.UpgradePartInterval : 5;

            int offset = Math.Max(0, currentLevel - 1);
            goldCost = goldBase + (offset * goldStep);
            partCost = partBase + (offset / partInterval);
        }

        private static void CalculateNextAscendCost(
            int currentTier,
            EquipmentQualityRuleConfig rule,
            out int goldCost,
            out int partCost)
        {
            int nextTier = Math.Max(1, currentTier + 1);
            int goldBase = rule != null ? rule.AscendGoldBase : 800;
            int partBase = rule != null ? rule.AscendPartBase : 5;
            goldCost = goldBase * nextTier;
            partCost = partBase * nextTier;
        }

        private static void CalculateLevelUpgradeInvestment(
            int currentLevel,
            EquipmentQualityRuleConfig rule,
            out long totalGold,
            out long totalParts)
        {
            totalGold = 0;
            totalParts = 0;
            for (int lv = 1; lv < currentLevel; lv++)
            {
                CalculateNextUpgradeCost(lv, rule, out int stepGold, out int stepParts);
                totalGold += stepGold;
                totalParts += stepParts;
            }
        }

        private static void CalculateTotalInvestedUpgradeMaterials(
            int currentLevel,
            int currentTier,
            EquipmentQualityRuleConfig rule,
            out long totalGold,
            out long totalParts)
        {
            CalculateLevelUpgradeInvestment(currentLevel, rule, out totalGold, out totalParts);
            for (int tier = 0; tier < currentTier; tier++)
            {
                CalculateNextAscendCost(tier, rule, out int ascendGold, out int ascendParts);
                totalGold += ascendGold;
                totalParts += ascendParts;
            }
        }

        private static void CalculateDismantleRefund(
            int currentLevel,
            int currentTier,
            EquipmentQualityRuleConfig rule,
            out long refundGold,
            out long refundParts)
        {
            long baseGold = rule != null ? rule.RecycleGold : 150;
            long baseParts = rule != null ? rule.RecycleParts : 3;
            CalculateTotalInvestedUpgradeMaterials(
                currentLevel,
                currentTier,
                rule,
                out long invGold,
                out long invParts);

            // 分解返还 = 品质基础分解产出 + 已投入强化/升阶材料的 70%（30% 损耗）。
            refundGold = baseGold + (long)Math.Floor(invGold * DISMANTLEREFUNDRATIO);
            refundParts = baseParts + (long)Math.Floor(invParts * DISMANTLEREFUNDRATIO);
        }

        private static string ResolveAwakeningDescription(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            switch (key)
            {
                case "awake_wp_em_desc":
                case "awake_em_cannon":
                    return "3阶觉醒：每发射 4 枪释放贯穿全屏的紫金电磁雷束";
                case "awake_wp_flame_desc":
                case "awake_flame_launcher":
                    return "3阶觉醒：榴弹爆裂后在落点残留 3 秒持续灼烧焦土";
                case "awake_wp_frost_desc":
                case "awake_frost_gatling":
                    return "3阶觉醒：累计冰冻敌人 5 次释放全场寒霜冲击波";
                case "awake_gloves_desc":
                    return "3阶觉醒：暴击命中后短时提升全武器暴击伤害";
                case "awake_battery_desc":
                    return "3阶觉醒：持续射击充能并触发超载攻速增幅";
                case "awake_vest_desc":
                    return "3阶觉醒：城墙受击时释放反伤护盾减免伤害";
                case "awake_helmet_desc":
                    return "3阶觉醒：对精英与首领目标造成额外暴击穿透";
                case "awake_spring_desc":
                    return "3阶觉醒：波次结束额外回复城墙生命并强化击退";
                default:
                    return string.Empty;
            }
        }

        private static bool MatchesSelectedQuality(
            EEquipmentQuality quality,
            bool includeGreen,
            bool includeBlue,
            bool includePurple)
        {
            switch (quality)
            {
                case EEquipmentQuality.Green: return includeGreen;
                case EEquipmentQuality.Blue: return includeBlue;
                case EEquipmentQuality.Purple: return includePurple;
                default: return false;
            }
        }

        private static EquipmentConfig ResolveEquipmentConfig(int configID)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            return GameConfig.StartupTables.EquipmentConfigTable.GetOrDefault(configID);
        }

        private static EquipmentQualityRuleConfig ResolveQualityRule(EEquipmentQuality quality)
        {
            if (!GameConfig.IsStartupLoaded || GameConfig.StartupTables == null)
            {
                return null;
            }

            IReadOnlyList<EquipmentQualityRuleConfig> list =
                GameConfig.StartupTables.EquipmentQualityRuleConfigTable.DataList;
            for (int index = 0; index < list.Count; index++)
            {
                EquipmentQualityRuleConfig rule = list[index];
                if (rule != null && rule.Quality == quality)
                {
                    return rule;
                }
            }

            return null;
        }

        private static PlayerSaveModel GetSaveModel()
        {
            return ModelManager.Instance.Get<PlayerSaveModel>();
        }

        private sealed class EquipmentSnapshotComparer : IComparer<EquipmentItemSnapshot>
        {
            public int Compare(EquipmentItemSnapshot left, EquipmentItemSnapshot right)
            {
                int equipCmp = right.IsEquipped.CompareTo(left.IsEquipped);
                if (equipCmp != 0)
                {
                    return equipCmp;
                }

                int qualityCmp = right.Quality.CompareTo(left.Quality);
                if (qualityCmp != 0)
                {
                    return qualityCmp;
                }

                int tierCmp = right.AscendTier.CompareTo(left.AscendTier);
                if (tierCmp != 0)
                {
                    return tierCmp;
                }

                int levelCmp = right.Level.CompareTo(left.Level);
                if (levelCmp != 0)
                {
                    return levelCmp;
                }

                int slotCmp = left.Slot.CompareTo(right.Slot);
                if (slotCmp != 0)
                {
                    return slotCmp;
                }

                return left.Uid.CompareTo(right.Uid);
            }
        }
    }
}
