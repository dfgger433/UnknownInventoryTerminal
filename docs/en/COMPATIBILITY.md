# Compatibility Evidence & Verification Boundaries

**English** · [简体中文](../zh/COMPATIBILITY.md) · [Documentation](README.md)

## 1.0.0 Compatibility Overview

### Dependencies & Optional Integrations

| Component | Role | Verified Baseline / Notes |
| --- | --- | --- |
| *Casualties: Unknown* (Steam) | Target game (required) | Native Unity client plugin; no web frontend. |
| BepInEx 5.4.x (x64) | Mod loader (required) | Local development uses `5.4.23.5` with HarmonyX `2.9.0`. |
| CUCoreLib | Settings, keybinds, wearable registry (required) | Static check against `1.1.0.0` (`BepInEx/plugins/CUCoreLib.dll`). |
| Casualties Together | Optional multiplayer compatibility | Static checks against `5.5.4.0` and `5.5.5.0`; host does not need UIT installed, only a compatible Together version. |
| Just Unknown Characters (JUC) | Optional pinyin search | Auto-detected via `PinyinMatcher.Contains(string, string)`; standard search works without it. |
| Not Enough Items (NEI) | Optional craftable browsing & ordering | Supports `OrderApi.TryOpenOrder`, `TryOpenOrderQuantity`, and legacy quantity page (0.10 and earlier). |
| Inventory Rule Sorter | Optional rule-based sorting | Adds *Rules* sort mode with reversible direction persisted in BepInEx config. |

### Verification Boundaries

- **Automated offline coverage:** Unit tests and harnesses cover inventory projection, state-aware stacking, search, 6-column layout, equipment row expansion, screen JSON/atlas cropping, texture packs, input shield lifecycle, and optional bridge logic.
- **Static binary verification:** The sections below record static checks of local DLLs performed with `ilspycmd 10.1.1.8388` against the game directory binaries. No REA MCP was used and no live host/client multiplayer session was executed for these static checks.
- **In-game acceptance still required:** Actual Unity rendering, vanilla item interactions, UI scaling, and live Together host/client synchronization still require hands-on verification in the target game build.

---

## Target DLL Identities (Historical Static Check)

| File | AssemblyVersion | Size (bytes) | SHA-256 |
|---|---:|---:|---|
| `BepInEx/plugins/CUCoreLib.dll` | `1.1.0.0` | `1,222,144` | `C0F064260B2671D02BF802C460AA346C6B858EC9269F2FF93439EBABAA940AA3` |
| `BepInEx/plugins/Together/CasualtiesMP.dll` | `5.5.4.0` | `2,697,216` | `606A7A9B3467CFBB916B41B86697EDB97C82508EE7FFE15432CCB7B08549CF41` |

Hashes were computed with `Get-FileHash -Algorithm SHA256`; versions were read via `AssemblyName.GetAssemblyName`. Upstream Together repositories are useful for conceptual reference, but the table and analysis below rely solely on the local DLLs and local decompilation.

## CUCoreLib Settings & Keybind API

Local `CUCoreLib` confirms the following compilable signatures:

```csharp
namespace CUCoreLib.Data;
public sealed class ModOptionDefinition
{
    public static ModOptionDefinition Bool(
        string id, string label, string description, string category,
        bool defaultValue, Action<bool> apply = null);

    public static ModOptionDefinition Keybind(
        string id, string label, string description, string category,
        UnityEngine.KeyCode defaultValue,
        Action<UnityEngine.KeyCode> apply = null);
}

namespace CUCoreLib.Registries;
public static class ModOptionsRegistry
{
    public static bool Register(ModOptionDefinition option);
}

namespace CUCoreLib.Helpers;
public static class CUCoreUtils
{
    public static CUCoreUtils.FriendlyKeybind GetFriendlyKeyBind(string friendlyKeybindName);
    public static bool AllowKeybindRebind(
        string friendlyKeybindName,
        string descriptionToShowInSettingsKeybindMenu);
}
public sealed class CUCoreUtils.FriendlyKeybind
{
    public UnityEngine.KeyCode KeyCode { get; }
    public bool disableInInputFields { get; set; }
    public bool disableInMainMenu { get; set; }
    public bool disableInHealthPanel { get; set; }
    public bool disableInInventory { get; set; }
    public bool IsPressed();
}
```

`FriendlyKeybind.IsPressed()` calls `Input.GetKeyDown(KeyCode)` first and then applies CUCoreLib's blocking checks: main menu, wound/health panel, `PlayerCamera.main.craftingPanel.activeSelf`, vanilla console input field, vanilla recipe filter input field, Together's `Together.Chat.CHAT_textbox_input_focused`, and `TMP_InputField.isFocused` on the current EventSystem selection.

UIT stores settings in BepInEx `ConfigEntry<T>` entries and registers its toggle keybind explicitly via `ModOptionDefinition.Keybind` with a stable option ID (`UnknownInventoryTerminal.ToggleKey`). `ModOptionsRegistry.Register` rejects duplicate option IDs; do not register both a CCL `FriendlyKeybind` option and another explicit option for the same key. In the verified DLL, `BepInExConfigAutoRegistrar.RunOnce()` decompiles to an empty method, so explicit registration is used rather than relying on auto-registration. Note also that UIT's global toggle poll ignores mouse buttons (`Mouse0`–`Mouse6`) so inventory clicks do not toggle the terminal.

## Input-Gating Boundaries

### Verified Vanilla Entry Point

UEI's existing compatibility pattern uses:

```csharp
[HarmonyPatch(typeof(PlayerCamera), "HandleInput")]
internal static class PlayerCameraInputPatch
{
    private static bool Prefix() => !TerminalVisible;
}
```

Before returning `false`, UIT's Prefix also clears local `Body.moveDir`, disables crouch/jump inputs, and holds `forceNoMovement`, restoring the previous value when the terminal closes; otherwise skipping the original method bypasses vanilla's per-frame input reset. Calling `Event.current.Use()` alone cannot block per-frame `Update()` logic. A transparent fullscreen UGUI `Image` + `GraphicRaycaster` blocks EventSystem UI clicks, but does not block `Input.GetKey*` polling in `Update()`.

### Together Independent Chat Input

Local `Together.Chat.Update()` reads directly on every frame:

```csharp
Input.GetKeyDown(KeyBinds.GetBind("casualtiestogether_chat"))
```

Even when `PlayerCamera.HandleInput` is skipped while the terminal is visible, Together's chat hotkey can still be read unless gated by an optional `Together.Chat.Update` Harmony Prefix. Do not rely on a postfix to undo input side effects already executed by the original method. Any gate must pause only chat hotkey/preview handling without altering network state.

## Vanilla Item UI & Together Synchronization Path

The terminal displays snapshots and hands real menu/drag actions back to vanilla objects; it never reimplements network write protocols.

Local Together decompilation confirms:

1. `Together.PlayerCamera_TryPerformInventoryAction_MultiplayerPatch` patches `PlayerCamera.TryPerformInventoryAction(RaycastResult, List<RaycastResult>)`. It validates `InvButton` and UI overlap before handling battery actions, container loading/pouring, item combinations, and equipment slot swaps.
2. Together's postfix on `Container.LoadItem(Item)` records `ItemSync.ItemContainerChanged` when `PlayerCamera_TryPerformInventoryAction_MultiplayerPatch.is_inside_TryPerformInventoryAction` is true and `ItemSync` metadata exists.
3. Together's prefix on `Container.UnloadItem(Item, Body)` similarly registers `ItemSync.ItemContainerChanged` inside the same inventory-action scope.
4. `ItemSync.Client_AnnounceContainerChange(SyncInfo)` batches container changes; `ItemSync.ItemGetContainerInfo(Item)` maps items to body slots, worn slots, surface inventory, or regular `Container` instances with `syncId` and container version data.
5. Together's `ItemSync.SafeUnloadItem` calls `PlayerCamera.main.RepopulateContainer()` if the currently open container matches; vanilla `Container.LoadItem`/`UnloadItem` and `PlayerCamera.RepopulateContainer` form the safe UI state boundary.

Consequently, "Original item menu" and "Drag with original controls" must pass through vanilla `PlayerCamera`/`InvButton`/`Container` paths (or invoke those same vanilla paths on the main thread) rather than mutating transforms, parents, or local lists directly. The host does not need an extra mod as long as client actions flow through Together's existing inventory-action patches and `ItemSync` paths, with UIT adding no custom network messages.

### Dropping onto Another Item

When dragging a concrete item onto another concrete item, battery removal/installation and combinations recognized by vanilla `Body.CanCombine` take priority over automatic bag placement and slot moves. The terminal forwards only the target `InvButton`, allowing `HandleReleaseDragging` to run pickup checks and `TryPerformInventoryAction` to complete the action. Stacked cells are not valid drop *targets* (expand the cell to pick a concrete target item, even though 0.8.0 lets you drag a single item *out* of a stacked cell directly); fluid transfer, pinned-bar reordering, and regular container placement follow terminal rules.

Static verification was also performed on local Together **5.5.5.0** (SHA-256 `42DB2CB04FF204EBC83F1B3FB81B02BF977CD37088458429C4094C6660B040EC`). Battery handling and item combinations run through Together's existing Harmony hooks with no custom messages. In multiplayer, if the world is not ready, either item is unregistered, or required hooks are missing, the terminal cancels the interaction instead of falling back to a slot move or local-only mutation.

**In-game acceptance checklist:** Drag a `tool`-tagged item onto battery-equipped devices in storage, hands, and the pinned bar; verify the battery is removed and the tool does not move, then reinsert a compatible battery. Verify mismatched battery sizes, occupied battery compartments, and releasing onto the same instance do not trigger removal/installation or slot moves. In multiplayer, confirm host and client battery and inventory states match.

### Dragging Out of the Terminal to Drop

Only drags started from a concrete terminal item cell and released with the vanilla drag key inside the game view—outside the full terminal window bounds—enter the drop flow. `PlayerCamera.HandleReleaseDragging` still runs vanilla `DoPickupCheck` and cleanup, invoking `Container.UnloadItem`, `Body.DropItem`, or `Body.DropWearable` during its UI phase. Vanilla world clicks remain blocked, so items are not deposited into scene containers under the cursor. Together's vanilla release hook compares ownership before and after release with no new network messages.

**In-game acceptance checklist:** Test dropping from storage instances, pinned bar, hand slots, and equipment slots. Confirm only the dragged instance drops, and that dragging back inside, holding without releasing, losing focus, or releasing on blank space inside the window does not drop it. Repeat on a Together client and verify on the host that the item lands on the ground and both inventories agree.

### Container-to-Container Fluid Transfer

The terminal recognizes only two concrete liquid containers in local inventory; stacked cells must be expanded when selecting a target instance. Vanilla `HandleReleaseDragging` still handles pickup checks and drag cleanup. Upon confirmation, the terminal re-validates ownership, source liquid volume, and target capacity before passing the chosen mL amount to vanilla `LiquidTransfer.Finish` instead of mutating liquid stacks directly. Local Together `5.5.4.0` was statically verified: `Finish`'s postfix emits the existing transfer message using `transferFrom`, `transferTo`, and `ml`. In multiplayer, if the hook is missing or either item is unregistered, the terminal refuses submission instead of mutating locally.

### Client Emptying Backpack Liquids

In the verified local Together `5.5.4.0`, `PlayerCamera_HandleWhileDragging_MultiplayerPatch` reports remaining container volume from the client using existing message `75`; the host receiver validates item sync ID, client character, reachability, and current capacity before applying the delta. Local `ItemSync` resolves carried/backpack containers owned by the same character, so the item does not need to be held in hand; the host does not need UnknownInventoryTerminal installed, only a compatible Together version. Before starting a client drain, the terminal verifies the postfix is actually patched, the network world is ready, and the item is registered; otherwise local mutation is refused. Starting a drain primes Together's existing state latch so even emptying a container on the first vanilla drain tick emits the standard sync message without adding any protocol.

This is a static code-path verification against the locally installed DLL only—it does not guarantee behavior across other Together builds or host validation outcomes, nor does it constitute live multiplayer confirmation. Residuals below `0.5 mL`, submerged states, disconnects, host rejections/rollbacks, and interleaved item actions during draining have not been live-tested and must be verified in a two-machine session.

**In-game acceptance checklist:** Drag between concrete instances, pinned bar, and hand slots to verify canceling, transferring exact mL amounts, mixed-liquid ratios, transfer caps, and lost ownership. After focusing the numeric input and clicking blank window space, click the input box, slider, and both buttons to confirm the first click responds immediately. After pressing `Esc` or clicking **Cancel**, confirm the click does not fall through to inventory, the next click works immediately, and reopening the dialog remains editable. Finally, retest on a Together client to confirm matching volumes on both sides, no second vanilla transfer dialog, and no unintended item movement (beyond vanilla encumbrance drops).

### Vanilla Backpack Terminal Button (0.6.0+)

The purple ME Terminal button attaches to the right of the vanilla radial menu's encumbrance control, using the vanilla Canvas and EventSystem. Left-click takes ownership only when pressed on the button, handing off to the normal terminal session on release; if left-click is also bound to pickup/drag or attack, that same click is not forwarded to vanilla item input. The button hides while dragging items, opening containers, or entering vanilla modal screens without modifying container state.

Offline verification covers button gesture state machines, atlas cropping, dark-pack fallback, and localization without launching the game. In-game acceptance should verify positioning across UI scales, hover feedback, pressing and dragging off before release, click-through when left-click is bound to pickup/attack, restoring the radial menu upon closing, and hiding the button when inspecting another player's backpack on a Together client.

## Unverified Areas & Risks

- Live game sessions and host/client multiplayer tests have not been executed in automation; differing Together rules, damaged containers/sleeping bags, distance limits, and item permissions remain unverified.
- Whether other mods patch `PlayerCamera.HandleInput` in the target game version is unverified; Harmony patch ordering may affect final input gating.
- Interaction between the transparent UGUI blocker and IMGUI `GUI.Window` across all resolutions, EventSystem setups, and pause states requires in-game checks; it serves only as a UI click layer and cannot replace the `HandleInput` Prefix.
- Restoring focus when Together's `Chat.Update` gate interacts with an already-focused chat box has not been live-tested; opening/closing the terminal must not clear or forge Together's network chat state.
- Legacy migration in CUCoreLib's settings menu has not been live-tested; published config keys and CCL option IDs must remain stable across minor updates.
