# 终端 UI 材质包编写指南

材质包可以只换一张图，不用复制整套资源或改代码。已发现的包可在终端左侧 **设置 → UI 材质** 切换，通常下一帧生效，不会清空搜索、容器分组或固定物品。选择以**目录 ID** 保存到 BepInEx 配置的 `[UnknownInventoryTerminal]` → `TexturePack`。

## 快速开始：只换仓储滚动条滑块

1. 找到插件 DLL 同级的 `resourcepacks/`，通常是游戏目录下的 `BepInEx/plugins/UnknownInventoryTerminal/resourcepacks/`。新建 `my_blue/`，与 `default/` 和 `modernity_dark/` 平级。把包放在这里才会被已安装的插件读取，放在项目源码目录不会自动安装。
2. 在 `my_blue/` 中保存以下 UTF-8 `pack.json`。在 `assets/unknowninventoryterminal/textures/gui/storage/` 中放入自己的 12×15 `scroll_thumb.png`；可用[默认滑块](../resourcepacks/default/assets/unknowninventoryterminal/textures/gui/storage/scroll_thumb.png)核对大小与透明边缘。

   ```text
   resourcepacks/
   ├─ default/
   ├─ modernity_dark/
   └─ my_blue/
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

3. 下次插件加载后，在 **UI 材质** 中选「我的蓝色材质」（英文界面为「My Blue」）。当列表超过可见行数时，滚动条会显示自制滑块；禁用滑块和其他未提供的图沿用默认包。**路径和裁切都没改，不需要 `terminal.json`。** 同一张 PNG 若被多个控件共用，同路径替换会同时影响使用该图的各个裁切。

## 包清单 `pack.json`

- ID 就是目录名，1–48 位小写 ASCII 字母、数字、`_` 或 `-`，首位须为字母或数字。插件只扫 `resourcepacks/` 的直接子目录，不读旧 `index.json`，也不直接读 ZIP 或 Minecraft 的 `pack.mcmeta`。`default` 始终排首位；其他有效包按 ID 序数排序。目录名无效或清单缺失、损坏的包会记录警告并跳过；`default` 即使清单不可用也保留回退入口。
- `name` 必填。可用非空语言映射，也兼容字符串（视为 `en_us`）；选择顺序是终端当前语言 → `en_us` → 目录 ID，不必改 `Lang/` 文件。名称须为 1–80 字符的非空白纯文本，不含控制字符或 `<`、`>`。语言 ID 用 1–32 位 ASCII 字母、数字、`_` 或 `-`；不区分大小写，`zh-cn` 和 `zh_cn` 视作同一个键，不能同时写入。
- `dark` 是可选布尔值，默认 `false`。设为 `true` 会为该包实际提供的相关表面和控件选用浅字；浅底的部分按钮状态仍使用深字，以保留对比度。回退到默认贴图的控件也使用默认字色。内置 `default` 不使用暗色字色规则。可参考 [Modernity 暗色包清单](../resourcepacks/modernity_dark/pack.json)。

## 改文件名或图集排布：写裁切覆盖

例如把自制滑块移到 `my_blue/assets/unknowninventoryterminal/textures/gui/storage/my_scroll.png`，从该 PNG 的 `(2, 3)` 开始放一块 12×15 的滑块（整张图至少 14×18）。此时可移除自制包里原来的 `scroll_thumb.png`，然后在包内建立 `assets/unknowninventoryterminal/screens/terminals/terminal.json`，只写要改的 `thumb`：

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

| 项目 | 写法 |
|---|---|
| 区段与键名 | `terminalStyle` 只放底板的 `header`、`firstRow`、`row`、`lastRow`、`bottom`；其他可替换控件放进 `images`。从[默认屏幕描述](../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json)查找键名，大小写必须一致。未识别的键不会生效。 |
| `texture` | 以 `unknowninventoryterminal:textures/gui/` 开头，以 `.png` 结尾，对应包内 `assets/unknowninventoryterminal/textures/gui/` 下的 PNG。用 `/` 分隔，目录名与文件主名只用小写 ASCII 字母、数字、`_`、`-`。不写包名、磁盘绝对路径或 `..`。 |
| `srcRect` | PNG **左上角**起算的 `[x, y, 宽, 高]`（像素、整数）；坐标非负，宽高为正，裁切必须完整落在图内。每个覆盖项都要写完整 `texture` 和 `srcRect`，不能只写改动的字段。 |
| `border` | 可选，默认 `0`；对支持九宫格的控件指定四边各保留多少源像素。用非负整数，满足 `2 × border < min(宽, 高)`，例如设置背景默认 `4`、工具提示 `3`。 |

- 底板五段宽度固定为 **141 px**，高度依次为 **17、18、18、18、99 px**，且 `border` 必须为 `0`。`row` 会随仓储行数重复，滚动槽须上下贯通。按钮栏背景宽 **21 px**；顶部 2 px 和底部 4 px 保留，中间至少留 1 px 供拉伸。其他控件的绘制和尺寸见[默认贴图说明](../resourcepacks/default/assets/unknowninventoryterminal/README.md)。屏幕 JSON 只换图和裁切，不改控件布局或点击范围，也不支持 AE2 的 `includes` 或完整屏幕结构。
- **换整张下拉图集时逐状态检查。** 语言、容器摆放和 UI 材质共用下拉资源。保留原排布时可直接替换同路径 PNG；若某帧起点或高度变了，覆盖对应的键。内置 [Modernity 暗色屏幕描述](../resourcepacks/modernity_dark/assets/unknowninventoryterminal/screens/terminals/terminal.json)就是局部覆盖示例：它只声明下拉的 `images`，不复制默认底板或其他控件。字段、列表项及默认／暗色裁切差异见[下拉图集说明](../resourcepacks/default/assets/unknowninventoryterminal/README.md#下拉图集)。

## 回退、刷新与排错

| 现象 | 检查方法 |
|---|---|
| 包没出现在列表 | 检查安装位置、目录 ID 与 `pack.json`；新增、删除、改目录名或改清单后，须等插件重新加载才会重新扫描（通常是下次启动游戏）。配置中的 ID 找不到时使用 `default`。 |
| 包已选中，某张图仍是默认 | 按控件解析：未声明覆盖的项先用**默认裁切读当前包同路径 PNG**；已声明的项先用**当前包的裁切与路径**。PNG 缺失、解码失败、声明无效或尺寸不合规时，改用**默认包自己的 PNG 与裁切**，不会在默认 PNG 上套自制裁切，也不会再试其他材质包。 |
| 整包都像默认，或只剩纯色／字符等基本外观 | 自制包的屏幕 JSON **不存在**时属于正常的仅换图模式；文件存在但整份不可读或无法解析时，整包都回退。若默认资源也不可用，受影响的控件仍会以纯色、字符或透明外框等方式显示。优先查看 BepInEx 日志里的材质包、屏幕声明和裁切警告。 |
| 改图后界面没变 | 对已发现的包，改 PNG 或非默认包屏幕 JSON 后，先切到另一包，待界面更新后再切回。改默认包屏幕 JSON 需重新加载插件。 |

可先用[离线贴图预览器](../tools/TexturePreviewer/README.md)检查单个图集和裁切。预览器不模拟多包回退；预览局部覆盖包时，可把默认包的资源复制到临时目录，再拷入自制 PNG，并把自制裁切逐项合并到临时目录的屏幕 JSON（不要用部分 JSON 整份替换）。具体控件的绘制和交互仍以游戏内表现为准。

## 升级与分发

旧插件根下的 `assets/unknowninventoryterminal/` 和 `index.json` 不再读取；要沿用旧贴图，请迁到独立包，按当前命名空间和默认裁切核对。自制包手动复制到安装目录即可，不依赖构建或安装脚本。[安装脚本](../scripts/Install.ps1)只更新清单列出的内置资源，保留已有 PNG 和独立自制包；内置包的 JSON 仍会更新，所以不要把自己的裁切保存在内置包中。若更新后内置 PNG 与新版 JSON 对不上，先备份旧 PNG，再从与当前插件同版本的安装包（或同版本构建产物）取出内置 `resourcepacks/` 中的 PNG 和屏幕 JSON，按原相对路径成对恢复。

[默认素材声明](../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt)与[暗色素材声明](../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt)分别记录来源和修改。公开分发前按[许可审计](LICENSE-AUDIT.md)核对所用素材的再分发条件。
