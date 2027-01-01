# GitHub 仓库描述与标签

[English](../en/DESCRIPTION.md) · **简体中文** · [文档首页](README.md)

> 适用于 GitHub 仓库首页「About」栏目及项目简介，贴合 **Unknown Inventory Terminal（UIT）1.0.0** 实际功能特性。

---

## 1. GitHub 仓库「About」短描述

### 中文（推荐）
《Casualties: Unknown》的 Unity 原生客户端物品终端 Mod。提供 6 列按状态分组的可搜索仓储、直接拖出取件、装备栏扩展、液体精确转移、快捷动作栏、材质包切换，以及可选 NEI、规则排序、拼音与 Together 联机兼容。

### 中文（极简版，单行）
Casualties: Unknown 的 Unity 原生物品终端，支持按状态分组搜索、直接拖出、液体转移、固定栏、材质包与可选 NEI / Together 兼容。

---

## 2. 建议 GitHub Topics 标签

`casualties-unknown` `unity` `bepinex` `mod` `inventory-management` `inventory-terminal` `csharp` `cucorelib` `together`

---

## 3. 1.0.0 核心特性概况

- **纯 Unity 原生终端**：固定居中渲染，不含 WebUI 依赖；支持快捷键（默认 `F7`）或原版背包负重区右侧紫色 ME 终端按钮打开。
- **按状态分组与直接拖出**：六列可搜索仓储按耐久、液量与成分、弹药、电量、标签、容器内容等物品状态分别合并计数，并可直接从合并格拖出一件物品而无需先展开。
- **大库存虚拟化优化**：2,000+ 物品规模下复用稳定分组并只绑定可见行，降低打开、搜索与排序卡顿。
- **双手、主槽位与装备扩展**：展示主手、副手、主槽位与原版/CUCoreLib 扩展穿戴槽，支持滚轮翻行与不可用槽位红圈标识。
- **容器、流体与组合交互**：支持自动/手动入包、电池拆装与原版物品组合、毫升输入/滑块液体精确转移弹窗，以及左侧长按连续倒空。
- **快捷动作、固定栏与材质包**：支持拖出丢弃、左侧使用/倒液及「动作后保留物品」、可拖拽调序的固定栏，以及可即时切换的 UI 材质包（默认、Modernity 暗色与自定义包）。
- **生态兼容**：必装 CUCoreLib；可选接入 Not Enough Items（NEI 可合成浏览与下单）、Inventory Rule Sorter（规则排序）、Just Unknown Characters（拼音搜索）与 Casualties Together（客户端复用原有同步消息）。
