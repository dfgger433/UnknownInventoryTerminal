# Unknown Inventory Terminal

[English](../../README.md) · **简体中文** · [English Docs](../en/README.md) · [更新记录](CHANGELOG.md)

Unknown Inventory Terminal（UIT）把《Casualties: Unknown》中散落在不同背包里的物品放在一个窗口里，方便搜索、比较和取用。它是客户端模组，使用 Unity 原生界面，不包含网页前端。

> **早期版本与 AI 声明：** 本模组仍处于早期开发阶段，功能和接口可能调整。开发过程使用了 AI 辅助，AI 辅助不属于模组的游戏内功能。单机交互和 Together 联机的验证范围见[兼容性说明](COMPATIBILITY.md)。

## 安装与首次打开

1. 在游戏目录安装 [BepInEx 5.4.x（x64）](https://github.com/BepInEx/BepInEx)，启动一次游戏生成目录后退出。安装 [CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib)，确认存在 `BepInEx/plugins/CUCoreLib.dll`（本地核对使用的是 CUCoreLib 1.1）。
2. **已有运行包**：将 `UnknownInventoryTerminal-1.0.0.zip` 内的整个 `UnknownInventoryTerminal` 文件夹解压到游戏的 `BepInEx/plugins/` 下，使最终路径为 `BepInEx/plugins/UnknownInventoryTerminal/UnknownInventoryTerminal.dll`。不要只复制主 DLL，也不要多套一层同名文件夹。
   **只有源码**：按下方[从源码构建与安装](#从源码构建与安装)操作。
3. 启动游戏，进入角色后按 **F7**。也可以打开原版背包，左键点击负重区右侧的紫色 **ME 终端**按钮。用按钮进入时，退出终端会回到原版背包。拖动物品、打开容器、暂停或交易时，按钮会自动隐藏。
4. 在搜索框输入物品名或背包名。右键清空搜索框，按 `Enter` 退出编辑。点击右上角关闭终端；快捷键在游戏的 **设置 → 输入/控制 → 打开物品终端** 中修改，请使用键盘按键（全局按键轮询会忽略鼠标按键）。

**更新或卸载**：先退出游戏，备份自定义材质包和语言文件。更新时替换 `BepInEx/plugins/UnknownInventoryTerminal/` 中的运行文件；卸载时删除该目录。终端设置保存在 BepInEx 配置中，固定栏仅保存在内存中，不写入存档。

## 终端 1.0.0：浏览与搜索

- **仅读取真实实例**：只读取本地玩家的真实物品实例，按实例身份去重；不复制物品、不修改真实容器层级。
- **居中原生窗口**：终端窗口固定在屏幕中央，不可拖动。打开时不显示原版径向物品栏或容器面板。上部是六列可搜索仓储网格，下部显示双手、主槽位和装备，不受搜索过滤。
- **按物品数据分组计数**：同种物品按自身数据分别合并计数，不限所在背包。耐久、收藏、标签、颜色、弹药、电池、液体成分或含量、容器内容等有差别时分格显示。例如 3 袋 100 mL 水和 2 袋 20 mL 水会显示为两格，数量分别为 3 和 2。混合液按每种成分的实际含量比较。
- **双手、主槽位与装备**：主槽位从左到右按游戏槽位索引排列：主手 `0`、副手 `1`，随后是其余槽位；数字是槽号，不是新增快捷键。装备格绑定游戏的 `wearSlotId`，空槽也显示。CUCoreLib 新注册的可穿戴物品会自动补进装备栏，先填满本行，再增加完整的六格行；屏幕放不下时可在装备栏用滚轮逐行查看。
- **搜索语法与拼音**：搜索不区分大小写。空格表示同时满足（AND），`|` 表示任选一组（OR），`*` 前缀只查物品 ID。例如 `medical *bandage | water` 查找匹配 `medical` 且 ID 含 `bandage` 的物品，或匹配 `water` 的物品。安装兼容的 [Just Unknown Characters（JUC）](https://github.com/XeronOwO/Just-Unknown-Characters) 后自动支持拼音匹配；未安装时仍可普通搜索。
- **排序、高度与滚动**：左侧可切换名称/数量排序、升/降序及终端高度（短、中等、长、最长）。用滚轮或右侧滑块逐行滚动。

## 可选排序与合成

- **Inventory Rule Sorter**：加载兼容的 Inventory Rule Sorter 后，左侧排序按钮会在名称、数量、规则之间循环。规则模式下，点击方向箭头可在规则原序和反序之间切换，重启游戏后仍保留选择。混合视图中的 NEI 配方产物仍按 NEI 原序接在仓储分组之后。
- **Not Enough Items（NEI）**：加载兼容的 Not Enough Items（NEI）后，左侧排序按钮下方会显示浏览按钮。左键依次切换「已存储/可合成」「已存储」「可合成」，悬停可看当前模式。「可合成」只显示 NEI 下单模式中已编码且当前可用的样板。右键查看配方。
- **样板下单流程**：左键或中键在同一样板上按下并松开，切换到 NEI「选择数量」页。输入希望新增的件数（液体按 mL），默认 `1`，范围 `1–9999`。点击「下一步」或按回车，NEI 会按所选数量、配方和库存计算批次及缺料。计划页可返回修改数量，从数量页返回则回到库存终端；只有满足开工条件并点击「开始」才会制作。
- **NEI 接口与回退**：终端优先使用 NEI 的 `OrderApi.TryOpenOrder`。若列表显示后样板失效且仍有生产配方，可在 NEI 中重新选择配方并编码，再选数量。没有该接口时使用 `TryOpenOrderQuantity`，0.10 和更早的兼容版本沿用原生数量页。在计划页取消或制作结束后会返回库存终端并刷新库存；主动关闭背包则不会自动返回。若无法下单，请先关闭打开的容器，并确认 NEI 已启用且未开启 `DebugRequireCraftingPanel`。

## 拖放、使用与固定

- **直接取出一件**：直接从合并格拖出一件物品，无需先展开。单击仍可逐件查看。实际物品继续使用原版 `ContainerItem` / `InvButton` 交互。悬停时由原版生成物品说明，终端以 Unity 默认 IMGUI 字体显示，保留灰蓝外框、原版图标、CUCoreLib 物品和展开描述按键。
- **穿戴与存入**：拖到相应的装备格可穿戴，拖到手持或穿戴的容器格可直接存入。拖到上部仓储网格时，自动模式按最小剩余容量或最高减重选取容器；手动模式请直接拖到目标容器格。
- **电池拆装与物品组合**：将工具拖到装有电池的设备上并松开拖拽键，可卸下电池；也可以将合适的电池拖到空设备上装入。其他可组合物品也沿用原版规则。作为放置目标的合并格仍需先展开并指定具体物品，固定栏内重排仍优先。
- **液体精确转移**：将装有液体的具体容器拖到另一个有空间的液体容器上，再松开拖拽键。弹窗中可输入整数毫升或拖动横向滑块，点击「转移」才会倒入；点「取消」不改变两件物品。转移上限取来源存量和目标剩余容量中较小的一项。
- **拖出丢弃**：将终端中的具体物品拖出窗口，在游戏画面内松开原拖拽键可把它丢到地上。仅拖出但不松手不会丢弃；拖回窗口内可照常操作。
- **左侧快捷动作栏（倒液与使用）**：将物品拖到左侧对应按钮。在「倒空容器」上按住鼠标左键可持续倒液，松开即停；在「使用物品」上单击左键使用。若左键也是拖拽键，先松开，再按一次左键；若拖拽用的是其他键，可以拖住时直接按左键。移开鼠标或右键可取消等待中的操作。倒液仍调用原版逻辑，并复用 Together 原有同步消息；客机使用自己的背包物品时，主机无需安装本模组，但必须运行兼容的 Together。物品转移交互前校验本地归属，不直接调用 `LoadItem`。
- **固定栏**：拖动物品到左侧的锁定按钮并松开，即可将这件物品固定到仓储首行；把已固定的物品拖到同一按钮即可解锁。拖动固定栏中的物品可调整顺序；固定栏不受搜索或排序影响，超过六件时可滚动固定栏或点击页码翻页。关掉终端再打开仍保留当前角色持有物品的固定状态；不写入存档。
- **终端内设置**：点击终端左侧的「设置」，可切换终端语言（不改变游戏语言）、选择容器放置规则、切换 UI 材质或关闭默认开启的「动作后保留物品」。开启时，使用后仍可用的同一物品会继续随按住的拖拽键移动；如果已松开拖拽键，可在使用按钮上连续单击。物品用完、鼠标离开等待中的按钮或右键取消时，不会继续使用。点击右上角返回库存。

## 常见问题

- **按键没反应**：先退出输入框、拖拽或其他弹窗，确认按键已绑定为键盘按键（鼠标按键会被忽略），再在 `BepInEx/LogOutput.log` 中查找 `Unknown Inventory Terminal 1.0.0 loaded; native inventory bridge ready.`。若提示 `disabled: required input hooks unavailable`，请核对游戏版本、依赖版本和日志中更早的补丁错误。
- **没有物品或样板**：清空搜索框并检查浏览模式。上部仓储不包含下方手持或穿戴的物品本身；可合成列表只显示已编码且可用的 NEI 样板，而非全部配方。未安装 NEI 时不会显示浏览按钮。
- **联机无法倒液或组合**：单机不需要 Together。联机时若无法确认同步条件或物品注册状态，终端会拒绝相应操作，不会仅在本机强行修改。Unity 渲染、原版交互和 Together 主客机链路仍需在目标游戏版本中实机验收，见[兼容性说明](COMPATIBILITY.md)。

## 从源码构建与安装

安装 [.NET 10 SDK](https://dotnet.microsoft.com/)（测试套件需要），并准备本机 *Casualties: Unknown* 游戏目录、BepInEx 5 与 `BepInEx/plugins/CUCoreLib.dll`。在项目根目录运行 PowerShell（将示例路径替换为你的游戏根目录）：

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Casualties Unknown'
.\scripts\Build.ps1 -GameRoot $game
# 构建和测试通过后，关闭游戏再安装：
.\scripts\Install.ps1 -GameRoot $game
```

- [`scripts/Build.ps1`](../../scripts/Build.ps1) 读取本机游戏 Managed DLL，构建插件与 Core，复制 GUI 资源到 `dist/`，并运行[单元测试和输入门测试](CORE-TESTS.md)。不需要 Node.js/npm。仅构建不会更新已安装的插件。
- [`scripts/Install.ps1`](../../scripts/Install.ps1) 仅向 `BepInEx/plugins/UnknownInventoryTerminal/` 复制运行文件，保留目标目录已有的 PNG 与额外语言包，不修改游戏 DLL、Together 或存档。旧的 `UseLegacyWebUi` 配置不再生效。
- [`scripts/Package.ps1`](../../scripts/Package.ps1) 单独执行 Release 构建并生成本地运行包 `dist/UnknownInventoryTerminal-1.0.0.zip`，不运行测试或安装。

源码目录结构、语义版本号规则与 GitHub Actions 自动发布流程见[开发与发布指南](DEVELOPMENT.md)。

## GUI 资源与材质包

在终端左侧打开 **设置 → UI 材质**，可在内置的 **默认**、**Modernity 暗色** 与已安装的自制材质包之间切换。选择会保存，未提供的贴图按控件回退默认。插件从 DLL 同级的 `resourcepacks/` 读取材质包；要替换单张图片或重排整个图集，请从[材质包编写指南](MATERIAL-PACK-STRUCTURE.md)的最小示例开始。

包内沿用 NeoForge 的命名空间约定，贴图按 `terminal`、`settings`、`storage`、`fluid`、`widgets` 用途归类，界面在运行时裁切和重组。逐项来源与许可见[默认包素材声明](../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt)与[暗色包素材声明](../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt)。

## 鸣谢

- **界面素材与设计**：感谢 [Applied Energistics 2](https://github.com/AppliedEnergistics/Applied-Energistics-2) 的 Ridanisaurus Rid、AlgorithmX2 等创作者提供 GUI 贴图和终端布局参考，以及 [Modernity-GTNH-UI](https://github.com/ModernityGTNH/Modernity-GTNH-UI) 的 Ranzu、WanQueen 等贡献者和 [CreativeCore](https://github.com/GTNH-Museum/CreativeCore) 的 N247S（流体滑轨和滑块的素材可追溯到两个项目）。感谢 [NeoForge](https://docs.neoforged.net/docs/1.21.1/misc/resourcelocation/) 的资源组织文档；本模组不依赖 Minecraft、AE2 或 NeoForge 运行时。
- **运行与兼容**：感谢 [Casualties: Unknown](https://store.steampowered.com/app/4576490/) 的原生物品界面，以及 [Unity](https://unity.com/)、[BepInEx](https://github.com/BepInEx/BepInEx)、[HarmonyX](https://github.com/BepInEx/HarmonyX)、[CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib)、[Json.NET](https://www.newtonsoft.com/json) 和 [TextMesh Pro](https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.0/manual/index.html)。[Together](https://github.com/creaturefeaturelarry/casualties-together) 提供可选的联机兼容，[Just Unknown Characters](https://github.com/XeronOwO/Just-Unknown-Characters) 提供可选拼音搜索。这些依赖不与本模组一起打包。
- **参考项目**：感谢 Aakber 的 [Unknown Enough Items（UEI）](https://github.com/MAakber/Unknown-Enough-Items) 提供输入拦截参考；UEI 不是安装前置。
- **开发与测试**：感谢 [.NET](https://dotnet.microsoft.com/)、[MSTest](https://github.com/microsoft/testfx) 和 [Fluent Assertions](https://fluentassertions.com/)；测试依赖不随模组分发，Fluent Assertions 8 的非商业社区许可见下方审计。

## 许可证与发布

- **代码：** 本项目自有代码（含插件、Core、测试、工具和构建脚本）采用 [GNU GPL v3.0](../../LICENSE)，SPDX 标识为 `GPL-3.0-only`。发布插件 DLL 时，须随附许可证并按 GPLv3 第 6 节提供同版本的对应源码；第三方依赖保留各自许可证。
- **贴图：** 贴图不纳入代码的 GPLv3 授权。AE2 贴图及本地改编和 Modernity 暗色素材按 **CC BY-NC-SA 3.0** 记录；默认包的 Modernity 流体滑块和滑轨修订按 **CC BY-NC-SA 4.0** 记录，不代表 CreativeCore 底图权利已确认。具体归属见[默认包素材声明](../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt)与[暗色包素材声明](../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt)。
- **发布：** 当前整包仅供本地验证。公开分发前，须确认流体滑轨、滑块的 CreativeCore 底图，以及 Modernity 暗色素材和备用状态图集的再分发权利，或换成原创素材；其余条件见[许可审计与发布清单](LICENSE-AUDIT.md)。

## 文档导航

- [英文主页（默认 README）](../../README.md) · [英文文档索引](../en/README.md)
- [开发与发布指南](DEVELOPMENT.md)
- [兼容性依据和未实测风险](COMPATIBILITY.md)
- [终端界面与物品 API（含接入示例）](TERMINAL-API.md)
- [外部搜索 API](SEARCH-API.md)
- [材质包编写指南](MATERIAL-PACK-STRUCTURE.md)
- [Core 自动化测试](CORE-TESTS.md)
- [第三方许可审计与发布清单](LICENSE-AUDIT.md)
- [更新记录导读](CHANGELOG.md) · [完整原始更新记录](../CHANGELOG.md)
- [仓库描述与标签](DESCRIPTION.md)
- [NexusMods 发布文案（描述、权限与更新记录）](nexusmods/README.md)
