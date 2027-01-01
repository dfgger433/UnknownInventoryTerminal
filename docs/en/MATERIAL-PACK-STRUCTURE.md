# Material Pack Authoring Guide

**English** · [简体中文](../zh/MATERIAL-PACK-STRUCTURE.md) · [Documentation](README.md)

## Quick Start: Replace Only the Storage Scrollbar Thumb

1. Create a folder named `my_blue/` under `resourcepacks/` next to the plugin DLL (alongside the built-in `default/` and `modernity_dark/` folders). Typically this is `BepInEx/plugins/UnknownInventoryTerminal/resourcepacks/` inside your game directory—no plugin rebuild is required.
2. Add a UTF-8 `pack.json` manifest and your custom 12×15 PNG (see the [default scroll thumb](../../resourcepacks/default/assets/unknowninventoryterminal/textures/gui/storage/scroll_thumb.png) for reference). When the path and crop match the default pack, no `terminal.json` is needed.

   ```text
   resourcepacks/my_blue/
   ├─ pack.json
   └─ assets/unknowninventoryterminal/
      └─ textures/gui/storage/scroll_thumb.png
   ```

   ```json
   {
     "name": { "en_us": "My Blue", "zh_cn": "我的蓝色材质" },
     "dark": false
   }
   ```

3. On the next plugin load, open **Settings → Terminal material** on the left side of the terminal and select **My Blue** (or **我的蓝色材质** in Chinese). The enabled thumb appears whenever the storage grid has scrollable rows; the unreplaced disabled thumb continues using the default pack. Your selection is saved by directory ID under `[UnknownInventoryTerminal]` → `TexturePack` in the BepInEx config.

## Discovery Rules & Manifest Fields

At load time, the plugin scans immediate subdirectories of `resourcepacks/`. Each directory name is the pack ID: 1–48 lowercase ASCII letters, digits, `_`, or `-`, starting with a letter or digit. Directories with invalid IDs or missing/invalid `pack.json` files are skipped with a warning. `default` is always listed first and acts as the fallback; remaining packs are sorted by ID.

| Field | Specification |
| --- | --- |
| `name` | Required. Either a non-empty object mapping language IDs to display names, or a plain string used as the English name. Lookup order: current language → `en_us` → pack ID. Each name must be 1–80 characters of non-whitespace plain text with no control characters, `<`, or `>`. Language IDs are 1–32 ASCII letters, digits, `_`, or `-` (case-insensitive; `zh-cn` and `zh_cn` normalize to the same key). |
| `dark` | Optional boolean, defaults to `false`. When `true`, light text is used on matching surfaces and controls supplied by the pack (some light button states still use dark text). Falling back to a default texture uses default text colors; `default` never enables dark-text rules. |

## Partial Crop Overrides

To modify a single control inside a shared atlas without affecting other controls, place it in its own PNG and override only that key. For example, place a 12×15 thumb at `(2, 3)` inside `assets/unknowninventoryterminal/textures/gui/storage/my_scroll.png` (at least 14×18 pixels) and declare only `images.thumb` in `assets/unknowninventoryterminal/screens/terminals/terminal.json`:

```json
{
  "images": {
    "thumb": {
      "texture": "unknowninventoryterminal:textures/gui/storage/my_scroll.png",
      "srcRect": [2, 3, 12, 15]
    }
  }
}
```

- Put the five board segments (`header`, `firstRow`, `row`, `lastRow`, `bottom`) under `terminalStyle`, and all other controls under `images`. Supported keys are defined by the [default screen manifest](../../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json) and are case-sensitive.
- Every entry requires both `texture` and `srcRect`. `texture` must begin with `unknowninventoryterminal:textures/gui/` and end with `.png`; folder names and file stems may contain only lowercase ASCII letters, digits, `_`, or `-`, separated by `/`. `srcRect` is `[x, y, width, height]` in integer pixels measured from the PNG's **top-left**, with non-negative coordinates, positive dimensions, and bounds within the image.
- `fallback` can supply a secondary crop for a control using the same structure as the primary entry. If loading the primary PNG fails or its crop is unusable, the fallback entry is tried before falling back to the default pack.
- `border` sets the 9-slice edge inset in source pixels (default `0`). It must be a non-negative integer satisfying `2 × border < min(width, height)`. The five board segments must be `141 px` wide with heights `17`, `18`, `18`, `18`, and `99 px` respectively, and `border: 0`. Left button-bar backgrounds must be `21 px` wide and at least `7 px` tall. See the [default GUI asset guide](../../resourcepacks/default/assets/unknowninventoryterminal/README.md) for all widget dimensions and dropdown state keys, and the [Modernity Dark screen manifest](../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/screens/terminals/terminal.json) for an example overriding only dropdown atlases.

If an older pack replaced only `textures/gui/terminal/terminal_controls.png`, declare that atlas and its original crops in `terminal.json` for the controls you want to override. The current default pack uses AE2 and Modernity GTNH atlases with different coordinates.

## Vanilla Backpack Entry Button

To replace the [default backpack button atlas](../../resourcepacks/default/assets/unknowninventoryterminal/textures/gui/backpack/open_terminal.png), drop a replacement at the same `textures/gui/backpack/open_terminal.png` path—no `terminal.json` edits required. The default atlas is 72×20 containing four left-to-right frames: normal, focus, hover/pressed, and disabled. To change crop coordinates, declare `backpackOpen`, `backpackOpenFocus`, `backpackOpenHover`, and `backpackOpenDisabled` under `images`; each frame must be `18×20` with `border: 0`. Visual press depression and transparent padding are authored inside the frames, while the hit box stays fixed. Both `default` and `modernity_dark` provide matching 4-state atlases sharing the purple ME Terminal face. Missing or invalid frames fall back per frame to `default`; if even the default normal frame cannot load, the backpack button hides while the hotkey keeps working.

## Fallback & Reloading

- Undeclared controls try the default crop against a same-path PNG in the selected pack; declared controls try the selected pack's own crop and PNG. If a PNG is missing, unreadable, or has an invalid crop, the control falls back to `default`'s **own PNG and crop**—crops are never mixed across packs.
- Omitting `terminal.json` in a custom pack treats all controls as undeclared overrides; if the file is unreadable or invalid JSON, all controls fall back to `default`. If the configured pack ID no longer exists, `default` is selected. When default assets are unavailable, affected controls render with basic solid/text/outline fallbacks. Check `BepInEx/LogOutput.log` when troubleshooting.
- Adding or removing packs or editing `pack.json` requires reloading the plugin. When editing only PNGs or a custom pack's `terminal.json`, switch to another pack, wait for the UI to update, and switch back; editing `default`'s `terminal.json` requires reloading the plugin.
