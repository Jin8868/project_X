using AlloyFramework;
using Game.Data;
using Game.RedDot;

namespace Game
{
    /// <summary>业务 Model 和 UIModel 的统一注册入口。</summary>
    public static class GameModelRegistration
    {
        /// <summary>
        /// 注册全部业务 Model 类型；只登记类型，首次 Get 时才创建和初始化。
        /// </summary>
        public static void RegisterModels()
        {
            // 注册玩家本地存档、系统设置、货币背包、体力恢复、货币补给、装备养成、抽卡、转盘、七日签到与红点汇总模型。
            ModelManager.Instance.Register<PlayerSaveModel>();
            ModelManager.Instance.Register<SettingsModel>();
            ModelManager.Instance.Register<StaminaModel>();
            ModelManager.Instance.Register<InventoryModel>();
            ModelManager.Instance.Register<CurrencySupplyModel>();
            ModelManager.Instance.Register<EquipmentModel>();
            ModelManager.Instance.Register<GachaModel>();
            ModelManager.Instance.Register<WheelModel>();
            ModelManager.Instance.Register<SevenDayModel>();
            ModelManager.Instance.Register<RedDotModel>();
        }
    }
}
