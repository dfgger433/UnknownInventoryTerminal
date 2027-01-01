# 终端 UI 材质包编写指南

[English](../en/MATERIAL-PACK-STRUCTURE.md) · **简体中文** · [文档首页](README.md)

## 添加材质包：只换仓储滑块

1. 在插件 DLL 同级的 `resourcepacks/` 下新建 `my_blue/`，与内置的 `default/`、`modernity_dark/` 平级。通常位置是游戏目录下的 `BepInEx/plugins/UnknownInventoryTerminal/resourcepacks/`，无需重新构建插件。
2. 按下列结构放入 UTF-8 清单和自制的 12×15 PNG，可参考[默认滑块](../../resourcepacks/default/assets/unknowninventoryterminal/textures/gui/storage/scroll_thumb.png)。路径和裁切与默认包相同时，不用写 `terminal.json`。

   ```text
   resourcepacks/my_blue/
   ├─ pack.json
   └─ assets/unknowninventoryterminal/
      └─ textures/gui/storage/scroll_thumb.png
   ```

   ```json
   {
     "name": { "en_us": "My Blue", "zh_cn": "我的蓝色材质" },
     "dark": false
   }
   ```

3. 下次插件加载后，在终端左侧 **设置 → UI 材质** 选择「我的蓝色材质」（英文界面为「My Blue」）。仓储列表有可滚动行时才会用到这张启用滑块；禁用滑块未替换，仍用默认贴图。选择以目录 ID 保存到 BepInEx 配置的 `[UnknownInventoryTerminal]` → `TexturePack`。

## 发现规则与清单字段

插件加载时扫描 `resourcepacks/` 的直接子目录，目录名即包 ID：1–48 位小写 ASCII 字母、数字、`_` 或 `-`，首位必须是字母或数字。目录名无效或 `pack.json` 缺失、无效的包会跳过并记录警告。`default` 始终是首项和回退入口，其余包按 ID 排序。

| 字段 | 写法 |
|---|---|
| `name` | 必填。可用以语言 ID 为键、名称为值的非空对象，也可用字符串表示英文名称。显示顺序为当前语言 → `en_us` → 包 ID。名称须为 1–80 字符的非空白纯文本，不含控制字符或 `<`、`>`。语言 ID 为 1–32 位 ASCII 字母、数字、`_` 或 `-`，不区分大小写，`zh-cn` 和 `zh_cn` 视为同一个键。 |
| `dark` | 可选布尔值，默认 `false`。`true` 为该包实际提供的相关表面和控件选用浅色文字；部分浅底按钮状态仍用深色文字。回退默认贴图时使用默认字色，`default` 不启用暗色规则。 |

## 局部裁切覆盖

如果只想改变共用图集中的一个控件，可用单独的 PNG 路径，避免影响其他控件。以滑块为例：将它改放在包内 `assets/unknowninventoryterminal/textures/gui/storage/my_scroll.png`，图块左上角为 `(2, 3)`，大小为 12×15，整图至少 14×18。然后在包内新建 `assets/unknowninventoryterminal/screens/terminals/terminal.json`，只声明 `images.thumb`：

```json
{
  "images": {
    "thumb": {
      "texture": "unknowninventoryterminal:textures/gui/storage/my_scroll.png",
      "srcRect": [2, 3, 12, 15]
    }
  }
}
```

- `terminalStyle` 放底板的 `header`、`firstRow`、`row`、`lastRow`、`bottom`，其他控件放 `images`。支持的键名以[默认屏幕描述](../../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json)为准，区分大小写。
- 每项须同时写 `texture` 和 `srcRect`。`texture` 以 `unknowninventoryterminal:textures/gui/` 开头，以 `.png` 结尾；目录名和文件主名只用小写 ASCII 字母、数字、`_` 或 `-`，用 `/` 分隔。`srcRect` 是从 PNG 左上角起算的整数像素 `[x, y, 宽, 高]`，坐标非负、宽高为正且裁切不得越界。
- `fallback` 可为控件提供一个备用裁切，写法与主裁切相同。读取主 PNG 失败或主裁切不适用时，先尝试该条目，再继续原有的材质包回退。
- `border` 是支持九宫格的控件四边各保留的源像素数，默认为 `0`；须为非负整数且 `2 × border < min(宽, 高)`。底板五段固定宽 141 px，高度依次为 17、18、18、18、99 px，且 `border` 为 `0`。按钮栏背景固定宽 21 px、高至少 7 px。其他尺寸与下拉状态键见[贴图说明](../../resourcepacks/default/assets/unknowninventoryterminal/README.md)；[Modernity 暗色屏幕描述](../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/screens/terminals/terminal.json)展示了如何只覆盖下拉图集。

旧版材质包若只替换了 `textures/gui/terminal/terminal_controls.png`，请在 `terminal.json` 中为要覆盖的控件声明该图集及原裁切。新版默认包使用 AE2 和 Modernity GTNH 图集，裁切坐标与旧图集不同。

## 原版背包入口

替换[默认按钮图集](../../resourcepacks/default/assets/unknowninventoryterminal/textures/gui/backpack/open_terminal.png)时，可直接放在包内同一 `textures/gui/backpack/open_terminal.png` 路径，不用改 `terminal.json`。默认图集为 72×20，从左到右是普通、焦点、悬停／按下、禁用四帧。需要改裁切时，在 `images` 中分别声明 `backpackOpen`、`backpackOpenFocus`、`backpackOpenHover`、`backpackOpenDisabled`，每帧必须为 18×20，不用九宫格。画面下沉及透明留白已画在状态帧中，点击范围不随之变化。内置默认包和 Modernity 暗色包各自提供对应底座的四态图集，共用紫屏图标。自定义包未提供有效裁切或贴图时逐帧回退默认包。默认按钮的普通帧也无法加载时，入口隐藏，快捷键仍可使用。

## 回退与刷新

- 未声明的控件先用默认裁切读所选包中的同路径 PNG；已声明的控件先用所选包的裁切和 PNG。PNG 缺失、无法解码或裁切无效时，回退到 `default` **自己的 PNG 和裁切**，不混用两包的裁切。
- 不提供自制包的 `terminal.json` 时，按未声明覆盖处理；若整份文件无法读取或解析，所有控件都回退到 `default`。配置中的包 ID 不存在时也选择 `default`；默认资源不可用时，受影响控件使用纯色、字符或透明外框等基本样式。排错时可查看 BepInEx 日志。
- 新增、移除包或修改 `pack.json` 后需重新加载插件。只修改已发现包的 PNG 或自制包的 `terminal.json` 时，切到另一包，待界面更新后再切回；修改默认包的 `terminal.json` 则需重新加载插件。
