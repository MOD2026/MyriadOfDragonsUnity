# Kit rect QA 2026-10-16 (GUI-134)

Scope: every `plate_text_fields_*3dv1.json` (33 kits, 568 plates, 926 rects) against its `*_MANIFEST.json` and PNG alpha. Automated checks only; no rect was judged against the art except where noted. NOT RUN: no tests, no Unity.

## Checks
- rect is 4 numbers, inside 0..1, not inverted, not tiny (<6 px)
- plate has a PNG and a manifest entry; manifest files exist; manifest `slots` count equals the `slot_N`/`well_N` fields
- `icon_window` / `well_N` roughly square (0.8..1.25)
- no more than 35 percent of a text rect is transparent (rect hanging off the art), except windows/art holes
- rect does not cover the whole piece

## Result after fixes
All hard checks pass except the findings below (listed as left open).

## Fixed in this pass (icon_window made a true square, centre kept, side = shorter side)

| kit | plate | field | before | after |
|---|---|---|---|---|
| Cards3DV1 | Chip_Filter_Dot | icon_window | [0.38, 0.12, 0.62, 0.88] | [0.38, 0.2726, 0.62, 0.7274] |
| Cards3DV1 | Chip_Filter_Selected | icon_window | [0.38, 0.12, 0.62, 0.88] | [0.38, 0.252, 0.62, 0.748] |
| Cards3DV1 | Chip_Filter_Normal | icon_window | [0.38, 0.12, 0.62, 0.88] | [0.38, 0.261, 0.62, 0.739] |
| MailChat3DV1 | Row_Unread | icon_window | [0.02, 0.15, 0.13, 0.85] | [0.02, 0.2439, 0.13, 0.7561] |
| MailChat3DV1 | Row_Read | icon_window | [0.02, 0.15, 0.13, 0.85] | [0.02, 0.2465, 0.13, 0.7536] |
| MailChat3DV1 | Button_Delete_Disabled | icon_window | [0.04, 0.1, 0.33, 0.9] | [0.04, 0.1795, 0.33, 0.8205] |
| Tavern3DV1 | Row_Locked | icon_window | [0.012, 0.12, 0.075, 0.88] | [0.012, 0.2284, 0.075, 0.7716] |
| Tavern3DV1 | Card_Available | icon_window | [0.3924, 0.0253, 0.5972, 0.2228] | [0.3924, 0.0494, 0.5972, 0.1987] |

Measured (not just squared): **Shop3DV1 Buy_Pressed `label` = [0.1812, 0.3008, 0.8262, 0.7218]** and **Buy_Glow `label` = [0.2012, 0.3366, 0.805, 0.6865]**, from row/column luminance profiles of the inner flat gold panel (between the rim lines and the end-spike clusters), checked on `artifacts/gui133/*_overlay.png`.

## Open findings (left as is)

| sev | kit | plate | field | finding |
|---|---|---|---|---|
| W | Avatar3DV1 | Panel_Big | header | 43% of the rect is transparent (rect hangs off the art) |
| W | Cards3DV1 | Chip_Filter_Dot | dot | 43% of the rect is transparent (rect hangs off the art) |
| W | Cards3DV1 | Stat_Row | well_2 | icon/well not square: 427x103 px (aspect 4.15) |
| W | Cards3DV1 | Panel_Requirements | icon_window | icon/well not square: 294x59 px (aspect 4.98) |
| W | EmpireBuildingSheet3DV1 | Stack_Rows5 | level_icon_window | icon/well not square: 169x98 px (aspect 1.72) |
| E | EmpireBuildingSheet3DV1 | _note_CR167 | - | plate has fields but no PNG found (plate may be a full-plate/backdrop name) |
| W | LoginOnboarding3DV1 | Rule_Or | icon_window | icon/well not square: 224x107 px (aspect 2.09) |
| W | Shop3DV1 | Rewards_Row | icon_window | icon/well not square: 386x46 px (aspect 8.39) |

Notes on the open items:
- Wide `icon_window` on rows (Stat_Row well_2, Panel_Requirements, Rewards_Row, Rule_Or, Stack_Rows5 level_icon_window) are row-shaped by design; the name is misleading, not the geometry. Consumers should treat them as `content`.
- `Avatar3DV1 Panel_Big.header` and `Chip_Filter_Dot.dot` hang over the piece edge by design (header band / corner dot).
- `EmpireBuildingSheet3DV1 _note_CR167` is a note key in the fields file, not a plate.
- Not covered: whether each rect is on the right well. Only the rects from GUI-118/119/127..133 were visually re-checked.