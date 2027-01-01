# NexusMods Permissions and Credits

**English** · [简体中文](../../zh/nexusmods/permissions-and-credits.md) · [NexusMods Guide](README.md)

> Ready-to-paste text and permission mapping for the NexusMods **Permissions and credits** section, grounded in [LICENSE-AUDIT.md](../LICENSE-AUDIT.md), the [Default Pack Notice](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt), the [Modernity Dark Pack Notice](../../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt), and [README.md](../../../README.md#credits). No rights beyond those documents are claimed.

## Copy-Paste Block

```text
Permissions

Code: my own code is licensed GNU GPL v3.0 only. You may reuse, modify and redistribute it under the GPL terms, including providing the corresponding source for any binary distribution.
Textures: the GUI artwork is NOT covered by the GPL. Applied Energistics 2 textures and Modernity Dark artwork are recorded under CC BY-NC-SA 3.0 (Ridanisaurus Rid, AlgorithmX2 et al.); the default pack's Modernity-GTNH-UI / CreativeCore fluid slider art is recorded as CC BY-NC-SA 4.0 (CreativeCore base-art redistribution rights remain unconfirmed). Non-commercial, attribution and ShareAlike conditions apply. Do not reupload the texture files as your own asset, and do not sell them.
Redistribution of the full archive: please do not mirror the package on other sites; link to this page instead. Ask first if you need to bundle it.
Modpacks: contact me before including it.

Credits

- Applied Energistics 2 — GUI textures and terminal layout reference. Ridanisaurus Rid, AlgorithmX2 et al. CC BY-NC-SA 3.0. https://github.com/AppliedEnergistics/Applied-Energistics-2
- Modernity-GTNH-UI — fluid slider and rail art. Ranzu, WanQueen and contributors; CreativeCore originals by N247S. Recorded as CC BY-NC-SA 4.0. https://github.com/ModernityGTNH/Modernity-GTNH-UI
- Modernity-GTNH-Dark-UI — dark palette/surface references. https://github.com/ModernityGTNH/Modernity-GTNH-Dark-UI
- CreativeCore — original SliderRail.png / Slider.png. N247S. https://github.com/GTNH-Museum/CreativeCore
- NeoForge documentation — namespace/directory convention reference only. No Minecraft or NeoForge runtime is required.
- Casualties: Unknown — vanilla item interface. Unity, BepInEx, HarmonyX, CUCoreLib, Json.NET, TextMesh Pro — runtime dependencies, not bundled.
- Together — optional multiplayer compatibility. Just Unknown Characters — optional pinyin search. Not Enough Items (NEI) — optional craftable browsing/ordering. Inventory Rule Sorter — optional rule sorting. Unknown Enough Items — input-gating reference only.
- AI-assisted tooling was used during development; it is not an in-game feature.
```

## Nexus Permission Matrix

| Nexus Permission Field | Suggested Setting | Basis |
| --- | --- | --- |
| Upload to other sites | Not allowed; link back to this page only | Full archive cannot be publicly redistributed until artwork blockers are cleared; code alone may be redistributed under GPLv3 with corresponding source. |
| Modify and release | Code: allowed under GPLv3 with modified source; Textures: adaptations allowed under CC BY-NC-SA with attribution, change notes, and ShareAlike | [LICENSE-AUDIT](../LICENSE-AUDIT.md#license-boundary-between-code-and-textures), [Default NOTICE](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L48-L51) |
| Use assets | Do not reuse texture files as your own; adaptations must comply with BY-NC-SA | [Default NOTICE](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L23-L51) |
| Sell | Not allowed for the full archive or textures; GPLv3 permits commercial code use, but artwork NC terms restrict the bundle | [LICENSE-AUDIT](../LICENSE-AUDIT.md#license-boundary-between-code-and-textures), [Default NOTICE](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L1-L6) |
| Include in modpacks | Ask first; any modpack carrying the textures is bound by NC-SA | Same as above |
| Convert to other games | Code only under GPLv3; textures cannot be bundled unless NC-SA conditions are satisfied | Same as above |

## Pre-Upload Blockers

As recorded in the [License Audit](../LICENSE-AUDIT.md#pre-release-checklist) and [Default Pack Notice](../../../resourcepacks/default/assets/unknowninventoryterminal/NOTICE.txt#L85-L90), redistribution rights for the CreativeCore base artwork used by the fluid slider rail and thumb are unconfirmed—even for free public distribution. **Do not upload a texture-bearing full archive before obtaining covering authorization or replacing those textures with original art.** The [Modernity Dark Pack Notice](../../../resourcepacks/modernity_dark/assets/unknowninventoryterminal/NOTICE.txt) and fallback `modernity_gtnh_states.png` atlas also remain unconfirmed for public redistribution. If publishing early, release only the cleared code and explicitly state that textures are excluded.

## Attribution Summary (Aligned with Bundled NOTICE Files)

| Material | Rights Holder / Source | License |
| --- | --- | --- |
| AE2 unmodified & adapted GUI textures (8 unmodified PNGs, terminal board, states atlas, settings background, button-bar variants, dropdown atlas, backpack button atlas) | Ridanisaurus Rid, AlgorithmX2 et al., [Applied Energistics 2](https://github.com/AppliedEnergistics/Applied-Energistics-2) | CC BY-NC-SA 3.0 |
| Fluid slider rail & thumb | Ranzu, WanQueen et al., [Modernity-GTNH-UI](https://github.com/ModernityGTNH/Modernity-GTNH-UI); originals by N247S in [CreativeCore](https://github.com/GTNH-Museum/CreativeCore) | Modernity revision recorded as CC BY-NC-SA 4.0; CreativeCore base-art rights unconfirmed |
| Dark-pack surface references | [Modernity-GTNH-Dark-UI](https://github.com/ModernityGTNH/Modernity-GTNH-Dark-UI) | Upstream README says 3.0 while LICENSE.txt is 4.0; rights unconfirmed |
| Namespace & directory naming convention | [NeoForge docs](https://docs.neoforged.net/docs/1.21.1/misc/resourcelocation/) | Reference only |
| Input-gating reference | Aakber, [Unknown Enough Items](https://github.com/MAakber/Unknown-Enough-Items) | MIT; no DLL referenced |
| Runtime & optional dependencies | Casualties: Unknown, Unity, BepInEx, HarmonyX, CUCoreLib, Json.NET, TextMesh Pro; optional Together, Just Unknown Characters, NEI, Inventory Rule Sorter | Respective licenses; none bundled |

## Notes

- This document does not alter any upstream license or grant third-party rights; configure NexusMods permission checkboxes according to the table above.
- AI-assisted tooling was used during development (disclosure of development workflow, not an in-game feature).
