---
name: luban-config-design
description: >-
  Project standard and workflow for designing, authoring, and exporting Luban Excel configuration tables
  in this repository. Use this skill whenever creating new config tables, modifying Luban XML schemas or
  Excel sheets, adding config enums, refactoring opaque string parameters into polymorphic multi-sheet tables,
  or integrating generated Luban configs into runtime C# code.
---

# Luban 配表规范与设计能力

本技能定义项目内所有 Luban 配置表的建模原则、Excel 编排规范、导表流程与代码接入边界。

## 一、核心配表红线

1. **禁止复杂参数塞进 `string`（严禁 `xxx=xxx;` 字符串）**
   - 禁止把多字段、多分支的逻辑参数拼成 `key=value;` 或位置字符串塞进单个 `string` 格子（如 `args`、`mover_args`、`action_args`）。
   - **唯一允许字符串分割的场景**：极简的**二元嵌套结构**（如 `id#个数`、`id:数量` 这类固定两段式，例如奖励 `1001:5;1002:10`、刷怪 `monsterId:count`），允许在表内用简单分隔串或 Luban `sep` Bean 配置，再由加载/运行时拆分。
   - **复杂结构必须分表或分 Sheet 多态**：
     - 同一概念存在多种形态、且各形态参数集合不同时，使用 **Luban 多态 Bean（基类 + 子类 `alias`）+ 单文件多 Sheet 分页**（一个 `.xlsx` 按子类型拆多个 Sheet，合导为同一张 `Table`），使每个 Sheet 仅保留自身所需的强类型列，无稀疏空列干扰。
     - 存在一对多或可复用子实体关系时，拆为独立关联表并用 `#ref=<TargetTable>` 建立外键引用（如 `BehaviorConfig` 引用 `BehaviorConditionConfig` 与 `BehaviorStepConfig`）。

2. **严禁使用 `string` 代替枚举，必须使用强类型枚举**
   - 所有有限集合（类型、策略、事件、作用域、叠加规则、阵营、失目标行为等）**一律定义为 Luban 枚举**，严禁填裸字符串。
   - 枚举统一维护在 `DesignData/Luban/Datas/Enums.xlsx`（命名遵循 `E` + PascalCase，如 `EBulletEffectType`、`ETargetStrategy`），由 `Tools/Luban/GenerateEnumDefines.ps1` 自动生成 `DesignData/Luban/Defines/GeneratedEnums.xml` 与 C# 枚举。
   - **Excel 写入注意**：`Enums.xlsx` 必须使用 `inlineStr` 单元格格式（不可仅写 `sharedStrings`），确保 `GenerateEnumDefines.ps1` 能正确解析。
   - 多态分 Sheet 表的 `$type` 判别列：
     - 子类 `alias` 必须与对应枚举成员名 1:1 一致；
     - Excel 的 `##type` 行必须标注对应枚举类型名（如 `EBulletEffectType`、`ETriggerType`），禁止标注为 `string`。

3. **必须为类型列与关键参数列添加 Excel 单元格批注（批注）**
   - 凡涉及枚举选择、多态 `$type`、外键引用、取值范围或特殊语义的列，必须在表头中文说明行（第 4 行 `##`）添加标准 OOXML 单元格批注：
     - 类型/枚举列批注：完整列出该枚举的全部成员、数值及对应效果说明，以及当前 Sheet 固定应填值；
     - 参数列批注：写明单位、合法范围（如 `> 0`、`0~1`）、默认值语义与关联目标表名。
   - 程序生成 `.xlsx` 批注时必须同时写入 `xl/comments*.xml`、`xl/drawings/vmlDrawing*.vml`、`xl/worksheets/_rels/sheet*.xml.rels`、`[Content_Types].xml` 中的 `vml` / `comments` 声明与 `<legacyDrawing>`，避免 Excel / WPS 打开报修复警告。

4. **优先启用 Luban 导表期强校验**
   - 凡指向 `map` 索引表（带 `index="id"`）的 ID 列或 ID 列表列，必须在 `DesignData/Luban/Defines/*.xml` 中声明 `#ref=<TableName>`（如 `(list#sep=,),int#ref=BulletEffectConfigTable`）。
   - `mode="list"` 表（如允许同 ID 多行的 `BuffConfigTable`）无法声明 `#ref`，须在 `BattleConfigValidator` 中补齐引用存在性校验。

---

## 二、多态多 Sheet 标准结构模板

### 1. Luban XML 定义（`DesignData/Luban/Defines/<Name>Config.xml`）
```xml
<module name="">
  <bean name="ExampleEffectConfig">
    <var name="id" type="int"/>
    <var name="art_id" type="int"/>
    <bean name="DamageExampleEffectConfig" alias="Damage">
      <var name="atk_ratio" type="float"/>
    </bean>
    <bean name="AoeExampleEffectConfig" alias="Aoe">
      <var name="radius" type="float"/>
      <var name="sub_effects" type="(list#sep=,),int#ref=ExampleEffectConfigTable"/>
    </bean>
  </bean>
  <table name="ExampleEffectConfigTable" value="ExampleEffectConfig" input="ExampleEffectConfig.xlsx" index="id" group="c"/>
</module>
```

### 2. Excel 分页布局（`DesignData/Luban/Datas/<Name>Config.xlsx`）
- Sheet 命名建议 `<EnumMember>_<中文名>`（如 `Damage_伤害`、`Aoe_范围`），便于策划直接辨认且按 `#` 前缀规则自动参与导表。
- 前 4 行固定表头：
  - 第 1 行 `##var`：`id`、`##remark`、`$type`、各强类型字段名
  - 第 2 行 `##type`：`int`、空、`<对应枚举名>`、各强类型（`float`/`int`/`bool`/`E...`/`(list#sep=,),int`）
  - 第 3 行 `##group`：`c`
  - 第 4 行 `##`：中文列名（挂载单元格批注）
- 仓库参考样板：
  - `DesignData/Luban/Defines/BulletEffectConfig.xml` + `DesignData/Luban/Datas/BulletEffectConfig.xlsx`
  - `DesignData/Luban/Defines/BulletConfig.xml` + `DesignData/Luban/Datas/BulletConfig.xlsx`
  - `DesignData/Luban/Defines/BehaviorConditionConfig.xml` + `DesignData/Luban/Datas/BehaviorConditionConfig.xlsx`
  - `DesignData/Luban/Defines/BehaviorStepConfig.xml` + `DesignData/Luban/Datas/BehaviorStepConfig.xlsx`

---

## 三、代码侧接入边界（防耦合、保扩展性）

- **`XxxConfig` 止步于 Factory / Builder 装配边界**：
  - 工厂（如 `BulletFactory`、`TriggerFactory`、`ActionFactory`）按多态子类型分发到对应的强类型 `I*Builder<TConfig>`，立即将配置字段翻译为纯运行时组件（`LineBulletMover`、`DamageBulletEffect`、`ShootAction` 等）。
  - **禁止**把 Luban 生成的 `*Config` 类直接作为字段持有或透传进运行时核心逻辑实体（单位、子弹、行为、轨迹、效果），防止运行时动态改写（如 Roguelike 局内词条强化、无表单元测试）被只读表结构卡死。
- 工厂注册禁止运行时闭包，统一使用具名 Builder 类按 `Type` 或枚举键注册。

---

## 四、新增或修改配置表的标准步骤

1. **枚举先行**：如需要新枚举，先更新 `DesignData/Luban/Datas/Enums.xlsx`（`inlineStr` 格式）。
2. **定义 Schema**：新增或修改 `DesignData/Luban/Defines/<Table>.xml`，补齐多态子类与 `#ref` 外键。
3. **编排 Excel**：生成或更新 `DesignData/Luban/Datas/<Table>.xlsx`，确认多态按 Sheet 拆分、类型列为枚举、关键表头均带批注。
4. **本地离线导表验证**：运行 `Tools/Luban/Generate.ps1`（使用本地 `Tools/Luban/Luban/Luban.exe`，不要联网下载），确认 `--strict` 退出码为 `0` 且 `UnityProj/Assets/Scripts/Runtime/Generated/Config/` 与 `UnityProj/Assets/Res/Config/Luban/` 已同步更新。
5. **同步加载器与校验器**（新增表时必做）：
   - 将新表二进制文件名（全小写）加入 `UnityProj/Assets/Scripts/Runtime/Config/GameConfig.cs` 的 `m_startupTableNames`；
   - 在 `BattleUnitConfigTableProviders.cs` 与 `GameConfigLoader.cs` 中补充 `IAlloyConfigTable<T>` 注册；
   - 在 `BattleConfigRepository.cs` 与 `BattleConfigValidator.cs` 中补充索引与静态校验。
6. **同步词表与验收**：更新 `DesignData/Luban/BattleBehaviorVocabulary.md`（若涉及战斗表），静态检查无遗留旧字段与超长行（<= 120 字符）。
