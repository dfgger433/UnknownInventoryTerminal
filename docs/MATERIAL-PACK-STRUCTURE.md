# 终端 UI 材质包结构

终端左侧工具栏 → **设置 → UI 材质**。内置「默认」和「Modernity 暗色」；选择保存在 BepInEx 的 `[UnknownInventoryTerminal]` / `TexturePack` 中。切换在下一帧应用，不需要关闭终端或重启游戏，也不会清空当前的搜索、容器分组或固定物品。

## 目录布局

源码、构建和安装使用同一相对路径。运行时从插件 DLL 同级的 `resourcepacks/` 读取，通常是 `BepInEx/plugins/UnknownInventoryTerminal/resourcepacks/`：

```text
resourcepacks/
├─ default/
│  ├─ pack.json
│  └─ assets/unknowninventoryterminal/
│     ├─ NOTICE.txt
│     ├─ licenses/modernity/LICENSE.txt
│     ├─ screens/terminals/terminal.json
│     └─ textures/gui/{terminal,settings,widgets,storage,fluid}/...
└─ modernity_dark/
   ├─ pack.json
   └─ assets/unknowninventoryterminal/
      ├─ NOTICE.txt
      └─ textures/gui/...
```

- 插件扫描 `resourcepacks/` 的直接子目录，并读取各目录中的 `pack.json`；不需要维护注册表。`default` 始终排首位且在清单缺失或损坏时保留内置回退，其余材质包按目录 ID 的序数顺序排列。ID 与目录名同名；用 1–48 位小写 ASCII 字母、数字、下划线、连字符，首位必须是字母或数字。无效目录名、缺失或损坏的清单会记录警告并跳过。旧版 `index.json` 不再读取。
- 每包的 [pack.json](../resourcepacks/modernity_dark/pack.json) 有一个 `name` 和可选布尔值 `dark`（默认为 `false`）。`name` 可用旧版纯文本字符串作为英文名称，也可用语言 ID 到名称的对象，例如 `{"name":{"en_us":"My pack","zh_cn":"我的材质"}}`；名称为 1–80 字符纯文本。界面按当前终端语言查找名称，缺少当前语言时回退到 `en_us`，再缺少英文时显示目录 ID。内置材质名称也由各自的 `pack.json` 提供，不放在 `Lang/*.json`。`dark: true` 为该包实际提供的底板、设置和控件使用浅字；如果某个控件回退到默认贴图，它也回退到默认字色。
- [默认屏幕描述](../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json) 的 `texture` 写法未变：`unknowninventoryterminal:textures/gui/widgets/text_field.png` 指向选中包命名空间下的对应文件。`srcRect` 是从 PNG 左上角取 `[x, y, 宽, 高]`，`border` 是可选的九宫格边宽。不同图集布局可在包内 `assets/unknowninventoryterminal/screens/terminals/terminal.json` 覆盖所需的 `images` 裁切；未声明项目继承默认裁切。位图路径限 `textures/gui/`，各段用小写字母、数字、下划线或连字符，扩展名为 `.png`。本模组不直接加载 Minecraft ZIP、`pack.mcmeta` 或 AE2 的完整界面 schema。

## 自制、回退与迁移

1. 在安装目录的 `resourcepacks/` 下创建例如 `my_dark/`，放入 `pack.json`（例如 `{"name":{"en_us":"My dark theme","zh_cn":"我的暗色"},"dark":true}`）。启动时会自动发现这个目录，并按 `name` 中当前语言的条目显示名称。
2. 按默认包的相对路径放入要替换的 PNG。只换图、不换裁切时，不需要复制屏幕 JSON。若图集排布不同，在自己的 `assets/unknowninventoryterminal/screens/terminals/terminal.json` 中写入要改的 `terminalStyle` 或 `images` 条目即可；省略的条目沿用默认裁切。底板、按钮栏和其他尺寸约定见[默认贴图说明](../resourcepacks/default/assets/unknowninventoryterminal/README.md)。
3. 找不到选中包的 PNG、PNG 无法解码或裁切不合规时，用默认包的**原裁切和原 PNG**，不在默认图片上应用暗色包的裁切。若覆盖包的屏幕 JSON 整份无法读取或解析，该包的全部控件都回退默认。默认包也不可用时，仍按原有方式显示纯色、字符或透明外框。配置里的 ID 不可用时，终端显示默认材质。
4. 插件在启动时扫描目录并读取包清单；新增、移除包或编辑 `pack.json` 后需重新加载插件（通常随下次启动游戏）。已发现的材质可以随时切换。修改现有包的 PNG 或非默认包的屏幕 JSON 后，可先切到另一包，待界面更新再切回；若改了默认屏幕 JSON，则重新加载插件。
5. 升级时，旧的插件根 `assets/unknowninventoryterminal/` 不再读取，但安装脚本不会删除它。要继续用旧自定义贴图，按上述步骤做成独立包；如沿用旧屏幕 JSON，也要核对其中的裁切和纹理引用。安装脚本只更新内置文件、保留已存在的 PNG 和其他自定义材质包目录；旧版 `index.json` 会留在磁盘但不再读取。

源码中的 [暗色素材声明](../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt) 与 [默认素材声明](../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt) 分别记录来源和修改。公开分发前仍须按[许可审计](LICENSE-AUDIT.md)核对使用条件。
