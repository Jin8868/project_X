namespace Game.UI
{
    /// <summary>
    /// 通用货币补给弹窗的打开参数。
    /// </summary>
    public sealed class CurrencySupplyUIData
    {
        /// <summary>
        /// 目标补给的货币配置 ID（来自 GameDefine.ItemID）。
        /// </summary>
        public int CurrencyID { get; }

        /// <summary>
        /// 创建货币补给弹窗打开参数。
        /// </summary>
        /// <param name="currencyID">目标货币配置 ID。</param>
        public CurrencySupplyUIData(int currencyID)
        {
            CurrencyID = currencyID;
        }
    }
}
