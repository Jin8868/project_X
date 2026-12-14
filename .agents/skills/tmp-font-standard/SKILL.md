---
name: tmp-font-standard
description: >-
  Project standard and workflow for TextMeshPro (TMP) fonts, unified single-material vertex outlines
  (TMP_Font.mat + TMPVertexOutlineUGUI), world-space TMP text, and static 3500-char 4096x4096 SDF
  ASTC 5x5 atlas authoring in this repository. Use this skill whenever adding or styling UI text,
  world-space floating text, outlines/shadows, rebuilding or updating TMP font assets, or adjusting
  TMP materials and texture compression settings.
---

# 项目 TMP 字体、统一材质与静态 SDF 图集规范

本技能定义项目内所有文本组件选型、唯一共享字体材质约束、顶点描边/阴影用法以及 3500 常用字静态 SDF（ASTC 5×5）图集的维护标准。

---

## 一、核心红线（全项目必须遵守）

1. **全项目只使用 TextMeshPro**
   - 所有 UI 文本统一使用 `TMPro.TextMeshProUGUI`（在 `UIView` 节点绑定中使用 `tmp_` 前缀）。
   - 所有世界空间文本（如战斗伤害飘字）统一使用 `TMPro.TextMeshPro`。
   - **禁止**在新建 UI 预制体或表现中使用 Unity 遗留组件 `UnityEngine.UI.Text`（Legacy Text）。

2. **全项目统一主字体与唯一共享材质**
   - **主字体资产**：`UnityProj/Assets/Res/Fonts/AlibabaPuHuiTi-Medium SDF.asset`（YooAsset 地址：`Fonts/AlibabaPuHuiTi-Medium SDF`），静态单页 `4096×4096` SDFAA，覆盖 3500 常用汉字与常用 ASCII/标点符号。
   - **外部图集纹理**：`UnityProj/Assets/Res/Fonts/AlibabaPuHuiTi-Medium SDF_Atlas.png`。
   - **唯一共享材质**：`UnityProj/Assets/Res/Materials/TMP/TMP_Font.mat`（YooAsset 地址：`Materials/TMP/TMP_Font`），使用 `com.jin.optimize-tmp` 提供的 `TextMeshPro/Distance Field Vertex Outline`（`TMP_SDF_VertexOutline.shader`）。
   - **禁止复制新字体材质球**：无论文本无描边、深棕粗描边、彩色描边、阴影还是文字弯曲，**必须共用同一个 `TMP_Font.mat`**，严禁为不同描边配色或粗细创建独立 `.mat` 预设（如已淘汰的 `ToyUIOutline.mat`）。
   - **运行时禁止访问 `text.fontMaterial`**：代码中如需动态改样式，使用 `fontSharedMaterial` 或 `TMPVertexOutlineUGUI` 属性；读取/修改 `fontMaterial` 会克隆材质实例并直接打断合批。

---

## 二、UI 文本样式与描边/阴影规范（`TMPVertexOutlineUGUI`）

1. **无描边普通文本**
   - 组件：`TextMeshProUGUI`
   - `Font Asset`：`AlibabaPuHuiTi-Medium SDF`
   - `Material Preset`：`TMP_Font`
   - 不挂载 `TMPVertexOutlineUGUI`（`TMP_Font.mat` 默认 `_OutlineWidth = 0`，直接呈现干净无描边字体，并与描边文本同材质合批）。

2. **带描边 / 阴影 / 弯曲的 UI 文本**
   - 保持 `Font Asset = AlibabaPuHuiTi-Medium SDF`、`Material Preset = TMP_Font` 不变。
   - 在同一节点挂载 `OptimizeUnityTMP.TMPVertexOutlineUGUI`，通过 `UV3`（`TexCoord2`）逐文本传递独立样式参数：
     - `EffectMode`：`ETMPVertexEffectMode.Outline` 或 `ETMPVertexEffectMode.Shadow`
     - `OutlineColor` / `OutlineWidth` / `OutlineDirection`（`Outer` 或 `Inner`）
     - `ShadowColor` / `ShadowOffset` / `ShadowStrength`
     - `EnableBend` / `BendStrength` / `BendCurve`
   - **本项目玩具画风默认描边标准参数**：
     - 描边色：`#22100D`（`new Color(0.135f, 0.063f, 0.052f, 1f)`）
     - 描边粗细：`0.18`~`0.20`（默认 `0.19`；小号次级字 `0.14`~`0.16`，大标题/加粗数字 `0.20`~`0.22`）
     - 描边方向：`ETMPVertexOutlineDirection.Inner`（避免 `Outer` 溢出 SDF padding 导致边缘发脏）
   - `TMPVertexOutlineUGUI` 在启用时会自动为所在 Canvas 与 Root Canvas 开启 `AdditionalCanvasShaderChannels.TexCoord2`，无需手工设置。

---

## 三、世界空间 TMP 文本规范（如战斗飘字）

- 世界空间 `TextMeshPro` 同样通过 YooAsset 加载 `Fonts/AlibabaPuHuiTi-Medium SDF` 与 `Materials/TMP/TMP_Font`（设置 `label.fontSharedMaterial = unifiedMaterial`）。
- 如需描边效果，不得新建独立描边材质，应复用 `TMP_SDF_VertexOutline.shader` 的 `UV3` 顶点编码协议（参考 `UnityProj/Assets/Scripts/Runtime/Battle/View/BattleDamageTextPlayer.cs`）：
  - 监听 `TMPro_EventManager.TEXT_CHANGED_EVENT`（使用具名方法，遵守运行时零闭包规范）；
  - 复用预分配 `List<Vector4>` 缓冲写入 `mesh.SetUVs(2, buffer)` 并调用 `label.UpdateGeometry(mesh, materialIndex)`；
  - 打包规则：`x = color.r`，`y = color.g`，`z = ((round(color.b * 255) << 8) | round(width * 255)) / 65535f`，`w = 1.0f`（`1.0` 表示 `Outline` 模式 + `Inner` 内描边）。

---

## 四、静态 3500 字 SDF 图集维护与重建规范

仅在需要更换源字体、增补常用字符或调整采样参数时执行以下流程：

1. **烘焙参数标准**
   - 字符集：3500 常用汉字 + 常用 ASCII + 常用中英文标点与项目符号（如 `+` `-` `!` `%` `×` `★`）。
   - 图集尺寸：`4096 × 4096` 单页静态图集，渲染模式 `SDFAA`，`Padding = 6`（为粗描边保留足够距离场渐变宽度）。
   - 采样字号：按 `54 → 50 → 46 → 42 pt` 取能装下全部字符的最大字号。
   - 资产模式：`Atlas Population Mode = Static`，`Multi Atlas Textures = false`。

2. **导出外部 PNG 与纹理压缩标准**
   - 使用工程内置包 `com.jin.optimize-tmp` 的菜单 `Tools/TMP/SDF字体纹理替换器`（或同类自动化流程）将内嵌图集导出为外部 PNG（`AlibabaPuHuiTi-Medium SDF_Atlas.png`）并移除 `.asset` 内的内嵌子纹理：
     - `Texture Type = Default`
     - `Alpha Source = Input Texture Alpha`
     - `Alpha Is Transparency = false`
     - `sRGB (Color Texture) = false`（必须线性空间保留距离值）
     - `Generate Mip Maps = false`
     - `Read/Write = false`
     - `Wrap Mode = Clamp`，`Filter Mode = Bilinear`，`Non-Power of 2 = None`，`Max Size = 4096`
   - **各平台压缩格式（`Compression Quality = 100` / Best，最大限度抑制 SDF 粗描边锯齿）**：
     - `Standalone`：`Alpha8`
     - `iPhone`：`ASTC 5×5`
     - `Android`：`ASTC 5×5`
     - `WebGL`：`ASTC 5×5`

3. **资产解耦与打包清洁约束**
   - 替换外部图集并切为 `Static` 后，必须清空字体资产的 `m_SourceFontFile` / `m_SourceFontFile_EditorRef` / `m_SourceFontFileGUID`，并将源 `.ttf/.otf` 移出或删除出 `Assets/Res/Fonts/`（`Assets/Res/Fonts/` 使用 YooAsset `CollectAll`，目录内仅保留 `.asset` 与 `_Atlas.png`，避免多余源字体打进包体，也避免 Play Mode 反复改脏 `.asset`）。
   - 每次图集尺寸或 `Padding` 变化后，必须同步刷新 `TMP_Font.mat` 的：
     - `_MainTex` → 指向新 `_Atlas.png`
     - `_TextureWidth` / `_TextureHeight` → 新图集宽高（`4096`）
     - `_GradientScale` → `Padding + 1`（`7`）
     - 调用 `ShaderUtilities.UpdateShaderRatios(material)` 锁定 `_ScaleRatioA/B/C`，防止运行期首次渲染再改脏材质。

4. **生僻字兜底策略（可选扩展）**
   - 游戏内固定文案全部落在 3500 常用字静态图集内。
   - 若未来接入玩家自定义昵称等不可控文本，可给主字体挂载一个基于系统字体（OS Font，不带 `.ttf` 进包）的轻量动态 Fallback 字体，专门兜底生僻字。

---

## 五、交付检查清单

新增或修改任何 TMP 文本、字体或材质后，确认以下全部项：

- [ ] 全界面与表现均使用 `TextMeshProUGUI` / `TextMeshPro`，无新增 Legacy `UnityEngine.UI.Text`。
- [ ] 所有文本共享唯一主字体 `AlibabaPuHuiTi-Medium SDF.asset` 与唯一共享材质 `TMP_Font.mat`，无私建新描边材质。
- [ ] 需要描边/阴影的 UI 文本已挂载 `TMPVertexOutlineUGUI`，代码中未访问会克隆材质的 `fontMaterial`。
- [ ] `Assets/Res/Fonts/` 目录保持干净，仅含静态 `.asset` 与外部 `_Atlas.png`（iOS/Android/WebGL 为 `ASTC 5×5`、`Quality = 100`、线性无 Mipmap），不含未使用的 `.ttf/.otf`。
- [ ] 新建任何字体、材质或纹理资产均未手工生成 `.meta` 文件（交由 Unity Editor 刷新自动生成）。
- [ ] `TMP_Font.mat` 的 `_MainTex`、`_TextureWidth/Height`、`_GradientScale` 与当前静态图集完全一致，进入/退出 Play Mode 后字体 `.asset` 与 `.mat` 不再在 Git 中变脏。
