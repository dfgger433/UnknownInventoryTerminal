# Repository Description & Topics

**English** · [简体中文](../zh/DESCRIPTION.md) · [Documentation](README.md)

> Suggested copy for the GitHub repository **About** section and summary listings, aligned with **Unknown Inventory Terminal (UIT) 1.0.0**.

---

## 1. GitHub Repository "About" Description

### Standard (Recommended)
A native Unity inventory terminal mod for Casualties: Unknown. Features a searchable 6-column state-aware storage grid, direct drag-out, expanded wearable slots, fluid transfer dialog, quick actions, material packs, and optional NEI, Rule Sorter, JUC, and Together support.

### Compact (One-Line)
Native Unity inventory terminal for Casualties: Unknown with searchable state-aware stacking, direct drag-out, fluid transfer, pin bar, material packs, and optional NEI / Together support.

---

## 2. Suggested GitHub Topics

`casualties-unknown` `unity` `bepinex` `mod` `inventory-management` `inventory-terminal` `csharp` `cucorelib` `together`

---

## 3. 1.0.0 Highlights

- **Pure Native Unity Terminal:** Centered native Unity UI with zero WebUI dependencies, accessible via hotkey (default `F7`) or the vanilla backpack ME Terminal button.
- **State-Aware 6-Column Grid & Direct Drag-Out:** Groups identical items across all carried bags by full item state (durability, liquid contents/volume, ammo, battery, tags, container contents, etc.) and lets you drag one item straight out of a stacked cell without expanding first.
- **Large-Inventory Virtualization:** Reuses cached projections and binds visible rows only for smooth browsing with 2,000+ items.
- **Hands, Main Slots & Equipment Expansion:** Displays hands, main slots, and vanilla/CUCoreLib wearables with scrollable extra rows and unavailable-slot markers.
- **Containers, Fluids & Item Combinations:** Supports auto/manual bag placement, battery install/removal and vanilla combinations, an exact mL + slider fluid transfer dialog, and continuous left-bar draining.
- **Quick Actions, Pinned Bar & Material Packs:** Drag out to drop, left-bar use/drain with optional *Keep item after action*, reorderable pinned bar, and live-switchable material packs (`Default`, `Modernity Dark`, and custom packs).
- **Mod Ecosystem Integration:** Requires CUCoreLib; optionally integrates with Not Enough Items (NEI craftable browsing & ordering), Inventory Rule Sorter, Just Unknown Characters (pinyin search), and Casualties Together (client-side sync reuse).
