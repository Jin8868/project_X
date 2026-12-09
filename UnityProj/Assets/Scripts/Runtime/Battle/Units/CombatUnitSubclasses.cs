using Game.Config;

namespace Game.Battle
{
    /// <summary>
    /// 己方战斗单位薄子类：归属 Player 阵营，并持有运行时可切换的武器引用。
    /// </summary>
    public sealed class PlayerUnit : CombatUnitBase
    {
        private IWeapon m_weapon; // 当前装备的武器引用（弹丸系统接入前可为空）。

        /// <summary>
        /// 构造己方阵营单位。
        /// </summary>
        public PlayerUnit() : base(EBattleFaction.Player)
        {
        }

        /// <summary>
        /// 获取当前装备的武器引用。
        /// </summary>
        public IWeapon Weapon => m_weapon;

        /// <summary>
        /// 运行时切换玩家装备的武器。
        /// </summary>
        /// <param name="weapon">新的武器实现（可传 null 卸下）。</param>
        public void EquipWeapon(IWeapon weapon)
        {
            m_weapon = weapon;
        }

        /// <inheritdoc/>
        protected override void OnDestroyInternal()
        {
            m_weapon = null;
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
