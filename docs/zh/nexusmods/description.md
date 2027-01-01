# Unknown Inventory Terminal（简体中文描述）

*《Casualties: Unknown》的 Unity 原生背包物品终端*

[English](../../en/nexusmods/description.md) · **简体中文** · [发布文案说明](README.md)

> 本文件是 [description.bbcode.txt](description.bbcode.txt) 的 Markdown 版本，内容一致，供仓库阅读或在支持 Markdown 的编辑器中使用。

## 简介

Unknown Inventory Terminal（UIT）在屏幕中央打开一个原生 Unity 窗口，所有物品交互仍走游戏自身的逻辑。终端只读取本地玩家的真实物品实例，按物品自身状态数据在所有背包间分别合并计数，不复制物品、不修改容器层级，也不新增任何网络消息。

终端打开期间，原版径向物品栏和容器面板不显示。

## 功能

- **原生窗口，快捷键与背包入口双开启** — 窗口固定在屏幕中央，不可拖动；默认按 **F7** 打开或关闭（按键列在游戏的「设置 → 输入/控制」中，请使用键盘按键，鼠标按键会被忽略），也可在原版背包中点击负重区右侧的紫色 **ME 终端**按钮。
- **六列按状态分组的可搜索仓储网格** — 同种物品仅在自身数据一致时合并计数（区分耐久、收藏、标签、颜色、弹药、电池、液体成分与含量及容器内容）。空格表示 AND，`|` 表示 OR，`*` 前缀仅匹配物品 ID；右键清空搜索框，*Enter* 退出编辑。安装 *Just Unknown Characters* 后自动接入拼音匹配。
- **合并格直接拖出与实例查看** — 直接从合并格拖出一件物品而无需先展开，单击仍可逐件查看实例。实际物品继续使用原版 `ContainerItem` / `InvButton` 交互，悬浮说明由原版生成，保留 CUCoreLib 物品详情与展开描述。
- **大库存虚拟化流畅浏览** — 在 2,000 件以上库存规模下复用稳定分组并只绑定可见行，显著降低打开、搜索与排序卡顿。
- **排序、高度与滚动** — 可按名称或数量升/降序排列，在 *短*、*中等*、*长*、*最长* 四档终端高度间切换，并用鼠标滚轮或右侧滑块逐行滚动。安装 *Inventory Rule Sorter* 后新增可反转顺序的「规则」排序。
- **可选 NEI 可合成浏览与下单** — 加载兼容的 *Not Enough Items（NEI）* 后，可在「已存储/可合成」「已存储」「可合成」模式间切换，右键查看配方，左键或中键点击已编码样板进入 NEI 数量选择与计划下单流程。
- **双手、主槽位与装备扩展** — 主手（`0`）、副手（`1`）及后续主槽位从左到右排列（数字为槽号，不是新增快捷键）。装备格绑定 `wearSlotId`（含空槽），自动追加 CUCoreLib 注册的可穿戴物品并支持滚轮逐行查看；不可用槽位显示红色禁止标识。
- **拖动穿戴、存放、电池拆装与物品组合** — 拖到装备格可穿戴，拖到容器格可直接存入，拖到仓储网格按容器放置规则处理（优先剩余容量最小、优先减重最多或手动选择）。将工具/电池拖放到具体设备上优先执行电池拆装与原版物品组合。
- **液体精确转移与拖出丢弃** — 两个具体液体容器互拖弹出整数毫升/滑块精确转移窗口；将具体物品拖出终端窗口并在游戏画面内松开即可丢到地上。
- **左侧快捷动作栏与可调序固定栏** — 拖到「倒空容器」按住左键持续倒液，拖到「使用物品」单击左键使用（支持「动作后保留物品」）；拖到锁定按钮可固定到仓储首行并拖动调序，固定状态不写入存档。
- **终端内设置与 UI 材质包** — 可切换终端语言（English / 简体中文）、容器放置规则、「动作后保留物品」及 UI 材质包（内置默认、Modernity 暗色与 `resourcepacks/` 下的自制材质包）。

## 前置要求

- **必装：** Casualties: Unknown（Steam）
- **必装：** BepInEx 5.4.x（x64），本地开发使用 5.4.23.5
- **必装：** CUCoreLib 1.1+，提供设置、按键与穿戴槽注册
- **可选：** Casualties Together，客户端联机兼容
- **可选：** Just Unknown Characters（JUC），拼音搜索
- **可选：** Not Enough Items（NEI），可合成浏览与下单
- **可选：** Inventory Rule Sorter，规则排序

插件目标框架为 .NET Standard 2.1，由 BepInEx 5 加载；运行时不需要 Minecraft、Applied Energistics 2 或 NeoForge。

## 安装

1. 把 BepInEx 5.4.x（x64）安装到游戏目录，并启动一次游戏，让 BepInEx 生成所需文件夹。
2. 安装 CUCoreLib，确认存在 `BepInEx/plugins/CUCoreLib.dll`。
3. 解压下载的压缩包，把整个 `UnknownInventoryTerminal` 文件夹复制到 `BepInEx/plugins/`，确认存在 `BepInEx/plugins/UnknownInventoryTerminal/UnknownInventoryTerminal.dll`。
4. 启动游戏并按 **F7**（或在原版背包点击紫色 ME 终端按钮）。

本模组只使用自身插件目录与 BepInEx 配置文件，不修改游戏 DLL、Together 或存档。

## 卸载

关闭游戏后删除 `BepInEx/plugins/UnknownInventoryTerminal` 文件夹即可。本模组不写入存档；BepInEx 配置目录中的残留配置条目可一并删除。

## 联机

终端是客户端模组。客机使用自己的背包物品时，主机无需安装 UIT，但需运行兼容的 Together。倒液、液体转移与物品组合复用 Together 既有的同步钩子；若当前会话无法确认安全同步条件，操作会被拒绝且不会仅修改本地状态。UIT 本身不新增网络消息。

## 验证状态

自动化测试覆盖库存投影、按状态分组、搜索、六列布局与装备扩展补行、屏幕 JSON / 图集裁切、材质包、输入屏蔽与可选桥接逻辑。Unity 实际渲染、原版物品交互与 Together 主客机链路仍需在目标游戏版本中实机验收。本模组处于早期开发阶段，功能与接口可能调整。

## 鸣谢与许可

- **代码：** GNU GPL v3.0（仅第 3 版）（[GPL-3.0-only](https://www.gnu.org/licenses/gpl-3.0.html)）。
- **贴图：** 界面贴图不受 GPL 覆盖。Applied Energistics 2 素材（Ridanisaurus Rid、AlgorithmX2 等）与 Modernity 暗色素材按 **CC BY-NC-SA 3.0** 记录；Modernity-GTNH-UI / CreativeCore 流体滑轨与滑块素材按 **CC BY-NC-SA 4.0** 记录（CreativeCore 底图再分发权利在公开分发前须确认）。非商业条款只适用于相应素材。
- **运行与兼容致谢：** Casualties: Unknown、Unity / TextMesh Pro、BepInEx、HarmonyX、CUCoreLib、Json.NET，以及可选的 Together、Just Unknown Characters、NEI、Inventory Rule Sorter。上述依赖均不随模组打包。
- 逐项署名与适用条件见压缩包内 `resourcepacks/*/assets/unknowninventoryterminal/NOTICE.txt`。
- 本项目在开发过程中使用了 AI 辅助工具；这不属于模组的游戏内功能。

## 常见问题

**按快捷键没有反应。** 确认已安装 CUCoreLib，退出文本输入框或弹窗，并检查「设置 → 输入/控制」中绑定的是键盘按键（鼠标按键会被忽略）。

**为什么终端打开后原版物品栏不见了？** 这是设计行为：终端打开期间接管浏览界面；通过背包按钮进入时，关闭终端会恢复原版背包。

**必须安装 Together 吗？** 单机不需要。Together 只用于联机兼容，且主机需要兼容版本的 Together，而不是 UIT。

**会改动存档吗？** 不会。固定状态只对当前角色保存在内存中，不写入存档；设置保存在 BepInEx 配置文件中。

**为什么看不到拼音搜索、规则排序或可合成样板？** 这些是可选集成功能，分别需要安装 *Just Unknown Characters*、*Inventory Rule Sorter* 或 *Not Enough Items（NEI）*。
