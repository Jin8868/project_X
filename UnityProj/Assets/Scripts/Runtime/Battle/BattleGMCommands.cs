using System.Collections.Generic;
using System.Globalization;
using AlloyFramework;
using AlloyFramework.GM;
using AlloyFramework.UI;
using Game.Config;
using Game.Data;
using Game.UI;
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
        private const int BOSSTESTLEVELID = 1010; // GM 霸王龙 Boss 测试默认关卡 ID（1-10 霸王龙总攻）。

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
        /// 直接跳关到第 N 关（支持输入关序 1~200 或关卡配置 ID 1001~1200）：同步更新存档进度，未在战斗中时立即进入该关。
        /// </summary>
        /// <param name="stageText">目标关序（如 50）或关卡 ID（如 1050）。</param>
        [Preserve]
        [GMCommand("战斗/跳关到第N关(1-200)")]
        public void JumpToStage(string stageText)
        {
            int rawNumber;
            if (string.IsNullOrWhiteSpace(stageText) ||
                !int.TryParse(stageText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out rawNumber) ||
                rawNumber <= 0)
            {
                AlloyDebug.Warning($"[BattleGM] 跳关参数无效：{stageText}，请输入正整数关序（如 1~200）或关卡 ID（如 1001~1200）。");
                return;
            }

            // 兼容两种输入：小于 FIRST（1001）按 1 基关序换算，大于等于 FIRST 按关卡配置 ID 直接定位。
            int targetLevelID = rawNumber >= GameDefine.LevelID.FIRST
                ? rawNumber
                : GameDefine.LevelID.FIRST + rawNumber - 1;
            int displayIndex = targetLevelID - GameDefine.LevelID.FIRST + 1;

            // 若配置表已加载，则校验目标关卡是否存在并提示有效范围。
            if (GameConfig.IsStartupLoaded && GameConfig.StartupTables != null)
            {
                LevelConfigTable table = GameConfig.StartupTables.LevelConfigTable;
                if (table.GetOrDefault(targetLevelID) == null)
                {
                    IReadOnlyList<LevelConfig> allLevels = table.DataList;
                    int maxStage = allLevels != null ? allLevels.Count : 0;
                    AlloyDebug.Warning(
                        $"[BattleGM] 未找到第 {displayIndex} 关（ID={targetLevelID}），当前有效范围：1~{maxStage}。");
                    return;
                }
            }

            // 同步存档进度到目标关卡，确保大厅与结算均按第 N 关显示与推进。
            if (ModelManager.Instance != null)
            {
                ModelManager.Instance.Get<PlayerSaveModel>().SetCurrentStageForDebug(targetLevelID);
            }

            if (BattleFlowManager.Instance.IsRunning)
            {
                AlloyDebug.Log(
                    $"[BattleGM] 已将关卡进度切换至第 {displayIndex} 关（ID={targetLevelID}），" +
                    "当前正处于战斗中，退出本局后即可直接挑战。");
                return;
            }

            BattleFlowManager.Instance.StartLevel(targetLevelID, isFirstClear: true);
            AlloyDebug.Log($"[BattleGM] 已直接跳关并进入第 {displayIndex} 关（ID={targetLevelID}）。");
        }

        /// <summary>
        /// 切换城墙无敌开关（城墙受击不掉血但保留受击特效与飘字，专用于测试 Boss 攻击动作）。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/切换城墙无敌(测Boss)")]
        public void ToggleWallInvincible()
        {
            bool isInvincible = BattleFlowManager.Instance.ToggleWallInvincible();
            UIManager.Instance?.ShowTips(isInvincible ? "城墙无敌：已开启" : "城墙无敌：已关闭");
        }

        /// <summary>
        /// 开启城墙无敌并进入单霸王龙技能验收关（不刷小怪，仅刷 1 只霸王龙完整演示远程火球与近战爪击）。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/进入霸王龙Boss验收关(单Boss+无敌)")]
        public void StartBossTestStage()
        {
            bool started = BattleFlowManager.Instance.StartBossTestStage(BOSSTESTLEVELID);
            if (started)
            {
                UIManager.Instance?.ShowTips("已开启城墙无敌，进入单霸王龙技能验收关");
                return;
            }

            UIManager.Instance?.ShowTips("已开启城墙无敌（请先退出当前战斗再进入 Boss 验收关）");
        }

        /// <summary>
        /// 进入 5 怪静止无限复活的木桩测试关（专用于测试武器换装、三选一与 3 阶觉醒特效）。
        /// </summary>
        [Preserve]
        [GMCommand("战斗/进入木桩测试关(5怪无限复活)")]
        public void StartTrainingSandbox()
        {
            BattleFlowManager.Instance.StartTrainingSandbox();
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
    }
}
