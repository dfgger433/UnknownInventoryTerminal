# Terminal UI & Items API

**English** · [简体中文](../zh/TERMINAL-API.md) · [Documentation](README.md)

The `UnknownInventoryTerminal` namespace exposes two public entry points: `TerminalApi` for controlling the local window and attaching extension UI, and `TerminalItemsApi` for reading the local inventory. **All calls must run on the Unity main thread.** For search integration, continue using [SearchApi](SEARCH-API.md).

## Assembly References & Load Order

At compile time, reference both `UnknownInventoryTerminal.dll` and `UnknownInventoryTerminal.Core.dll`, along with any game/Unity assemblies you use. Do **not** bundle these DLLs into your own mod—reference the copies from the game installation (set `Private=false` on MSBuild references). For a required integration, declare a minimum-version BepInEx dependency:

```csharp
[BepInDependency("com.unknown.inventoryterminal", "0.4.4")]
```

If terminal integration is optional, declare a soft dependency and check `Chainloader.PluginInfos` for plugin presence and version. Do not expose terminal types in fields or method signatures of always-loaded types; isolate direct calls behind methods entered only after passing the check (with inlining disabled) or use reflection.

## UI: Toggle, Bounds & Extension Mounting

| Entry Point | Purpose |
| --- | --- |
| `TerminalApi.IsOpen` | Whether the terminal window is currently visible. |
| `TerminalApi.TryOpen()` / `TryClose()` | Runs the terminal's normal open checks and close cleanup. Returns `true` when the requested state transition succeeds. Opening may be refused while paused, in another modal UI, typing in a text field, dragging an item, or without a local character. |
| `TerminalApi.TryGetBounds(out Rect bounds)` | Returns the window outer bounds in Unity screen pixels with the origin at the **bottom-left**, matching `Input.mousePosition`. The window is fixed-center and non-draggable, and rescales with resolution; query as needed when positioning. |
| `TerminalApi.ExtensionRoot` | Returns a dedicated `RectTransform` while the terminal is open and its root is ready. Child controls are clipped to the native panel; outer screen bounds and the extension root do not share the same coordinate space. |

The terminal owns the extension root and its parent visibility: child controls hide when the terminal closes and do not need to be re-registered on reopen. Do not alter the root's layout, components, or Canvas, and do not look up or move the terminal's own child objects. Clean up only the children you created. Extensions may use standard Unity UI controls, but they do not receive vanilla item drag-and-drop; disable `raycastTarget` on display-only elements so they do not block item cells.

The example below creates an overlay once per extension root instance and cleans it up when the extension mod is disabled:

```csharp
using BepInEx;
using UnityEngine;
using UnityEngine.UI;
using UnknownInventoryTerminal;

[BepInPlugin("example.terminal.overlay", "Terminal Overlay Example", "1.0.0")]
[BepInDependency("com.unknown.inventoryterminal", "0.4.4")]
public sealed class TerminalOverlay : BaseUnityPlugin
{
    private GameObject? _overlay;
    private RectTransform? _host;

    private void Update()
    {
        var root = TerminalApi.ExtensionRoot;
        if (!root || (_overlay && _host == root)) return;
        RemoveOverlay(); // Clean up old controls if the root was recreated.
        _host = root;
        _overlay = new GameObject("example.terminal.overlay", typeof(RectTransform), typeof(Image));
        var rect = _overlay.GetComponent<RectTransform>();
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-4, -4);
        rect.sizeDelta = new Vector2(5, 5);
        var image = _overlay.GetComponent<Image>();
        image.color = Color.cyan;
        image.raycastTarget = false;
    }

    private void OnDisable() => RemoveOverlay();

    private void RemoveOverlay()
    {
        if (_overlay) Destroy(_overlay);
        _overlay = null;
        _host = null;
    }
}
```

## Items: Storage Snapshot & Loadout

- `TryGetSnapshot(out entries, out filteredRows)` returns the latest cached storage refresh without triggering a fresh scan. `entries` holds real instances inside the local player's containers (including nested containers), unaffected by search; `filteredRows` reflects the latest search and grouping projection. `row.Instances` retains every member instance in the group while `row.First` represents one member. Do not rely on grid display order. Returns `false` with empty lists when the terminal is closed or the session is invalid; `true` may still return an empty inventory.
- `TryResolve(instanceKey, out item)` resolves only keys in the current storage index, re-checking that the item still belongs to the local player and still resides in the direct parent container recorded in the snapshot. Re-read the snapshot if an item moves, is destroyed, or the character session changes. `InstanceKey` is scoped to the currently open terminal session—it is not an item type ID, save ID, or Together sync ID.
- `GetLoadout()` returns deduplicated live items currently held in hands, main slots, or worn by the local player, unaffected by search and excluding items inside containers. It is not a slot table and omits empty slots; multi-slot wearables appear once. Returns an empty list when no session is active.

```csharp
if (TerminalItemsApi.TryGetSnapshot(out var entries, out var rows))
{
    foreach (var row in rows)
        foreach (var entry in row.Instances)
            if (TerminalItemsApi.TryResolve(entry.InstanceKey, out var item))
                Logger.LogInfo($"{item.id}: {entry.DisplayName}");
}
```

Snapshots and lists are strictly for read-only display. `Item`, `InventoryEntry.NativeItem`, and sprites are live game object references—never cache them across sessions or mutate them directly. This API neither spawns items nor exposes move, equip, or sync commands: define new items through CUCoreLib's `ItemRegistry`, and rely on the game's vanilla item handling and Together's existing synchronization path for item interactions.
