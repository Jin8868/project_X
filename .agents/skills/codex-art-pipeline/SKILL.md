---
name: codex-art-pipeline
description: >-
  Workflow and division of labor for delegating art asset generation (icons, UI sprites, panels,
  backgrounds, character illustrations, VFX textures) and visual UI mockups to OpenAI Codex via the
  `codex-bridge` MCP server (`codex_run` / `codex_resume`) or `codex exec` fallback, while
  Antigravity handles visual QA, Unity asset setup, UI prefab wiring, and C# logic. Use this skill
  whenever a task requires generating or iterating on game art, UI textures/sprites, or visual UI
  design assets in this repository.
---

# Codex 美术出图与前后端分工协作规范

本技能规定项目内“**Codex 负责美术/界面视觉资源生成，Antigravity 负责总控验收与 Unity/C# 逻辑实现**”的标准工作流与**额度保护硬规则**。

## 一、职责边界

- **Antigravity（主控、视觉审核与工程落地）**：
  1. 拆解需求，确定资源清单、尺寸规格、透明通道、九宫格需求、美术风格与目标落盘路径。
  2. 调度 Codex 执行出图或视觉稿生成。
  3. 使用 `read_file` 直观审阅每一张产出图片（构图、边缘、透明底、风格一致性、分辨率），并**将所有新生成资源与界面效果图发给用户确认通过后再进工程落地**。
  4. **直接自行处理所有纯工程与 UGUI 排版调优**：九宫格 `PixelsPerUnitMultiplier`、锚点/坐标防重叠、文字描边与颜色对比度修正、TextureImporter / Sprite / 9-slice 配置、UI 预制体搭建（遵循 `alloy-ui-authoring`）、TMP 字体描边（遵循 `tmp-font-standard`）、Luban 配表（遵循 `luban-config-design`）以及所有 C# 业务逻辑（遵循 `AGENTS.md`）——**严禁将纯 UGUI 坐标/颜色计算交给 Codex 消耗额度**。
- **Codex（美术与视觉生成）**：
  1. 使用内置 `image_generation` 能力生成高质量 PNG 美术资源或界面视觉参考稿，并保存到指定路径。
  2. 根据审阅反馈在原会话上下文（`--resume` / `codex_resume`）中迭代修改图片。
  3. **严禁**越界修改业务 C# 脚本、`GameUI.*.g.cs` 或 `<alloy-generated-*>` 自动生成区，也不要在审图/出图任务中扫描无关的 `.prefab` 或源码。

---

## 二、额度保护与防超时浪费硬规则（必须遵守）

1. **按资源难度和重要性动态选择推理强度（`--effort medium` / `high`）**：
   - 本机 `~/.codex/config.toml` 默认保持 `model_reasoning_effort = "medium"`，每次调用显式评估**制作难度**与**视觉重要性**来决定档位：
   - **`--effort medium`（常规/低复杂度资源，高性价比）**：常规功能图标、货币/材料小图标、基础子弹/技能图标、通用九宫格面板底框、单元素状态特效贴图、已有会话的局部小改图。
   - **`--effort high`（高难度或高重要性核心资源）**：整页复杂 UI 效果图（Mockup）、核心场景大背景/防线主体美术、主角/Boss 级怪物或高稀有度（紫/红/神话）核心武器立绘、多元素强构图 Banner、需要确立新美术风格锚点的首张示范图。
   - **严禁使用 `xhigh`**，除非用户在当前轮次明确指定。
2. **长耗时任务禁止走 MCP `codex_run`**：
   - MCP 工具调用受宿主 **180 秒（3 分钟）硬超时** 限制，一旦超时断连，额度已扣却拿不到返回值。
   - 仅在单次预计 **< 90 秒** 的极轻量调用或 `codex_status` 检查时使用 `codex-bridge` MCP。
   - 凡是**多张出图、整页 Mockup、或附带多张参考图**的任务，**必须使用 `run_codex.mjs`**（默认超时 `600s`，实时向日志打印 `threadId` 与事件进度）。
3. **单次熔断，严禁超时后盲目开新会话重发**：
   - 同一个任务**最多发起 1 次新会话**。
   - 若发生超时或报错，**绝对禁止直接重新发起第 2 次新会话重跑**！必须按以下顺序止损：
     1. 检查任务日志中的 `[codex] threadId=...`、错误原因与 `quotaExhausted` 字段；
     2. 检查目标输出目录是否已经生成了部分或全部 PNG 文件；
     3. 若已拿到 `threadId` 且未耗尽额度，优先询问或使用 `--resume <threadId>` 续接已完成的推理结果，而不是重头消耗额度。
4. **额度耗尽立刻暂停**：
   - 一旦检测到 `quotaExhausted: true` 或任何额度/频率限制错误，立即停止后续 Codex 调用并向用户报告当前进度与剩余清单，绝不空等或循环重试。
5. **精简输入上下文**：
   - 仅附带最关键的 **1~2 张**风格参考图；
   - 在 Brief 末尾显式写明：“仅执行指定出图/审图任务，不要读取或搜索仓库内 `.prefab`、`.cs` 等无关文件”。

---

## 三、调用通道与命令模板

### 1. 推荐主力通道：`run_codex.mjs`（防断连、实时输出 `threadId`、支持 `--prompt-file` 与 `--effort`）
使用 [scripts/run_codex.mjs](./scripts/run_codex.mjs)：

```powershell
# 单图 / 图标 / 子弹 / 特效（medium，最省额度）
node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" `
  --cwd "d:\WorkSpeace\UnityProject\project_X" `
  --effort medium `
  --prompt-file "brief.txt" `
  --image "path\to\style_ref.png"

# 整页复杂 UI 效果图（high，默认 600s 超时防断连）
node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" `
  --cwd "d:\WorkSpeace\UnityProject\project_X" `
  --effort high `
  --timeout 600 `
  --prompt-file "mockup_brief.txt" `
  --image "path\to\style_ref.png"

# 按日志中的 threadId 续接或改图（不浪费前置上下文）
node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" `
  --resume "<thread_id>" `
  --effort medium `
  --prompt-file "revise.txt"
```

### 2. 轻量快捷通道：`codex-bridge` MCP Server
- `codex_status`：零消耗检查 Codex 可用性、版本与 `image_generation` 状态。
- `codex_run` / `codex_resume`：仅用于预计 90 秒内可完成的单次轻量调用。

---

## 四、标准出图 Brief 模板

下发给 Codex 的 `prompt` 必须明确以下要素，避免返工：

1. **明确要求使用原生生图工具**：写明“使用原生 `image_generation` 工具生成 PNG 并保存到指定路径”。
2. **精确输出路径**：给出项目内完整或相对路径（如 `UnityProj/Assets/Res/Sprites/UI/Shop/icon_gold_chest.png`），确保目录归属清晰。
3. **画幅与构图**：指定比例/分辨率用途（如 1:1 图标居中留 12% 安全边距、9:16 竖屏界面参考稿、适合九宫格拉伸的对称面板框）。
4. **背景与透明要求**：
   - 图标/立绘/按钮/面板：明确要求透明背景（PNG with alpha），边缘干净无杂色晕边。
   - 若需要文字留白给 Unity TMP 渲染：**严禁在最终贴图上烘烤动态文字**，明确要求“无文字（no text / no watermark）”，由 Unity `TextMeshProUGUI` 叠加（整页 UI 效果图除外）。
5. **风格锚点**：附带 1~2 张项目内现有同类美术图作为 `--image` 参考，保持画风、描边粗细、光影方向与配色统一。
6. **范围限制**：声明“仅生成并保存指定图片文件，不要扫描/修改任何 C# 代码或 `.prefab`/`.meta` 文件”。

---

## 五、验收与 Unity 落地流程

1. **视觉自检**：调用 `read_file` 查看 Codex 保存的每张 PNG，检查构图、风格、透明底与杂边。
2. **用户确认**：将新生成的美术图与 UI 效果图整理展示给用户确认，**未获确认前不推进对应界面的 Unity 预制体落地**。
3. **迭代追改**：如有修改意见，优先使用 `--resume <threadId>` / `codex_resume` 在原会话中精修。
4. **工程集成**：
   - 将确认通过的图片落入规范目录（`UnityProj/Assets/Res/...`），**严禁手工生成 `.meta` 文件**，等待用户在 Unity 刷新/编译自动生成 `.meta` 后再按需配置 Sprite / 9-slice / 压缩设置；
   - 依据 `alloy-ui-authoring` 与 `tmp-font-standard` 搭建或更新 UI 预制体；
   - 编写 C# View/Controller 与业务逻辑，并执行 `AGENTS.md` 中的静态规范检查。
