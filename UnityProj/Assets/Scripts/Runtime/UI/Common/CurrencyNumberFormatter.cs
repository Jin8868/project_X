using System.Globalization;

namespace Game.UI
{
    /// <summary>
    /// 货币数量、体力与恢复倒计时格式化工具。
    /// </summary>
    public static class CurrencyNumberFormatter
    {
        private const long THOUSANDTHRESHOLD = 100000; // 达到 10 万开始缩写为 K。
        private const long MILLIONTHRESHOLD = 10000000; // 达到 1000 万开始缩写为 M。

        /// <summary>
        /// 将货币或道具数量格式化为适合顶部栏展示的紧凑字符串。
        /// </summary>
        /// <param name="amount">非负数量值。</param>
        /// <returns>格式化后的数量字符串。</returns>
        public static string FormatAmount(long amount)
        {
            if (amount < 0)
            {
                amount = 0;
            }

            if (amount >= MILLIONTHRESHOLD)
            {
                double millions = amount / 1000000.0;
                return $"{millions.ToString("0.#", CultureInfo.InvariantCulture)}M";
            }

            if (amount >= THOUSANDTHRESHOLD)
            {
                double thousands = amount / 1000.0;
                return $"{thousands.ToString("0.#", CultureInfo.InvariantCulture)}K";
            }

            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 格式化体力当前值与自然恢复上限（如 25/30）。
        /// </summary>
        /// <param name="current">当前体力。</param>
        /// <param name="max">自然恢复上限。</param>
        /// <returns>体力展示字符串。</returns>
        public static string FormatStamina(int current, int max)
        {
            int safeCurrent = current < 0 ? 0 : current;
            int safeMax = max < 0 ? 0 : max;
            return $"{safeCurrent}/{safeMax}";
        }

        /// <summary>
        /// 将剩余秒数格式化为 mm:ss 倒计时文本。
        /// </summary>
        /// <param name="totalSeconds">剩余秒数。</param>
        /// <returns>mm:ss 格式字符串。</returns>
        public static string FormatCountdown(int totalSeconds)
        {
            int safeSeconds = totalSeconds < 0 ? 0 : totalSeconds;
            int minutes = safeSeconds / 60;
            int seconds = safeSeconds % 60;
            return $"{minutes:00}:{seconds:00}";
        }
    }
}
