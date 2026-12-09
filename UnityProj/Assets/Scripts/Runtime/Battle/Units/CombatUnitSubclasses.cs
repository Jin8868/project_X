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

        /// <summary>
        /// 构造己方阵营单位。
        /// </summary>
        public PlayerUnit() : base(EBattleFaction.Player)
        {
        }

        /// <summary>
        /// 获取当前装备的自定义武器接口引用。
        /// </summary>
        public IWeapon Weapon => m_weapon;

        /// <summary>
        /// 获取当前装备的配置表武器引用（弹速、射速、散布、索敌与穿透全由武器配置决定）。
        /// </summary>
        public WeaponConfig EquippedWeapon => m_equippedWeapon;

        /// <summary>
        /// 运行时切换玩家装备的自定义武器接口。
        /// </summary>
        /// <param name="weapon">新的武器实现（可传 null 卸下）。</param>
        public void EquipWeapon(IWeapon weapon)
        {
            m_weapon = weapon;
        }

        /// <summary>
        /// 运行时切换玩家装备的配置表武器（换武器 = 换配置引用，射速、子弹与散布全跟随）。
        /// </summary>
        /// <param name="weaponConfig">新的武器配置记录（传 null 卸下武器）。</param>
        public void EquipWeapon(WeaponConfig weaponConfig)
        {
            m_equippedWeapon = weaponConfig;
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
            return true;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            m_weapon = null;
            m_equippedWeapon = null;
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
