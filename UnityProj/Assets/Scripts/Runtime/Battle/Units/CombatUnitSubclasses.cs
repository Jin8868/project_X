using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 己方战斗单位薄子类：归属 Player 阵营，并持有运行时可切换的武器引用。
    /// </summary>
    public sealed class PlayerUnit : CombatUnitBase
    {
        private IWeapon m_weapon; // 可选自定义武器接口引用。
        private WeaponConfig m_equippedWeapon; // 当前装备的配置表武器引用（运行时换枪立即生效）。
        private float m_waveHealRatio; // 弹簧槽升阶提供的波间城墙回血比例（0~0.35）。
        private PlayerEquipmentAwakeningProfile m_equipmentProfile; // 进局穿戴装备的升阶与 3 阶觉醒档案。

        /// <summary>
        /// 构造己方阵营单位。
        /// </summary>
        public PlayerUnit() : base(EBattleFaction.Player)
        {
        }

        /// <summary>
        /// 当玩家运行时切换武器（含三选一紫武体验卡）时触发，供 Spine 表现层更换武器挂件与流光。
        /// </summary>
        public event System.Action<PlayerUnit, WeaponConfig> OnWeaponChanged;

        /// <summary>
        /// 获取当前装备的自定义武器接口引用。
        /// </summary>
        public IWeapon Weapon => m_weapon;

        /// <summary>
        /// 获取当前装备的配置表武器引用（弹速、射速、散布、触发系数与穿透全由武器配置决定）。
        /// </summary>
        public WeaponConfig EquippedWeapon => m_equippedWeapon;

        /// <summary>
        /// 获取或设置波间自动回复的最大生命值比例（由弹簧槽升阶副属性写入）。
        /// </summary>
        public float WaveHealRatio
        {
            get => m_waveHealRatio;
            set => m_waveHealRatio = UnityEngine.Mathf.Clamp(value, 0f, 0.35f);
        }

        /// <summary>
        /// 获取当前进局装备升阶与 3 阶觉醒档案。
        /// </summary>
        public PlayerEquipmentAwakeningProfile EquipmentProfile => m_equipmentProfile;

        /// <summary>
        /// 写入玩家本局穿戴装备的升阶阶数与 3 阶觉醒掩码（在 BattleEnterState 进局边界调用）。
        /// </summary>
        /// <param name="profile">玩家进局装备升阶与觉醒档案。</param>
        public void SetEquipmentProfile(PlayerEquipmentAwakeningProfile profile)
        {
            m_equipmentProfile = profile;
        }

        /// <summary>
        /// 查询当前玩家是否已激活指定的紫装 3 阶觉醒效果。
        /// </summary>
        /// <param name="flag">要查询的觉醒标记。</param>
        /// <returns>已激活返回 true。</returns>
        public bool HasAwakening(EEquipmentAwakeningFlags flag)
        {
            return m_equipmentProfile.HasAwakening(flag);
        }

        /// <summary>
        /// 查询玩家当前实际手持目标武器时生效的升阶阶数（0~3）。
        /// </summary>
        /// <param name="targetWeaponID">要查询强化的目标武器 ID。</param>
        /// <returns>生效的升阶阶数。</returns>
        public int GetActiveWeaponAscendTier(int targetWeaponID)
        {
            int activeID = m_equippedWeapon != null ? m_equippedWeapon.Id : 0;
            return m_equipmentProfile.GetActiveWeaponTier(activeID, targetWeaponID);
        }

        /// <summary>
        /// 运行时切换玩家装备的自定义武器接口。
        /// </summary>
        /// <param name="weapon">新的武器实现（可传 null 卸下）。</param>
        public void EquipWeapon(IWeapon weapon)
        {
            m_weapon = weapon;
        }

        /// <summary>
        /// 运行时切换玩家装备的配置表武器（换武器 = 换配置引用，射速、子弹、散布与 Spine 样式全跟随）。
        /// </summary>
        /// <param name="weaponConfig">新的武器配置记录（传 null 卸下武器）。</param>
        public void EquipWeapon(WeaponConfig weaponConfig)
        {
            m_equippedWeapon = weaponConfig;
            OnWeaponChanged?.Invoke(this, weaponConfig);
        }

        /// <summary>
        /// 按武器配置 ID 从当前战斗配置仓库切换武器。
        /// </summary>
        /// <param name="weaponID">weapons 表中的武器 ID。</param>
        /// <returns>找到配置并切换成功返回 true。</returns>
        public bool EquipWeaponByID(int weaponID)
        {
            if (Simulation == null || Simulation.ConfigRepository == null)
            {
                return false;
            }

            WeaponConfig config;
            if (!Simulation.ConfigRepository.TryGetWeapon(weaponID, out config))
            {
                return false;
            }

            m_equippedWeapon = config;
            OnWeaponChanged?.Invoke(this, config);
            return true;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            OnWeaponChanged = null;
            m_weapon = null;
            m_equippedWeapon = null;
            m_waveHealRatio = 0f;
            m_equipmentProfile = PlayerEquipmentAwakeningProfile.EMPTY;
            base.OnDestroyInternal();
        }
    }

    /// <summary>
    /// 敌方怪物单位薄子类：归属 Enemy 阵营。
    /// </summary>
    public sealed class MonsterUnit : CombatUnitBase
    {
        /// <summary>
        /// 构造敌方阵营怪物单位。
        /// </summary>
        public MonsterUnit() : base(EBattleFaction.Enemy)
        {
        }
    }
}
