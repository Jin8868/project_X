# 战斗行为、子弹与配置协作规范

本文档维护战斗配置表的**Luban 多态多 Sheet 结构**、组合器闩锁契约、合法 Tag 词表及施法时间轴协作纪律。

> **架构边界原则**：Luban 生成的多态 `*Config` 仅在工厂装配边界（`BulletFactory` / `TriggerFactory` / `ActionFactory`）被消费并翻译为纯运行时组件，运行时对象不持有或透传 `*Config` 引用，兼顾填表直观性与动态扩展能力。
>
> **填表说明**：`BulletEffectConfig.xlsx`、`BulletConfig.xlsx`、`BehaviorConditionConfig.xlsx`、`BehaviorStepConfig.xlsx` 均采用单文件多 Sheet 多态分页，所有 `$type` 列与参数表头均配有 Excel 单元格**批注**（鼠标悬停可查看完整枚举值与说明）。

---

## 一、触发器多态表（`BehaviorConditionConfig.xlsx`，`ETriggerType`）

> 所有行为共有的执行控制参数（`cooldown`、`limit`、`-1` 不限、`chance`）统一写在主表 `BehaviorConfig.xlsx`，不重复写在触发器表。

| Sheet 分页名 | `$type` 枚举 | 强类型参数列 | 含义 |
| --- | --- | --- | --- |
| `Always_恒成立` | `Always` | 无 | 每帧恒成立（可被多条行为共享同一 ID） |
| `InRange_射程内` | `InRange` | `range` (`float`)、`strategy` (`ETargetStrategy`)、`tag_filter` | 射程内存在符合标签过滤条件的敌方存活单位时成立，并锁定目标 |
| `Interval_周期` | `Interval` | `period` (`float > 0`) | 累计满 `period` 秒后置位瞬时闩锁，保持至最外层消费 |
| `HpBelow_低血量` | `HpBelow` | `ratio` (`0~1`)、`once` (`bool`) | 当前血量比例 `<= ratio` 时成立，默认一次性触发 |
| `OnEvent_事件` | `OnEvent` | `game_event` (`EGameEvent`) | 对应战斗事件发生时由事件分桶直达置位闩锁 |
| `AllOf_逻辑与` | `AllOf` | `cond_ids` (`(list#sep=,),int#ref`) | 所有子条件同时成立（`&&`），Luban 校验外键，深度 ≤ 1 |
| `AnyOf_逻辑或` | `AnyOf` | `cond_ids` (`(list#sep=,),int#ref`) | 任意一个子条件成立（`||`），深度 ≤ 1 |
| `Not_逻辑非` | `Not` | `cond_id` (`int#ref`) | 对单个普通子条件取反（`!`），深度 ≤ 1 |

### 组合器闩锁语义契约（必读）
1. **瞬时型触发器（`Interval`、`OnEvent`）** 成立后将内部 `IsLatched` 置为 `true`，**`Check()` 只读不消费**，闩锁保持至最外层 `BehaviorEntry` 正式触发消费时调用 `Consume()` 才清零。
2. **组合器（`AllOf`、`AnyOf`、`Not`）** 轮询子条件时只读不消费，非短路推进全部子条件计时器；仅最外层触发被消费时递归消费全部子条件闩锁。
3. **深度限制**：组合器引用的子条件/子动作严禁再引用组合器（最大嵌套深度为 1）。

---

## 二、动作多态表（`BehaviorStepConfig.xlsx`，`EActionType`）

> 公共列包含 `id` 与 `delay`（独立顶层动作填 `0`；`Sequence` 时间轴子步骤填相对前置延迟秒数）。主表 `BehaviorConfig.xlsx` 只需填写 `id | trigger_id(#ref) | action_id(#ref) | cooldown | limit | chance`。

| Sheet 分页名 | `$type` 枚举 | 强类型参数列 | 含义 |
| --- | --- | --- | --- |
| `MoveForward_前进` | `MoveForward` | 无 | 按合成后 `MoveSpeed` 沿单位前进方向移动 |
| `Stop_停步` | `Stop` | 无 | 清除本帧普通移动意图（不打断冲锋） |
| `MeleeAttack_近战` | `MeleeAttack` | `atk_ratio`、`range`、`tag_filter` | 按 `AttackSpeed` 节流进行近战攻击 |
| `Shoot_射击` | `Shoot` | `bullet_id(#ref)`、`strategy`、`range`、`ignore_atk_speed`、`use_weapon`、`tag_filter` | 经 `BulletManager` 发射子弹；`use_weapon=true` 时玩家主射击跟随武器表（`fireInterval / attackSpeed`） |
| `Aoe_范围伤害` | `Aoe` | `radius`、`atk_ratio`、`tag_filter` | 以自身为中心对半径内敌方结算范围伤害 |
| `NotifyDisplay_表现事件` | `NotifyDisplay` | `event_name` | 发出语义表现事件（震屏、吼叫、红圈），逻辑侧零副作用 |
| `CastDisplay_施法动画` | `CastDisplay` | `anim_key` | 发出 `OnCastStart` 语义动画名，由表现层经 `ArtConfig.anim_map` 映射真实 Spine 动画 |
| `Dash_冲锋` | `Dash` | `speed`、`duration`、`strategy`、`tag_filter` | 朝目标高速冲锋，期间覆盖普通移动意图 |
| `Spawn_召唤` | `Spawn` | `monster_id(#ref)`、`count`、`spread` | 经 `UnitFactory` 召唤新单位（mark & sweep 延迟入列） |
| `ApplyBuff_施加Buff` | `ApplyBuff` | `buff_id`、`target_scope` (`EBuffTargetScope`)、`stack_count`、`radius`、`tag_filter` | 按阵营范围枚举与标签过滤批量施加 Buff |
| `Sequence_顺序时间轴` | `Sequence` | `step_ids` (`(list#sep=,),int#ref`) | 顺序执行子动作；任一步 `delay > 0` 自动进入施法独占态，深度 ≤ 1 |
| `RandomOne_权重随机` | `RandomOne` | `step_ids` (`(list#sep=,),int#ref`)、`weights` | 按正整数权重随机抽选单个子动作，深度 ≤ 1 |
| `EquipTempWeapon_体验武器` | `EquipTempWeapon` | `weapon_id` (`int#ref=WeaponConfigTable`) | 本局临时替换玩家武器（三选一紫武体验卡），不落盘存档 |

---

## 三、5 大受控乘区、方案 A 攻防公式与 Buff 叠加规则（写死契约）

1. **统一伤害流水线抽象（`IDamageCalculator` / `DamageFormulaPipeline`）**：
   - `FinalDmg = EffAtk × HitRatio × DefFactor × MergedDmgMult × CritMult`；
   - **方案 A 攻防动态比值**：`DefFactor = EffAtk / (EffAtk + c × EffDef)`（其中 `EffDef = BaseDef × (1 - ΣArmorBreak)`，破甲上限 `85%`），单发与多发武器共享面板总攻破防率；
   - **乘区 4 合并加法池**：玩家增伤（`DamageBonus`）+ 怪物易伤（`IncomingDamage`）+ 状态特攻（`BurnDamageBonus`）相加且硬封顶 `+150%`（即 `2.5×`）；
   - **乘区 5 暴击上限**：`CritRate ≤ 75%`、`CritDamage ≤ 3.0×`；攻速同区加法且硬封顶 `+120%`。
2. **唯一修正形态**：`(attr, op, value)` 三元组（`EBuffAttr` × `EBuffModifierOp` × `float`），同 `id` 多行自动聚合为同一条 Buff 的多条修正。
3. **周期型 Buff**：`tick_interval > 0` 按周期触发，优先使用 `tick_atk_ratio`（按施法者攻击力比例跳伤，禁止无上限目标最大生命百分比扣血），为 `0` 时回退 `tick_value`，目标死亡立即停止。
4. **`MaxHp` 特殊语义**：提高上限时当前血量等量增加；到期扣减上限时当前血量等量扣除但不扣死（钳制到 `1`）。
5. **标签与免疫**：`affect_tags` 不满足拒绝挂载；`immune_tags` 命中时允许挂载但修正与周期跳伤不生效（Boss 免疫冰冻时自动回退强力减速 `105`）。
6. **未来扩展防崩边界（`PlayerStatComposer` + `SystemPowerBudgetConfig`）**：所有局外系统按 `EStatSourceSystem` 分桶并受 `unlock_level_id` 与预算上限约束，汇入唯一共享加法池，杜绝新系统打穿旧关卡。

---

## 四、子弹与效果多态表（`BulletConfig.xlsx` / `BulletEffectConfig.xlsx` / `WeaponConfig.xlsx`）

> 子弹不是战斗单位（无 HP、不挂 Buff、不进 `UnitRegistry`），由 **轨迹 × 命中类型 × 效果列表** 纯组合装配，无子弹子类。命中/爆炸特效跟 `BulletEffectConfig.art_id` 走，逻辑回收绝不等待表现特效。

### 4.1 子弹轨迹多态表（`BulletConfig.xlsx`，`EBulletMoverType`）

> 公共列：`id`、`hit_type` (`EBulletHitType`: `Single` / `Pierce`)、`max_hit`、`effects` (`#ref=BulletEffectConfigTable`)、`art_id` (`#ref=ArtConfigTable`, `type=Bullet`)、`radius`。

| Sheet 分页名 | `$type` 枚举 | 专属强类型参数列 | 含义 |
| --- | --- | --- | --- |
| `Line_直线` | `Line` | `speed`、`max_range` | 沿固定方向匀速直线飞行，扫掠线段防隧穿 |
| `Homing_追踪` | `Homing` | `speed`、`turn_rate`、`max_range`、`on_lost` (`EHomingLostPolicy`) | 追踪目标飞行；目标死亡按 `FlyStraight` / `Despawn` 降级 |
| `Parabola_抛物线` | `Parabola` | `speed`、`height` | 发射锁定固定落点，飞行途中不碰撞，落地触发效果 |

### 4.2 子弹效果多态表（`BulletEffectConfig.xlsx`，`EBulletEffectType`）

> 公共列：`id`、`art_id`（`ArtConfig.type = Effect`，`0` 表示无特效）。

| Sheet 分页名 | `$type` 枚举 | 专属强类型参数列 | 含义 |
| --- | --- | --- | --- |
| `Damage_伤害` | `Damage` | `atk_ratio` | 发射者合成后 `Atk × atk_ratio`，走目标 `TakeDamage` 流水线 |
| `Aoe_范围` | `Aoe` | `radius`、`atk_ratio`、`scale_by_bullet_ratio`、`sub_effects` (`#ref`)、`tag_filter` | 命中/落点范围伤害并递归执行子效果（深度 ≤ 1） |
| `Knockback_击退` | `Knockback` | `distance` | 写入目标 `AddKnockbackIntent` 移动意图，不直接改坐标 |
| `ApplyBuff_挂Buff` | `ApplyBuff` | `buff_id`、`stack_count`、`chance`、`use_proc_rate` | 支持基础概率与武器 `proc_rate` 折算挂 Buff，走完整叠层与免疫校验 |
| `ChainLightning_连锁闪电` | `ChainLightning` | `max_targets`、`chain_radius`、`atk_ratio`、`damage_decay`、`scale_by_bullet_ratio`、`tag_filter` | 命中后按半径链式弹射周围未重复敌方单位，支持每跳衰减与主弹倍率折算 |

---

## 五、合法 Tag 词表（`UnitTagRegistry`）

| Tag 名称 | 典型过滤引用方 |
| --- | --- |
| `boss` | 自爆/范围伤害排除首领（`!boss`）或对 Boss 特攻 |
| `elite` | 精英优先炮台 / 狙击枪（`elite`） |
| `summon` | 区分召唤物与本体（`AllAllies` + `summon`） |
| `stun_immune` | 免疫眩晕/控制类 Buff 过滤 |
| `air` | 对空/对地攻击过滤 |

---

## 六、施法时机与动画协作纪律（方案 A：手配 `delay`）

1. **权威单一来源**：技能发射、爆炸或结算时刻完全由 `BehaviorStepConfig.delay` 决定，逻辑层严禁监听 Spine 动画事件驱动伤害或出弹。
2. **语义解耦**：`CastDisplay` 只填语义动画键（如 `skill1`），真实 Spine 动画名统一维护在 `ArtConfig.anim_map`。
3. **提交流程纪律**：美术调整技能动画前摇/关键帧时长时，同一提交必须同步更新 `BehaviorStepConfig.xlsx` 中对应的 `delay` 列并重新导表。
