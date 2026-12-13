using System;
using System.Threading;
using AlloyFramework;
using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using Game.Data;
using Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Battle
{
    /// <summary>
    /// 进入关卡状态：关闭大厅界面、初始化战斗模拟与玩家单位、挂载战斗场景视图，随后进入首波倒计时。
    /// </summary>
    public sealed class BattleEnterState : BattleStateBase
    {
        private const int DEFAULTPLAYERUNITID = 100; // 玩家玩具士兵单位配置 ID。
        private const int DEFAULTWEAPONID = 1; // 玩家默认装备武器配置 ID。
        private const float DEFAULTPLAYERCRITRATE = 0.18f; // 玩家基础暴击率（用于实战暴击结算与红字反馈）。
        private const float DEFAULTPLAYERCRITDAMAGE = 1.8f; // 玩家基础暴击伤害倍率。
        private const float PLAYERWALLOFFSETY = -0.5f; // 玩家逻辑受击点相对城墙接触线的纵向偏移。

        private bool m_isEnterCompleted; // 关卡入场准备是否已完成。
        private bool m_isEnterFailed; // 关卡入场是否发生异常。

        /// <inheritdoc/>
        protected override void OnBattleEnter()
        {
            m_isEnterCompleted = false;
            m_isEnterFailed = false;
            EnterLevelAsync(StateCancellationToken).Forget();
        }

        /// <inheritdoc/>
        protected override void OnBattleUpdate(
            float battleDeltaTime,
            float rawDeltaTime,
            float unscaledDeltaTime)
        {
            if (m_isEnterFailed)
            {
                Context.Result = EBattleResult.Aborted;
                ChangeState<BattleCleanupState>();
                return;
            }

            if (m_isEnterCompleted)
            {
                ChangeState<BattleWaveCountdownState>();
            }
        }

        private async UniTaskVoid EnterLevelAsync(CancellationToken cancellationToken)
        {
            try
            {
                // 关闭所有处于打开状态的大厅主界面，呈现战斗场景。
                await CloseLobbyUIAsync();
                cancellationToken.ThrowIfCancellationRequested();

                // 初始化本局纯 C# 战斗世界与单位装配工厂，供波次刷怪与战斗模拟使用。
                if (GameConfig.StartupTables != null)
                {
                    Context.InitializeSimulation(GameConfig.StartupTables);
                }

                // 定位已加载的战斗场景控制器并按城墙位置生成己方主控单位。
                BattleSceneController sceneController = FindBattleSceneController();
                Vector2 wallContact = sceneController != null
                    ? sceneController.WallContactPosition
                    : new Vector2(0f, -5.95f);

                if (Context.UnitFactory != null)
                {
                    Vector2 playerPosition = new Vector2(0f, wallContact.y + PLAYERWALLOFFSETY);
                    CombatUnitBase spawned = Context.UnitFactory.SpawnUnit(DEFAULTPLAYERUNITID, playerPosition);
                    PlayerUnit playerUnit = spawned as PlayerUnit;
                    if (playerUnit != null)
                    {
                        ApplyPlayerEquipmentAndStats(playerUnit);
                        Context.PlayerUnit = playerUnit;
                    }
                }

                // 挂接场景表现控制器、单位表现绑定器与子弹表现绑定器。
                if (sceneController != null)
                {
                    Context.AttachSceneView(sceneController);
                }

                Context.ResetWaveRuntimeState();
                m_isEnterCompleted = true;
            }
            catch (OperationCanceledException)
            {
                // 状态提前离开或取消时静默退出。
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleFSM] 进入关卡 {Context.LevelID} 失败：{exception}");
                m_isEnterFailed = true;
            }
        }

        private void ApplyPlayerEquipmentAndStats(PlayerUnit playerUnit)
        {
            if (ModelManager.Instance != null)
            {
                EquipmentModel equipmentModel = ModelManager.Instance.Get<EquipmentModel>();
                equipmentModel.CollectOwnedWeaponIDs(Context.OwnedWeaponIDs);
                ComposedPlayerStats composedStats = equipmentModel.ComposePlayerStats();
                PlayerStatComposer.ApplyToPlayerUnit(playerUnit, composedStats);

                // 未穿戴任何武器时安全兜底默认玩具水枪（ID=1），保证新号空背包也可正常进局射击。
                int weaponID = equipmentModel.GetEquippedWeaponID(DEFAULTWEAPONID);
                playerUnit.EquipWeaponByID(weaponID);
                AlloyDebug.Log(
                    $"[BattleFSM] 玩家装备属性入局：Atk={composedStats.Atk:F1}, MaxHp={composedStats.MaxHp:F0}, " +
                    $"Def={composedStats.Defense:F1}, Crit={composedStats.CritRate:P0}, " +
                    $"Power={composedStats.CombatPower}, WeaponID={weaponID}");
                return;
            }

            playerUnit.Attr.SetBaseValue(EAttrType.CritRate, DEFAULTPLAYERCRITRATE);
            playerUnit.Attr.SetBaseValue(EAttrType.CritDamage, DEFAULTPLAYERCRITDAMAGE);
            playerUnit.EquipWeaponByID(DEFAULTWEAPONID);
        }

        private BattleSceneController FindBattleSceneController()
        {
            ISceneHandle sceneHandle = Context.BattleSceneHandle;
            if (sceneHandle != null && !sceneHandle.IsUnloaded && sceneHandle.Scene.IsValid())
            {
                Scene battleScene = sceneHandle.Scene;
                GameObject[] roots = battleScene.GetRootGameObjects();
                for (int index = 0; index < roots.Length; index++)
                {
                    BattleSceneController controller =
                        roots[index].GetComponentInChildren<BattleSceneController>(true);
                    if (controller != null)
                    {
                        return controller;
                    }
                }
            }

            return UnityEngine.Object.FindObjectOfType<BattleSceneController>();
        }

        private static async UniTask CloseLobbyUIAsync()
        {
            if (UIManager.Instance == null)
            {
                return;
            }

            if (UIManager.Instance.IsOpen(GameUI.HomeUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.HomeUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.EquipmentUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.EquipmentUI);
            }

            if (UIManager.Instance.IsOpen(GameUI.DrawUI))
            {
                await UIManager.Instance.CloseAsync(GameUI.DrawUI);
            }
        }
    }
}
