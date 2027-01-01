# Development & Release Guide

**English** · [简体中文](../zh/DEVELOPMENT.md) · [Documentation](README.md)

This guide covers the repository source layout, local build/test/package scripts, semantic versioning rules, and the GitHub Actions automated release pipeline.

## Source Layout

Source files are organized by functional area; physical directory organization does not change existing C# namespaces or assembly boundaries:

- [`src/UnknownInventoryTerminal.Core/Domain/`](../../src/UnknownInventoryTerminal.Core/Domain/): Unity-independent inventory projection, search registry, and container data models (`netstandard2.1`).
- [`src/UnknownInventoryTerminal/Api/`](../../src/UnknownInventoryTerminal/Api/): Public `TerminalApi` and `TerminalItemsApi` entry points.
- [`src/UnknownInventoryTerminal/Presentation/`](../../src/UnknownInventoryTerminal/Presentation/): Layout calculations, interaction state machines, texture pack / screen style schemas, equipment slot logic, and localization.
- [`src/UnknownInventoryTerminal/UI/`](../../src/UnknownInventoryTerminal/UI/): Native Unity terminal window, settings controls, input shield, item tooltips, and modal dialogs.
- [`src/UnknownInventoryTerminal/Integration/`](../../src/UnknownInventoryTerminal/Integration/): Game Harmony patches, BepInEx/CUCoreLib settings bindings, and optional integrations (JUC, NEI, Inventory Rule Sorter, Together).

## Local Build, Test, Install & Packaging

Prerequisites: [.NET 10 SDK](https://dotnet.microsoft.com/) (used by test projects), local *Casualties: Unknown* Managed DLLs, BepInEx 5, and `BepInEx/plugins/CUCoreLib.dll`. Node.js/npm is not required.

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Casualties Unknown'

# Build Release plugin + Core, copy GUI assets, run unit tests and InputShieldHarness
.\scripts\Build.ps1 -GameRoot $game

# Install runtime files into BepInEx/plugins/UnknownInventoryTerminal (close the game first)
.\scripts\Install.ps1 -GameRoot $game

# Build a standalone local runtime ZIP at dist/UnknownInventoryTerminal-<Version>.zip
.\scripts\Package.ps1 -GameRoot $game
```

- [`scripts/Build.ps1`](../../scripts/Build.ps1) compiles the plugin in `Release`, runs [`UnknownInventoryTerminal.Tests`](CORE-TESTS.md), and executes `InputShieldHarness`.
- [`scripts/Install.ps1`](../../scripts/Install.ps1) copies only the allowlisted runtime files defined in [`scripts/RuntimeFiles.props`](../../scripts/RuntimeFiles.props) and [`scripts/RuntimeFiles.ps1`](../../scripts/RuntimeFiles.ps1). Existing PNGs and extra language JSON files in the destination are preserved.
- [`scripts/Package.ps1`](../../scripts/Package.ps1) runs an isolated Release build and packs `dist/UnknownInventoryTerminal-<Version>.zip` without installing or running tests.

## Semantic Versioning & Release Channels

Starting from `1.0.0`, the project uses three-part semantic versions (`x.y.z`) and separates **development Pre-releases (`-dev`)** from **stable `Latest` Releases**:

1. **Major (`x`)**: Only changed upon explicit operator request.
2. **Minor (`y`)**: Incremented for major changes (new features, major system/UI changes); reset `z` to `0`.
3. **Patch (`z`)**: Incremented for small changes (bug fixes, texture tweaks, minor refinements).
4. **Docs-only / repeated test builds**: Do not bump the version, tag, or trigger a Release.
5. **Routine development Pre-releases (`-dev`)**: Routine automated releases use a `-dev` suffix (`x.y.(z+1)-dev` for small changes, `x.(y+1).0-dev` for major changes, then `-dev.2`, `-dev.3`, etc. within the same cycle) and publish as public **Pre-releases** (`prerelease=true`, `draft=false`, `make_latest=false`).
6. **Stable `Latest` Releases**: Published without `-dev` (`prerelease=false`, `draft=false`, `make_latest=true`) only when explicitly requested, consolidating all changes since the previous `Latest` into a single `x.y.z` version and a single `## x.y.z` changelog section.
7. **Single version source**: Update `<Version>` in [`src/Directory.Build.props`](../../src/Directory.Build.props) (Core, plugin assemblies, and load logs read from it; the build automatically strips `-dev` from BepInEx 5 `[BepInPlugin]` metadata for `System.Version` compatibility), add the matching `## <Version>` entry to [`docs/CHANGELOG.md`](../CHANGELOG.md), and keep README version headers in sync.

## GitHub Actions Automated Release

The [Release workflow](../../.github/workflows/release.yml) protects stable releases while automating `-dev` pre-releases:

1. **Automatic `-dev` pre-release:** Push a `-dev` `<Version>` change to `master`, push a `v*.*.*-dev*` tag, or run `Release` manually via `workflow_dispatch`.
2. **Explicit stable `Latest` release:** Pushing a non-`-dev` `x.y.z` version to `master` does **not** automatically publish a stable Release. A stable Release runs only when pushing a `v<x.y.z>` tag or triggering `workflow_dispatch` with `publish_stable=true` explicitly enabled.

When publishing runs, the workflow executes [`tests/PublishGitHubRelease.Tests.ps1`](../../tests/PublishGitHubRelease.Tests.ps1), [`scripts/Build.ps1`](../../scripts/Build.ps1), [`scripts/Package.ps1`](../../scripts/Package.ps1), and [`scripts/Publish-GitHubRelease.ps1`](../../scripts/Publish-GitHubRelease.ps1) with `GITHUB_TOKEN` (`contents: write`):

- **Tag:** `v<Version>`
- **Release title:** `Unknown Inventory Terminal v<Version>`
- **Release notes:** Extracted from the matching `## <Version>` section in [`docs/CHANGELOG.md`](../CHANGELOG.md)
- **Asset:** `dist/UnknownInventoryTerminal-<Version>.zip` (re-runs update notes and asset in place)

Because plugin compilation requires local *Casualties: Unknown* game assemblies, BepInEx 5, and `CUCoreLib.dll` (not present on GitHub-hosted runners), the publish job defaults to `[self-hosted, windows, x64]`:

- **Runner labels:** Register an x64 Windows self-hosted runner with the game dependencies, PowerShell 7, and .NET SDK installed. To use custom runner labels, set the repository Actions variable `UIT_RUNNER_LABELS` to a JSON array (for example, `["self-hosted","windows","x64","uit-release"]`).
- **Game directory:** Configure `UIT_GAME_ROOT` as a repository Actions variable or runner environment variable (for example, `D:\SteamLibrary\steamapps\common\Casualties Unknown`). If unset, the publisher script checks parent directories of the workspace and local Steam library paths.
- **Offline preflight check:** Run `./scripts/Build.ps1`, `./tests/PublishGitHubRelease.Tests.ps1`, `./scripts/Package.ps1`, and `pwsh -File .\scripts\Publish-GitHubRelease.ps1 -PrepareOnly` locally to validate metadata, channel flags (`prerelease` / `make_latest`), and the `dist` ZIP before pushing. Before any public distribution, review the [Third-Party License Audit & Release Checklist](LICENSE-AUDIT.md).
