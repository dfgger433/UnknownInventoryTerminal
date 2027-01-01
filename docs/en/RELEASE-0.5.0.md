# Unknown Inventory Terminal v0.5.0 GitHub Release Notes (Archive)

**English** · [简体中文](../zh/RELEASE-0.5.0.md) · [Documentation](README.md)

> Historical GitHub Release draft for **Unknown Inventory Terminal (UIT) v0.5.0**, preserved for reference. For current release notes (`1.0.0`), see [Changelog](CHANGELOG.md) and [`docs/CHANGELOG.md`](../CHANGELOG.md).

---

## Release Title

`Unknown Inventory Terminal v0.5.0 - Native Unity Inventory Terminal Update`
*(Tag: `v0.5.0`)*

---

## Release Body (Markdown)

```markdown
# Unknown Inventory Terminal v0.5.0

A native Unity inventory terminal mod for *Casualties: Unknown*. Version 0.5.0 brings tooltip canvas lifecycle fixes, pin bar item reordering, improved Together multiplayer fluid emptying sync, and refined settings/action bar UI layouts.

---

### Release Asset

- **File Name:** `UnknownInventoryTerminal-0.5.0.zip`
- **File Size:** 137,434 bytes (~134 KB)
- **SHA-256 Checksum:**
  `12A909A1DAF73AC89B4DDE8B052B858C9AE30EF3B827B7BFC68C0DEF62EAB65C`
- **Archive Layout (historical 0.5.0 layout):**
  ```text
  UnknownInventoryTerminal/
  ├── UnknownInventoryTerminal.dll        # Main plugin assembly
  ├── UnknownInventoryTerminal.Core.dll   # Core domain assembly
  ├── Lang/                               # Language files (zh_cn.json, en_us.json)
  ├── assets/unknowninventoryterminal/    # GUI screen manifest and textures
  ├── LICENSE                             # GNU GPL v3.0 license
  └── LGPL-3.0.txt                        # Dependency reference license
  ```

---

### What's Changed in 0.5.0

- **Tooltip Lifecycle & State Cleanup:** Fixed vanilla tooltip state release after closing the terminal; the terminal no longer borrows or mutates the vanilla tooltip Canvas, menu state, or raycast list, while preserving native custom item tooltips with clean TextMesh Pro rendering.
- **Pin Bar Drag Reordering:** Pinned items in the top pinned bar can now be dragged to rearrange their order; cross-page reordering switches to the corresponding page without moving the underlying items.
- **Multiplayer Fluid Emptying Sync (Together):** Client fluid emptying now reuses Together's existing network synchronization messages with strict boundary checks when emptying containers on first pour; host does not require UIT as long as compatible Together is running.
- **Settings Layout & Animation:** Moved the "Keep item after action" toggle to the left side of its label with preserved smooth hover animations; the whole row remains clickable.
- **Contextual Drag Action Bar:** Dragging items now only displays valid action buttons on the left bar; selected buttons stay pinned in place during hold/confirmation states.
- **Asset Integrity:** Restored the 21×26 variant of `vertical_buttons_bg_2.png` and included it in the screen configuration and installation manifests (pixel-tested reconstruction, not original PNG bytes).

---

### Key Features (0.5.0)

1. **Pure Native Unity Terminal:** Centered native window with no WebUI or external service dependencies.
2. **Searchable 6-Column Grid:** Aggregates identical items by exact ID with name/quantity sorting and smooth scrolling; click grouped cells to inspect individual instances.
3. **Expanded Equipment & Main Slots:** Displays hands, main slots, and CUCoreLib-registered wearables with scrollable extra rows.
4. **Precise Fluid Transfer & Quick Drain:** Drag two liquid containers together for integer mL / horizontal slider transfer; hold the left action button to drain continuously.
5. **Quick Actions & Pinned Bar:** Reorderable pinned top row, drag-out-to-drop, and left-bar item use with optional "Keep item after action".
6. **Ecosystem Compatibility:** CUCoreLib settings and keybinds, optional Just Unknown Characters (JUC) pinyin search, and optional Casualties Together compatibility.

---

### Installation

1. **Prerequisites:**
   - *Casualties: Unknown*
   - [BepInEx 5.4.x (x64)](https://github.com/BepInEx/BepInEx)
   - [CUCoreLib v1.1+](https://github.com/jimmyking9999999/CUCoreLib) (required for settings and keybind registration)
2. **Download & Extract:**
   - Download `UnknownInventoryTerminal-0.5.0.zip` from Releases.
   - Extract the `UnknownInventoryTerminal` folder into `BepInEx/plugins/`.
   - Expected path: `Casualties Unknown/BepInEx/plugins/UnknownInventoryTerminal/UnknownInventoryTerminal.dll`.
3. **Hotkey:**
   - Default hotkey is `F7`, rebindable in the game's **Settings → Input/Controls** menu.

---

### Licenses & Notice

- **Code:** First-party code is licensed under [GNU General Public License v3.0 (GPL-3.0-only)](LICENSE).
- **Textures:**
  - Adapted terminal board and button artwork from [Applied Energistics 2](https://github.com/AppliedEnergistics/Applied-Energistics-2) under **CC BY-NC-SA 3.0**.
  - Fluid slider and rail artwork traced to [Modernity-GTNH-UI](https://github.com/ModernityGTNH/Modernity-GTNH-UI) / [CreativeCore](https://github.com/GTNH-Museum/CreativeCore) (Modernity revision recorded as **CC BY-NC-SA 4.0**; see the License Audit regarding CreativeCore base-art rights).
  - Full attributions and per-file notices are included in `NOTICE.txt` inside the archive.
```
