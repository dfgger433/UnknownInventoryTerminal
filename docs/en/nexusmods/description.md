# Unknown Inventory Terminal

*A native Unity inventory terminal for Casualties: Unknown*

**English** · [简体中文](../../zh/nexusmods/description.md) · [NexusMods Guide](README.md)

> Markdown mirror of [description.bbcode.txt](description.bbcode.txt) for repository reading or Markdown-capable editors.

## Overview

Unknown Inventory Terminal (UIT) opens one native Unity window in the center of the screen and keeps every item interaction on the game's own logic. It reads the local character's real item instances, groups identical items by full item state across all bags, and never duplicates items, rewrites container hierarchies, or adds custom network messages.

While the terminal is open, the vanilla radial inventory and container panels stay hidden.

## Features

- **Native window with hotkey & backpack button** — fixed in the center of the screen and non-draggable. Open and close with a keyboard hotkey (default **F7**, rebindable under *Settings → Input/Controls*; mouse buttons are ignored) or click the purple **ME Terminal** button next to the vanilla backpack's encumbrance display.
- **Searchable 6-column state-aware grid** — identical items are grouped and counted across bags only when their state matches (durability, tags, color, favorite state, ammo, battery, liquid mixture/amount, and nested container contents). Spaces mean AND, `|` means OR, and `*` searches item IDs only; right-click clears search and *Enter* leaves editing. Installing *Just Unknown Characters* automatically adds pinyin matching.
- **Direct drag-out & instance inspection** — drag a single item straight out of a stacked cell without expanding it first, or click the cell to browse individual instances. Concrete items retain vanilla *ContainerItem* / *InvButton* interaction and vanilla-generated tooltips (including CUCoreLib details and expandable descriptions).
- **Smooth large-inventory browsing** — reuses stable projections and virtualizes visible rows to reduce hitching with 2,000+ items.
- **Sorting, height & scrolling** — sort by name or quantity (ascending or descending), cycle four terminal heights (*Small*, *Medium*, *Tall*, *Full height*), and scroll with the mouse wheel or scrollbar. Installing *Inventory Rule Sorter* adds reversible *Rules* sorting.
- **Optional NEI craftable browsing & ordering** — when a compatible *Not Enough Items (NEI)* build is installed, switch between *Stored / Craftable*, *Stored*, and *Craftable* views, right-click patterns to view recipes, or left/middle-click encoded patterns to place orders through NEI's quantity and plan pages.
- **Hands, main slots & expanded equipment** — main hand (`0`), off hand (`1`), and remaining main slots run left to right (slot indices, not extra hotkeys). Equipment cells bind to `wearSlotId` including empty slots and automatically append CUCoreLib-registered wearables in scrollable 6-slot rows. Unusable slots display a red no-entry marker.
- **Drag to equip, store, combine, or swap batteries** — drop onto an equipment cell to wear, onto a container cell to store directly, or onto the storage grid using your configured placement rule (*Smallest remaining capacity*, *Highest weight reduction*, or *Manual*). Dragging tools/batteries onto concrete devices handles battery removal/installation and vanilla combinations first.
- **Precise fluid transfer & drag-out drop** — drag one concrete liquid container onto another with free space for an exact mL / slider transfer dialog. Dragging a concrete item outside the terminal window and releasing drops it on the ground.
- **Left action bar & reorderable pinned bar** — drop onto *Empty container* and hold left mouse to drain continuously; drop onto *Use item* and left-click to use (with optional *Keep item after action*). Drop onto the lock button to pin items to the top row and drag pinned items to reorder; pins never touch save files.
- **In-terminal settings & material packs** — switch terminal language (English / Simplified Chinese), container placement rule, *Keep item after action*, and UI material packs (*Default*, *Modernity Dark*, or custom packs under `resourcepacks/`).

## Requirements

- **Required:** Casualties: Unknown (Steam)
- **Required:** BepInEx 5.4.x (x64) — local development uses 5.4.23.5
- **Required:** CUCoreLib 1.1+ — settings, keybind, and wearable registration
- **Optional:** Casualties Together — client-side multiplayer compatibility
- **Optional:** Just Unknown Characters (JUC) — pinyin search
- **Optional:** Not Enough Items (NEI) — craftable browsing and ordering
- **Optional:** Inventory Rule Sorter — rule-based sorting

The plugin targets .NET Standard 2.1 and runs under BepInEx 5. It does not require Minecraft, Applied Energistics 2, or NeoForge at runtime.

## Installation

1. Install BepInEx 5.4.x (x64) into the game directory and launch the game once so BepInEx generates its folders.
2. Install CUCoreLib so that `BepInEx/plugins/CUCoreLib.dll` exists.
3. Extract the downloaded archive and copy the entire `UnknownInventoryTerminal` folder into `BepInEx/plugins/` so `BepInEx/plugins/UnknownInventoryTerminal/UnknownInventoryTerminal.dll` exists.
4. Launch the game and press **F7** (or click the purple ME Terminal button in the vanilla backpack).

The mod only uses its own plugin folder and BepInEx config file; it never modifies game DLLs, *Together*, or save files.

## Uninstallation

Close the game and delete `BepInEx/plugins/UnknownInventoryTerminal`. Nothing is written to save files; optional leftover config entries in BepInEx's config folder can also be removed.

## Multiplayer

UIT is client-side. A client managing its own backpack does not require the host to install UIT, provided the host runs a compatible *Together* version. Container draining, fluid transfer, and item combinations reuse *Together*'s existing sync hooks; if safe synchronization cannot be verified, the action is refused without mutating local state. UIT adds no custom network messages.

## Verification Status

Automated tests cover inventory projection, state-aware stacking, search, 6-column layout, equipment expansion, screen JSON/atlas cropping, texture packs, input shielding, and optional bridge logic. Actual Unity rendering, vanilla item interactions, and live *Together* host/client chains still require in-game verification on the target game version. The mod is in early development, so features and interfaces may still change.

## Credits & Licenses

- **Code:** GNU GPL v3.0 only ([GPL-3.0-only](https://www.gnu.org/licenses/gpl-3.0.html)).
- **Textures:** GUI artwork is not covered by the GPL. Applied Energistics 2 artwork (Ridanisaurus Rid, AlgorithmX2 et al.) and Modernity Dark artwork are recorded under **CC BY-NC-SA 3.0**; Modernity-GTNH-UI / CreativeCore fluid slider artwork is recorded as **CC BY-NC-SA 4.0** (CreativeCore base-art rights require confirmation before public redistribution). Non-commercial terms apply to artwork only.
- **Runtime & compatibility:** Casualties: Unknown, Unity / TextMesh Pro, BepInEx, HarmonyX, CUCoreLib, Json.NET, and optional integrations (Together, Just Unknown Characters, NEI, Inventory Rule Sorter). None are bundled.
- Full per-file notices are in `resourcepacks/*/assets/unknowninventoryterminal/NOTICE.txt` inside the archive.
- AI-assisted tooling was used during development; it is not an in-game feature.

## Frequently Asked Questions

**The hotkey does nothing.** Confirm CUCoreLib is installed, exit any focused text box or modal dialog, and make sure the keybind in *Settings → Input/Controls* is a keyboard key (mouse buttons are ignored).

**Why is the vanilla inventory hidden while the terminal is open?** By design: the terminal replaces the browsing view while open and restores the vanilla backpack when opened via the backpack button.

**Do I need Together?** Not for single-player. *Together* is only needed for multiplayer, and the host needs a compatible *Together* version rather than UIT.

**Does the mod modify my save?** No. Pinned items are stored in memory for the current character only; settings live in the BepInEx config file.

**Why don't I see pinyin search, rule sorting, or craftable patterns?** Each is an optional integration requiring *Just Unknown Characters*, *Inventory Rule Sorter*, or *Not Enough Items (NEI)* respectively.
