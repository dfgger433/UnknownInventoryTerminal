# 更新记录导读

[English](../en/CHANGELOG.md) · **简体中文** · [文档首页](README.md)

> 完整的原始中文更新记录维护在 [`docs/CHANGELOG.md`](../CHANGELOG.md)，该文件也是 GitHub Actions 自动发布提取 Release 正文的唯一来源。为避免重复维护同一份长记录，本页提供当前版本要点与按系列直达原始记录的索引。

## 当前版本：1.0.0

- 进入 `1.0.0` 版本基准，统一采用 `x.y.z` 语义版本号。
- 调整 GitHub Release 自动发布规则：常规版本变更自动以带 `-dev` 后缀的版本号（如 `1.0.1-dev`）发布为 Pre-release，不再占用 `Latest`；仅在明确要求发布正式版时才合并为单一 `x.y.z` 正式版并标记为 `Latest`。
- 构建插件时自动为 BepInEx 5 元数据剥离 `-dev` 后缀，同时保留完整语义版本日志输出。

查看完整条目：[docs/CHANGELOG.md#100](../CHANGELOG.md#100)

## 按版本系列浏览（跳转至原始记录）

| 版本系列 | 里程碑要点 | 原始记录锚点 |
| --- | --- | --- |
| **1.0.x** | `1.0.0` 版本基准、`-dev` Pre-release 与 `Latest` 正式版发布通道分离、BepInEx 5 `-dev` 元数据兼容 | [1.0.0](../CHANGELOG.md#100) |
| **0.8.x** | 按物品状态数据分组计数、合并格直接拖出一件物品 | [0.8.0](../CHANGELOG.md#080) |
| **0.7.x** | 2,000+ 物品虚拟化与缓存优化、NEI 可合成浏览与下单闭环、Inventory Rule Sorter 规则排序、拆分下拉贴图与 AE2/Modernity 双图集回退 | [0.7.13](../CHANGELOG.md#0713) · [0.7.12](../CHANGELOG.md#0712) · [0.7.11](../CHANGELOG.md#0711) · [0.7.9](../CHANGELOG.md#079) · [0.7.5](../CHANGELOG.md#075) · [0.7.1](../CHANGELOG.md#071) · [0.7.0](../CHANGELOG.md#070) |
| **0.6.x** | 原版背包负重区右侧紫色 ME 终端入口按钮、暗色底座适配、Inventory Rule Sorter 0.2.0 适配 | [0.6.2](../CHANGELOG.md#062) · [0.6.1](../CHANGELOG.md#061) · [0.6.0](../CHANGELOG.md#060) |
| **0.5.x** | 原版悬浮框生命周期修复、固定栏拖拽调序、Together 客机倒液同步校验、电池拆装与物品组合优先、`resourcepacks/` 材质包系统与 Modernity 暗色包 | [0.5.8](../CHANGELOG.md#058) · [0.5.2](../CHANGELOG.md#052) · [0.5.1](../CHANGELOG.md#051) · [0.5.0](../CHANGELOG.md#050) |
| **0.4.x** | 原生 Unity 六列终端成型、终端设置页、液体精确转移弹窗、拖出丢弃、固定栏、倒液/使用快捷动作栏、独立悬浮框、不可用槽位红圈标识、外部 API 与 JSON 多语言 | [0.4.48](../CHANGELOG.md#0448) · [0.4.34](../CHANGELOG.md#0434) · [0.4.29](../CHANGELOG.md#0429) · [0.4.27](../CHANGELOG.md#0427) · [0.4.13](../CHANGELOG.md#0413) · [0.4.8](../CHANGELOG.md#048) · [0.4.3](../CHANGELOG.md#043) · [0.4.1](../CHANGELOG.md#041) |

- 阅读完整中文记录：[`docs/CHANGELOG.md`](../CHANGELOG.md)
- 阅读完整英文翻译：[`docs/en/CHANGELOG.md`](../en/CHANGELOG.md)
