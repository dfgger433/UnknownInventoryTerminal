# Unknown Inventory Terminal

**English** · [简体中文](docs/zh/README.md) · [English Docs](docs/en/README.md) · [Changelog](docs/en/CHANGELOG.md)

Unknown Inventory Terminal (UIT) brings items scattered across your bags in *Casualties: Unknown* into a single native Unity window for fast searching, comparison, and direct interaction. It is a client-side mod with a pure Unity UI and no web frontend.

> **Early Development & AI Disclosure:** This mod is still in early development; features and APIs may change. AI-assisted tooling was used during development—AI assistance is not an in-game feature. For single-player and *Together* multiplayer verification boundaries, see [Compatibility & Verification](docs/en/COMPATIBILITY.md).

## Installation & First Launch

1. Install [BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx) into your *Casualties: Unknown* directory, launch the game once so BepInEx creates its folders, then close the game. Install [CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib) and verify `BepInEx/plugins/CUCoreLib.dll` exists (local verification uses CUCoreLib 1.1).
2. **From a runtime ZIP:** Extract the entire `UnknownInventoryTerminal` folder from `UnknownInventoryTerminal-1.0.0.zip` into `BepInEx/plugins/` so that `BepInEx/plugins/UnknownInventoryTerminal/UnknownInventoryTerminal.dll` exists. Do not copy only the main DLL, and do not nest an extra `UnknownInventoryTerminal` folder.
   **From source:** Follow [Build & Install from Source](#build--install-from-source) below.
3. Launch the game, enter a run, and press **F7**. You can also open the vanilla backpack and left-click the purple **ME Terminal** button to the right of the encumbrance area. When opened via that button, closing the terminal returns you to the vanilla backpack. The button is automatically hidden while dragging items, inspecting a container, pausing, or trading.
4. Type an item name or bag name into the search field. Right-click clears the search box; press `Enter` to exit text editing. Click the top-right close button to exit the terminal. Rebind the hotkey under **Settings → Input/Controls → Open inventory terminal** using a keyboard key (mouse buttons are ignored by the global toggle poll).

**Updating or uninstalling:** Close the game first and back up any custom material packs or language files. To update, replace the runtime files under `BepInEx/plugins/UnknownInventoryTerminal/`. To uninstall, delete that folder. Settings are stored in the BepInEx config file; pinned items stay in memory only and are never written to your save.

## Terminal 1.0.0: Browsing & Search

- **Real instances only:** Reads only the local player's real item instances, deduplicated by instance identity. Never duplicates items or alters real container hierarchies.
- **Fixed centered window:** Centered on screen and non-draggable. While open, the vanilla radial inventory and container panels stay hidden. The top section is a 6-column searchable storage grid; the bottom section displays hands, main slots, and equipment, unaffected by search filters.
- **State-aware stacking:** Identical items are grouped and counted across all carried bags only when their item state matches. Items differing in durability, favorite state, tags, color, ammo, battery, liquid mixture/amount, or nested container contents appear in separate cells (for example, 3 × 100 mL water bags and 2 × 20 mL water bags appear as two cells showing `3` and `2`). Liquid mixtures compare exact per-reagent amounts.
- **Hands, main slots & equipment:** Main slots run left to right by game slot index: main hand (`0`), off hand (`1`), followed by the remaining slots—these numbers are slot IDs, not extra hotkeys. Equipment cells bind to the game's `wearSlotId` (including empty slots). Wearables registered via CUCoreLib are appended automatically, filling the current row first before adding full 6-slot rows; scroll the equipment section row by row if it exceeds screen height.
- **Search syntax & pinyin:** Case-insensitive. Spaces mean AND, `|` means OR, and a `*` prefix matches item IDs only (for example, `medical *bandage | water` matches items containing `medical` with `bandage` in their ID, or anything matching `water`). Installing a compatible version of [Just Unknown Characters (JUC)](https://github.com/XeronOwO/Just-Unknown-Characters) automatically enables pinyin matching; standard search works without it.
- **Sorting, height & scrolling:** Use the left toolbar to switch sort mode (name / quantity), sort direction (ascending / descending), and terminal height (*Small*, *Medium*, *Tall*, *Full height*). Scroll row by row with the mouse wheel or the right-hand scrollbar.

## Optional Sorting & Crafting

- **Inventory Rule Sorter:** When a compatible version of Inventory Rule Sorter is loaded, the left sort button cycles through *Name*, *Quantity*, and *Rules*. In *Rules* mode, the direction arrow toggles between normal and reversed rule order and persists across restarts. In the mixed browse view, NEI recipe outputs stay appended after storage groups in NEI's native order.
- **Not Enough Items (NEI):** When a compatible version of NEI is loaded, a browse-mode button appears beneath the sort button. Left-click cycles through *Stored / Craftable*, *Stored*, and *Craftable* (hover to see the active mode). *Craftable* shows only encoded, currently available patterns from NEI order mode. Right-click a pattern to view its recipe.
- **Ordering from patterns:** Press and release left or middle mouse on the same pattern to open NEI's **Select Quantity** page. Enter the desired count (or mL for liquids; default `1`, range `1–9999`), then click **Next** or press `Enter` so NEI calculates batches and missing materials from your inventory. From the plan page you can go back to adjust quantity; returning from the quantity page brings you back to the terminal. Crafting starts only when prerequisites are met and you click **Start**.
- **NEI API & fallback behavior:** The terminal prefers NEI's `OrderApi.TryOpenOrder` (allowing you to re-pick and re-encode a recipe in NEI if a listed pattern became stale while recipes still exist), falls back to `TryOpenOrderQuantity`, and retains the legacy quantity page for NEI 0.10 and earlier. Canceling the plan or finishing crafting returns to the terminal and refreshes inventory; actively closing the backpack does not pull you back. If ordering is unavailable, close any open container and verify NEI is enabled with `DebugRequireCraftingPanel` turned off.

## Drag, Drop, Use & Pinning

- **Direct drag-out:** Drag a single item straight out of a stacked cell without expanding it first. Single-click still opens the per-instance list. Concrete items keep vanilla `ContainerItem` / `InvButton` behavior; tooltips are generated by the game and rendered with Unity's default IMGUI font while preserving the blue-gray frame, inline icons, CUCoreLib details, and expand-description key.
- **Equip & store:** Drop an item onto a matching equipment slot to wear it, or onto a held/worn container slot to store it directly. Dropping onto the upper storage grid uses your configured container placement rule (*Smallest remaining capacity* or *Highest weight reduction* in auto mode; in *Manual* mode, drop directly onto the desired container slot).
- **Batteries & item combinations:** Dragging a tool onto a battery-powered device and releasing removes its battery; dragging a compatible battery onto an empty device installs it. Other combinable items follow vanilla rules. Stacked cells still need to be expanded when used as a drop *target*, and reordering inside the pinned bar takes priority.
- **Precise fluid transfer:** Drag a concrete container holding liquid onto another liquid container with free space and release. In the dialog, enter an integer mL value or drag the horizontal slider. Only clicking **Transfer** pours liquid; **Cancel** leaves both items untouched. The cap is the smaller of source volume and target free space.
- **Drag out to drop:** Drag a concrete item outside the terminal window and release the drag key over the game view to drop it on the ground. Dragging outside without releasing does not drop it; dragging back inside resumes normal handling.
- **Left action bar (Drain & Use):** Drag an item onto the left action buttons. Hold left mouse on **Empty container** to pour continuously and release to stop; click left mouse on **Use item** to use it. If left mouse is also your drag key, release first and then press left mouse; if you drag with another key, you can press left mouse while holding drag. Move the cursor away or right-click to cancel a pending action. Draining calls vanilla logic and reuses *Together*'s existing sync message—when a client uses its own backpack items, the host does not need UIT installed, only a compatible *Together* build. Local ownership is checked before transfers; `LoadItem` is never called directly.
- **Pinned bar:** Drag an item onto the lock button and release to pin it to the top storage row; drag a pinned item onto the same button to unlock it. Drag pinned items to reorder them. The pinned bar ignores search and sorting, and scrolls or pages when holding more than 6 items. Pins persist across closing and reopening the terminal for items held by the current character and are never written to saves.
- **In-terminal settings:** Click **Settings** on the left toolbar to switch terminal language (independent of the game language), choose the container placement rule, select the UI material pack, or toggle **Keep item after action** (enabled by default). When enabled, a still-usable item stays ready after use—continuing with a held drag key or allowing repeated clicks on the action button if released. Depleting the item, moving off the pending button, or right-clicking ends the action. Click the top-right button to return to inventory.

## Troubleshooting

- **Hotkey does nothing:** Exit any focused text input, drag operation, or modal dialog, verify your keybind uses a keyboard key (mouse buttons are ignored), and check `BepInEx/LogOutput.log` for `Unknown Inventory Terminal 1.0.0 loaded; native inventory bridge ready.`. If the log reports `disabled: required input hooks unavailable`, check your game version, dependency versions, and earlier patch errors in the log.
- **Missing items or patterns:** Clear the search box and check the browse mode. The upper storage grid excludes items currently held or worn in the lower loadout section; *Craftable* lists only encoded, available NEI patterns rather than every recipe. The browse button is hidden when NEI is not installed.
- **Multiplayer drain or combine refused:** Single-player does not require *Together*. In multiplayer, if UIT cannot verify safe synchronization hooks or item registration, it refuses the action rather than mutating local state. Unity rendering, vanilla item interactions, and *Together* host/client chains still require in-game acceptance testing; see [Compatibility & Verification](docs/en/COMPATIBILITY.md).

## Build & Install from Source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/) (required by the test suite) alongside a local *Casualties: Unknown* installation with BepInEx 5 and `CUCoreLib.dll`. From the repository root in PowerShell (replace the example path with your game directory):

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Casualties Unknown'
.\scripts\Build.ps1 -GameRoot $game
# After build and tests pass, close the game and install:
.\scripts\Install.ps1 -GameRoot $game
```

- [`scripts/Build.ps1`](scripts/Build.ps1) builds the plugin and Core against your local game Managed DLLs, copies GUI resources to `dist/`, and runs [unit tests and the input-shield test harness](docs/en/CORE-TESTS.md). Node.js/npm is not required. Building alone does not update an installed plugin.
- [`scripts/Install.ps1`](scripts/Install.ps1) copies runtime files into `BepInEx/plugins/UnknownInventoryTerminal/`, preserves existing PNGs and extra language packs in the target folder, and never touches game DLLs, *Together*, or save files. The legacy `UseLegacyWebUi` option is no longer used.
- [`scripts/Package.ps1`](scripts/Package.ps1) builds a local runtime archive at `dist/UnknownInventoryTerminal-1.0.0.zip` without running tests or installing.

For source directory layout, semantic versioning rules, and the GitHub Actions automated release pipeline, see [Development & Release Guide](docs/en/DEVELOPMENT.md).

## GUI Resources & Material Packs

Open **Settings → Terminal material** inside the terminal to switch between the built-in **Default** pack, **Modernity Dark**, and any custom pack installed under `resourcepacks/` next to the plugin DLL. Your selection is saved, and any missing textures fall back per control to the default pack. To replace a single sprite or rearrange an entire atlas, start with the minimal example in the [Material Pack Authoring Guide](docs/en/MATERIAL-PACK-STRUCTURE.md).

Packs follow NeoForge's namespace conventions, grouping textures under `terminal`, `settings`, `storage`, `fluid`, and `widgets` for runtime slicing and composition. Per-file origins and licenses are documented in the [Default Pack Notice](resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt) and [Modernity Dark Pack Notice](resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt).

## Credits

- **UI artwork & layout:** Thanks to Ridanisaurus Rid, AlgorithmX2, and contributors of [Applied Energistics 2](https://github.com/AppliedEnergistics/Applied-Energistics-2) for GUI textures and terminal layout reference; Ranzu, WanQueen, and contributors of [Modernity-GTNH-UI](https://github.com/ModernityGTNH/Modernity-GTNH-UI) and N247S of [CreativeCore](https://github.com/GTNH-Museum/CreativeCore) (the fluid slider rail and thumb trace back to both projects); and the [NeoForge documentation](https://docs.neoforged.net/docs/1.21.1/misc/resourcelocation/) for resource namespace conventions. This mod does not require Minecraft, AE2, or NeoForge at runtime.
- **Runtime & compatibility:** Thanks to [Casualties: Unknown](https://store.steampowered.com/app/4576490/) for the native item interface, plus [Unity](https://unity.com/), [BepInEx](https://github.com/BepInEx/BepInEx), [HarmonyX](https://github.com/BepInEx/HarmonyX), [CUCoreLib](https://github.com/jimmyking9999999/CUCoreLib), [Json.NET](https://www.newtonsoft.com/json), and [TextMesh Pro](https://docs.unity3d.com/Packages/com.unity.textmeshpro@3.0/manual/index.html). [Together](https://github.com/creaturefeaturelarry/casualties-together) provides optional multiplayer compatibility, and [Just Unknown Characters](https://github.com/XeronOwO/Just-Unknown-Characters) provides optional pinyin search. None of these dependencies are bundled.
- **Reference projects:** Thanks to Aakber's [Unknown Enough Items (UEI)](https://github.com/MAakber/Unknown-Enough-Items) for input-gating reference; UEI is not a runtime dependency.
- **Development & testing:** Thanks to [.NET](https://dotnet.microsoft.com/), [MSTest](https://github.com/microsoft/testfx), and [Fluent Assertions](https://fluentassertions.com/). Test dependencies are not distributed with the mod; see the audit below regarding Fluent Assertions 8's non-commercial community license.

## Licenses & Distribution

- **Code:** First-party code (plugin, Core, tests, tools, and build scripts) is licensed under [GNU GPL v3.0](LICENSE) (`GPL-3.0-only`). Any binary distribution of the plugin DLLs must include the license text and provide corresponding source for the exact version per GPLv3 Section 6. Third-party dependencies keep their own licenses.
- **Textures:** GUI artwork is **not** covered by the code's GPLv3 license. Applied Energistics 2 artwork (including local adaptations) and Modernity Dark artwork are recorded under **CC BY-NC-SA 3.0**; the default pack's Modernity fluid slider and rail revisions are recorded under **CC BY-NC-SA 4.0**, which does not confirm redistribution rights for the underlying CreativeCore originals. See the [Default Pack Notice](resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt) and [Modernity Dark Pack Notice](resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt).
- **Distribution notice:** The complete archive is currently intended for local verification only. Before public redistribution, confirm redistribution rights for the CreativeCore base textures used by the fluid slider/rail, the Modernity Dark assets, and the fallback states atlas—or replace them with original assets. See the full [License Audit & Release Checklist](docs/en/LICENSE-AUDIT.md).

## Documentation

- [English Documentation Index](docs/en/README.md) · [中文文档（简体中文 README）](docs/zh/README.md)
- [Development & Release Guide](docs/en/DEVELOPMENT.md)
- [Compatibility Evidence & Unverified Risks](docs/en/COMPATIBILITY.md)
- [Terminal UI & Items API (with integration examples)](docs/en/TERMINAL-API.md)
- [External Search API](docs/en/SEARCH-API.md)
- [Material Pack Authoring Guide](docs/en/MATERIAL-PACK-STRUCTURE.md)
- [Automated Core Tests](docs/en/CORE-TESTS.md)
- [Third-Party License Audit & Release Checklist](docs/en/LICENSE-AUDIT.md)
- [Changelog (English)](docs/en/CHANGELOG.md) · [Canonical Changelog (ZH)](docs/CHANGELOG.md)
- [Repository Description & Topics](docs/en/DESCRIPTION.md)
- [NexusMods Publishing Copy](docs/en/nexusmods/README.md)
