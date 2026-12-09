using System.Globalization;
using AlloyFramework;
using AlloyFramework.GM;
using UnityEngine.Scripting;

namespace Game.Battle
{
    /// <summary>
    /// 战斗倍速与关卡状态机调试 GM 命令集合，供开发期快速验证流程。
    /// </summary>
    [Preserve]
    public sealed class BattleGMCommands
    {
        private const int DEFAULTGMLEVELID = 1001; // GM 快捷进入的默认关卡 ID。

        /// <summary>
        /// 按字符串参数设置战斗倍速（1~8 倍速）。
        /// </summary>
        /// <param name="speedText">倍速数值文本，如 2、3、8。</param>
        [Preserve]
        [GMCommand("战斗/设置倍速(1-8)")]
        public void SetBattleSpeed(string speedText)
        {
            float speed;
            if (!float.TryParse(
                    speedText,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out speed))
            {
                AlloyDebug.Warning($"[BattleGM] 倍速参数无效：{speedText}，请输入 1~8 之间的数字。");
                return;
            }

            BattleFlowManager.Instance.SetGMBattleSpeed(speed);
        }

        /// <summary>
        /// 一键在 8 倍速与 1 倍速之间切换。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/切换8倍速")]
        public void ToggleEightTimesSpeed()
        {
            float targetSpeed = BattleFlowManager.Instance.BattleSpeed >= BattleClock.MAXGMBATTLESPEED - 0.01f
                ? BattleClock.DEFAULTBATTLESPEED
                : BattleClock.MAXGMBATTLESPEED;
            BattleFlowManager.Instance.SetGMBattleSpeed(targetSpeed);
        }

        /// <summary>
        /// 快捷启动默认关卡 1001，用于跳过首页按钮直接联调状态机。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/进入测试关卡")]
        public void StartDefaultLevel()
        {
            BattleFlowManager.Instance.StartLevel(DEFAULTGMLEVELID);
        }

        /// <summary>
        /// 在战斗中一键模拟当前波次清空。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/强制本波胜利")]
        public void CompleteCurrentWave()
        {
            BattleFlowManager.Instance.CompleteCurrentWave();
        }

        /// <summary>
        /// 在战斗中一键模拟防守失败。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/强制战斗失败")]
        public void ForceDefeat()
        {
            BattleFlowManager.Instance.FailBattle();
        }

        /// <summary>
        /// 在失败结算状态中模拟看视频原地复活。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/模拟视频原地复活")]
        public void SimulateVideoRevive()
        {
            BattleFlowManager.Instance.TryReviveByVideo();
        }

        /// <summary>
        /// 在结算状态中确认退出关卡，进入资源卸载与回收。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/确认结算退出")]
        public void ConfirmExitResult()
        {
            BattleFlowManager.Instance.ConfirmExitResult();
        }

        /// <summary>
        /// 运行战斗系统 1~10 阶段无渲染纯逻辑验证套件。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/运行10阶段无渲染验证")]
        public void RunAllBattleVerification()
        {
            BattleSystemVerifier.RunAll(GameConfig.StartupTables);
        }

        /// <summary>
        /// 运行 Buff 与技能系统 1~10 阶段无渲染纯逻辑验证套件。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/运行Buff与技能10阶段验证")]
        public void RunAllBuffVerification()
        {
            BuffSystemVerifier.RunAll(GameConfig.StartupTables);
        }

        /// <summary>
        /// 运行子弹与武器系统 1~4 阶段无渲染纯逻辑验证套件（含 60+ 池复用压力验证）。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/运行子弹与武器全阶段验证")]
        public void RunAllBulletVerification()
        {
            BulletSystemVerifier.RunAll(GameConfig.StartupTables);
        }
    }
}
