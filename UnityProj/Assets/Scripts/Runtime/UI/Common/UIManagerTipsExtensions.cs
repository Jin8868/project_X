using Game.UI;

namespace AlloyFramework.UI
{
    /// <summary>
    /// UIManager 通用黑框上浮提示（Tips）扩展方法：业务层可直接通过 UIManager.Instance.ShowTips 快速调用。
    /// </summary>
    public static class UIManagerTipsExtensions
    {
        /// <summary>
        /// 弹出一条通用黑框文字上浮提示（默认展示 1.6 秒）。
        /// </summary>
        /// <param name="uiManager">UI 管理器实例。</param>
        /// <param name="message">需要展示的提示文案。</param>
        public static void ShowTips(this UIManager uiManager, string message)
        {
            if (uiManager == null)
            {
                AlloyDebug.Warning($"[CommonTips] UIManager 实例为空，跳过提示：{message}");
                return;
            }

            CommonTipsService.Instance.Show(message);
        }

        /// <summary>
        /// 弹出一条自定义展示时长的通用黑框文字上浮提示。
        /// </summary>
        /// <param name="uiManager">UI 管理器实例。</param>
        /// <param name="message">需要展示的提示文案。</param>
        /// <param name="durationSeconds">完整展示时长（秒）。</param>
        public static void ShowTips(this UIManager uiManager, string message, float durationSeconds)
        {
            if (uiManager == null)
            {
                AlloyDebug.Warning($"[CommonTips] UIManager 实例为空，跳过提示：{message}");
                return;
            }

            CommonTipsService.Instance.Show(message, durationSeconds);
        }

        /// <summary>
        /// 立即清空当前屏幕上全部正在播放的通用上浮提示。
        /// </summary>
        /// <param name="uiManager">UI 管理器实例。</param>
        public static void ClearTips(this UIManager uiManager)
        {
            if (uiManager == null)
            {
                return;
            }

            CommonTipsService.Instance.Clear();
        }
    }
}
