# External Search API

**English** · [简体中文](../zh/SEARCH-API.md) · [Documentation](README.md)

Reference only `UnknownInventoryTerminal.Core.dll`—no hard reference to the plugin entry assembly or Together is required. All calls (including disposal/unregistration) **must run on the Unity main thread**.

```csharp
using UnknownInventoryTerminal.Core;

// Update the terminal search box externally. Does not force the window open.
SearchApi.Query = "bandage";

// External providers extend per-term matching via OR with built-in fields.
// Distinct space-separated terms are combined with AND (e.g., "bag bandage" requires both).
IDisposable token = SearchApi.Matchers.RegisterMatcher((entry, term) =>
    MyPinyin.Contains(entry.DisplayName, term));

// Unregister when your provider unloads:
token.Dispose();
```

## Query Syntax & Matching Rules

- **Built-in fields:** Current display name (`DisplayName`), raw item ID (`TypeId`), and parent container path (`ContainerName`). Matching is case-insensitive.
- **Operators:** Whitespace separates **AND** terms; `|` separates **OR** alternatives; a `*` prefix matches item IDs only. For example, `medical *bandage | water` matches items that match `medical` AND have `bandage` in their ID, OR match `water`.
- **ID-only terms:** Terms prefixed with `*` are not forwarded to external matcher providers.
- **Unsupported AE2 prefixes:** Because the game does not expose AE2 mod, tag, or tooltip indices, `@`, `#`, and `$` prefixes are not enabled in UIT's storage search (note: NEI's own craftable view supports `#description` search separately when NEI is loaded).
- **Grouping identity:** Item type IDs are compared with exact game case sensitivity; display names are never used as identity.
- **Fault isolation:** Any external matcher that throws an exception is disabled automatically while built-in search continues working. `InventoryEntry.NativeItem` is for identification only—never mutate game items or launch Unity async operations inside a matcher.

## Just Unknown Characters (JUC) Auto-Integration

When a compatible version of [Just Unknown Characters (JUC)](https://github.com/XeronOwO/Just-Unknown-Characters) is installed, UIT automatically calls its `PinyinMatcher.Contains(string, string)` against item display names and container names with no extra settings required. If JUC is absent, incompatible, or fails, standard search continues normally.
