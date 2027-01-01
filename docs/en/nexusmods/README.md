# NexusMods Publishing Copy (English)

**English** · [简体中文](../../zh/nexusmods/README.md) · [Documentation](../README.md)

This folder stores the English [NexusMods](https://www.nexusmods.com/) listing copy separately from GitHub repository docs ([DESCRIPTION.md](../DESCRIPTION.md), [RELEASE-0.5.0.md](../RELEASE-0.5.0.md)) so platform-specific formatting (such as BBCode) stays isolated. All copy is aligned with [README.md](../../../README.md), [CHANGELOG.md](../CHANGELOG.md), [COMPATIBILITY.md](../COMPATIBILITY.md), [LICENSE-AUDIT.md](../LICENSE-AUDIT.md), the [Default Pack Notice](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt), and the [Modernity Dark Pack Notice](../../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt).

## Files

| File | Purpose | NexusMods Field |
| --- | --- | --- |
| [short-description.txt](short-description.txt) | Single-line summary (<= 255 chars) | **Short description** |
| [description.bbcode.txt](description.bbcode.txt) | Complete English mod description in BBCode | **Description** (BBCode editor) |
| [description.md](description.md) | Readable Markdown mirror of the same description | Repository reading / Markdown editor |
| [permissions-and-credits.md](permissions-and-credits.md) | Permissions, credits, and Nexus permission matrix | **Permissions and credits** |
| [changelog-0.5.0.bbcode.txt](changelog-0.5.0.bbcode.txt) | Historical `0.5.0` BBCode changelog archive | **Changelog** (historical archive) |

## NexusMods Field Mapping

| Nexus Field | Recommended Value |
| --- | --- |
| Mod name | `Unknown Inventory Terminal` (abbreviated `UIT`) |
| Game | Casualties: Unknown (Steam App ID `4576490`) |
| Version | Match `<Version>` in [`src/Directory.Build.props`](../../../src/Directory.Build.props) (currently `1.0.0`) and the uploaded archive filename |
| Category | Suggested: **User Interface** (or **Miscellaneous** if unavailable) |
| Tags | `BepInEx`, `Inventory`, `User Interface`, `Utility`, `Client-side`, `Multiplayer (Together)` |
| Short description | [short-description.txt](short-description.txt) |
| Description | [description.bbcode.txt](description.bbcode.txt) |
| Dependencies | Required: BepInEx 5.4.x (x64), CUCoreLib 1.1+; Optional: Casualties Together, Just Unknown Characters, Not Enough Items (NEI), Inventory Rule Sorter |
| Permissions and credits | [permissions-and-credits.md](permissions-and-credits.md) |
| Changelog | Pull current release notes from [CHANGELOG.md](../CHANGELOG.md); `0.5.0` archive in [changelog-0.5.0.bbcode.txt](changelog-0.5.0.bbcode.txt) |

## BBCode Conventions

`description.bbcode.txt` and `changelog-0.5.0.bbcode.txt` use only the Nexus-supported BBCode subset: `[b]`, `[i]`, `[list]`/`[*]`, `[url=]`, `[center]`, `[line]`, and `[size=2]`–`[size=5]`. Tables, Markdown headings, and inline HTML are avoided. Always preview list indentation and blank lines in the Nexus editor before publishing.

## Pre-Upload Checklist (Important)

1. **Do not upload the full archive before artwork rights are cleared.** As documented in the [License Audit](../LICENSE-AUDIT.md#pre-release-checklist) and [Default Pack Notice](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L85-L90), redistribution rights for the CreativeCore base textures used by the fluid slider/rail are unconfirmed—even for free distribution. Modernity Dark assets and the fallback `modernity_gtnh_states.png` atlas are also unconfirmed for public redistribution.
2. **Keep code and artwork licenses separate.** First-party code is `GPL-3.0-only`; AE2 artwork is `CC BY-NC-SA 3.0`; the default pack's Modernity fluid textures are recorded as `CC BY-NC-SA 4.0`. Do not override texture licenses with the GPL, and keep `LICENSE`, `LGPL-3.0.txt`, and `NOTICE.txt` inside the archive.
3. **Keep versions consistent.** The uploaded ZIP filename, NexusMods page version, and `<Version>` in `src/Directory.Build.props` must match.
4. **Language setting.** The mod includes English and Simplified Chinese UI; select **English** as the Nexus page language and optionally include the Chinese description from [`docs/zh/nexusmods/`](../../zh/nexusmods/README.md).
5. **Screenshots.** This folder contains no screenshots. Capture fresh in-game screenshots from the current build rather than uploading raw source texture sheets.

## Promotional Artwork (Local Drafts)

Local drafts in `artwork/nexusmods/` (1300×372 header and 1920×1080 hero image) were built from an offline UI preview (`TestResults/terminal-namespace-preview.png`) and are explicitly labeled as non-gameplay mockups. Capture actual in-game screenshots before public upload and verify Nexus crop previews. Those drafts reuse Applied Energistics 2 GUI artwork (Ridanisaurus Rid, AlgorithmX2 et al., CC BY-NC-SA 3.0); if distributed publicly, include attribution and share adaptations under CC BY-NC-SA 3.0 (non-commercial).

## Maintenance

- Whenever mod features change, update [`README.md`](../../../README.md) and [`docs/CHANGELOG.md`](../../CHANGELOG.md) first, then sync both English and Chinese `nexusmods/` copies.
- Store publishing copy only—never place DLLs, textures, saves, or game files here.
