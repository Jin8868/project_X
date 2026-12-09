# 战斗行为词表与配置协作规范

本文档维护 `UnitConfig` / `ArtConfig` / `BehaviorConfig` / `BehaviorConditionConfig` / `BehaviorStepConfig` 五张战斗表的词表、组合器闩锁契约、合法 Tag 词表及施法时间轴协作纪律。

---

## 一、触发器词表（`ETriggerType`）

> 所有触发器共有的执行控制参数（`cooldown`、`limit`、`-1` 不限、`chance`）统一写在 `BehaviorConfig` 公共列，不重复写入 `trigger_args`。

| 枚举名 | 分类 | `trigger_args` 参数（`key=value;`） | 含义 | 示例 |
| --- | --- | --- | --- | --- |
| `Always` | 轮询 | 无 | 每帧恒成立 | （留空） |
| `InRange` | 轮询 | `range` (`float`, 必填)、`strategy` (`ETargetStrategy`, 可选默认 `Nearest`)、`tagFilter` (`string`, 可选) | 射程内存在符合标签过滤条件的敌方存活单位时成立，并锁定目标供动作使用 | `range=1.5;tagFilter=elite` |
| `Interval` | 轮询（瞬时闩锁） | `period` (`float`, 必填 > 0) | 累计满 `period` 秒后置位闩锁，保持至最外层消费 | `period=1.0` |
| `HpBelow` | 轮询 | `ratio` (`float`, 必填 0~1)、`once` (`bool`, 可选默认 `true`) | 当前血量比例 `<= ratio` 时成立，默认一次性触发（单位复用重置） | `ratio=0.5` 或 `ratio=0.3;once=false` |
| `OnEvent` | 事件（瞬时闩锁） | `event` (`EGameEvent`, 必填：`OnSpawn`/`OnHurt`/`OnDeath`/`OnKill`/`OnPickup`) | 对应战斗事件发生时由单位事件字典桶直达置位闩锁 | `event=OnDeath` |
| `AllOf` | 组合器（深度 ≤ 1） | `conds` (`int` 列表，可选；缺省自动取 `behavior_conditions` 中归属本 `behavior_id` 的全部子行) | 所有子条件同时成立（`&&`），子条件各自持独立状态槽 | （留空或 `conds=101,102`） |
| `AnyOf` | 组合器（深度 ≤ 1） | `conds`（同上） | 任意一个子条件成立（`||`） | （留空） |
| `Not` | 组合器（深度 ≤ 1） | `conds`（必须且仅有 1 个子条件） | 对单个子条件取反（`!`） | （留空） |

### 组合器闩锁语义契约（必读）
1. **瞬时型触发器（`Interval`、`OnEvent`）** 成立后将内部 `IsLatched` 置为 `true`，**`Check()` 只读不消费**，闩锁保持至最外层 `BehaviorEntry` 执行壳正式触发消费时调用 `Consume()` 才清零。
2. **组合器（`AllOf`、`AnyOf`、`Not`）** 轮询子条件时只读不消费，并保证非短路推进全部子条件计时器；只有在最外层触发成立被执行壳消费时，才递归消费所有子条件的闩锁。
3. **深度限制**：`behavior_conditions` 与 `behavior_steps` 子表只能填写普通原子，严禁嵌套组合器（最大嵌套深度为 1）。

---

## 二、动作词表（`EActionType`）

| 枚举名 | `action_args` 参数（`key=value;`） | 含义 | 示例 |
| --- | --- | --- | --- |
| `MoveForward` | 无 | 按合成后的 `MoveSpeed` 属性沿单位前进方向移动 | （留空） |
| `Stop` | 无 | 清除本帧普通移动意图（不打断冲锋） | （留空） |
| `MeleeAttack` | `atkRatio` (`float`, 默认 `1`)、`range` (`float`, 可选)、`tagFilter` (`string`, 可选) | 按 `AttackSpeed` 节流，对锁定目标或最近敌方造成近战伤害 | `atkRatio=1.0;range=1.5` |
| `Shoot` | `bulletId` (`int`, 必填)、`strategy` (`ETargetStrategy`, 默认 `Nearest`，支持 `Densest`)、`range` (`float`, 默认 `0` 全场)、`tagFilter` (`string`, 可选)、`ignoreAtkSpeed` (`bool`, 顶层默认 `false`，子步骤默认 `true`)、`useWeapon` (`bool`, 默认 `!ignoreAtkSpeed`) | 索敌并经 `BulletManager` 发射子弹；玩家主射击装备武器时射速、散布与子弹全跟随 `WeaponConfig`（`fireInterval / attackSpeed`） | `bulletId=1;strategy=Nearest;tagFilter=elite` |
| `Aoe` | `radius` (`float`, 必填)、`atkRatio` (`float`, 默认 `1`)、`tagFilter` (`string`, 可选，支持 `!boss` 排除) | 以自身为中心对半径内符合过滤条件的敌方结算范围伤害 | `radius=3.0;atkRatio=2.0;tagFilter=!boss` |
| `NotifyDisplay` | `name` (`string`, 必填) | 发出语义表现事件（震屏、吼叫、红圈预警等），逻辑侧零副作用 | `name=camera_shake` |
| `CastDisplay` | `animKey` (`string`, 必填) | 发出 `OnCastStart` 语义动画事件，由表现层经 `ArtConfig.anim_map` 映射到真实 Spine 动画名 | `animKey=skill1` |
| `Dash` | `speed` (`float`, 必填)、`duration` (`float`, 必填)、`strategy` (`ETargetStrategy`, 默认 `Nearest`)、`tagFilter` (`string`, 可选) | 朝目标方向高速冲锋，期间覆盖普通移动意图 | `speed=6.0;duration=0.4` |
| `Spawn` | `monsterId` (`int`, 必填)、`count` (`int`, 默认 `1`)、`spread` (`float`, 默认 `0.8`) | 经 `UnitFactory` 召唤新单位（遍历期间自动延迟入列，mark & sweep 安全） | `monsterId=1001;count=2;spread=0.8` |
| `Sequence` | `steps` (`int` 列表，可选；缺省自动取 `behavior_steps` 中归属本 `behavior_id` 的全部子行) | 顺序执行子步骤；任意步骤 `delay > 0` 时自动进入 `casting` 施法独占时间轴 | （留空） |
| `RandomOne` | `steps`（可选）、`weights` (`int` 列表，逗号分隔，可选默认等权) | 按权重随机抽取一个子步骤执行 | `weights=60,40` |
| `ApplyBuff` | `buffId` (`int`, 必填)、`target` (`EBuffTargetScope`, 默认 `Self`，支持 `+tag` 如 `AllAllies+summon`)、`stackCount` (`int`, 默认 `1`)、`radius` (`float`, 默认 `0` 全场)、`tagFilter` (`string`, 可选) | 复用 `CombatUnitManager` 零分配圈人逻辑按阵营与标签批量施加 Buff | `buffId=202;target=AllAllies+summon` |

---

## 二·附：Buff 数值合成与叠加规则（写死契约）

1. **唯一修正形态**：`(attr, op, value)` 三元组（`EBuffAttr` × `EBuffModifierOp` × `float`），同 `id` 多行自动聚合为同一条 Buff 的多条修正。
2. **三层合成公式**（仅在 `AttrContainer.Get(key)` 与 `TakeDamage` 受入伤害两处合成）：
   - `最终值 = (base + Σ(add × 层数)) × Π(各 Buff 的 mul)`
   - 同 Buff 乘算层数按线性增量：`mul = 1 + (value - 1) × 层数`（如 `1.05` 叠 3 层 = `1.15`）
   - 不同 Buff 乘算互相累乘（如 `+5%` 与 `+10%` 两条 Buff = `1.05 × 1.10 = 1.155`）
3. **`MaxHp` 特殊语义**：加算提高 `MaxHp` 时当前血量等量增加；到期/移除扣减上限时当前血量等量扣除但不扣死（钳制到 `1`）。
4. **标签与免疫**：`affect_tags` 不满足时拒绝挂载；`immune_tags` 命中时允许挂载但修正与周期跳伤均不生效。
5. **周期型 Buff**：`tick_interval > 0` 时按周期触发，`tick_value < 0` 走 `TakeDamage` 流水线扣血，`tick_value > 0` 走 `Heal` 流水线回血，目标死亡立即停止。
6. **技能等级双通道**：数值总量成长复用 `Stack` Buff 叠层（再次派发 `OnPickup`）；行为参数质变走 `SkillConfig.level_up_behavior_id`（`RemoveBehavior` 旧级 + `AddBehavior` 新级）。

---

## 三、合法 Tag 词表（`UnitTagRegistry`）

> 加 Tag 的唯一标准：**有明确的配置过滤引用方（`tagFilter`）想圈选或排除它**；答不出引用方就不加。全部采用全小写下划线命名：

| Tag 名称 | 典型过滤引用方 |
| --- | --- |
| `boss` | 自爆/范围伤害排除首领（`tagFilter=!boss`）或对 Boss 特攻 |
| `elite` | 精英优先炮台（`tagFilter=elite`） |
| `summon` | 区分召唤小怪与本体 |
| `stun_immune` | 免疫眩晕/控制类行为过滤 |
| `air` | 对空/对地攻击过滤 |

---

## 四、施法时机与动画协作纪律（方案 A：手配 `delay`）

1. **权威单一来源**：技能发射、爆炸或结算的真实时刻**完全由 `BehaviorStepConfig.delay` 决定**，逻辑层严禁监听 Spine 动画事件驱动伤害或出弹。
2. **语义解耦**：行为表中 `CastDisplay` 只填语义名（如 `skill1`），真实 Spine 动画名统一维护在 `ArtConfig.anim_map`（如 `skill1=attack`）；美术换皮或重命名动画只需改 `ArtConfig`。
3. **提交流程纪律**：美术调整技能动画前摇/关键帧时长时，**同一提交必须同步更新 `BehaviorStepConfig.xlsx` 中对应的 `delay` 列并重新导表**。
4. **后续演进（方案 C 触发条件）**：当动画迭代频繁导致手动对齐 `delay` 开始出现漏改时，再立项编写编辑器扫描 Spine 命名事件（`fire / aoe_hit / muzzle`）自动回写 `delay` 列的离线同步工具，运行时权威仍保持不变。

---

## 五、子弹与武器词表（`BulletConfig` / `BulletEffectConfig` / `WeaponConfig`）

> 子弹不是战斗单位（无 HP、不挂 Buff、不进 `UnitRegistry`），由 **轨迹（Mover） × 命中类型（HitType） × 效果列表（Effects）** 纯配置组合，无子弹子类。命中/爆炸特效跟 `BulletEffectConfig.art_id` 走，弹体外观/拖尾/枪口闪光跟 `BulletConfig.art_id`（`ArtConfig.type = Bullet`）走，逻辑回收绝不等待表现特效。

### 5.1 轨迹词表（`EBulletMoverType`）

| 枚举名 | `mover_args` 参数（`key=value;`） | 含义 | 示例 |
| --- | --- | --- | --- |
| `Line` | `speed` (`float`, 必填 > 0)、`maxRange` (`float`, 可选默认 `24`) | 沿固定方向匀速直线飞行，扫掠线段防隧穿，超射程/出界自动归还池 | `speed=24;maxRange=24` |
| `Homing` | `speed` (`float`, 必填 > 0)、`turnRate` (`float`, 必填 >= 0，度/秒)、`maxRange` (`float`, 可选默认 `26`)、`onLost` (`EHomingLostPolicy`, 默认 `FlyStraight`，可选 `Despawn`) | 追踪锁定目标转向飞行；目标死亡时按 `onLost` 降级为继续直飞或直接消失 | `speed=16;turnRate=360;onLost=FlyStraight` |
| `Parabola` | `speed` (`float`, 必填 > 0)、`height` (`float`, 必填 >= 0) | 发射时锁定固定落点，飞行途中不碰撞（视觉拱起 `VisualHeight`），抵达落点触发效果 | `speed=10;height=3.0` |

### 5.2 命中类型词表（`EBulletHitType`）

| 枚举名 | `hit_args` 参数（`key=value;`） | 含义 | 示例 |
| --- | --- | --- | --- |
| `Single` | 无 | 单体命中即执行效果并标记归还对象池 | （留空） |
| `Pierce` | `maxHit` (`int`, 必填 > 0) | 穿透命中多目标，内部记录已命中列表防止同一目标重复结算，达到上限后归还池 | `maxHit=3` |

### 5.3 效果词表（`EBulletEffectType`）

| 枚举名 | `args` 参数（`key=value;`） | 含义 | 示例 |
| --- | --- | --- | --- |
| `Damage` | `atkRatio` (`float`, 默认 `1`) | 取发射者合成后 `Atk × atkRatio`，走目标 `TakeDamage` 统一伤害流水线 | `atkRatio=2.2` |
| `Aoe` | `radius` (`float`, 必填 > 0)、`atkRatio` (`float`, 默认 `0`)、`effects` (`int` 列表，逗号分隔，可选，嵌套深度 ≤ 1)、`tagFilter` (`string`, 可选) | 以命中/落点为中心圈选敌方结算范围伤害并递归执行子效果，支持 `!boss` 等标签过滤 | `radius=2.5;atkRatio=1.5;effects=104` |
| `Knockback` | `distance` (`float`, 必填 > 0) | 对命中目标写入击退移动意图（`AddKnockbackIntent`），不直接篡改坐标 | `distance=0.8` |
| `ApplyBuff` | `buffId` (`int`, 必填，须存在于 `BuffConfig`)、`stackCount` (`int`, 默认 `1`) | 直接调用目标 `BuffContainer.AddBuff` 挂载 Buff（走叠层、标签与免疫校验） | `buffId=105;stackCount=1` |
