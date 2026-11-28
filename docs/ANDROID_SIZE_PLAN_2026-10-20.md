# Android size plan — 2026-10-20

## Measurement

The current integration-tree measure run completed with the splash disabled and restored in
`AndroidReleaseBuild`.

| Item | Value |
|---|---:|
| BuildReport `summary.totalSize` | 1,560,333,708 bytes |
| On-disk AAB | 386,656,867 bytes |
| Base-module budget | 200 MB |
| Status | NOT VERIFIED for store release; measurement only |

The BuildReport total and the compressed AAB file size are different measures; both are recorded
to avoid treating the former as the Play base-module size.

## Resources totals from the verified asset list

| Top-level folder | Approx. MiB |
|---|---:|
| UI | 376.1 |
| CardArt | 24.8 |
| Cinematics | 8.3 |
| Audio | 2.3 |
| VFX | 1.9 |
| Fonts | 1.5 |
| Localization | 0.3 |
| Config | 0.1 |

These are source-asset-list sums from `artifacts/cc13_measure_int.log`, not a replacement for a
Play Console base-module report.

## Proposed plan (no visible-art cuts applied)

| Priority | Candidate | Proposed treatment | Screen impact / owner decision |
|---:|---|---|---|
| 1 | Unused or duplicate UI kits under `Assets/Resources/UI` | Prove with code/resource-load search, then remove only unreferenced folders | No impact only after proof; CC13/owner approval required |
| 2 | Large legacy Empire terrain and other non-hero backdrops | Move to Play Asset Delivery or remove only if no live loader references it | Empire/map presentation impact; owner decision required |
| 3 | Chapter/story backdrops and cinematics | Put chapter-specific content in an on-demand or fast-follow asset pack | Story/campaign screens unavailable until the pack is installed |
| 4 | CardArt not used by the beta slice | Move to a fast-follow pack after catalog usage is proven | Collection/deck screens may show unavailable art until installed |
| 5 | UI compression/import policy | Measure 6x6/8x8 changes on a scratch copy and compare hero kits separately | Possible edge softness; owner visual approval required |

## Play Asset Delivery fallback

If the base remains over budget after proven unused-content removal and approved compression:

- **Install-time pack:** mandatory beta shell, Home/Empire hero kits, core Battle/Lineup kits,
  shared fonts and required startup assets.
- **Fast-follow pack:** Chapter 1 campaign maps, stage art and the first story backdrop set.
- **On-demand packs:** later chapter backdrops/cinematics, non-beta Empire terrain variants,
  optional CardArt families and large expedition/event presentation kits.

The exact folders must be finalized from the generated BuildReport and runtime load graph before
moving them. No art was deleted or moved in this task.

## Pending

FR-109 is not verified: `com.unity.mobile.notifications` has not been added, compiled, or included
in a successful release AAB. The Unity 6000.0 documentation lists 2.4.2, while Unity 6000.5
release notes reference 2.4.3; the package version still requires validation in this project before
 any patch is offered.

## FR-148 controlled measurement

The baseline AAB file length was 368,124,978 bytes. The BuildReport does not expose compressed
bytes per individual asset; the asset list below is therefore the report's uncompressed asset
size, and is not substituted for AAB file length. The controlled proof forced the existing
Android texture override to ASTC 8x8, imported the affected PNGs, and produced the following
on-disk result:

| Build | AAB file length |
|---|---:|
| Baseline | 368,124,978 bytes |
| FR-148 ASTC 8x8 proof | 366,470,271 bytes |
| Delta | -1,654,707 bytes |

The Unity log records TextureImporter imports for the five Campaign Level2 masters and the
build success marker. The temporary override was restored after the build; no importer policy
change is committed by this proof.

### Largest 25 report assets (uncompressed)

| Asset | MiB |
|---|---:|
| UI/Empire/Terrain/Empire_Terrain_Approved_5760x3240.png | 7.9 |
| Fonts/NotoSansKR-Regular.otf | 4.4 |
| Fonts/NotoSansJP-Regular.otf | 4.3 |
| Built-in Splash Screen Unity Logo | 2.7 |
| UI/Borders/middle border.png | 1.7 |
| UI/Effects/An7b/found_item_sheet.png | 1.7 |
| UI/Effects/An7b/reveal_rare_sheet.png | 1.5 |
| Audio/UI/HOME_THEME_90s_loop.wav | 1.5 |
| UI/Effects/An7b/upgrade_dust_sheet.png | 1.5 |
| UI/Effects/An7b/reveal_legendary_sheet.png | 1.4 |
| UI/Effects/An7b/snow_sheet.png | 1.4 |
| UI/Empire/Fx/Fx_sparks_embers.png | 1.4 |
| UI/Effects/An12/bld_completion_flash_sheet.png | 1.4 |
| UI/Effects/An7b/tap_ripple_sheet.png | 1.4 |
| UI/Effects/An7b/levelup_pillar_sheet.png | 1.3 |
| UI/Effects/An7b/reveal_common_sheet.png | 1.3 |
| UI/Effects/An7b/falling_leaves_sheet.png | 1.3 |
| UI/Effects/An7b/water_shimmer_sheet.png | 1.2 |
| UI/Effects/An7b/crystal_glow_sheet.png | 1.2 |
| UI/Borders/battle_page_frame.png | 1.2 |
| UI/Empire/Fx/waterfall_flow_sheet.png | 1.2 |
| UI/Effects/An12/bld_scaffold_glow_sheet.png | 1.2 |
| Audio/Music/Battle_Theme.wav | 1.2 |
| UI/Effects/An7b/rain_light_sheet.png | 1.2 |
| UI/Effects/An7b/defeat_ash_sheet.png | 1.2 |

### BuildReport category totals

| Type/category | Uncompressed |
|---|---:|
| Texture2D / Textures | 449.4 MiB |
| AudioClip / Sounds | 4.9 MiB |
| VideoClip | Not separately reported |
| Meshes | 0.0 MiB |
| Other Assets | 23.9 MiB |

Top-level Resources totals from the asset list are approximately UI 376.1 MiB, CardArt 24.8
MiB, Cinematics 8.3 MiB, Audio 2.3 MiB, VFX 1.9 MiB, Fonts 1.5 MiB, Localization 0.3 MiB,
and Config 0.1 MiB. These are uncompressed report-list sums.

### Asset-pack finding and recommendation

The measure log has no UnityDataAssetPack/asset-pack output and the AAB contains no additional
asset pack. Resources content is therefore in the base module for this build. The cheapest
verified lever in this task is the ASTC override, but it saved only 1,654,707 AAB bytes in the
controlled proof. The remaining gap to the 200 MB base limit is 158,409,778 bytes from the
baseline file length, so texture policy alone is insufficient. The lowest-risk route is to prove
and remove only CANDIDATE rows in `artifacts/unused_resources_scan.csv` (no removals were made
here), then move chapter/story backdrops, optional Empire terrain, effects and unused CardArt
into Addressables/PAD; those groups require an explicit loader migration because Resources stays
in the base module.
