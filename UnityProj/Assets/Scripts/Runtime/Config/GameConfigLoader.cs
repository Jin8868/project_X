using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using Game.Config;

namespace Game
{
    internal sealed class GameConfigLoader : IAlloyConfigLoader
    {
        /// <summary>
        /// 全量加载游戏配置并注册业务配置表。
        /// </summary>
        /// <param name="config">用于注册配置表的框架配置入口。</param>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>表示异步加载过程的任务。</returns>
        public async UniTask LoadAsync(AlloyConfig config, CancellationToken cancellationToken)
        {
            // 加载全量启动配置并注册业务配置表。
            await GameConfig.LoadStartupAsync(cancellationToken);
            Tables tables = GameConfig.StartupTables;
            config.Register(new UIJumpConfigTableProvider(tables.UIJumpConfigTable));
            config.Register(new ItemConfigTableProvider(tables.ItemConfigTable));
            config.Register(new MonsterConfigTableProvider(tables.MonsterConfigTable));
            config.Register(new WaveConfigTableProvider(tables.WaveConfigTable));
            config.Register(new LevelConfigTableProvider(tables.LevelConfigTable));
            config.Register(new ArtConfigTableProvider(tables.ArtConfigTable));
            config.Register(new BehaviorConfigTableProvider(tables.BehaviorConfigTable));
            config.Register(new BehaviorConditionConfigTableProvider(tables.BehaviorConditionConfigTable));
            config.Register(new BehaviorStepConfigTableProvider(tables.BehaviorStepConfigTable));
            config.Register(new UnitConfigTableProvider(tables.UnitConfigTable));
            config.Register(new SkillConfigTableProvider(tables.SkillConfigTable));
            config.Register(new BulletEffectConfigTableProvider(tables.BulletEffectConfigTable));
            config.Register(new BulletConfigTableProvider(tables.BulletConfigTable));
            config.Register(new WeaponConfigTableProvider(tables.WeaponConfigTable));
            config.Register(new EquipmentConfigTableProvider(tables.EquipmentConfigTable));
            config.Register(new EquipmentQualityRuleConfigTableProvider(tables.EquipmentQualityRuleConfigTable));
            config.Register(new GachaBannerConfigTableProvider(tables.GachaBannerConfigTable));
            config.Register(new GachaPoolConfigTableProvider(tables.GachaPoolConfigTable));
            config.Register(new WheelConfigTableProvider(tables.WheelConfigTable));
            config.Register(new SevenDayConfigTableProvider(tables.SevenDayConfigTable));
            config.Register(new GameBalanceConfigTableProvider(tables.GameBalanceConfigTable));
            config.Register(new SystemPowerBudgetConfigTableProvider(tables.SystemPowerBudgetConfigTable));
            config.Register(new CurrencySupplyConfigTableProvider(tables.CurrencySupplyConfigTable));
        }

        /// <summary>
        /// 释放游戏配置加载器持有的资源。
        /// </summary>
        public void Unload()
        {
            GameConfig.UnloadStartup();
        }
    }
}
