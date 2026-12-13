using System;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 紫色装备 3 阶终极觉醒位掩码（由 EquipmentModel 在进局边界翻译，运行时战斗逻辑不持有 Config 对象）。
    /// </summary>
    [Flags]
    public enum EEquipmentAwakeningFlags
    {
        /// <summary>无已激活的 3 阶觉醒。</summary>
        None = 0,

        /// <summary>紫·电磁脉冲炮 3 阶：每发射 4 枪释放贯穿全屏的紫金电磁雷束。</summary>
        WeaponEmBeam = 1 << 0,

        /// <summary>紫·烈焰榴弹炮 3 阶：榴弹爆裂后在落点残留 3 秒持续灼烧焦土。</summary>
        WeaponFlameZone = 1 << 1,

        /// <summary>紫·寒霜水晶炮 3 阶：累计冰冻敌人 5 次释放全场寒霜冲击波。</summary>
        WeaponFrostNova = 1 << 2,

        /// <summary>紫·雷霆手套 3 阶：暴击命中后 3 秒内提升全武器暴击伤害。</summary>
        GlovesCritSurge = 1 << 3,

        /// <summary>紫·核能电池 3 阶：持续射击充能并触发 4 秒超载攻速增幅。</summary>
        BatteryOvercharge = 1 << 4,

        /// <summary>紫·合金战甲 3 阶：城墙受击时释放反伤护盾减免 20% 伤害并反伤攻击者。</summary>
        VestThornsShield = 1 << 5,

        /// <summary>紫·星际头盔 3 阶：对精英与首领目标造成额外暴击与穿甲伤害。</summary>
        HelmetElitePierce = 1 << 6,

        /// <summary>紫·超导弹簧 3 阶：波次结束额外回复城墙生命并强化击退距离。</summary>
        SpringWaveBoost = 1 << 7,
    }

    /// <summary>
    /// 玩家进局装备升阶与 3 阶觉醒运行时快照（纯值类型，解耦战斗核心与局外存档/配表）。
    /// </summary>
    public readonly struct PlayerEquipmentAwakeningProfile
    {
        /// <summary>无升阶与无觉醒的默认空档案。</summary>
        public static readonly PlayerEquipmentAwakeningProfile EMPTY =
            new PlayerEquipmentAwakeningProfile(0, 0, EEquipmentAwakeningFlags.None);

        /// <summary>
        /// 构造玩家进局装备升阶与觉醒档案。
        /// </summary>
        /// <param name="ownedWeaponID">玩家进局穿戴武器对应的 WeaponConfig ID（0 表示未穿戴武器）。</param>
        /// <param name="weaponAscendTier">玩家进局穿戴武器的当前升阶阶数（0~3）。</param>
        /// <param name="activeAwakenings">当前全身穿戴装备已激活的全部 3 阶觉醒位掩码。</param>
        public PlayerEquipmentAwakeningProfile(
            int ownedWeaponID,
            int weaponAscendTier,
            EEquipmentAwakeningFlags activeAwakenings)
        {
            OwnedWeaponID = ownedWeaponID;
            WeaponAscendTier = Mathf.Clamp(weaponAscendTier, 0, 3);
            ActiveAwakenings = activeAwakenings;
        }

        /// <summary>玩家进局穿戴武器对应的武器 ID。</summary>
        public int OwnedWeaponID { get; }

        /// <summary>玩家进局穿戴武器的升阶阶数（0~3）。</summary>
        public int WeaponAscendTier { get; }

        /// <summary>全身穿戴装备已激活的 3 阶觉醒位掩码。</summary>
        public EEquipmentAwakeningFlags ActiveAwakenings { get; }

        /// <summary>
        /// 判断是否已激活指定的 3 阶觉醒效果。
        /// </summary>
        /// <param name="flag">要查询的觉醒标记。</param>
        /// <returns>已激活返回 true。</returns>
        public bool HasAwakening(EEquipmentAwakeningFlags flag)
        {
            return flag != EEquipmentAwakeningFlags.None && (ActiveAwakenings & flag) == flag;
        }

        /// <summary>
        /// 查询当前手持目标武器时生效的升阶阶数（仅当实际手持该局外穿戴武器时返回阶数，避免串用到体验卡）。
        /// </summary>
        /// <param name="activeWeaponID">玩家当前正在使用的 WeaponConfig ID。</param>
        /// <param name="targetWeaponID">要查询强化的目标武器 ID。</param>
        /// <returns>生效的升阶阶数（0~3）。</returns>
        public int GetActiveWeaponTier(int activeWeaponID, int targetWeaponID)
        {
            if (targetWeaponID <= 0 || activeWeaponID != targetWeaponID || OwnedWeaponID != targetWeaponID)
            {
                return 0;
            }

            return WeaponAscendTier;
        }
    }
}
