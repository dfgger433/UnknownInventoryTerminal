# Changelog

**English** · [简体中文导读](../zh/CHANGELOG.md) · [Canonical Changelog (ZH)](../CHANGELOG.md) · [Documentation](README.md)

> This is the English translation of the canonical release changelog in [`docs/CHANGELOG.md`](../CHANGELOG.md). Automated GitHub Releases read release notes from `docs/CHANGELOG.md`.

## 1.0.0

- Established the `1.0.0` baseline with three-part `x.y.z` semantic versioning.
- Updated GitHub Release automation rules: routine changes publish automatically as `-dev` Pre-releases (for example, `1.0.1-dev`) without claiming `Latest`; stable releases without `-dev` are published as `Latest` only when explicitly requested, consolidating accumulated changes into a single `x.y.z` version.
- Automatically strips the `-dev` suffix from BepInEx 5 `[BepInPlugin]` metadata at build time while preserving the full semantic version in load logs so dev builds load cleanly.

## 0.8.0

- In the storage grid, identical items are now grouped and counted separately by their item state. Items differing in durability, tags, color, favorite state, ammo, battery, liquid mixture or volume, or nested container contents appear in separate cells.
- Drag a single item straight out of a stacked cell without expanding it first. Single-click still opens the per-instance list; dragging out and returning to the original cell before releasing does not open the instance view.

## 0.7.13

- Reduced hitching when opening, refreshing, searching, sorting, and switching browse modes with 2,000+ items. Existing groups are reused when inventory has not changed while search still inspects every instance.
- The storage grid, expanded instance view, and NEI pattern grid now bind controls only for visible rows and recycle them during scrolling, preserving all items, the 6-column layout, the pinned bar, and order return positions.

## 0.7.12

- Fixed unexpectedly landing in the NEI order terminal after exiting the quantity page from a terminal pattern, canceling recipe selection, or finishing crafting. Returning to storage preserves search text, browse mode, and scroll position.
- Fixed the NEI order page overlapping the inventory terminal and letting the underlying window process the same click. Hotkeys and the backpack button no longer overwrite active order drafts.
- Patterns now respond only to a complete press-and-release on the same cell. Left/middle click still opens quantity selection and right-click still views recipes.

## 0.7.11

- Fixed the browse button and craftable pattern list disappearing after newer NEI builds changed their recipe lookup API. Right-click still opens recipes and older lookup APIs remain compatible.
- Integrated NEI 0.18's interactive order API. Valid patterns still open quantity selection first; if a pattern became stale when clicked while recipes still exist, you can re-pick and re-encode a recipe in NEI before choosing quantity. Older NEI builds continue using the legacy quantity page.

## 0.7.10

- Fixed the vanilla backpack flashing and sidebars briefly disappearing when exiting NEI ordering, canceling a plan, or finishing crafting. Returning refreshes storage while keeping search text, browse mode, and scroll position.

## 0.7.9

- Fixed clicking a craftable pattern skipping the **Select Quantity** page. Left or middle click now opens NEI's quantity page first; enter desired count or liquid mL and click **Next** or press `Enter` to review batches and missing materials. Crafting starts only when prerequisites are met and **Start** is clicked.
- Integrated NEI 0.11.0's quantity selection API while staying compatible with 0.10.0 and earlier quantity pages. Right-click still views recipes; canceling a plan or finishing crafting returns to the terminal with search, browse mode, and scroll position intact.

## 0.7.8

- With NEI 0.10.0 `OrderApi` v1, left or middle clicking a craftable pattern opens the order confirmation page directly with a default count of 1 (1 mL for liquids). Clicking **Start** is still required; go back inside NEI to adjust quantity.
- Canceling an order or finishing crafting returns to the terminal preserving search, browse mode, and scroll position. Refused requests are not retried automatically. Older NEI versions without this API keep using the quantity page; right-click still views recipes.

## 0.7.7

- Fixed remaining on the vanilla backpack after crafting finishes for an order placed from the inventory terminal. NEI now returns automatically to the terminal, refreshing storage while keeping search, browse mode, and scroll position. Manually closing the backpack or switching characters does not snap back.

## 0.7.6

- Left or middle clicking a craftable pattern hands control back to the backpack and opens NEI's pattern library quantity page directly. Preview and confirmation remain handled by NEI without jumping to the game's crafting panel.
- When a pattern is stale, the backpack is unavailable, or NEI's `DebugRequireCraftingPanel` option is enabled, ordering stops with an alert rather than jumping to the recipe page. Right-click still views recipes.

## 0.7.5

- Restored the terminal's original browse button beneath the left sort button using the material pack's three native icons and focus effects instead of borrowing NEI order icons. Restored original tooltips and left-click cycle order: *Stored / Craftable → Stored → Craftable → Stored / Craftable*.
- Kept the newer NEI pattern lookup compatibility fix; queried recipe outputs stay visible even when NEI badge text is temporarily unavailable.

## 0.7.4

- Pinned the NEI pattern button to the fifth slot below the left gear icon without shifting the four original buttons. Left-clicking once from the default mixed view shows craftable patterns with encoded patterns highlighted; clicking again shows stored items only, and a third click restores the mixed view.
- When NEI is loaded with an incompatible pattern API, a disabled button remains shown with a tooltip noting pattern data is unavailable. Layout is unchanged when NEI is not installed.
- Before upgrading, exit the game completely and overwrite `BepInEx/plugins/UnknownInventoryTerminal` with the folder from the ZIP. After restarting, check `BepInEx/LogOutput.log` for `Unknown Inventory Terminal 0.7.4 loaded`. Building or downloading alone does not update an installed plugin.

## 0.7.3

- When a compatible NEI is loaded, a pattern browse button appears below the left sort button. Mixed and pattern-only modes use NEI's blank/encoded pattern icons with fallback to the terminal's own icons.
- Hover shows the active mode; left-click cycles *Stored / Craftable Patterns*, *Stored*, and *Craftable Patterns*. The button remains switchable even with no encoded patterns; pattern lists continue using NEI's lookup and order quantity page.

## 0.7.2

- Fixed newer NEI builds (verified with 0.5.6) hiding the browse button and craftable patterns while retaining older lookup compatibility. Encoded, currently available patterns appear without opening NEI order mode first; left/middle click opens the order quantity page and right-click views recipes.
- Craftable view supports newer NEI `#description` search, including expanded descriptions once indexed. Items, liquids, and virtual outputs sharing an ID remain distinguished by type.

## 0.7.1

- Switched language, container placement, and UI material dropdowns in Settings to split textures: field button, expanded menu background, and collapsed/expanded indicators are drawn separately. Expanded option row height is `18 px` (`19 px` pitch), inset `4 px` horizontally inside the `112 px` field with full borders.
- Added the split dropdown field, item background, and arrow PNGs to `default`; updated `modernity_dark` to use the split `modernity_dark` dropdown textures and dark button faces supplied by NotEnoughItems.
- Updated screen manifests, runtime file lists, and layout regression tests to cover the split dropdown assets and crops.

## 0.7.0

- Terminal control sprites prefer the AE2 atlas, falling back to the Modernity GTNH atlas for controls with paired fallback crops when the primary image is unavailable.
- Added rule-based sorting to the left sort button when a compatible Inventory Rule Sorter is loaded. The direction arrow reverses rule order and persists across game restarts.
- Added a browse button when a compatible Not Enough Items (NEI) is detected, cycling *Stored / Craftable*, *Stored*, and *Craftable* with recipe outputs searchable and previewable in the main grid.
- Grouped fluid containers such as IV bags by liquid type in storage (ignoring volume differences, while separating distinct liquids, mixtures, and empty containers).
- Persisted selected sort mode across restarts; falls back to name sorting if rule sorting is temporarily unavailable and resumes once the dependency returns.

## 0.6.2

- Adapted to Inventory Rule Sorter 0.2.0. Storage groups participate in quantity sorting by visible instance count, and ammo, battery, fluid contents, and crafting-role rules read representative group items. Block rules can combine these conditions.

## 0.6.1

- The vanilla backpack ME Terminal button now switches between default and Modernity Dark bases according to the selected **Terminal material**.

## 0.6.0

- Added a purple-screen ME Terminal button to the right of the vanilla radial backpack's encumbrance area. Left-clicking opens the terminal, and closing returns to the vanilla backpack. Hidden while dragging items, opening containers, pausing, or trading; the hotkey still works.
- Uses the approved 4-state pixel atlas and follows the vanilla radial menu's scale and position. Custom material packs can override it with automatic fallback to `default`.

## 0.5.8

- Fixed bottom-border clipping on expanded settings dropdown options by completing bottom-edge pixels across all option states in default and dark packs while keeping `19 px` row pitch, inset gaps, and static selected outlines without altering hand-drawn PNGs.

## 0.5.7

- Updated dropdown field and expanded option states to the latest default/dark atlas frames (including the newly drawn `1 px` top edge), keeping inset gaps within `19 px` rows and static selected outlines.

## 0.5.6

- Restored inset gaps on settings dropdown buttons and expanded options so hover, pressed, and selected states reveal background seams again while static selected items keep normal fill with a selection outline.

## 0.5.5

- Changed static selected options in settings dropdowns to retain normal fill color with only the selection outline; hover, pressed feedback, and hit bounds remain unchanged.

## 0.5.4

- Fixed background seam gaps showing on hover/press for settings dropdown buttons and expanded options while keeping press depression feedback, original hit bounds, and updated hand-drawn textures.

## 0.5.3

- Updated field and option crop sizes for the latest default and dark dropdown atlases, preserving both pressed-state seams with pixel regression tests.

## 0.5.2

- Material pack dropdown names now come from localized `pack.json` entries; fixed open-state dropdown field cropping and distinguished both pressed states along the new atlas borders.
- Added the **Terminal material** dropdown in Settings for live switching between Default and Modernity Dark with persistence. Moved GUI assets into `resourcepacks/` with per-item fallback to default and automatic discovery via `pack.json` (no `index.json` needed). See the [Material Pack Authoring Guide](MATERIAL-PACK-STRUCTURE.md).

## 0.5.1

- Dropping an item onto another concrete item inside the terminal now prioritizes vanilla battery removal/installation and item combinations over automatic bag placement or slot moves. Fluid transfer dialogs and pinned-bar reordering keep prior behavior; multiplayer continues reusing Together sync.

## 0.5.0

- Fixed vanilla tooltip state release when the terminal closes; the terminal no longer borrows or mutates the vanilla tooltip Canvas, menu state, or raycast list while preserving custom terminal tooltips.
- Added drag reordering for items in the pinned bar; cross-page reordering switches to the item's page without moving underlying items.
- Client backpack fluid draining reuses Together's existing sync messages and preserves sync verification when the first pour empties the container; the host does not need UIT installed, only a compatible Together build.
- Moved the **Keep item after action** toggle in Settings to the left of its label with hover animations intact; the entire row remains clickable.
- During drags, the left action bar lists only currently valid buttons; entering confirmation keeps the chosen button in place.
- Restored the `21×26` pixel variant `vertical_buttons_bg_2.png` and added it to screen configuration and install manifests (pixel-tested reconstruction, not original PNG bytes).

## 0.4.48

- Drag highlight now checks only the dragged item's wearable type and `wearSlotId` match; matching slots show normal highlight even when the target limb is missing or unusable. Actual equip on release still enforces limb checks while keeping the red no-entry badge beneath the highlight.

## 0.4.47

- Static unavailable slots retain their red no-entry badge while hover and equippable drag highlights draw above it instead of being hidden.

## 0.4.46

- Dragging an item no longer paints every mismatched equipment slot with the no-entry badge; only slots statically unavailable due to missing limbs display the badge, while drags keep normal equippable highlights.

## 0.4.45

- Fixed unavailable-slot badge aspect ratio: preserves the red circle-slash proportions centered in the slot without stretching; shown on equipment slots when the target limb is missing or the dragged item cannot be equipped, hidden on empty/available slots.

## 0.4.44

- Restored unavailable-slot badge aspect ratio centered in the slot and extended equipment-slot unavailability checks based on limb state for corresponding wearables.

## 0.4.43

- Switched item tooltips to the same default IMGUI font and layout rules as NEI (13 pt title, 12 pt body, softer lavender text, NEI color tags and drop shadows), retaining inline vanilla icons, blue-gray background, and CUCoreLib data.

## 0.4.42

- Improved tooltip readability inspired by NEI: opaque blue-gray background, `1 px` dark text shadow, and adjusted font sizes, line spacing, padding, and word wrap while keeping vanilla parsing, CCL data, and icons.

## 0.4.41

- Expanded the unavailable-slot badge to fill the slot face after trimming transparent edges from `states.png` and hid the slot-number overlay without blocking interaction.

## 0.4.40

- Removed the black backing behind item tooltips, restoring the original blue-gray background with vanilla text parsing, icons, and expandable descriptions.

## 0.4.39

- Updated the unavailable-slot badge to use the unnumbered red no-entry glyph from `states.png` centered by non-transparent bounds.

## 0.4.38

- Rendered terminal item tooltips using vanilla descriptions and TextMesh Pro layout without rebuilding color/icon tags, retaining CUCoreLib details, weight/capacity/corrosion info, group hints, and terminal borders.

## 0.4.37

- Added a red no-entry badge on hand and main slots reported unusable by the game, hiding automatically when slots recover without changing interaction.

## 0.4.35

- Fixed fluid transfer dialog becoming unclickable after losing input focus. Clicking blank space finishes editing while keeping the input box, slider, and buttons immediately responsive; `Esc` or **Cancel** restores terminal clicks without passing the closing click through to inventory.

## 0.4.34

- Dragging two concrete liquid containers together now opens a fluid transfer dialog accepting integer mL input or a Modernity horizontal slider, committing via vanilla fluid handling and Together's finish hook.

## 0.4.33

- Migrated terminal resources to `assets/unknowninventoryterminal/` using `unknowninventoryterminal:textures/...` references across both the plugin and TexturePreviewer; legacy and unnamespaced paths are no longer accepted. PNGs and crops were unchanged.

## 0.4.32

- When the pinned bar has only one page, the storage scrollbar now starts at the top instead of reserving blank space for hidden pagination buttons; multi-page pinned bars (>6 items) retain pagination controls.

## 0.4.31

- Switched the **Keep item after action** toggle in Settings to the sliding switch sprites in the lower half of `checkbox.png` at native pixel ratios with hover states and full-row clicking.

## 0.4.30

- At the 3-row minimum terminal height, aligned the drag action bar (including lock/unlock) to the bottom panel edge using the hand-drawn seam texture without altering taller panels or the top toolbar.

## 0.4.29

- Dragging a concrete item outside the terminal window and releasing the vanilla drag key drops it onto the ground; dragging back inside does not drop it, and world containers beneath the cursor do not receive it.

## 0.4.28

- Tightened lock/unlock source crops to exclude stray transparent pixels so both icons share the same horizontal center without modifying the hand-drawn PNG.

## 0.4.27

- Added lock/unlock icons to the left drag action bar to toggle pinned state on release without moving the underlying item.
- When items are pinned, the first storage row switches to a hand-drawn pinned bar unaffected by search or sorting, with scroll and page controls beyond 6 items.

## 0.4.26

- Restored the uniform blue-gray background and border across search, toolbar, scrollbar, drag action, and item tooltips without altering scrollbar interaction or external game tooltips.

## 0.4.25

- Unified terminal style, search, use-item, and drain-container tooltips onto the topmost terminal tooltip layer with screen-edge clamping and toolbar-button styling.

## 0.4.24

- Fixed a seam gap between the lower action bar and the main panel by revealing the panel's `1 px` highlight edge at draw time without modifying PNGs.
- Added the **Keep item after action** setting (enabled by default) so usable items continue dragging while the drag key is held or allow repeated clicks on the button if released.

## 0.4.23

- Matched bottom drain/use buttons to top toolbar dimensions, padding, and slicing, and used fixed screen hit bounds for left-click confirmation and continuous draining.

## 0.4.22

- Consolidated **Empty container** and **Use item** onto the left vertical button bar without covering item cells: dropping prepares the action, holding left-click drains or clicking left-click uses, and moving away, right-clicking, or closing cancels.

## 0.4.21

- Fixed item tooltips being occluded by terminal buttons and the search bar by rendering tooltips above terminal controls without intercepting clicks or drags.

## 0.4.20

- Kept settings dropdown text single-line with room for arrows and borders, rendered disabled scrollbar thumbs at native colors, and added in-terminal drain/use drag actions preserving Together sync hooks.

## 0.4.19

- Added terminal-rendered item tooltips for storage cells, instance pickers, hands, and equipment using CUCoreLib definitions and live instance stats, marking stacked cells as showing one representative instance.

## 0.4.18

- Unified language and container-placement dropdowns onto the hand-drawn atlas with normal, disabled, hover, expanded, and selected states, inline 9-slice expansion, and clean headers.

## 0.4.17

- Turned Settings into a dedicated page hiding inventory and toolbar while open (with a top-right return button), switched language to atlas radio controls and container placement to an expandable dropdown, and restored scrollbar hover/tooltip hit testing.

## 0.4.16

- Drew settings buttons at native sprite dimensions with full-row click targets and 9-slice backgrounds, switched the left settings button to press-and-release toggling without click-through, and added missing settings textures to the install script.

## 0.4.15

- Set the settings panel background to `background.png`, updated settings buttons to `states.png` normal/focus/hover frames (`[145,65]`, `[163,65]`, `[181,65]`), and allowed clicking the left settings button again to close the panel.

## 0.4.14

- Updated the settings button icon to `states.png` (`[32,48,16,16]`), hooked up `background.png` and `checkbox.png`, and updated TexturePreviewer and asset validation accordingly.

## 0.4.13

- Added the left **Settings** button panel to switch terminal language and container placement rules directly while saving to existing BepInEx config keys and keeping the hotkey under **Settings → Input/Controls**.

## 0.4.12

- Fixed terminal cells stopping vanilla tooltips after reopening or Together sessions, moved the toggle hotkey to **Settings → Input/Controls**, and added component selection, X/Y offset, hover/focus simulation, and reset controls to TexturePreviewer.

## 0.4.11

- Fixed unresponsive terminal buttons by removing reliance on IMGUI repaint/control IDs and routing item-cell clicks through fixed hit surfaces to vanilla item controls.

## 0.4.10

- Restored the close button to the top-right corner without overlapping search or scrollbar, and centered toolbar icons by non-transparent pixel bounds across both the game and TexturePreviewer.

## 0.4.9

- Restored AE2's `12×15` enabled/disabled scrollbar thumbs, added 3-state left buttons with `1 px` hover depression and AE2 blue slot hover outlines, and synced TexturePreviewer to watch source textures directly.

## 0.4.8

- Added the AE2 terminal-style height button (*Small*, *Medium*, *Tall*, *Full height*, minimum 3 rows, persisted as `TerminalStyle`), switched board rendering to AE2's 5-slice composition (`header`, `firstRow`, `row`, `lastRow`, `bottom`), and placed left buttons on scalable `vertical_buttons_bg.png`.

## 0.4.7

- Rendered the full `terminal.png` board preserving transparency, drew buttons/icons/thumbs at native PNG dimensions aligned with updated `states.png`, and moved the return-to-groups button to the left toolbar.

## 0.4.6

- Removed the manual refresh button from the terminal sidebar while keeping open-time and automatic refresh unchanged.

## 0.4.5

- Migrated terminal assets to AE2-style `textures` and `screens` directories driven by terminal screen JSON; removed legacy tiled textures and `AE2_New` override loading.

## 0.4.4

- Unified AE2 terminal button styles and fixed button hover rendering.

## 0.4.3

- Fixed the terminal window to screen center and hid the vanilla inventory sidebar while open.
- Aggregated storage by item ID (removing the group-by-container toggle), added automatic JustUnknownCharacters pinyin search when installed, and exposed the public Terminal UI & Items API.

## 0.4.2

- Unified AE2 button styles with tooltips, removed the search clear button in favor of right-click clear, switched grouped cells to vanilla tooltips, added JSON language files (`English` / `简体中文`), and handed off held drags on close so the vanilla medical panel can be opened directly.

## 0.4.1

- Fixed Unity texture errors when initializing 6-column item buttons while keeping configured hotkeys, and grouped the four terminal settings at the top of **Settings → Game**.
