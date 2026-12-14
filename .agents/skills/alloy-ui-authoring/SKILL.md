---
name: alloy-ui-authoring
description: >-
  Project standard and workflow for creating UI prefabs, naming UI hierarchy nodes with AlloyFramework
  binding prefixes, and generating strongly-typed View, Controller, and GameUI definitions in this
  repository. Use this skill whenever creating a new UI page, renaming UI prefab nodes, adding or
  regenerating UIView/UIController bindings, configuring UIAuthoringSettings, or wiring UI navigation.
---

# AlloyFramework UI 新建、节点命名与代码生成规范

本技能定义项目内所有业务 UI 预制体的创建结构、节点绑定前缀命名规范、View/Controller 自动生成流程与运行时接入红线。

## 一、新建 UI 预制体规范

1. **目录与文件命名**
   - **`UnityProj/Assets/Res/Prefabs/UI/` 严格只允许存放 `UIRoot` 与挂载唯一 `UIView` 的完整业务界面预制体**：框架菜单 `★AlloyFramework★/UI/校验全部界面绑定`（`UIBindingGenerator.ValidateAll`）会扫描该目录下所有预制体（除 `UIRoot` 外）并强制要求根节点挂载唯一 `UIView`。
   - 每个业务界面独立成目录，统一放置在 `UnityProj/Assets/Res/Prefabs/UI/<UIName>/<UIName>.prefab`（如 `HomeUI/HomeUI.prefab`、`VictoryUI/VictoryUI.prefab`）。
   - 界面名必须以 `UI` 结尾且为合法 PascalCase C# 标识符（UI 生成器窗口 `UIAuthoringWindow` 依赖 `EndsWith("UI")` 识别尚未生成过脚本的新界面）。
   - **公共复用组件、列表项模板与非页面 UI 子预制体严禁放入 `Assets/Res/Prefabs/UI/`**，必须统一放置在 `UnityProj/Assets/Res/Prefabs/UIWidgets/` 下按模块分目录存放（如 `UIWidgets/Common/MainTabs.prefab`、`UIWidgets/Common/CurrencyHeader.prefab`、`UIWidgets/Common/btn_superbig.prefab`、`UIWidgets/Common/btn_large.prefab`、`UIWidgets/Common/btn_medium.prefab`、`UIWidgets/Common/btn_small.prefab`、`UIWidgets/EquipmentUI/EquipmentItem.prefab`、`UIWidgets/VictoryUI/RewardItem.prefab`），其根节点不挂载 `UIView`，外层界面以嵌套 PrefabInstance（GUID 引用）方式复用。
   - **禁止手动生成 `.meta` 文件**：新建预制体、脚本、材质、贴图或目录等任何 Unity 资源时，**严禁手工创建 `.meta` 文件**，统一交由用户在 Unity Editor 刷新/编译时自动生成；仅在 Unity 已生成 `.meta` 后按需调整导入参数。
   - **四档统一按钮规格**：项目内业务交互按钮统一采用 `UIWidgets/Common/` 下固定四档预制体，避免各界面按钮尺寸随意不一：
     - `btn_superbig.prefab`（**560 × 176**，`ppu = 1.0`，主字号 `52pt` / 副行 `36pt`）：主界面超大主入口 CTA（如双行「开始战斗 + 关卡名」）。
     - `btn_large.prefab`（**440 × 144**，`ppu = 1.18`，主字号 `44pt` / 副行 `34pt`）：全屏双列大按钮与单按钮主 CTA（如抽卡界面 `btn_Draw1`/`btn_Draw10`/`btn_FreeDraw1`/`btn_FreeDraw10`、「确认领取」「提升装备」「看视频刷新」）。
     - `btn_medium.prefab`（**360 × 104**，`ppu = 1.55`，字号 `38pt`）：弹窗双按钮并排主操作（如「返回大厅 / 原地复活」「穿戴 / 提升装备」「退出战斗 / 继续战斗」「取消 / 确认」）。
     - `btn_small.prefab`（**220 × 80**，`ppu = 1.95`，字号 `30pt`）：列表行内按钮、次级操作按钮、顶部/角落快捷按钮（如补给购买/看视频、重置/分解、一键穿戴/分解装备、跳过）。
     - 四档预制体均内置 `LayoutElement` 锁定尺寸，以及居中布局下的可选 `Icon`（默认隐藏）与 `Label`（`TMP_Font.mat` + `#22100D` 粗描边 + `AutoSize`）；其中 `btn_large` 与 `btn_superbig` 额外内置默认隐藏的副行 `SubContent`（`SubIcon` + `SubLabel`），开启后即可零改结构支持双行价格/关卡按钮。
     - **统一激励视频按钮与关闭按钮预制体**：所有看视频领奖按钮统一使用 `UIWidgets/Common/` 下的 `btn_video_large.prefab` / `btn_video_medium.prefab` / `btn_video_small.prefab`（内置视频图标并挂载框架组件 `AlloyFramework.UI.UIAdButton`，可在 Inspector 配置 `Short15s` / `Long30s` 时长档位，节点命名使用 `adbtn_` 前缀并在 Controller 通过 `AdbtnXxx.AddListener(Action<bool>)` 监听观看结果）；所有弹窗关闭按钮统一复用 `UIWidgets/Common/btn_close.prefab`（100×100，`ppu = 1.8`）。
   - YooAsset 资源地址按 `Assets/Res/` 相对路径自动去扩展名生成，例如 `Prefabs/UI/HomeUI/HomeUI`。

2. **标准层级与根节点组件**
   - UI 内所有文本统一使用 `TMPro.TextMeshProUGUI`（`tmp_` 前缀）、主字体 `AlibabaPuHuiTi-Medium SDF.asset` 与唯一共享材质 `TMP_Font.mat`（描边/阴影通过 `TMPVertexOutlineUGUI` 配置），禁止使用遗留 `UnityEngine.UI.Text` 或另建描边材质；详见技能 `tmp-font-standard`。
   - 推荐在 Unity Hierarchy 中使用菜单 `GameObject/UI/★AlloyFramework★/创建界面` 创建标准模板；手工或脚本创建时必须保持完全一致结构：
     - 根节点（Layer = `UI`）：`RectTransform`（全屏拉伸 `anchorMin=(0,0), anchorMax=(1,1)`）、`CanvasGroup`、`UIAnimationPlayer`、`Canvas`（`ScreenSpaceCamera`）、`CanvasScaler`（`ScaleWithScreenSize`）、`GraphicRaycaster`，以及生成后挂载的唯一 `<UIName>View`。
     - `Background`（全屏子容器，不受安全区裁剪）：承载全屏背景图或半透明黑色遮罩。
     - `SafeAreaContent`（全屏子容器 + `UISafeAreaFitter`）：承载所有交互按钮、文案、列表与核心内容，避免异形屏遮挡。

---

## 二、节点绑定前缀命名规范

AlloyFramework 的 `UIBindingGenerator` 递归扫描预制体整棵子树，凡节点名以约定前缀（不区分大小写，必须以 `_` 结尾）开头，自动在 `<UIName>View.cs` 中生成强类型序列化字段与只读属性，并回写到预制体。

### 1. 框架默认前缀对照表（`UIBindingPrefixSettings`）

| 节点前缀 | 绑定组件类型 | 节点命名示例 | 生成私有字段 | 生成公开属性 |
| --- | --- | --- | --- | --- |
| `adbtn_` | `AlloyFramework.UI.UIAdButton` | `adbtn_AdSpin` | `m_adbtnAdSpin` | `AdbtnAdSpin` |
| `btn_` | `UnityEngine.UI.Button` | `btn_Start` | `m_btnStart` | `BtnStart` |
| `txt_` | `UnityEngine.UI.Text` | `txt_Title` | `m_txtTitle` | `TxtTitle` |
| `tmp_` | `TMPro.TMP_Text`（兼容 `TextMeshProUGUI`） | `tmp_Level` | `m_tmpLevel` | `TmpLevel` |
| `img_` | `UnityEngine.UI.Image` | `img_ToySoldier` | `m_imgToySoldier` | `ImgToySoldier` |
| `raw_` | `UnityEngine.UI.RawImage` | `raw_Avatar` | `m_rawAvatar` | `RawAvatar` |
| `input_` | `TMPro.TMP_InputField` | `input_Account` | `m_inputAccount` | `InputAccount` |
| `toggle_` | `UnityEngine.UI.Toggle` | `toggle_Mute` | `m_toggleMute` | `ToggleMute` |
| `slider_` | `UnityEngine.UI.Slider` | `slider_Progress` | `m_sliderProgress` | `SliderProgress` |
| `scroll_` | `UnityEngine.UI.ScrollRect` | `scroll_Bag` | `m_scrollBag` | `ScrollBag` |
| `list_` | `AlloyFramework.UI.UIInfiniteList` | `list_Shop` | `m_listShop` | `ListShop` |
| `rlist_` | `AlloyFramework.UI.UIIrregularList` | `rlist_Feed` | `m_rlistFeed` | `RlistFeed` |
| `go_` | `UnityEngine.GameObject` | `go_EquipmentActions` | `m_goEquipmentActions` | `GoEquipmentActions` |
| `tf_` | `UnityEngine.Transform` | `tf_EffectAnchor` | `m_tfEffectAnchor` | `TfEffectAnchor` |
| `rt_` | `UnityEngine.RectTransform` | `rt_RewardList` | `m_rtRewardList` | `RtRewardList` |

- **命名转换规则**：去掉前缀末尾 `_`，首字母大写作为前缀词干，后缀按 `_` 分词做 PascalCase 拼接（如 `btn_Start` → `BtnStart`，字段 `m_btnStart`）。后缀不允许为空，结果必须是合法 C# 标识符，且节点上必须存在对应组件。
- **语义去冗余**：节点名不要重复组件词，如用 `btn_Start`、`btn_Return`，不要写成 `btn_StartButton`、`tmp_LevelText`。

### 2. 命名范围与防冲突红线

1. **只给业务需要引用的节点加前缀**
   - 需要代码监听事件、动态改字/换图、显隐切换或作为动态挂点的节点，必须加对应前缀。
   - 纯静态装饰节点（如 `Background`、`bg`、`Sunburst`、`Sparkle`、不动态改字的按钮静态 `Label`/图标）保持无前缀普通命名，避免生成无用绑定或触发重名报错。
2. **严禁同一界面内绑定属性重名**
   - `UIBindingGenerator.Scan` 会递归穿透**所有嵌套 PrefabInstance**；同一界面内若存在两个生成相同属性名的节点，生成与校验会直接抛出 `绑定属性重名` 异常。
3. **嵌套子预制体分两类处理**
   - **单实例公共区块**（如每页只放 1 份的 `MainTabs`、`CurrencyHeader`）：内部交互节点使用带模块语义的前缀（如 `btn_TabHome`、`btn_TabDraw`、`btn_TabEquipment`、`tmp_CurrencyAmount`、`btn_CurrencyAdd`、`btn_Settings`），嵌入页面即可直接自动获得强类型绑定且不与页面自身节点冲突。
   - **多实例列表项 / 模板子预制体**（如 `EquipmentItem`、`RewardItem`）：**严禁**在其内部子节点使用绑定前缀！应仅给父容器或单个模板根节点加唯一前缀（如 `rt_Inventory`、`go_RewardItemTemplate`，或 6 个独立装备槽的实例名覆写 `btn_WaterPistolSlot`、`btn_HelmetSlot` 等），子项内部保持 `Icon`、`Level`、`Amount` 等无前缀名称。

---

## 三、View、Controller 与 GameUI 生成流程

### 1. 标准编辑器一键生成（首选）

1. 打开菜单 `★AlloyFramework★/UI/打开界面生成器`（`UIAuthoringWindow`）。
2. 在左侧列表中选中或勾选目标预制体，配置右侧参数：
   - **UI 名称**：与预制体同名（如 `VictoryUI`）。
   - **业务命名空间**：统一为 `Game.UI`（所有注册到 `GameUI` 的界面必须同命名空间）。
   - **View 文件夹**：`Assets/Scripts/Runtime/UI/Views/<UIName>`。
   - **Controller 文件夹**：`Assets/Scripts/Runtime/UI/Controllers/<UIName>`。
   - **打开参数类型**：无参数留空（使用 `UIEmptyData`）；有参数填全限定类型名，且须与 `UIController<TView, TData>` 的泛型参数一致。
   - **展示策略**：常规全屏/主界面用 `UILayer.WINDOW`（100），结算/确认弹窗用 `UILayer.POPUP`（200），按需配置 `Layout`/`Background`/`Input`/`Cache`/`OpenMode`/`Navigation`/`PauseCovered`。
3. 点击 **生成界面代码并绑定预制体**（或顶部 **生成选中项**）。生成器会自动完成：
   - 创建或增量更新 `<ViewFolder>/<UIName>View.cs`（仅替换 `// <alloy-generated-bindings>` 与 `// <alloy-generated-animation-keys>` 两个标记区块，保留区块外的手写代码）；
   - 若缺失则创建 `<ControllerFolder>/<UIName>Controller.cs`（已有手写 Controller 不会被覆盖）；
   - 重新生成 `Assets/Scripts/Runtime/UI/Generated/GameUI.Definitions.g.cs` 与 `GameUI.Properties.g.cs`；
   - 更新 `Assets/Editor/UIEditor/UIAuthoring/UIAuthoringSettings.asset`；
   - 编译完成后自动在预制体根节点补齐 `<UIName>View`、`Canvas`、`CanvasScaler`、`GraphicRaycaster` 并写入全部强类型字段引用。

### 2. 离线/批量同步检查清单（无编辑器 GUI 操作时）

若在外部直接修改预制体或代码，必须保证以下 6 处完全一致：

1. 预制体节点名符合前缀规则且无重名；
2. `<UIName>View.cs` 中 `<alloy-generated-bindings>` 按节点完整路径（`string.CompareOrdinal`）升序排列，字段名 `m_<camelCase>`、属性名 `<PascalCase>` 与预制体严格匹配；
3. 预制体根节点 `<UIName>View` 组件的 YAML 序列化字段（嵌套预制体组件需同步维护 `stripped` 存根）全部指向正确 `fileID`；
4. `<UIName>Controller.cs` 继承 `UIController<<UIName>View>`（或 `UIController<<UIName>View, TData>`）；
5. `UIAuthoringSettings.asset` 与 `GameUI.Definitions.g.cs` / `GameUI.Properties.g.cs` 同步注册（`GameUI` 内条目按 `UIName` 字典序排列）；
6. 离线修改 `.prefab` YAML 后必须核验无空行、无同行粘连（如两条 `- component:` 写在同一行）、无悬空 `fileID`；
7. 回到 Unity 后执行 `★AlloyFramework★/UI/校验全部界面绑定` 确认零报错。

---

## 四、运行时代码接入与编码红线

1. **确保启动管线注入 `GameUI.DefinitionProvider`**
   - 检查 `UnityProj/Assets/Scripts/Runtime/Bootstrap/Startup/ConfigureFrameworkExtensionsStep.cs`，必须调用 `UIManager.Instance.SetDefinitionProvider(GameUI.DefinitionProvider);`，否则 `UIManager.Instance.OpenAsync(GameUI.XxxUI)` 会找不到界面定义。
2. **禁止手动修改自动生成区块与 `.g.cs` 文件**
   - View 的 `// <alloy-generated-bindings>`、`// <alloy-generated-animation-keys>` 以及 `GameUI.*.g.cs` 均由生成器维护。扩展 View 表现方法请写在区块之外或新建 `<UIName>View.Partial.cs`。
3. **严禁运行时闭包**
   - 绑定 `Button.onClick`、Toggle、列表回调等**禁止使用捕获 `this` 或局部变量的 Lambda / 匿名委托**；必须在 Controller 中定义具名私有方法（如 `HandleStartClicked`），在 `OnCreate` 注册并在 `OnDispose` 中成对 `RemoveListener`。
4. **生命周期职责分离**
   - `OnCreate` / `OnDispose`：注册与反注册一次性按钮事件监听、释放动态克隆节点。
   - `OnPrepareAsync`：异步加载外部数据或图集资源。
   - `OnInitData` / `OnRefresh`：根据传入数据或业务上下文刷新文本、显隐、奖励列表等视图状态。
   - `OnClose`：清理单次打开产生的临时视图状态或取消异步任务。
5. **遵守仓库统一 C# 规范**
   - 所有字段置顶、私有字段 `m_` 前缀加同行中文注释、常量全大写无下划线、每行单变量声明、公开方法与字段补齐中文 XML 文档、行宽不超过 120 字符。
