# Corrected texture size estimate

Source set: 3,663 image entries from `artifacts/cc13_measure_int.log`; folders not in that used-asset list are excluded as not packed by the measured build. Android maxTextureSize and textureFormat were read from each `.meta`; mip multiplier 1.33.

## Totals

- Modeled current-format/6x6 total: **780.20 MiB**
- Modeled ASTC 8x8 total: **459.63 MiB**
- BuildReport calibration: **449.4 MiB**
- Tolerance: 381.99–516.81 MiB
- Result: **outside tolerance; no savings claim published**.

The remaining gap is modeled compressed block storage versus Unity BuildReport Texture2D uncompressed/category accounting; the report does not expose per-asset packed bytes.

## Ten largest modeled discrepancies/cost drivers

| Asset | Model MB | Android max | Format |
|---|---:|---:|---:|
| `UI/Borders/battle_page_frame.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX36_CH1_01_VolcanicRidge_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX40_CH1_02_StrongholdGate_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX49_CH1_03_WhisperingGrove_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX51_CH1_04_IronQuarry_WolfsbanePass_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX52_CH1_05_SunkenAqueduct_ObsidianWatchtower_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Campaign/Level2/UX53_CH1_06_EmberHollow_BoiotiaGate_Master_3840x2160.png` | 3.17 | 2048 | 50 |
| `UI/Standees/Anim/Standee_Anim_idle_warrior.png` | 3.17 | 2048 | 50 |
| `UI/Standees/Anim/Standee_Anim_idle_archer_elf.png` | 2.37 | 2048 | 50 |
| `UI/Effects/An12/bld_completion_flash_sheet.png` | 2.37 | 2048 | 50 |

Excluded: Resources files absent from the measured used-asset list, including editor/test-only content and any runtime-unloaded CardArt entries; exact folder exclusions are represented by the absence of their paths in the source list.

Per-file data: `artifacts/texture_size_estimate.csv`.
