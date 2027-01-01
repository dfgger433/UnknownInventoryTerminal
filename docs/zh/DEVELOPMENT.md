# 开发与发布指南

[English](../en/DEVELOPMENT.md) · **简体中文** · [文档首页](README.md)

本文档说明项目的源码目录结构、本地构建/测试/安装与打包脚本、语义版本号规则，以及 GitHub Actions 自动发布流程。

## 源码结构

源码按功能目录组织，物理目录调整不改变现有 C# 命名空间或程序集边界：

- [`src/UnknownInventoryTerminal.Core/Domain/`](../../src/UnknownInventoryTerminal.Core/Domain/)：与 Unity 无关的库存投影、搜索注册表及容器数据模型（`netstandard2.1`）。
- [`src/UnknownInventoryTerminal/Api/`](../../src/UnknownInventoryTerminal/Api/)：对外的 `TerminalApi` / `TerminalItemsApi`。
- [`src/UnknownInventoryTerminal/Presentation/`](../../src/UnknownInventoryTerminal/Presentation/)：布局计算、交互状态机、贴图与屏幕 schema、装备槽位和本地化逻辑。
- [`src/UnknownInventoryTerminal/UI/`](../../src/UnknownInventoryTerminal/UI/)：Unity 原生终端窗口、设置控件、输入屏蔽层、物品悬浮提示和模态弹窗。
- [`src/UnknownInventoryTerminal/Integration/`](../../src/UnknownInventoryTerminal/Integration/)：游戏 Harmony 补丁、BepInEx/CUCoreLib 设置绑定，以及可选模组集成（JUC、NEI、Inventory Rule Sorter、Together）。

## 本地构建、测试、安装与打包

前置环境：[.NET 10 SDK](https://dotnet.microsoft.com/)（测试项目需要）、本机 *Casualties: Unknown* 游戏 Managed DLL、BepInEx 5 与 `BepInEx/plugins/CUCoreLib.dll`。不需要 Node.js/npm。

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Casualties Unknown'

# 执行 Release 构建、复制 GUI 资源，并运行单元测试与输入门测试
.\scripts\Build.ps1 -GameRoot $game

# 关闭游戏后将运行文件安装到 BepInEx/plugins/UnknownInventoryTerminal
.\scripts\Install.ps1 -GameRoot $game

# 单独生成本地运行压缩包 dist/UnknownInventoryTerminal-<版本>.zip
.\scripts\Package.ps1 -GameRoot $game
```

- [`scripts/Build.ps1`](../../scripts/Build.ps1) 以 `Release` 配置编译插件与 Core，运行 [`UnknownInventoryTerminal.Tests`](CORE-TESTS.md) 单元测试并执行 `InputShieldHarness` 输入门测试。
- [`scripts/Install.ps1`](../../scripts/Install.ps1) 仅复制 [`scripts/RuntimeFiles.props`](../../scripts/RuntimeFiles.props) 与 [`scripts/RuntimeFiles.ps1`](../../scripts/RuntimeFiles.ps1) 中列出的运行文件，并保留目标目录中已有的 PNG 与额外语言包。
- [`scripts/Package.ps1`](../../scripts/Package.ps1) 在独立暂存目录中完成 Release 构建并打包 `dist/UnknownInventoryTerminal-<版本>.zip`，不执行测试或安装。

## 语义版本号与发布通道规范

本项目自 `1.0.0` 起采用 `x.y.z` 三段式语义版本号，并严格区分**开发版 Pre-release（带 `-dev` 后缀）**与**正式版 Latest Release（无 `-dev` 后缀）**：

1. **`x`（主版本号）**：仅在用户明确要求时修改。
2. **`y`（次版本号）**：用于大修改（新增功能、系统/交互大改等）；递增 `y` 时将 `z` 归零。
3. **`z`（修订号）**：用于小修改（修复 Bug、调整贴图、细节优化等）。
4. **仅文档修改 / 重复测试构建**：不修改版本号，不新建标签或触发 Release。
5. **日常开发版（`-dev` Pre-release）**：常规自动发布均使用带 `-dev` 后缀的版本号（小修改为 `x.y.(z+1)-dev`，大修改为 `x.(y+1).0-dev`，同周期后续版本依次递增为 `-dev.2`、`-dev.3`……），并发布为公开的 **Pre-release**（`prerelease=true`、`draft=false`、`make_latest=false`）。
6. **正式版（`Latest`）**：仅在明确要求发布正式版时发布无 `-dev` 后缀版本（`prerelease=false`、`draft=false`、`make_latest=true`），并将上一个 `Latest` 以来累计的改动合并到单一 `x.y.z` 版本及单一 `## x.y.z` 更新记录中。
7. **统一版本源**：在 [`src/Directory.Build.props`](../../src/Directory.Build.props) 中更新 `<Version>`（Core、插件程序集及加载日志均由此生成；构建时会自动为 BepInEx 5 `[BepInPlugin]` 元数据剥离 `-dev` 后缀以保持 `System.Version` 兼容），同步更新 [`docs/CHANGELOG.md`](../CHANGELOG.md) 中完全一致的 `## <Version>` 记录，并在需要时同步 README 中的版本标题。

## GitHub Actions 自动发布与防误发保护

[发布工作流](../../.github/workflows/release.yml)支持开发版自动预发布与正式版显式发布：

1. **开发版自动预发布**：将带 `-dev` 后缀的 `<Version>` 推送到 `master`、推送 `v*.*.*-dev*` 标签，或在 Actions 页面运行 `workflow_dispatch`。
2. **正式版显式发布**：仅将无 `-dev` 后缀的 `x.y.z` 推送到 `master` **不会**自动发布正式版；只有在推送 `v<x.y.z>` 正式标签或运行 `workflow_dispatch` 并显式勾选 `publish_stable=true` 时才会发布 `Latest` Release。

触发发布时，工作流依次执行 [`tests/PublishGitHubRelease.Tests.ps1`](../../tests/PublishGitHubRelease.Tests.ps1)、[`scripts/Build.ps1`](../../scripts/Build.ps1)、[`scripts/Package.ps1`](../../scripts/Package.ps1) 与 [`scripts/Publish-GitHubRelease.ps1`](../../scripts/Publish-GitHubRelease.ps1)，使用 `GITHUB_TOKEN`（`contents: write`）创建或更新 GitHub Release：

- **Tag**：`v<Version>`
- **Release 标题**：`Unknown Inventory Terminal v<Version>`
- **更新说明**：取自 [`docs/CHANGELOG.md`](../CHANGELOG.md) 中对应 `## <Version>` 的条目
- **附件**：`dist/UnknownInventoryTerminal-<Version>.zip`（重跑会原地更新说明与同名附件）

由于插件编译依赖本机安装的 *Casualties: Unknown* 游戏程序集、BepInEx 5 与 `CUCoreLib.dll`（GitHub 托管 Runner 不含这些外部二进制），构建与发布作业默认运行在 `[self-hosted, windows, x64]` 自助 Runner 上：

- **Runner 标签**：在已安装游戏依赖、PowerShell 7 与 .NET SDK 的 Windows 机器上为仓库注册 x64 自助 Runner 即可匹配默认标签；如需指定自定义标签组，可在仓库 Actions 变量 `UIT_RUNNER_LABELS` 中配置 JSON 数组（例如 `["self-hosted","windows","x64","uit-release"]`）。
- **游戏目录**：可通过仓库 Actions 变量或 Runner 环境变量 `UIT_GAME_ROOT` 显式指定游戏根目录（例如 `D:\SteamLibrary\steamapps\common\Casualties Unknown`）；未设置时脚本会自动检查工作区上层目录及本机 Steam 库路径。
- **离线预检**：本地可依次运行 `./scripts/Build.ps1`、`./tests/PublishGitHubRelease.Tests.ps1`、`./scripts/Package.ps1` 与 `pwsh -File .\scripts\Publish-GitHubRelease.ps1 -PrepareOnly` 校验当前版本的标签、标题、通道标记（`prerelease` / `make_latest`）、更新说明与 `dist` 发布压缩包。公开分发前请先核对[第三方许可审计与发布清单](LICENSE-AUDIT.md)。
