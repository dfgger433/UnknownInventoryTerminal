# Automated Core Tests

**English** · [简体中文](../zh/CORE-TESTS.md) · [Documentation](README.md)

The main test project lives at [`tests/UnknownInventoryTerminal.Tests`](../../tests/UnknownInventoryTerminal.Tests/UnknownInventoryTerminal.Tests.csproj), targets `.NET 10`, and tests the `netstandard2.1` [`UnknownInventoryTerminal.Core`](../../src/UnknownInventoryTerminal.Core/UnknownInventoryTerminal.Core.csproj) library alongside linked presentation, interaction, style, localization, and bridge files. It uses **MSTest** and **Fluent Assertions** (`8.6.0`, non-commercial community license—see [License Audit](LICENSE-AUDIT.md)); no Moq dependency is used because Core extension points are exercised directly with real delegates.

## Test Coverage

- **Inventory projection & state stacking:** Duplicate instance-key deduplication, retention of all original `InventoryEntry` / native item references in grouped rows, state-aware stacking (`ItemStateSnapshot` / `LiquidContentsSnapshot`), container-key grouping for identically named bags, case-sensitive type IDs, and large-inventory caching/virtualization (`LargeInventoryTests`).
- **Search & external matchers:** Filtering before grouping, null/whitespace queries, case-insensitive matching, multi-term AND / `|` OR / `*` ID-only queries, plus external matcher registration, disposal, exception isolation, and automatic disable-on-failure.
- **UI layout, controls & tooltips:** Six-column terminal layout, equipment row expansion, unavailable-slot badges, pinned bar ordering/paging, drag gestures, fluid transfer amount clamping, drop rules, backpack button gestures, settings popup/row layout, and tooltip text/layout formatting.
- **Screen JSON & texture packs:** Named regions and PNG crop bounds in [`terminal.json`](../../resourcepacks/default/assets/unknowninventoryterminal/screens/terminals/terminal.json), invalid JSON/path/9-slice border handling, `pack.json`-based texture pack discovery, localized display names with English/ID fallback, invalid pack warnings, and default/dark dropdown edge pixel checks.
- **Optional bridges:** NEI bridge and pattern-press state machine (`NeiBridgeTests`, `PatternPressTests`, `BrowseProjectionTests`) and Inventory Rule Sorter sorting (`InventoryRuleSorterBridgeTests`, `TerminalSortModeTests`).
- **Companion harnesses:**
  - [`tests/InputShieldHarness`](../../tests/InputShieldHarness/): Verifies input-shield lifecycle behavior (run automatically by `scripts/Build.ps1`).
  - [`tests/InventoryBenchmark`](../../tests/InventoryBenchmark/): Benchmarks inventory projection pipelines at 2k, 5k, and 10k items.
  - [`tests/TexturePreviewerHarness`](../../tests/TexturePreviewerHarness/): Offline preview harness for dropdown and UI texture rendering.
  - [`tests/PublishGitHubRelease.Tests.ps1`](../../tests/PublishGitHubRelease.Tests.ps1): Pester/PowerShell self-tests for the GitHub Release publisher script.

## Running Tests

From the repository root:

```powershell
# Run the MSTest suite directly
dotnet test .\tests\UnknownInventoryTerminal.Tests\UnknownInventoryTerminal.Tests.csproj

# Run full Release plugin build + MSTest suite + InputShieldHarness
.\scripts\Build.ps1 -GameRoot 'D:\SteamLibrary\steamapps\common\Casualties Unknown'
```

These tests validate PNG dimensions, crop bounds, dark-board geometry, and pure C# logic, but do **not** replace in-game Unity rendering and multiplayer acceptance testing. `UnknownInventoryTerminal.Core` continues targeting `netstandard2.1`.
