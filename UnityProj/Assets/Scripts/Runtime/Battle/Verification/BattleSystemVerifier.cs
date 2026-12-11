using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 战斗系统 1~10 阶段无渲染纯 C# 验证套件（零 MonoBehaviour 依赖，可直接通过 GM 面板一键验收）。
    /// </summary>
    public static class BattleSystemVerifier
    {
        private sealed class Stage1ProbeUnit : CombatUnitBase
        {
            public int UpdateCount; // 记录收到的 OnUpdate 次数。
            public int DisableCount; // 记录收到的 OnDisable 次数。

            public Stage1ProbeUnit() : base(EBattleFaction.Enemy)
            {
            }

            protected override void OnUpdateInternal(float deltaTime)
            {
                UpdateCount++;
                if (UpdateCount >= 2)
                {
                    MarkForRemoval();
                }
            }

            protected override void OnDisableInternal()
            {
                DisableCount++;
            }
        }

        private sealed class Stage2EventRecorder
        {
            public int HurtCount; // 累计受击表现事件次数。
            public int DeathCount; // 累计死亡表现事件次数。

            public void HandleHurt(CombatUnitBase target, CombatUnitBase attacker, float damage)
            {
                HurtCount++;
            }

            public void HandleDeath(CombatUnitBase target, CombatUnitBase killer)
            {
                DeathCount++;
            }
        }

        private sealed class Stage3CountTrigger : ITrigger
        {
            public bool Check(CombatUnitBase unit, BehaviorState state, float deltaTime)
            {
                return true;
            }

            public void Consume(BehaviorState state)
            {
            }
        }

        private sealed class Stage3CountAction : IAction
        {
            public int ExecuteCount; // 动作累计执行次数。

            public void Execute(CombatUnitBase unit, BehaviorState state)
            {
                ExecuteCount++;
            }
        }

        private sealed class DisplayEventRecorder
        {
            public readonly List<string> Events = new List<string>(); // 收集到的表现语义事件名。
            public readonly List<float> EventTimes = new List<float>(); // 对应事件触发时的战斗逻辑时刻。
            public readonly List<string> CastKeys = new List<string>(); // 收集到的施法语义动画名。
            public readonly List<float> CastTimes = new List<float>(); // 对应施法动画触发时刻。
            public int BulletCount; // 累计发射子弹次数。
            public float LastBulletTime; // 最近一次发弹时刻。
            private readonly BattleSimulation m_simulation; // 用于读取当前逻辑时间。

            public DisplayEventRecorder(BattleSimulation simulation)
            {
                m_simulation = simulation;
            }

            public void HandleDisplayEvent(CombatUnitBase source, string eventName)
            {
                Events.Add(eventName);
                EventTimes.Add(m_simulation.ElapsedBattleTime);
            }

            public void HandleCastStart(CombatUnitBase unit, string animKey)
            {
                CastKeys.Add(animKey);
                CastTimes.Add(m_simulation.ElapsedBattleTime);
            }

            public void HandleBulletSpawned(Bullet bullet)
            {
                BulletCount++;
                LastBulletTime = m_simulation.ElapsedBattleTime;
            }
        }

        /// <summary>
        /// 依次运行阶段 1~10 的无渲染纯逻辑验证项，全部通过返回 true，失败时输出详细诊断日志。
        /// </summary>
        /// <param name="tables">已加载的 Luban 配置表（阶段 5~10 验证必需）。</param>
        /// <returns>全部验证通过返回 true，否则返回 false。</returns>
        public static bool RunAll(Tables tables)
        {
            bool allPassed = true;
            allPassed &= RunStage("阶段1-地基与mark&sweep", VerifyStage1);
            allPassed &= RunStage("阶段2-单位属性与受击死亡", VerifyStage2);
            allPassed &= RunStage("阶段3-行为执行壳与重置", VerifyStage3);
            allPassed &= RunStage("阶段4-最小战斗循环", VerifyStage4);

            if (tables == null)
            {
                AlloyDebug.Warning("[BattleVerifier] StartupTables 尚未加载，跳过阶段 5~10 配置驱动验证。");
                return allPassed;
            }

            BattleConfigRepository repository = BattleConfigRepository.FromTables(tables);
            allPassed &= RunStageWithRepo("阶段5-配置校验与纯配置装配", repository, VerifyStage5);
            allPassed &= RunStageWithRepo("阶段6-Boss震屏吼叫与死亡自爆", repository, VerifyStage6);
            allPassed &= RunStageWithRepo("阶段7-组合器与瞬时闩锁语义", repository, VerifyStage7);
            allPassed &= RunStageWithRepo("阶段8-残血冲锋与召唤安全入列", repository, VerifyStage8And9);
            allPassed &= RunStageWithRepo("阶段10-Boss技能时间轴与施法独占", repository, VerifyStage10);

            AlloyDebug.Log($"[BattleVerifier] 全阶段验证完成，最终结果={(allPassed ? "全部通过" : "存在失败项")}。");
            return allPassed;
        }

        private static bool RunStage(string stageName, Action verifier)
        {
            try
            {
                verifier();
                AlloyDebug.Log($"[BattleVerifier] PASS: {stageName}");
                return true;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleVerifier] FAIL: {stageName} -> {exception.Message}");
                return false;
            }
        }

        private static bool RunStageWithRepo(
            string stageName,
            BattleConfigRepository repository,
            Action<BattleConfigRepository> verifier)
        {
            try
            {
                verifier(repository);
                AlloyDebug.Log($"[BattleVerifier] PASS: {stageName}");
                return true;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BattleVerifier] FAIL: {stageName} -> {exception.Message}");
                return false;
            }
        }

        private static void VerifyStage1()
        {
            BattleClock clock = new BattleClock();
            clock.SetPaused(true);
            CombatUnitManager manager = new CombatUnitManager(clock);
            Stage1ProbeUnit probe = new Stage1ProbeUnit();

            manager.Register(probe);
            manager.TickFromTimeSource(0.1f);
            Assert(probe.UpdateCount == 0, "暂停时不应推进 OnUpdate。");

            clock.SetPaused(false);
            manager.TickFromTimeSource(0.05f);
            Assert(probe.UpdateCount == 1 && manager.ActiveCount == 1, "首次 tick 后对象应仍存活。");

            manager.TickFromTimeSource(0.05f);
            Assert(probe.UpdateCount == 2 && probe.DisableCount == 1 && manager.ActiveCount == 0,
                "第 2 次 tick 打死亡标记后应在帧末清扫并调 OnDisable。");
        }

        private static void VerifyStage2()
        {
            BattleSimulation simulation = new BattleSimulation();
            MonsterUnit left = new MonsterUnit();
            MonsterUnit right = new MonsterUnit();
            left.Attr.InitializeBaseValues(50f, 30f, 1f, 0f, 0f);
            right.Attr.InitializeBaseValues(50f, 30f, 1f, 0f, 0f);

            Stage2EventRecorder recorder = new Stage2EventRecorder();
            right.OnHurt += recorder.HandleHurt;
            right.OnDeath += recorder.HandleDeath;

            simulation.RegisterUnit(left);
            simulation.RegisterUnit(right);

            right.TakeDamage(left, 30f);
            right.TakeDamage(left, 30f);
            Assert(recorder.HurtCount == 2 && recorder.DeathCount == 1, "受击与死亡表现事件计数异常。");
            Assert(right.IsMarkedForRemoval && right.IsEnabled, "死亡当下只打标记，不应立即 OnDisable。");

            simulation.Step(0.05f);
            Assert(!right.IsEnabled && simulation.UnitManager.ActiveCount == 1, "帧末清扫应停用并移除死亡单位。");
        }

        private static void VerifyStage3()
        {
            BattleSimulation simulation = new BattleSimulation();
            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 1f, 0f, 0f);

            Stage3CountAction action = new Stage3CountAction();
            BehaviorEntry entry = new BehaviorEntry(
                9001,
                new Stage3CountTrigger(),
                action,
                cooldown: 1f,
                limit: 2,
                chance: 1f);
            unit.AddBehavior(entry);
            simulation.RegisterUnit(unit);

            simulation.Step(0.05f);
            simulation.Step(0.5f);
            Assert(action.ExecuteCount == 1, "冷却期内不应重复触发。");

            simulation.Step(0.6f);
            simulation.Step(1.2f);
            Assert(action.ExecuteCount == 2, "达到次数上限 2 后不应继续触发。");

            entry.Reset();
            Assert(entry.State.TriggeredCount == 0 && entry.State.Cooldown == 0f, "Reset 后状态槽应彻底清零。");
        }

        private static void VerifyStage4()
        {
            BattleSimulation simulation = new BattleSimulation();

            PlayerUnit player = new PlayerUnit();
            player.Position = new Vector2(0f, -5f);
            player.Attr.InitializeBaseValues(200f, 35f, 2f, 0f, 0f);
            player.AddBehavior(new BehaviorEntry(
                1001,
                new AlwaysTrigger(),
                new ShootAction(new ShootActionArgs
                {
                    BulletID = 1,
                    Strategy = ETargetStrategy.Nearest,
                })));

            MonsterUnit zombie = new MonsterUnit();
            zombie.Position = new Vector2(0f, 4f);
            zombie.Attr.InitializeBaseValues(60f, 8f, 1f, 0f, 2f);
            zombie.AddBehavior(new BehaviorEntry(2001, new AlwaysTrigger(), new MoveForwardAction()));
            zombie.AddBehavior(new BehaviorEntry(
                2002,
                new InRangeTrigger(new InRangeTriggerArgs { Range = 1.5f }),
                new StopAction()));
            zombie.AddBehavior(new BehaviorEntry(
                2003,
                new InRangeTrigger(new InRangeTriggerArgs { Range = 1.5f }),
                new MeleeAttackAction(new MeleeAttackActionArgs { AtkRatio = 1f, Range = 1.5f })));

            simulation.RegisterUnit(player);
            simulation.RegisterUnit(zombie);

            float startY = zombie.Position.y;
            for (int frame = 0; frame < 60 && zombie.IsAlive; frame++)
            {
                simulation.Step(0.05f);
            }

            Assert(zombie.Position.y < startY, "小怪应向下逼近玩家。");
            Assert(!zombie.IsAlive && simulation.UnitManager.CountAlive(EBattleFaction.Enemy) == 0,
                "小怪应被玩家直线弹击杀并通过 mark & sweep 退场。");
        }

        private static void VerifyStage5(BattleConfigRepository repository)
        {
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);

            List<string> errors = BattleConfigValidator.ValidateAll(repository, triggerFactory, actionFactory);
            Assert(errors.Count == 0, "配置表校验存在错误：" + string.Join(" | ", errors));

            BattleSimulation simulation = new BattleSimulation();
            UnitFactory unitFactory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                simulation,
                logBehaviorOrder: false);
            simulation.SetUnitSpawner(unitFactory);

            PlayerUnit player = (PlayerUnit)unitFactory.SpawnUnit(100, new Vector2(0f, -5f));
            player.EquipWeaponByID(1);
            CombatUnitBase monster = unitFactory.SpawnUnit(1001, new Vector2(0f, 3f));

            for (int frame = 0; frame < 140 && monster.IsAlive; frame++)
            {
                simulation.Step(0.05f);
            }

            Assert(player.IsAlive && !monster.IsAlive, "纯配置驱动的最小战斗循环未能击杀怪物。");
        }

        private static void VerifyStage6(BattleConfigRepository repository)
        {
            BattleClock clock = new BattleClock();
            clock.SetPaused(false);
            BattleSimulation simulation = new BattleSimulation(clock);
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory unitFactory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                simulation,
                logBehaviorOrder: false);
            simulation.SetUnitSpawner(unitFactory);

            DisplayEventRecorder recorder = new DisplayEventRecorder(simulation);
            simulation.DisplayBus.DisplayEventRaised += recorder.HandleDisplayEvent;

            // 场景：Boss 附近放一个普通己方目标（可受自爆伤害）和一个带 boss 标签的己方目标（应被 !boss 排除）。
            CombatUnitBase boss = unitFactory.SpawnUnit(1006, new Vector2(0f, 0f));
            PlayerUnit normalTarget = new PlayerUnit();
            normalTarget.Position = new Vector2(1f, 0f);
            normalTarget.Attr.InitializeBaseValues(300f, 0f, 1f, 0f, 0f);
            PlayerUnit bossTaggedTarget = new PlayerUnit();
            bossTaggedTarget.Position = new Vector2(-1f, 0f);
            bossTaggedTarget.Tags = EUnitTag.Boss;
            bossTaggedTarget.Attr.InitializeBaseValues(300f, 0f, 1f, 0f, 0f);
            simulation.RegisterUnit(normalTarget);
            simulation.RegisterUnit(bossTaggedTarget);

            // 推进 1.1 秒验证走路震屏。
            for (int step = 0; step < 22; step++)
            {
                clock.Advance(0.05f);
                simulation.Step(0.05f);
            }

            Assert(recorder.Events.Contains("camera_shake"), "Boss 走路定时震屏未触发。");

            // 按 Boss 真实上限血量折算扣血到 45% 以下，验证残血吼叫（适配方案 A 防御与未来血量调优）。
            float bossMaxHp = boss.Attr.Get(EAttrType.MaxHp);
            boss.TakeDamage(new DamageRequest(
                normalTarget,
                boss,
                bossMaxHp * 0.6f,
                ignoreDefense: true,
                ignoreCrit: true));
            simulation.Step(0.05f);
            Assert(recorder.Events.Contains("boss_roar"), "Boss 残血吼叫未触发。");

            // 击杀 Boss 验证死亡自爆：普通目标掉血，带 boss 标签的目标不受 !boss 自爆伤害。
            float hpBefore = normalTarget.Attr.CurrentHp;
            float bossTaggedHpBefore = bossTaggedTarget.Attr.CurrentHp;
            boss.TakeDamage(new DamageRequest(
                normalTarget,
                boss,
                bossMaxHp * 2f,
                ignoreDefense: true,
                ignoreCrit: true));
            simulation.Step(0.05f);

            Assert(normalTarget.Attr.CurrentHp < hpBefore, "Boss 死亡自爆应伤害范围内的非 Boss 目标。");
            Assert(Mathf.Approximately(bossTaggedTarget.Attr.CurrentHp, bossTaggedHpBefore),
                "Boss 死亡自爆 tagFilter=!boss 不应伤害带 boss 标签的目标。");
        }

        private static void VerifyStage7(BattleConfigRepository repository)
        {
            BattleSimulation simulation = new BattleSimulation();
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory unitFactory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                simulation,
                logBehaviorOrder: false);

            DisplayEventRecorder recorder = new DisplayEventRecorder(simulation);
            simulation.DisplayBus.DisplayEventRaised += recorder.HandleDisplayEvent;

            // 单独装配 behaviors#3004: AllOf(HpBelow 0.3, OnEvent OnHurt) -> Sequence(NotifyDisplay(rage_burst), Aoe)
            MonsterUnit tester = new MonsterUnit();
            tester.Position = Vector2.zero;
            tester.Attr.InitializeBaseValues(100f, 20f, 1f, 0f, 0f);
            tester.AddBehavior(unitFactory.AssembleBehavior(3004, "VerifyStage7"));
            simulation.RegisterUnit(tester);

            // 满血受击 20（剩 80% > 30%）：不应触发 rage_burst，但 on_event 闩锁已置位。
            tester.TakeDamage(null, 20f);
            Assert(!recorder.Events.Contains("rage_burst"), "血量高于 30% 时不应触发组合行为。");

            // 再次受击 55（剩 25% <= 30%）：两个条件同时成立，触发并消费闩锁。
            tester.TakeDamage(null, 55f);
            Assert(recorder.Events.Contains("rage_burst"), "残血受击后应触发 all_of 组合行为 rage_burst。");
        }

        private static void VerifyStage8And9(BattleConfigRepository repository)
        {
            BattleSimulation simulation = new BattleSimulation();
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory unitFactory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                simulation,
                logBehaviorOrder: false);
            simulation.SetUnitSpawner(unitFactory);

            // 单独验证 Boss 的 3005 残血冲锋 + 召唤两只发条牙齿（无渲染纯逻辑模式）。
            MonsterUnit boss = new MonsterUnit();
            boss.Position = new Vector2(0f, 5f);
            boss.Attr.InitializeBaseValues(500f, 35f, 0.6f, 0f, 1f);
            boss.AddBehavior(unitFactory.AssembleBehavior(3005, "VerifyStage8"));
            PlayerUnit anchor = new PlayerUnit();
            anchor.Position = new Vector2(0f, -5f);
            anchor.Attr.InitializeBaseValues(500f, 0f, 1f, 0f, 0f);

            simulation.RegisterUnit(boss);
            simulation.RegisterUnit(anchor);

            boss.TakeDamage(anchor, 250f);
            simulation.Step(0.05f);
            Assert(boss.IsDashing, "残血后应启动 dash 冲锋覆盖移动意图。");
            Assert(simulation.UnitManager.CountAlive(EBattleFaction.Enemy) == 3,
                "spawn(1001, 2) 应在同一帧末安全入列 2 只新小怪（总敌方=3）。");

            float yAfterFirstStep = boss.Position.y;
            simulation.Step(0.1f);
            Assert(boss.Position.y < yAfterFirstStep - 0.5f, "冲锋位移速度应明显高于普通移速。");
        }

        private static void VerifyStage10(BattleConfigRepository repository)
        {
            BattleClock clock = new BattleClock();
            clock.SetPaused(false);
            BattleSimulation simulation = new BattleSimulation(clock);
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory unitFactory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                simulation,
                logBehaviorOrder: false);

            DisplayEventRecorder recorder = new DisplayEventRecorder(simulation);
            simulation.BulletManager.BulletSpawned += recorder.HandleBulletSpawned;

            // 装配技能1时间轴(3006: cast_display 0s -> shoot 0.8s -> cast_display 0.4s) + 普通移动(2001)。
            MonsterUnit boss = new MonsterUnit();
            boss.ArtID = 1006;
            boss.Position = new Vector2(0f, 4f);
            boss.Attr.InitializeBaseValues(500f, 35f, 1f, 0f, 2f);
            boss.AddBehavior(unitFactory.AssembleBehavior(3006, "VerifyStage10"));
            boss.AddBehavior(unitFactory.AssembleBehavior(2001, "VerifyStage10"));
            boss.OnCastStart += recorder.HandleCastStart;

            PlayerUnit target = new PlayerUnit();
            target.Position = new Vector2(0f, -5f);
            target.Attr.InitializeBaseValues(500f, 0f, 1f, 0f, 0f);

            simulation.RegisterUnit(boss);
            simulation.RegisterUnit(target);

            // 推进 4.0s 触发技能 1 进入 casting 施法态。
            for (int step = 0; step < 81; step++)
            {
                float dt = clock.Advance(0.05f);
                simulation.Step(dt);
            }

            Assert(boss.IsCasting, "到达 4.0s 周期后应进入 casting 施法态。");
            Assert(recorder.CastKeys.Count >= 1 && recorder.CastKeys[0] == "skill1", "技能 1 前摇语义名应为 skill1。");
            Assert(repository.ResolveSpineAnimationName(1006, "skill1") == "attack", "animMap 应将 skill1 映射为 attack。");

            // 施法中推进 0.5s：位置不应被 move_forward 拖走，且尚未发弹（delay=0.8s）。
            float castPosY = boss.Position.y;
            for (int step = 0; step < 10; step++)
            {
                float dt = clock.Advance(0.05f);
                simulation.Step(dt);
            }

            Assert(Mathf.Approximately(boss.Position.y, castPosY), "施法独占期间移动行为应被执行壳跳过。");
            Assert(recorder.BulletCount == 0, "未满 0.8s delay 时不应提前发射子弹。");

            // 再推进 0.8s（覆盖 0.8s 发弹与 0.4s 收招）：应发弹并退出施法态。
            for (int step = 0; step < 16; step++)
            {
                float dt = clock.Advance(0.05f);
                simulation.Step(dt);
            }

            Assert(recorder.BulletCount == 1, "到达 0.8s delay 后应准确发射 1 发技能子弹。");
            Assert(!boss.IsCasting && recorder.CastKeys.Contains("recover"), "执行完收招步骤后应退出施法态。");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
