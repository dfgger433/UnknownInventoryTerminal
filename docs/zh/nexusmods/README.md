# NexusMods 发布文案（简体中文）

[English](../../en/nexusmods/README.md) · **简体中文** · [文档首页](../README.md)

本文件夹单独存放 [NexusMods](https://www.nexusmods.com/) 发布所需的中文文案与字段说明，与 GitHub 仓库文档（[DESCRIPTION.md](../DESCRIPTION.md)、[RELEASE-0.5.0.md](../RELEASE-0.5.0.md)）分开维护，避免两套平台的格式互相污染。所有内容依据[中文 README](../README.md)、[更新记录导读](../CHANGELOG.md)、[兼容性说明](../COMPATIBILITY.md)、[许可审计](../LICENSE-AUDIT.md)与[默认包素材声明](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt)、[暗色包素材声明](../../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt)编写。

## 文件清单

| 文件 | 用途 | 粘贴到 NexusMods 的位置 |
| --- | --- | --- |
| [short-description.txt](short-description.txt) | 一句话简介（简体中文，<= 255 字符） | 「Short description」字段（上限 255 字符） |
| [description.bbcode.txt](description.bbcode.txt) | 完整模组描述（BBCode 格式，简体中文） | 「Description」字段（BBCode 编辑器） |
| [description.md](description.md) | 同一份描述的可读 Markdown 版本 | 仓库留档或支持 Markdown 的编辑器 |
| [permissions-and-credits.md](permissions-and-credits.md) | 授权与鸣谢，按 Nexus 权限问卷口径整理 | 「Permissions and credits」区块 |
| [changelog-0.5.0.bbcode.txt](changelog-0.5.0.bbcode.txt) | `0.5.0` 历史版本更新说明归档 | 「Changelog」字段（历史归档） |

## NexusMods 字段对照

| Nexus 字段 | 本文件夹中的内容 |
| --- | --- |
| Mod name | `Unknown Inventory Terminal`（缩写 UIT） |
| Game | Casualties: Unknown（Steam App ID `4576490`） |
| Version | 与 [`src/Directory.Build.props`](../../../src/Directory.Build.props)（当前 `1.0.0`）及上传的压缩包文件名保持一致 |
| Category | 建议放在「User Interface」或最接近的原生 UI 分类；若不适用则选「Miscellaneous」。这只是分类建议，不是模组功能。 |
| Tags | `BepInEx`、`Inventory`、`User Interface`、`Utility`、`Client-side`、`Multiplayer (Together)` |
| Short description | [short-description.txt](short-description.txt) |
| Description | [description.bbcode.txt](description.bbcode.txt) |
| Dependencies | 必装：BepInEx 5.4.x（x64）、CUCoreLib 1.1+；可选：Casualties Together、Just Unknown Characters、Not Enough Items（NEI）、Inventory Rule Sorter |
| Permissions and credits | [permissions-and-credits.md](permissions-and-credits.md) |
| Changelog | 当前版本更新说明取自[完整更新记录](../../CHANGELOG.md)；`0.5.0` 历史归档见 [changelog-0.5.0.bbcode.txt](changelog-0.5.0.bbcode.txt) |

## BBCode 约定

`description.bbcode.txt` 与 `changelog-0.5.0.bbcode.txt` 只使用 Nexus 描述编辑器支持的 BBCode 子集：`[b]`、`[i]`、`[list]`/`[*]`、`[url=]`、`[center]`、`[line]`、`[size=2]`–`[size=5]`。不使用表格、Markdown 标题或行内 HTML，以免粘贴后显示原始标记。修改后建议在 Nexus 编辑器的预览里检查一次列表缩进和空行。

## 发布前置检查（重要）

1. **贴图授权未清前不要上传完整包。** [许可审计](../LICENSE-AUDIT.md#发布前检查)与[默认包素材声明](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L85-L90)记录：Modernity / CreativeCore 流体滑轨与滑块的底图再分发权利尚未确认，免费公开发布同样受限。请先取得覆盖再分发的授权或替换为原创素材。暗色适配素材及默认包的备用 `modernity_gtnh_states.png` 图集也尚未完成公开分发权利核查，见[暗色包素材声明](../../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt)。
2. **代码与贴图许可分离。** 自有代码为 `GPL-3.0-only`；AE2 贴图按 CC BY-NC-SA 3.0、默认包的 Modernity-GTNH-UI 流体贴图按 CC BY-NC-SA 4.0 记录；不用主许可证覆盖贴图许可，商用须另获许可。上传时随包保留 `LICENSE`、`LGPL-3.0.txt`、各随包材质包的 `NOTICE.txt` 及其中的署名与许可链接。
3. **版本号一致。** 上传文件名、页面版本号、`src/Directory.Build.props` 的 `<Version>` 三处必须完全一致。
4. **语言选项。** 本模组界面内置 English / 简体中文；Nexus 页面语言建议选 English，并结合[`docs/en/nexusmods/`](../../en/nexusmods/README.md)中的英文描述与本目录中的简体中文段落发布。
5. **截图与视频。** 本文件夹不包含截图。需要上传媒体素材时请在游戏内自行截图，不要使用仓库中与界面无关的贴图源文件。

## 宣传图素材（本地草稿）

`artwork/nexusmods/` 中的 1300×372 头图与 1920×1080 主图是基于离线界面预览 `TestResults/terminal-namespace-preview.png` 制作的产品视觉稿，均明确标注「非实机截图」，不能替代当前版本的游戏内截图。公开上传前，建议另拍当前构建的实机画面，并核对 Nexus 上传器的裁切预览。两张图复用了 Applied Energistics 2 的 GUI 素材（Ridanisaurus Rid、AlgorithmX2 等，CC BY-NC-SA 3.0）；若公开分发，请一并注明来源及上述作者、将改编图按 CC BY-NC-SA 3.0 共享，并遵守署名、非商业及相同方式共享条件。详见[默认包素材声明](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt)。

## 维护约定

- 模组功能变化时，先更新[英文 README](../../../README.md)、[中文 README](../README.md) 与[更新记录](../../CHANGELOG.md)，再同步中英文 `nexusmods/` 中的描述与更新说明。
- 本文件夹只放发布文案，不放 DLL、贴图、存档或游戏文件。
