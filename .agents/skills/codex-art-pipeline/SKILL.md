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

本技能规定项目内“**Codex 负责美术/界面视觉资源生成，Antigravity 负责总控验收与 Unity/C# 逻辑实现**”的标准工作流。

## 一、职责边界

- **Antigravity（主控与逻辑开发）**：
  1. 拆解需求，确定资源清单、尺寸规格、透明通道、九宫格需求、美术风格与目标落盘路径。
  2. 调度 Codex 执行出图或视觉稿生成。
  3. 使用 `read_file` 直观审阅每一张产出图片（构图、边缘、透明底、风格一致性、分辨率），不达标时用 `codex_resume` 追改。
  4. 负责全部 Unity 工程接入与代码实现：TextureImporter / Sprite / 9-slice 配置、UI 预制体搭建（遵循 `alloy-ui-authoring`）、TMP 字体描边（遵循 `tmp-font-standard`）、Luban 配表（遵循 `luban-config-design`）以及所有 C# 业务逻辑（遵循 `AGENTS.md`）。
- **Codex（美术与视觉生成）**：
  1. 使用内置 `image_generation` 能力生成高质量 PNG 美术资源或界面视觉参考稿，并保存到指定路径。
  2. 根据审阅反馈在原会话上下文中迭代修改图片。
  3. **严禁**越界修改业务 C# 脚本、`GameUI.*.g.cs` 或 `<alloy-generated-*>` 自动生成区。

---

## 二、调用通道选择

### 1. 首选通道：`codex-bridge` MCP Server（适合单张/少量资源与多轮改图）
全局配置文件 `C:\Users\98304\.gemini\config\mcp_config.json` 已注册 `codex-bridge`（自动定位本机最新 `codex.exe`）：
- `codex_status`：零消耗检查 Codex 可用性、版本与 `image_generation` 状态。
- `codex_run`：启动新的 Codex 会话，参数支持 `prompt`、`cwd`、`images`（参考图数组）、`sandbox`（默认 `workspace-write`）、`timeoutSeconds`。返回值包含 `threadId`。
- `codex_resume`：传入 `threadId` + 修订意见（可附新参考图 `images`），在原会话上下文中直接改图。

### 2. 兜底/批量通道：CLI 包装脚本（适合大批量后台出图或当前会话未加载 MCP 时）
使用 [scripts/run_codex.mjs](./scripts/run_codex.mjs)（内部自动查找最新 `codex.exe`，并以 UTF-8 stdin 和 `-c approval_policy="never"` 调用 `codex exec`）：

```powershell
# 新建任务（推荐通过文件或 stdin 传入中文 Prompt，避免 PowerShell 转义问题）
Get-Content brief.txt -Raw -Encoding UTF8 | node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" --cwd "d:\WorkSpeace\UnityProject\project_X"

# 带参考图
Get-Content brief.txt -Raw -Encoding UTF8 | node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" --cwd "d:\WorkSpeace\UnityProject\project_X" --image "path\to\style_ref.png"

# 按 threadId 多轮追改
Get-Content revise.txt -Raw -Encoding UTF8 | node ".agents/skills/codex-art-pipeline/scripts/run_codex.mjs" --resume "<thread_id>" --cwd "d:\WorkSpeace\UnityProject\project_X"
```

---

## 三、标准出图 Brief 模板

下发给 Codex 的 `prompt` 必须明确以下要素，避免返工：

1. **明确要求使用原生生图工具**：写明“使用原生 `image_generation` 工具生成 PNG 并保存到指定路径”。
2. **精确输出路径**：给出项目内完整或相对路径（如 `UnityProj/Assets/Res/Sprites/UI/Shop/icon_gold_chest.png`），确保目录归属清晰。
3. **画幅与构图**：指定比例/分辨率用途（如 1:1 图标居中留 12% 安全边距、16:9 界面底图、适合九宫格拉伸的对称面板框）。
4. **背景与透明要求**：
   - 图标/立绘/按钮/面板：明确要求透明背景（PNG with alpha），边缘干净无杂色晕边。
   - 若需要文字留白给 Unity TMP 渲染：**严禁在图上烘烤动态文字**，明确要求“无文字（no text / no watermark）”，由 Unity `TextMeshProUGUI` 叠加。
5. **风格锚点**：尽量附带项目中已有的同类美术图作为 `images` 参考，保持画风、描边粗细、光影方向与配色统一。
6. **范围限制**：声明“仅生成并保存指定图片文件，不要修改任何 C# 代码或 `.prefab`/`.meta` 文件”。

---

## 四、验收与 Unity 落地流程

1. **视觉验收**：调用 `read_file` 查看 Codex 保存的每张 PNG，检查：
   - 构图、风格、主视觉是否符合游戏调性；
   - 是否误烤了乱码文字或多余边框；
   - 图标/按钮边缘是否干净，透明通道是否正常。
2. **迭代追改**：如有偏差，直接调用 `codex_resume`（传入 `threadId` + 具体修改点），直到通过。
3. **工程集成**：
   - 将图片落入规范目录（`UnityProj/Assets/Res/...`），按需配置 Sprite / 9-slice / 压缩设置；
   - 依据 `alloy-ui-authoring` 与 `tmp-font-standard` 搭建或更新 UI 预制体；
   - 编写 C# View/Controller 与业务逻辑，并执行 `AGENTS.md` 中的静态规范检查。
