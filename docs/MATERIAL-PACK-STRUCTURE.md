# 终端 UI 材质包结构

终端左侧工具栏 → **设置 → UI 材质**。内置「默认」和「Modernity 暗色」；选择保存在 BepInEx 的 `[UnknownInventoryTerminal]` / `TexturePack` 中。切换在下一帧应用，不需要关闭终端或重启游戏，也不会清空当前的搜索、容器分组或固定物品。

## 目录布局

源码、构建和安装使用同一相对路径。运行时从插件 DLL 同级的 `resourcepacks/` 读取，通常是 `BepInEx/plugins/UnknownInventoryTerminal/resourcepacks/`：

```text
resourcepacks/
├─ index.json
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

- [index.json](../resourcepacks/index.json) 的 `packs` 是有序材质包 ID 数组。`default` 始终可用且排首位，其余选项按索引顺序排列。ID 与目录名同名；用 1–48 位小写 ASCII 字母、数字、下划线、连字符，首位必须是字母或数字。重复 ID 只取第一次，非法 ID 或缺失、损坏的包清单会被忽略。
- 每包的 [pack.json](../resourcepacks/modernity_dark/pack.json) 有一个非空纯文本 `name`（最多 80 字符）及可选布尔值 `dark`（默认为 `false`）。`dark: true` 为该包实际提供的底板、设置和控件使用浅字；如果某个控件回退到默认贴图，它也回退到默认字色。内置包的名称随终端语言显示。
- [默认屏幕描述](../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json) 的 `texture` 写法未变：`unknowninventoryterminal:textures/gui/widgets/text_field.png` 指向选中包命名空间下的对应文件。`srcRect` 是从 PNG 左上角取 `[x, y, 宽, 高]`，`border` 是可选的九宫格边宽。位图路径限 `textures/gui/`，各段用小写字母、数字、下划线或连字符，扩展名为 `.png`。本模组不直接加载 Minecraft ZIP、`pack.mcmeta` 或 AE2 的完整界面 schema。

## 自制、回退与迁移

1. 在安装目录的 `resourcepacks/` 下创建例如 `my_dark/`，放入 `pack.json`（例如 `{"name":"我的暗色","dark":true}`），把 `my_dark` 加入 `index.json` 的 `packs` 数组。
2. 按默认包的相对路径放入要替换的 PNG。只换图、不换裁切时，不需要复制屏幕 JSON。若图集排布不同，在自己的 `assets/unknowninventoryterminal/screens/terminals/terminal.json` 中写入要改的 `terminalStyle` 或 `images` 条目即可；省略的条目沿用默认裁切。底板、按钮栏和其他尺寸约定见[默认贴图说明](../resourcepacks/default/assets/unknowninventoryterminal/README.md)。
3. 找不到选中包的 PNG、PNG 无法解码或裁切不合规时，用默认包的**原裁切和原 PNG**，不在默认图片上应用暗色包的裁切。若覆盖包的屏幕 JSON 整份无法读取或解析，该包的全部控件都回退默认。默认包也不可用时，仍按原有方式显示纯色、字符或透明外框。配置里的 ID 不可用时，终端显示默认材质。
4. 插件启动时读取索引和包清单；新增、移除包或编辑这两个文件后需重新加载插件（通常随下次启动游戏）。已在列表里的材质可以随时切换。修改现有包的 PNG 或非默认包的屏幕 JSON 后，可先切到另一包，待界面更新再切回；若改了默认屏幕 JSON，则重新加载插件。
5. 升级时，旧的插件根 `assets/unknowninventoryterminal/` 不再读取，但安装脚本不会删除它。要继续用旧自定义贴图，按上述步骤做成独立包；如沿用旧屏幕 JSON，也要核对其中的裁切和纹理引用。安装脚本会给现有索引补上缺少的内置 ID，保留自定义条目和已存在的 PNG。若索引损坏，脚本会提示修复而不覆盖。

源码中的 [暗色素材声明](../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt) 与 [默认素材声明](../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt) 分别记录来源和修改。公开分发前仍须按[许可审计](LICENSE-AUDIT.md)核对使用条件。
