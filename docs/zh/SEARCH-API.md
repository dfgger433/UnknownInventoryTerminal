# 搜索扩展接口

[English](../en/SEARCH-API.md) · **简体中文** · [文档首页](README.md)

引用 `UnknownInventoryTerminal.Core.dll` 即可，不需要强引用插件入口或 Together。所有调用（含注销）都须在 Unity 主线程执行。

```csharp
using UnknownInventoryTerminal.Core;

// 外部修改终端搜索框内容。不会强制打开窗口。
SearchApi.Query = "绷带";

// 外部 provider 按词进行扩展匹配，和内置字段匹配为 OR。
// 不同词之间为 AND，例如「背包 绷带」要求两个词都匹配。
IDisposable token = SearchApi.Matchers.RegisterMatcher((entry, term) =>
    MyPinyin.Contains(entry.DisplayName, term));

// 在 provider 卸载时注销：
token.Dispose();
```

## 查询语法与匹配规则

- **内置匹配字段**：当前显示名称（`DisplayName`）、原始物品 ID（`TypeId`）、所在容器路径（`ContainerName`）；不区分搜索文本大小写。
- **逻辑操作符**：空白分隔 **AND** 条件，`|` 分隔 **OR** 条件，`*` 前缀仅匹配物品 ID。例如，`medical *bandage | water` 匹配同时满足 `medical` 与 ID 含 `bandage` 的物品，或匹配 `water` 的物品。
- **仅查 ID 的词**：带 `*` 前缀的词不会交给扩展 provider。
- **未启用的 AE2 前缀**：游戏没有对应的 AE2 模组、标签和 tooltip 索引，仓储搜索不启用 `@`、`#` 和 `$` 前缀（注：加载新版 NEI 时，NEI 自身的可合成视图另行支持 `#描述` 搜索）。
- **分组标识**：物品分组的 ID 按游戏的精确大小写比较，不用显示名称作为身份。
- **异常隔离**：出错的 provider 会被自动禁用，其他内置搜索继续使用。返回的 `InventoryEntry.NativeItem` 仅供识别；不要在 matcher 内更改游戏物品或调用 Unity 异步操作。

## Just Unknown Characters（JUC）自动接入

若安装了兼容版本的 [Just Unknown Characters（JUC）](https://github.com/XeronOwO/Just-Unknown-Characters)，终端自动调用其 `PinyinMatcher.Contains(string, string)` 匹配物品名和容器名，不需要额外开启设置。没有安装 JUC、接口不兼容或匹配器出错时，普通搜索仍可正常使用。
