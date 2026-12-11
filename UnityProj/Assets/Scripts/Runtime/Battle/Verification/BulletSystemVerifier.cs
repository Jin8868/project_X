using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// 子弹与武器系统 1~4 阶段无渲染纯 C# 验证套件（覆盖对象池复用、扫掠防隧穿、穿透爆炸、纯配置换枪与 60+ 压力复用）。
    /// </summary>
    public static class BulletSystemVerifier
    {
        private sealed class FastLineBlueprint : IBulletBlueprint
        {
            public Bullet CreateBullet(int bulletID)
            {
                Bullet bullet = new Bullet();
                bullet.InitBlueprint(
                    bulletID,
                    artID: 0,
                    radius: 0.25f,
                    mover: new LineBulletMover(speed: 100f, maxRange: 30f),
                    hitType: new SingleBulletHitType(),
                    effects: new IBulletEffect[] { new DamageBulletEffect(atkRatio: 1f, artID: 0) });
                return bullet;
            }
        }

        private sealed class BulletEventRecorder
        {
            public readonly List<Vector2> SpawnDirections = new List<Vector2>(); // 记录每发子弹的发射方向。
            public readonly List<int> SpawnBulletIDs = new List<int>(); // 记录每发子弹的配置 ID。
            public readonly List<int> EffectArtIDs = new List<int>(); // 记录触发过的效果特效美术 ID。
            public int SpawnedCount; // 累计发射子弹次数。
            public int RecycledCount; // 累计归还对象池次数。
            public int MuzzleFxCount; // 枪口闪光触发次数。
            public int EffectFxCount; // 命中/爆炸特效触发次数。

            public void HandleBulletSpawned(Bullet bullet)
            {
                SpawnedCount++;
                SpawnDirections.Add(bullet.Direction);
                SpawnBulletIDs.Add(bullet.BulletConfigID);
            }

            public void HandleBulletRecycled(Bullet bullet)
            {
                RecycledCount++;
            }

            public void HandleMuzzleFx(CombatUnitBase owner, string fxName, Vector2 pos)
            {
                MuzzleFxCount++;
            }

            public void HandleEffectFx(int effectArtID, string fxName, Vector2 pos)
            {
                EffectFxCount++;
                EffectArtIDs.Add(effectArtID);
            }
        }

        /// <summary>
        /// 依次运行子弹与武器系统 1~4 阶段无渲染验收项。
        /// </summary>
        /// <param name="tables">已加载的 Luban 配置表集合。</param>
        /// <returns>全部通过返回 true，否则返回 false。</returns>
        public static bool RunAll(Tables tables)
        {
            bool allPassed = true;
            allPassed &= RunStage("阶段1-子弹池复用出界回收与扫掠防隧穿", VerifyStage1);

            if (tables == null)
            {
                AlloyDebug.Warning("[BulletVerifier] StartupTables 未加载，跳过阶段 2~4 配置驱动验证。");
                return allPassed;
            }

            BattleConfigRepository repository = BattleConfigRepository.FromTables(tables);
            allPassed &= RunStageWithRepo("阶段2-直线穿透爆炸与追踪抛物线击退挂Buff", repository, VerifyStage2);
            allPassed &= RunStageWithRepo("阶段3-水枪加特林狙击枪纯配置换枪与Densest索敌", repository, VerifyStage3);
            allPassed &= RunStageWithRepo("阶段4-表现层可拔插解耦与60+子弹池化压测", repository, VerifyStage4);
            allPassed &= RunStageWithRepo("阶段5-连锁闪电紫武体验卡与关卡三倍率刷怪", repository, VerifyStage5);

            AlloyDebug.Log($"[BulletVerifier] 全 5 阶段验证完成，最终结果={(allPassed ? "全部通过" : "存在失败项")}。");
            return allPassed;
        }

        private static bool RunStage(string stageName, Action verifier)
        {
            try
            {
                verifier();
                AlloyDebug.Log($"[BulletVerifier] PASS: {stageName}");
                return true;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BulletVerifier] FAIL: {stageName} -> {exception.Message}");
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
                AlloyDebug.Log($"[BulletVerifier] PASS: {stageName}");
                return true;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BulletVerifier] FAIL: {stageName} -> {exception.Message}");
                return false;
            }
        }

        private static void VerifyStage1()
        {
            BattleSimulation sim = new BattleSimulation();
            PlayerUnit shooter = new PlayerUnit();
            shooter.Position = Vector2.zero;
            shooter.Attr.InitializeBaseValues(200f, 30f, 1f, 0f, 0f);
            sim.RegisterUnit(shooter);

            // 1. 分两批共发射 10 发同种默认子弹，确认出界回收后第二批完全复用对象池。
            for (int i = 0; i < 5; i++)
            {
                sim.BulletManager.Fire(9001, shooter, overrideDirection: Vector2.up);
            }

            Assert(sim.ActiveBulletCount == 5 && sim.BulletManager.GetCreatedCount(9001) == 5,
                "首批发射 5 发应新建 5 个子弹实例。");

            for (int step = 0; step < 40; step++)
            {
                sim.Step(0.05f);
            }

            Assert(sim.ActiveBulletCount == 0 && sim.BulletManager.GetIdleCount(9001) == 5,
                "全部出界或超射程后应回收至闲置池（active=0, idle=5）。");

            for (int i = 0; i < 5; i++)
            {
                sim.BulletManager.Fire(9001, shooter, overrideDirection: Vector2.up);
            }

            Assert(sim.BulletManager.GetCreatedCount(9001) == 5 && sim.BulletManager.GetIdleCount(9001) == 0,
                "第二批 5 发应全部从闲置池复用，新建总数保持 5 不增长。");

            for (int step = 0; step < 40; step++)
            {
                sim.Step(0.05f);
            }

            // 2. 高速防隧穿验证：速度 100 单位/秒，单步 dt=0.1 位移 10 单位，直接扫过 y=5 处的小怪，仍必须命中。
            sim.BulletManager.RegisterCustomBlueprint(9002, new FastLineBlueprint());
            MonsterUnit thinTarget = new MonsterUnit();
            thinTarget.Position = new Vector2(0f, 5f);
            thinTarget.Radius = 0.3f;
            thinTarget.Attr.InitializeBaseValues(50f, 0f, 1f, 0f, 0f);
            sim.RegisterUnit(thinTarget);

            sim.BulletManager.Fire(9002, shooter, overrideDirection: Vector2.up);
            sim.Step(0.1f);
            Assert(thinTarget.Attr.CurrentHp < 50f && sim.ActiveBulletCount == 0,
                "高速子弹单步跨过小怪时，扫掠线段检测必须防隧穿准确命中并回收。");
        }

        private static void VerifyStage2(BattleConfigRepository repository)
        {
            BattleSimulation sim = new BattleSimulation();
            sim.SetConfigRepository(repository);

            PlayerUnit shooter = new PlayerUnit();
            shooter.Position = new Vector2(0f, -2f);
            shooter.Attr.InitializeBaseValues(500f, 20f, 1f, 0f, 0f);
            sim.RegisterUnit(shooter);

            // 1. 阶段 2 核心验证题：子弹 302 = Line + Pierce(3) + [Damage(1.0), Aoe(r=2.0, 1.2x, !boss)] 打一列怪。
            MonsterUnit m1 = CreateDummyMonster(sim, new Vector2(0f, 1f), 200f, EUnitTag.None);
            MonsterUnit m2 = CreateDummyMonster(sim, new Vector2(0f, 3f), 200f, EUnitTag.None);
            MonsterUnit m3 = CreateDummyMonster(sim, new Vector2(0f, 5f), 200f, EUnitTag.None);
            MonsterUnit m4Behind = CreateDummyMonster(sim, new Vector2(0f, 9f), 200f, EUnitTag.None);
            MonsterUnit sideBoss = CreateDummyMonster(sim, new Vector2(1.2f, 1f), 500f, EUnitTag.Boss);

            sim.BulletManager.Fire(302, shooter, overrideDirection: Vector2.up);
            for (int step = 0; step < 25; step++)
            {
                sim.Step(0.05f);
            }

            Assert(m1.Attr.CurrentHp < 200f && m2.Attr.CurrentHp < 200f && m3.Attr.CurrentHp < 200f,
                "穿透(3)爆炸弹应对排成一列的 3 只小怪均造成伤害。");
            Assert(Mathf.Approximately(m4Behind.Attr.CurrentHp, 200f),
                "穿透计数达到 3 次后子弹应立即回收，后方第 4 只小怪不应受伤害。");
            Assert(Mathf.Approximately(sideBoss.Attr.CurrentHp, 500f),
                "爆炸效果 107 配置了 tagFilter=!boss，侧方爆炸范围内的 Boss 不应受到爆炸伤害。");
            Assert(sim.ActiveBulletCount == 0, "穿透计数耗尽后子弹应归还逻辑池。");

            // 2. Homing 追踪目标死亡降级策略：子弹 2(FlyStraight) 继续飞，子弹 202(Despawn) 立刻消失。
            MonsterUnit homingTarget = CreateDummyMonster(sim, new Vector2(3f, 6f), 10f, EUnitTag.None);
            Bullet straightHoming = sim.BulletManager.Fire(2, shooter, homingTarget, overrideDirection: Vector2.right);
            Bullet despawnHoming = sim.BulletManager.Fire(202, shooter, homingTarget, overrideDirection: Vector2.right);
            sim.Step(0.05f);
            homingTarget.TakeDamage(shooter, 100f);
            sim.Step(0.05f);
            Assert(straightHoming.IsEnabled && !despawnHoming.IsEnabled,
                "目标死亡后 FlyStraight 追踪弹应继续直飞，Despawn 追踪弹应立即消失回收。");

            // 3. Parabola 抛物线(301)：飞越中途怪物不碰撞，落地在目标点触发 AOE + 递归击退（走移动意图）。
            sim.BulletManager.ClearAll();
            sim.SetConfigRepository(repository);
            MonsterUnit midObstacle = CreateDummyMonster(sim, new Vector2(0f, 2f), 200f, EUnitTag.None);
            MonsterUnit bombVictim = CreateDummyMonster(sim, new Vector2(1f, 8f), 200f, EUnitTag.None);
            Vector2 victimStartPos = bombVictim.Position;
            Bullet bomb = sim.BulletManager.Fire(301, shooter, overrideTargetPoint: new Vector2(0f, 8f));
            bool sawArcHeight = false;
            for (int step = 0; step < 30; step++)
            {
                sim.Step(0.05f);
                if (bomb.IsEnabled && bomb.VisualHeight > 0.5f)
                {
                    sawArcHeight = true;
                }
            }

            Assert(sawArcHeight, "抛物线子弹飞行途中应产生明显的视觉拱起高度 VisualHeight。");
            Assert(Mathf.Approximately(midObstacle.Attr.CurrentHp, 200f),
                "抛物线飞行途中不应碰撞中途怪物（轨迹与命中解耦）。");
            Assert(bombVictim.Attr.CurrentHp < 200f && bombVictim.Position.x > victimStartPos.x + 0.5f,
                "抛物线炸弹落地后应触发 AOE 伤害与递归击退位移意图。");

            // 4. 水枪弹(101)：直接验证 ApplyBuff(105) + Knockback(104) 组合生效。
            MonsterUnit knockVictim = CreateDummyMonster(sim, new Vector2(0f, 2f), 200f, EUnitTag.None);
            float knockStartY = knockVictim.Position.y;
            sim.BulletManager.Fire(101, shooter, knockVictim);
            for (int step = 0; step < 15; step++)
            {
                sim.Step(0.05f);
            }

            Assert(knockVictim.Buffs.HasBuff(105) && knockVictim.Position.y > knockStartY + 0.5f,
                "水枪弹(101)命中后应同时挂上减速 Buff(105) 并写入正向击退位移意图。");
        }

        private static void VerifyStage3(BattleConfigRepository repository)
        {
            // 1. 校验工具扩展：全表含 bullets / bullet_effects / weapons 必须零报错。
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            List<string> errors = BattleConfigValidator.ValidateAll(repository, triggerFactory, actionFactory);
            Assert(errors.Count == 0, "全表校验（含子弹/效果/武器表）失败：" + string.Join(" | ", errors));

            BattleSimulation sim = new BattleSimulation();
            sim.SetConfigRepository(repository);
            UnitFactory factory = new UnitFactory(repository, triggerFactory, actionFactory, sim, false);
            sim.SetUnitSpawner(factory);

            BulletEventRecorder recorder = new BulletEventRecorder();
            sim.BulletManager.BulletSpawned += recorder.HandleBulletSpawned;

            PlayerUnit player = (PlayerUnit)factory.SpawnUnit(100, new Vector2(0f, -5f));
            player.Attr.InitializeBaseValues(500f, 30f, 1f, 0f, 0f);

            MonsterUnit normalFront = CreateDummyMonster(sim, new Vector2(0f, 0f), 500f, EUnitTag.None);
            MonsterUnit eliteBack = CreateDummyMonster(sim, new Vector2(0f, 4f), 500f, EUnitTag.Elite);

            // 2. 换装武器 1（水枪）：单发、bulletId=101、命中减速+击退。
            Assert(player.EquipWeaponByID(1), "应成功切换为武器 1（水枪）。");
            sim.Step(0.05f);
            Assert(recorder.SpawnedCount == 1 && recorder.SpawnBulletIDs[0] == 101,
                "水枪首次射击应发射 1 发 101 子弹。");

            // 3. 运行时热切换为武器 2（加特林）：冷却过 0.55s 后连射 3 发 102 扇形散布子弹。
            Assert(player.EquipWeaponByID(2), "应成功运行时切换为武器 2（加特林）。");
            recorder.SpawnDirections.Clear();
            recorder.SpawnBulletIDs.Clear();
            recorder.SpawnedCount = 0;
            for (int step = 0; step < 12; step++)
            {
                sim.Step(0.05f);
            }

            Assert(recorder.SpawnedCount >= 3 && recorder.SpawnBulletIDs[0] == 102,
                "切换加特林后应按武器表发射 3 发扇形 102 子弹。");
            float spreadAngle = Vector2.Angle(recorder.SpawnDirections[0], recorder.SpawnDirections[2]);
            Assert(Mathf.Abs(spreadAngle - 24f) < 1f, $"加特林 3 发扇形总张角应约 24°，实际={spreadAngle:F1}°。");

            // 4. 运行时热切换为武器 3（狙击枪 tagFilter=elite + 穿透 3）：专打精英并穿透。
            Assert(player.EquipWeaponByID(3), "应成功运行时切换为武器 3（狙击枪）。");
            float eliteHpBefore = eliteBack.Attr.CurrentHp;
            for (int step = 0; step < 25; step++)
            {
                sim.Step(0.05f);
            }

            Assert(eliteBack.Attr.CurrentHp < eliteHpBefore, "狙击枪应锁定 elite 标签的精英怪并穿透命中。");

            // 5. Densest 索敌策略验证：左侧孤立 1 只怪，右侧密集 4 只怪，应锁定右侧加权中心。
            BattleSimulation denseSim = new BattleSimulation();
            denseSim.SetConfigRepository(repository);
            PlayerUnit bomber = new PlayerUnit();
            bomber.Position = new Vector2(0f, -5f);
            bomber.Attr.InitializeBaseValues(500f, 30f, 1f, 0f, 0f);
            denseSim.RegisterUnit(bomber);

            CreateDummyMonster(denseSim, new Vector2(-6f, 2f), 200f, EUnitTag.None);
            CreateDummyMonster(denseSim, new Vector2(5f, 3f), 200f, EUnitTag.None);
            CreateDummyMonster(denseSim, new Vector2(5.4f, 3.3f), 200f, EUnitTag.None);
            CreateDummyMonster(denseSim, new Vector2(4.6f, 2.8f), 200f, EUnitTag.None);
            CreateDummyMonster(denseSim, new Vector2(5.2f, 2.6f), 200f, EUnitTag.None);

            CombatUnitBase anchor;
            Vector2 denseCenter;
            bool foundDense = denseSim.UnitManager.FindDensestEnemyPoint(
                bomber,
                2.5f,
                0f,
                EUnitTag.None,
                EUnitTag.None,
                out anchor,
                out denseCenter);
            Assert(foundDense && denseCenter.x > 4f && denseCenter.x < 6f,
                $"Densest 策略应选出右侧 4 怪簇加权中心（x≈5），实际={denseCenter}。");
        }

        private static void VerifyStage4(BattleConfigRepository repository)
        {
            BattleSimulation sim = new BattleSimulation();
            sim.SetConfigRepository(repository);
            BattleBulletViewBinder viewBinder = new BattleBulletViewBinder(sim, repository, viewRoot: null);
            BulletEventRecorder recorder = new BulletEventRecorder();

            sim.BulletManager.BulletSpawned += recorder.HandleBulletSpawned;
            sim.BulletManager.BulletRecycled += recorder.HandleBulletRecycled;
            viewBinder.MuzzleFxTriggered += recorder.HandleMuzzleFx;
            viewBinder.EffectFxTriggered += recorder.HandleEffectFx;

            PlayerUnit shooter = new PlayerUnit();
            shooter.Position = new Vector2(0f, -4f);
            shooter.Attr.InitializeBaseValues(500f, 20f, 1f, 0f, 0f);
            sim.RegisterUnit(shooter);

            MonsterUnit target = CreateDummyMonster(sim, new Vector2(0f, 2f), 5000f, EUnitTag.None);

            // 1. 验证逻辑回收不等表现特效、枪口闪光与效果驱动命中特效正确转发。
            sim.BulletManager.Fire(301, shooter, overrideTargetPoint: target.Position);
            for (int step = 0; step < 25; step++)
            {
                sim.Step(0.05f);
            }

            Assert(recorder.MuzzleFxCount >= 1 && recorder.EffectFxCount >= 1,
                "子弹表现绑定器应收到枪口闪光与效果驱动的爆炸特效通知。");
            Assert(recorder.EffectArtIDs.Contains(3002), "炸弹爆炸应触发 effects#106 绑定的爆炸特效 artId=3002。");
            Assert(sim.ActiveBulletCount == 0 && recorder.RecycledCount >= 1,
                "逻辑子弹在落地结算后必须立即归还逻辑池，绝不等待表现特效播完。");

            // 2. 拔除表现层后进行 60+ 发子弹池化压力复用验证（无渲染纯逻辑独立运行）。
            viewBinder.Dispose();
            int fxBeforeDispose = recorder.EffectFxCount;

            for (int wave = 0; wave < 4; wave++)
            {
                for (int shot = 0; shot < 20; shot++)
                {
                    float angle = (shot - 9.5f) * 2f;
                    Vector2 dir = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
                    sim.BulletManager.Fire(102, shooter, overrideDirection: dir);
                }

                for (int step = 0; step < 30; step++)
                {
                    sim.Step(0.05f);
                }
            }

            Assert(recorder.EffectFxCount == fxBeforeDispose, "Dispose 拔除表现层后不再触发任何表现回调。");
            Assert(sim.BulletManager.GetCreatedCount(102) <= 20 && sim.BulletManager.GetIdleCount(102) <= 20,
                $"4 波共发射 80 发 102 子弹后，池累计新建实例应稳定在单波峰值(<=20)，实际={sim.BulletManager.GetCreatedCount(102)}。");
            Assert(sim.ActiveBulletCount == 0, "全部压测子弹飞行结束后活跃数应清零。");
        }

        private static void VerifyStage5(BattleConfigRepository repository)
        {
            BattleSimulation sim = new BattleSimulation();
            sim.SetConfigRepository(repository);
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory unitFactory = new UnitFactory(repository, triggerFactory, actionFactory, sim, false);
            sim.SetUnitSpawner(unitFactory);

            // 1. 紫武电磁脉冲炮(武器5/子弹105) 命中主目标后通过 ChainLightning(113) 弹射周围 2 名敌人。
            PlayerUnit player = (PlayerUnit)unitFactory.SpawnUnit(100, new Vector2(0f, -4f));
            player.Attr.InitializeBaseValues(800f, 60f, 1f, 5f, 0f, critRate: 0f, critDamage: 1.8f);
            MonsterUnit mainTarget = CreateDummyMonster(sim, new Vector2(0f, 1f), 500f, EUnitTag.None);
            MonsterUnit chainA = CreateDummyMonster(sim, new Vector2(1.5f, 1.5f), 500f, EUnitTag.None);
            MonsterUnit chainB = CreateDummyMonster(sim, new Vector2(2.8f, 1.5f), 500f, EUnitTag.None);

            // 2. 通过三选一紫武体验卡(619) 切换玩家武器为电磁脉冲炮(Weapon 5)。
            SkillSelector selector = new SkillSelector(repository, unitFactory, sim);
            Assert(selector.ApplySkill(player, 619), "选择紫武体验卡(619)应成功切换武器为电磁脉冲炮。");
            Assert(player.EquippedWeapon != null && player.EquippedWeapon.Id == 5,
                "EquipTempWeapon 动作应将玩家武器切换为 Weapon 5。");

            sim.BulletManager.Fire(105, player, mainTarget);
            for (int step = 0; step < 20; step++)
            {
                sim.Step(0.05f);
            }

            Assert(mainTarget.Attr.CurrentHp < 500f && chainA.Attr.CurrentHp < 500f && chainB.Attr.CurrentHp < 500f,
                "紫武电磁脉冲炮子弹(105)命中后应经 ChainLightning 连锁弹射伤害周围 2 名敌人。");

            // 3. 关卡三倍率刷怪校验：验证 hp_scale / def_scale / atk_scale 独立缩放且移速受 1.15 上限保护。
            CombatUnitBase scaledBoss = unitFactory.SpawnUnit(
                1006,
                new Vector2(0f, 5f),
                hpScale: 5.10f,
                atkScale: 2.20f,
                defScale: 2.90f,
                moveSpeedScale: 2.0f);
            Assert(Mathf.Abs(scaledBoss.Attr.GetBase(EAttrType.MaxHp) - 1550f * 5.10f) < 1f,
                "关卡 1-10 Boss 血量应严格按 hp_scale=5.10 缩放。");
            Assert(Mathf.Abs(scaledBoss.Attr.GetBase(EAttrType.Defense) - 28f * 2.90f) < 0.5f,
                "关卡 1-10 Boss 防御应严格按 def_scale=2.90 缩放。");
            Assert(scaledBoss.Attr.GetBase(EAttrType.MoveSpeed) <= 0.95f * 1.15f + 0.01f,
                "怪物移速缩放必须受 1.15 硬上限保护，防止破坏行军输出时间窗。");
        }

        private static MonsterUnit CreateDummyMonster(
            BattleSimulation sim,
            Vector2 position,
            float hp,
            EUnitTag tags)
        {
            MonsterUnit monster = new MonsterUnit();
            monster.Position = position;
            monster.Tags = tags;
            monster.Radius = 0.45f;
            monster.Attr.InitializeBaseValues(hp, 5f, 1f, 0f, 0f);
            sim.RegisterUnit(monster);
            return monster;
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
