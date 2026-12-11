using System;
using System.Collections.Generic;
using AlloyFramework;
using Game.Config;
using UnityEngine;

namespace Game.Battle
{
    /// <summary>
    /// Buff 与技能系统 1~10 阶段无渲染纯 C# 验证套件（零 MonoBehaviour，覆盖全部四类技能验收题）。
    /// </summary>
    public static class BuffSystemVerifier
    {
        private sealed class BuffEventRecorder
        {
            public int AddedCount; // 新增事件计数。
            public int RemovedCount; // 移除事件计数。
            public int StackChangedCount; // 层数变化事件计数。
            public int LastStack; // 最近一次层数。

            public void HandleAdded(CombatUnitBase unit, BuffInstance instance)
            {
                AddedCount++;
                LastStack = instance.Stack;
            }

            public void HandleRemoved(CombatUnitBase unit, BuffInstance instance)
            {
                RemovedCount++;
            }

            public void HandleStackChanged(CombatUnitBase unit, BuffInstance instance, int oldStack, int newStack)
            {
                StackChangedCount++;
                LastStack = newStack;
            }
        }

        private sealed class BuffIconRecorder
        {
            public int AddedCount; // UI 图标新增计数。
            public int RemovedCount; // UI 图标移除计数。
            public int StackChangedCount; // UI 图标层数变更计数。

            public void HandleIconAdded(CombatUnitBase unit, BuffIconSnapshot snapshot)
            {
                AddedCount++;
            }

            public void HandleIconRemoved(CombatUnitBase unit, int buffID)
            {
                RemovedCount++;
            }

            public void HandleIconStackChanged(CombatUnitBase unit, BuffIconSnapshot snapshot)
            {
                StackChangedCount++;
            }
        }

        private sealed class WaveClearedRecorder
        {
            public int ClearedCount; // 敌方全清空钩子触发次数。

            public void HandleAllEnemiesCleared()
            {
                ClearedCount++;
            }
        }

        /// <summary>
        /// 依次运行 Buff 与技能系统 1~10 阶段无渲染验证项。
        /// </summary>
        /// <param name="tables">已加载的 Luban 配置表集合。</param>
        /// <returns>全部通过返回 true，否则返回 false。</returns>
        public static bool RunAll(Tables tables)
        {
            if (tables == null)
            {
                AlloyDebug.Warning("[BuffVerifier] StartupTables 未加载，无法运行 Buff 与技能配置验证。");
                return false;
            }

            BattleConfigRepository repository = BattleConfigRepository.FromTables(tables);
            bool allPassed = true;
            allPassed &= RunStage("阶段1-Buff挂载到期与OnDisable全清", repository, VerifyStage1);
            allPassed &= RunStage("阶段2-三层合成与MaxHp增减血规则", repository, VerifyStage2);
            allPassed &= RunStage("阶段3-buffs表校验与首三条纯配置生效", repository, VerifyStage3);
            allPassed &= RunStage("阶段4-Boss残血狂暴apply_buff与子弹挂Buff", repository, VerifyStage4);
            allPassed &= RunStage("阶段5-refresh/stack/once叠加规则", repository, VerifyStage5);
            allPassed &= RunStage("阶段6-affectTags拒绝与immuneTags免控", repository, VerifyStage6);
            allPassed &= RunStage("阶段7-灼烧DoT与死亡立即停止", repository, VerifyStage7);
            allPassed &= RunStage("阶段8-Buff表现绑定器可整体拔插", repository, VerifyStage8);
            allPassed &= RunStage("阶段9-AddBehavior/RemoveBehavior运行时挂载", repository, VerifyStage9);
            allPassed &= RunStage("阶段10-三选一与四类技能纯配置验收", repository, VerifyStage10);
            allPassed &= RunStage("阶段11-5乘区封顶方案A破甲与未来系统预算隔离", repository, VerifyStage11);

            AlloyDebug.Log($"[BuffVerifier] 全 11 阶段验收完成，结果={(allPassed ? "全部通过" : "存在失败项")}。");
            return allPassed;
        }

        private static bool RunStage(
            string stageName,
            BattleConfigRepository repository,
            Action<BattleConfigRepository> verifier)
        {
            try
            {
                verifier(repository);
                AlloyDebug.Log($"[BuffVerifier] PASS: {stageName}");
                return true;
            }
            catch (Exception exception)
            {
                AlloyDebug.Error($"[BuffVerifier] FAIL: {stageName} -> {exception.Message}");
                return false;
            }
        }

        private static void VerifyStage1(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 1f, 0f, 2f);
            BuffEventRecorder recorder = new BuffEventRecorder();
            unit.Buffs.OnBuffAdded += recorder.HandleAdded;
            unit.Buffs.OnBuffRemoved += recorder.HandleRemoved;
            sim.RegisterUnit(unit);

            // 挂载 5 秒易伤(101) 与永久攻速(201)。
            Assert(unit.Buffs.AddBuff(101, null), "应成功挂载 101 易伤 Buff。");
            Assert(unit.Buffs.AddBuff(201, null), "应成功挂载 201 永久 Buff。");
            Assert(recorder.AddedCount == 2 && unit.Buffs.Count == 2, "挂载后应包含 2 个 Buff。");

            // 推进 5.1 秒：易伤到期移除，永久 Buff 保留。
            sim.Step(5.1f);
            Assert(!unit.Buffs.HasBuff(101) && unit.Buffs.HasBuff(201), "到期后易伤应移除，永久 Buff 应保留。");

            // OnDisable 全清，池化复用零残留。
            unit.OnDisable();
            Assert(unit.Buffs.Count == 0 && recorder.RemovedCount == 2, "OnDisable 后容器必须为空。");
        }

        private static void VerifyStage2(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 1f, 0f, 2f);
            sim.RegisterUnit(unit);

            // 1. 易伤 x1.3：原始伤害 20 -> 26；到期后恢复 20。
            unit.Buffs.AddBuff(101, null);
            float hurtVulnerable = unit.TakeDamage(null, 20f);
            Assert(Mathf.Approximately(hurtVulnerable, 26f), $"易伤伤害应为 26，实际={hurtVulnerable}。");

            sim.Step(5.1f);
            float hurtNormal = unit.TakeDamage(null, 20f);
            Assert(Mathf.Approximately(hurtNormal, 20f), $"易伤到期后伤害应恢复为 20，实际={hurtNormal}。");

            // 2. 攻速乘区同区加法叠加（防指数膨胀）：201(+5%) + 103(+50%) = 1 + 0.55 = 1.55。
            unit.Buffs.AddBuff(201, null);
            unit.Buffs.AddBuff(103, null);
            float atkSpeed = unit.Attr.Get(EAttrType.AttackSpeed);
            Assert(Mathf.Approximately(atkSpeed, 1.55f), $"同区加法合成攻速应为 1.55，实际={atkSpeed}。");

            // 3. MaxHp 特殊语义：挂 204(+50 MaxHp) 当前血量等量加 50；压血到 30 后到期等量扣 50 钳制为 1 不扣死。
            float hpBeforeBuff = unit.Attr.CurrentHp;
            unit.Buffs.AddBuff(204, null);
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.MaxHp), 150f), "MaxHp 应变为 150。");
            Assert(Mathf.Approximately(unit.Attr.CurrentHp, hpBeforeBuff + 50f), "挂 MaxHp Buff 当前血量应等量加 50。");

            unit.Attr.ChangeHp(-(unit.Attr.CurrentHp - 30f));
            unit.Buffs.RemoveBuff(204);
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.MaxHp), 100f), "移除后 MaxHp 应恢复 100。");
            Assert(Mathf.Approximately(unit.Attr.CurrentHp, 1f) && unit.IsAlive, "MaxHp 到期扣血不得扣死，应钳制到 1。");
        }

        private static void VerifyStage3(BattleConfigRepository repository)
        {
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);

            List<string> errors = BattleConfigValidator.ValidateAll(repository, triggerFactory, actionFactory);
            Assert(errors.Count == 0, "全表校验失败：" + string.Join(" | ", errors));

            // 验证首三条配置：101 易伤、105 强力减速(x0.5)、103 狂暴双修正(攻速+移速 x1.5)。
            BattleSimulation sim = CreateSimulation(repository);
            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 2f, 0f, 4f);
            sim.RegisterUnit(unit);

            unit.Buffs.AddBuff(105, null);
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.MoveSpeed), 2f), "减速 0.5 移速应为 2。");
            unit.Buffs.RemoveBuff(105);

            unit.Buffs.AddBuff(103, null);
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.AttackSpeed), 3f), "狂暴攻速应为 3。");
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.MoveSpeed), 6f), "狂暴移速应为 6。");
        }

        private static void VerifyStage4(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            UnitFactory factory = CreateUnitFactory(repository, sim);

            // 1. Boss(1006) 残血触发纯配置 behaviors#3009 (HpBelow 0.5 -> ApplyBuff 103 狂暴)。
            CombatUnitBase boss = factory.SpawnUnit(1006, Vector2.zero);
            float baseSpeed = boss.Attr.Get(EAttrType.MoveSpeed);
            float bossMaxHp = boss.Attr.Get(EAttrType.MaxHp);
            boss.TakeDamage(new DamageRequest(null, boss, bossMaxHp * 0.6f, ignoreDefense: true, ignoreCrit: true));
            sim.Step(0.05f);
            Assert(boss.Buffs.HasBuff(103), "Boss 残血后应通过 apply_buff 挂上狂暴(103)。");
            Assert(Mathf.Approximately(boss.Attr.Get(EAttrType.MoveSpeed), baseSpeed * 1.5f),
                "Boss 狂暴期间移速应提升 1.5 倍。");

            // 2. 子弹命中挂 Buff(105 减速)：使用配置表水枪子弹(101)，效果包含 Damage + ApplyBuff(105) + Knockback。
            PlayerUnit shooter = new PlayerUnit();
            shooter.Position = new Vector2(0f, -3f);
            shooter.Attr.InitializeBaseValues(200f, 10f, 1f, 0f, 0f);
            sim.RegisterUnit(shooter);
            sim.BulletManager.Fire(101, shooter, boss);
            for (int step = 0; step < 15 && !boss.Buffs.HasBuff(105); step++)
            {
                sim.Step(0.05f);
            }

            Assert(boss.Buffs.HasBuff(105), "子弹命中目标后应成功附加 Buff 105。");
        }

        private static void VerifyStage5(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 1f, 0f, 10f);
            BuffEventRecorder recorder = new BuffEventRecorder();
            unit.Buffs.OnBuffStackChanged += recorder.HandleStackChanged;
            sim.RegisterUnit(unit);

            // Stack 规则：102 减速 (mul=0.85, maxStack=3)，叠 4 次上限为 3 层，移速 = 10 * (1 + (-0.15)*3) = 5.5。
            unit.Buffs.AddBuff(102, null);
            unit.Buffs.AddBuff(102, null);
            unit.Buffs.AddBuff(102, null);
            unit.Buffs.AddBuff(102, null);
            Assert(unit.Buffs.GetStack(102) == 3 && recorder.StackChangedCount == 2, "叠层减速应上限 3 层且发 2 次变更事件。");
            Assert(Mathf.Approximately(unit.Attr.Get(EAttrType.MoveSpeed), 5.5f), "3 层减速移速应为 5.5。");

            // Refresh 规则：101 易伤 (duration=5)，推进 3 秒后重挂应刷新回 5 秒。
            unit.Buffs.AddBuff(101, null);
            sim.Step(3f);
            Assert(unit.Buffs.GetRemainingDuration(101) < 2.5f, "推进 3 秒后易伤剩余时长应约 2 秒。");
            unit.Buffs.AddBuff(101, null);
            Assert(Mathf.Approximately(unit.Buffs.GetRemainingDuration(101), 5f), "Refresh 规则重挂应刷新剩余时长为 5 秒。");

            // Once 规则：103 狂暴不可重复挂载。
            Assert(unit.Buffs.AddBuff(103, null), "首次挂狂暴应成功。");
            Assert(!unit.Buffs.AddBuff(103, null), "Once 规则重复挂狂暴应被忽略返回 false。");
        }

        private static void VerifyStage6(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            UnitFactory factory = CreateUnitFactory(repository, sim);

            // Boss(1006) 带 boss,stun_immune，不带 summon。
            CombatUnitBase boss = factory.SpawnUnit(1006, Vector2.zero);

            // affectTags=summon 的 202 应拒绝挂载到 Boss。
            Assert(!boss.Buffs.AddBuff(202, null), "不具备 summon 标签的单位应被 affectTags 拒绝挂载 202。");

            // immuneTags=stun_immune 的 104 眩晕：挂得上但修正与眩晕不生效。
            Assert(boss.Buffs.AddBuff(104, null), "免疫是挂得上不生效，Boss 应允许挂载 104。");
            Assert(boss.Buffs.HasBuff(104) && !boss.IsStunned, "Boss 带 stun_immune 时眩晕不应生效。");
            Assert(boss.Attr.Get(EAttrType.MoveSpeed) > 0f, "Boss 免疫眩晕时其移速乘 0 修正也不应生效。");

            // 易伤(101) + 方案 A 攻防比值对 Boss 正常生效：参考攻 50 vs Boss 防御 28 -> 50/(50+28) * 1.3。
            PlayerUnit attacker = new PlayerUnit();
            attacker.Attr.InitializeBaseValues(500f, 50f, 1f, 0f, 0f, critRate: 0f, critDamage: 1.8f);
            sim.RegisterUnit(attacker);
            boss.Buffs.AddBuff(101, attacker);
            float bossDefense = boss.Attr.Get(EAttrType.Defense);
            float expectedDamage = 50f * (50f / (50f + bossDefense)) * 1.3f;
            float bossHurt = boss.TakeDamage(attacker, 50f);
            Assert(Mathf.Abs(bossHurt - expectedDamage) < 0.05f,
                $"Boss 方案 A 易伤伤害预期={expectedDamage:F2}，实际={bossHurt:F2}。");
        }

        private static void VerifyStage7(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            MonsterUnit victim = new MonsterUnit();
            victim.Attr.InitializeBaseValues(12f, 0f, 1f, 0f, 0f);
            sim.RegisterUnit(victim);

            // 灼烧 106：3 秒每秒 5 伤，12 血在第 3 跳致死（剩余 0 血立即停止并清扫）。
            victim.Buffs.AddBuff(106, null);
            sim.Step(1f);
            Assert(Mathf.Approximately(victim.Attr.CurrentHp, 7f), "第 1 秒灼烧后应剩 7 血。");
            sim.Step(1f);
            Assert(Mathf.Approximately(victim.Attr.CurrentHp, 2f), "第 2 秒灼烧后应剩 2 血。");
            sim.Step(1f);
            Assert(!victim.IsAlive && victim.Buffs.Count == 0, "第 3 秒灼烧致死后应立即停止并清扫全部 Buff。");
        }

        private static void VerifyStage8(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            BattleBuffViewBinder binder = new BattleBuffViewBinder(sim);
            BuffIconRecorder iconRecorder = new BuffIconRecorder();
            binder.BuffIconAdded += iconRecorder.HandleIconAdded;
            binder.BuffIconRemoved += iconRecorder.HandleIconRemoved;
            binder.BuffIconStackChanged += iconRecorder.HandleIconStackChanged;

            MonsterUnit unit = new MonsterUnit();
            unit.Attr.InitializeBaseValues(100f, 10f, 1f, 0f, 2f);
            sim.RegisterUnit(unit);

            unit.Buffs.AddBuff(102, null);
            unit.Buffs.AddBuff(102, null);
            Assert(iconRecorder.AddedCount == 1 && iconRecorder.StackChangedCount == 1, "表现绑定器应收到新增与叠层通知。");

            // 整体拔除表现层后，逻辑世界仍正常运转。
            binder.Dispose();
            unit.Buffs.AddBuff(102, null);
            Assert(unit.Buffs.GetStack(102) == 3 && iconRecorder.StackChangedCount == 1,
                "拔掉表现绑定器后逻辑正常叠至 3 层，且表现回调不再触发。");
        }

        private static void VerifyStage9(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            UnitFactory factory = CreateUnitFactory(repository, sim);
            PlayerUnit player = (PlayerUnit)factory.SpawnUnit(100, Vector2.zero);

            // 运行时 AddBehavior 挂一条 OnPickup -> ApplyBuff(201 攻速+5%) 并派发 OnPickup。
            BehaviorEntry skillEntry = factory.AssembleBehavior(4007, "VerifyStage9");
            player.AddBehavior(skillEntry);
            player.DispatchEvent(EGameEvent.OnPickup);
            Assert(player.Buffs.GetStack(201) == 1, "挂载技能行为并派发 OnPickup 后应立即获得 1 层攻速 Buff。");

            // RemoveBehavior 摘除后再派发 OnPickup，不再叠层。
            Assert(player.RemoveBehavior(skillEntry), "RemoveBehavior 应成功摘除行为。");
            player.DispatchEvent(EGameEvent.OnPickup);
            Assert(player.Buffs.GetStack(201) == 1, "摘除行为后再派发 OnPickup 不应再生效。");
        }

        private static void VerifyStage10(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            UnitFactory factory = CreateUnitFactory(repository, sim);
            SkillSelector selector = new SkillSelector(repository, factory, sim);
            WaveClearedRecorder waveRecorder = new WaveClearedRecorder();
            sim.AllEnemiesCleared += waveRecorder.HandleAllEnemiesCleared;

            PlayerUnit player = (PlayerUnit)factory.SpawnUnit(100, new Vector2(0f, -5f));
            CombatUnitBase enemy = factory.SpawnUnit(1001, new Vector2(0f, -2f));

            // 0. 校验三选一候选抽取返回 3 个不重复候选。
            List<SkillCandidate> candidates = new List<SkillCandidate>();
            int rolled = selector.RollCandidates(3, candidates);
            Assert(rolled == 3, $"三选一应抽到 3 个候选技能，实际={rolled}。");

            // 1. 纯 Buff 技能：自身永久攻速(506)连选两次，验证 +5% -> +10% 成长；全体易伤(505)验证敌方挂 203。
            float baseAtkSpeed = player.Attr.Get(EAttrType.AttackSpeed);
            Assert(selector.ApplySkill(player, 506), "首次选自身攻速技能(506)应成功。");
            Assert(Mathf.Approximately(player.Attr.Get(EAttrType.AttackSpeed), baseAtkSpeed * 1.05f),
                "1 级攻速技能应使攻速 +5%。");
            Assert(selector.ApplySkill(player, 506), "二次选自身攻速技能(506)应升级成功。");
            Assert(Mathf.Approximately(player.Attr.Get(EAttrType.AttackSpeed), baseAtkSpeed * 1.10f),
                "2 级攻速技能应使攻速线性增至 +10%。");

            Assert(selector.ApplySkill(player, 505), "选全体易伤技能(505)应成功。");
            Assert(enemy.Buffs.HasBuff(203), "全体易伤技能应给场上敌方挂上 203 Buff。");

            // 2. 生成物·光环技能(502 减速场)：不可被索敌、给敌方挂减速(105)、lifetime=6 到期消失。
            Assert(selector.ApplySkill(player, 502), "选减速场技能(502)应成功。");
            sim.Step(0.55f);
            Assert(enemy.Buffs.HasBuff(105), "减速场光环应给范围内敌方挂上减速 105。");

            // 3. 生成物·攻击器(503 炮台) + 召唤物专属强化(504 AllAllies+summon)：仅召唤物获得 202，玩家本体不获得。
            Assert(selector.ApplySkill(player, 503), "选自动炮台技能(503)应成功。");
            sim.Step(0.05f);
            Assert(selector.ApplySkill(player, 504), "选召唤物攻速强化技能(504)应成功。");
            Assert(!player.Buffs.HasBuff(202), "玩家本体不带 summon 标签，不应获得 202。");

            bool foundBoostedTurret = false;
            IReadOnlyList<CombatUnitBase> units = sim.UnitManager.ActiveUnits;
            for (int index = 0; index < units.Count; index++)
            {
                if (units[index].UnitConfigID == 202 && units[index].Buffs.HasBuff(202))
                {
                    foundBoostedTurret = true;
                    break;
                }
            }

            Assert(foundBoostedTurret, "带 summon 标签的自动炮台(202)应获得 202 攻速强化。");

            // 4. 投掷物技能(501 炸弹) + 波次全清钩子 + 生成物 lifetime 到期回收。
            Assert(selector.ApplySkill(player, 501), "选投掷物炸弹技能(501)应成功。");
            for (int step = 0; step < 140; step++)
            {
                sim.Step(0.05f);
            }

            Assert(waveRecorder.ClearedCount >= 1, "敌方全部击杀后应触发 AllEnemiesCleared 波次结束钩子。");

            bool slowFieldStillAlive = false;
            units = sim.UnitManager.ActiveUnits;
            for (int index = 0; index < units.Count; index++)
            {
                if (units[index].UnitConfigID == 201)
                {
                    slowFieldStillAlive = true;
                    break;
                }
            }

            Assert(!slowFieldStillAlive, "减速场(201)超过 lifetime=6 秒后应已被自动清扫回收。");
        }

        private static void VerifyStage11(BattleConfigRepository repository)
        {
            BattleSimulation sim = CreateSimulation(repository);
            PlayerUnit player = new PlayerUnit();
            player.Attr.InitializeBaseValues(800f, 100f, 1f, 10f, 0f, critRate: 0f, critDamage: 1.8f);
            sim.RegisterUnit(player);

            MonsterUnit boss = new MonsterUnit();
            boss.Attr.InitializeBaseValues(5000f, 60f, 1f, 100f, 1f);
            sim.RegisterUnit(boss);

            // 1. 方案 A 攻防比值与破甲酸液：Atk=100 vs Def=100 -> 50% 伤害；挂 304(-60%防) -> Def=40 -> 71.43%。
            float dmgBeforeBreak = boss.TakeDamage(player, 100f);
            Assert(Mathf.Abs(dmgBeforeBreak - 50f) < 0.05f, $"平级 100 攻打 100 防应为 50，实际={dmgBeforeBreak:F2}。");

            Assert(boss.Buffs.AddBuff(304, player), "应成功挂载 304 破甲酸液(-60%防)。");
            float dmgAfterBreak = boss.TakeDamage(player, 100f);
            float expectedAfterBreak = 100f * (100f / 140f);
            Assert(Mathf.Abs(dmgAfterBreak - expectedAfterBreak) < 0.1f,
                $"破甲后预期={expectedAfterBreak:F2}，实际={dmgAfterBreak:F2}。");

            // 2. 乘区 4 硬封顶验证（增伤 + 易伤 + 灼烧特攻合并不得超过 2.5 倍）。
            MonsterUnit dummy = new MonsterUnit();
            dummy.Attr.InitializeBaseValues(5000f, 0f, 1f, 0f, 0f);
            sim.RegisterUnit(dummy);
            player.Buffs.AddBuff(312, player, 3); // +75% 增伤
            player.Buffs.AddBuff(318, player, 2); // +60% 对灼烧增伤
            dummy.Buffs.AddBuff(301, player, 1);  // 挂灼烧 status_tag=burn
            dummy.Buffs.AddBuff(101, player, 1);  // +30% 易伤
            dummy.Buffs.AddBuff(305, player, 2);  // +40% 易伤 (总计 +205% > 150% 上限)
            DamageResult cappedResult = dummy.TakeDamage(new DamageRequest(player, dummy, 100f, ignoreCrit: true));
            Assert(Mathf.Approximately(cappedResult.DamageBonusMultiplier, 2.5f),
                $"乘区 4 必须严格硬封顶 2.5x，实际={cappedResult.DamageBonusMultiplier:F2}。");

            // 3. 未来系统战力预算门禁验证：第 1 章(通关 1005) 时未启用/未解锁的 Talent 不得膨胀玩家战力。
            List<SystemPowerBudgetConfig> budgets = new List<SystemPowerBudgetConfig>();
            PlayerStatComposer composer = new PlayerStatComposer(CombatBalanceCaps.Default, budgets);
            StatSystemContribution equip = new StatSystemContribution(
                EStatSourceSystem.Equipment,
                flatAtk: 34f,
                flatMaxHp: 300f);
            ComposedPlayerStats stage1Stats = composer.Compose(
                500f,
                16f,
                1f,
                2f,
                0.18f,
                1.8f,
                highestClearedLevelID: 1005,
                contributions: new StatSystemContribution[] { equip });
            Assert(Mathf.Approximately(stage1Stats.Atk, 50f) && Mathf.Approximately(stage1Stats.MaxHp, 800f),
                $"第 1 关合成属性应为 Atk=50 / MaxHp=800，实际={stage1Stats.Atk}/{stage1Stats.MaxHp}。");
        }

        private static BattleSimulation CreateSimulation(BattleConfigRepository repository)
        {
            BattleSimulation sim = new BattleSimulation();
            sim.SetConfigRepository(repository);
            return sim;
        }

        private static UnitFactory CreateUnitFactory(BattleConfigRepository repository, BattleSimulation sim)
        {
            TriggerFactory triggerFactory = new TriggerFactory();
            ActionFactory actionFactory = new ActionFactory();
            BattleBehaviorBootstrap.RegisterAllBuiltins(triggerFactory, actionFactory);
            UnitFactory factory = new UnitFactory(
                repository,
                triggerFactory,
                actionFactory,
                sim,
                logBehaviorOrder: false);
            sim.SetUnitSpawner(factory);
            return factory;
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
