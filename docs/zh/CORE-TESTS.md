# Core 自动化测试

[English](../en/CORE-TESTS.md) · **简体中文** · [文档首页](README.md)

主测试项目位于 [`tests/UnknownInventoryTerminal.Tests`](../../tests/UnknownInventoryTerminal.Tests/UnknownInventoryTerminal.Tests.csproj)，目标框架为 `.NET 10`，测试 `netstandard2.1` 的 [`UnknownInventoryTerminal.Core`](../../src/UnknownInventoryTerminal.Core/UnknownInventoryTerminal.Core.csproj) 以及链接引入的展示层、交互状态、贴图样式、本地化与可选桥接代码。测试框架为 **MSTest**，断言使用 **Fluent Assertions**（`8.6.0`，非商业社区许可见[许可审计](LICENSE-AUDIT.md)）；没有引入 Moq，因为 Core 扩展点可直接用真实委托验证。

## 覆盖范围

- **库存投影与按状态分组**：重复实例 key 去重、合并行保留全部原始 `InventoryEntry` / native item 引用、物品与液体状态快照（`ItemStateSnapshot` / `LiquidContentsSnapshot`）、按容器 key 区分同名背包、区分 type ID 大小写，以及大规模库存缓存与虚拟化（`LargeInventoryTests`）。
- **搜索与外部 matcher**：先过滤后分组、null/空白查询、大小写不敏感、多词 AND / `|` OR / `*` 仅 ID 查询，以及外部 matcher 的注册、释放、异常隔离和出错后自动禁用。
- **界面布局、控件与悬浮框**：六列终端布局、装备扩展补行、不可用槽位标识、固定栏排序与翻页、拖拽手势、液体转移量约束、丢弃规则、背包入口按钮手势、设置页弹窗/行布局，以及悬浮框富文本与排版。
- **屏幕 JSON 与材质包**：[默认终端屏幕描述](../../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json)的命名区域与 PNG 裁切边界、无效 JSON / 路径 / 九宫格边宽处理、基于 `pack.json` 的材质包发现、按语言显示名称与英文/目录 ID 回退、无效包告警，以及默认/暗色下拉选项裁切与边缘像素校验。
- **可选模组桥接**：NEI 桥接与样板点击状态机（`NeiBridgeTests`、`PatternPressTests`、`BrowseProjectionTests`）以及 Inventory Rule Sorter 规则排序（`InventoryRuleSorterBridgeTests`、`TerminalSortModeTests`）。
- **配套测试夹具与脚本**：
  - [`tests/InputShieldHarness`](../../tests/InputShieldHarness/)：验证输入屏蔽生命周期（由 `scripts/Build.ps1` 自动运行）。
  - [`tests/InventoryBenchmark`](../../tests/InventoryBenchmark/)：针对 2k、5k、10k 物品规模的库存管线基准测试。
  - [`tests/TexturePreviewerHarness`](../../tests/TexturePreviewerHarness/)：下拉控件与 UI 贴图的离线预览夹具。
  - [`tests/PublishGitHubRelease.Tests.ps1`](../../tests/PublishGitHubRelease.Tests.ps1)：GitHub Release 发布脚本的 PowerShell 自测。

## 运行命令

在项目根目录运行：

```powershell
# 仅运行 MSTest 单元测试套件
dotnet test .\tests\UnknownInventoryTerminal.Tests\UnknownInventoryTerminal.Tests.csproj

# 执行完整 Release 插件构建 + 单元测试 + InputShieldHarness
.\scripts\Build.ps1 -GameRoot 'D:\SteamLibrary\steamapps\common\Casualties Unknown'
```

测试会校验 PNG 的尺寸、裁切边界、暗色底板几何以及纯 C# 逻辑，但不替代 Unity 实机渲染与联机验收。Core 目标框架仍保持为 `netstandard2.1`。
