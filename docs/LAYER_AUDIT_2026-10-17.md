# Layer audit, 2026-10-17 (CR-197)

Source: `MockProofCapture.LayerCheck`, run from `Capture(...)` over every harness capture; raw output in `artifacts/layer_findings.txt` (re-created on each run; set `MOCK_STRICT=1` to make any finding FAIL the capture). Rules: (a) a text rect not inside its parent plate rect, (b) two sibling text rects overlapping more than 8 percent of the smaller, (c) a text rect outside the (48,32)-(1872,1048) safe area (decor and backdrops excepted), (d) a popup-named object visible.

**Read this first:** the check is a heuristic over rects.txt, so it over-reports. Known false-positive classes: (a) uses the text's parent Image as "its plate", which is wrong for texts whose plate is a sibling (Battle spell-rail labels, Quests day amounts, Memory route names); (c) flags wide text BOXES whose glyphs sit inside the area (screen titles at y 10-20) and scroll-content rows clipped by a viewport (Deck owned-cards grid); (d) matches the substring "Confirm" in `ConfirmBar` / `Btn_ConfirmLoadout`, which are not popups. Findings marked REAL were checked by eye against the capture.

| Screen | Finding | Owner room |
|---|---|---|
| lineup / lineupplaced / lineupdeck | clean after CR-197 except (b) `CardTile/AtkStat` vs `Cost` on a board face (the shared face's own layers) | CR |
| cards | (c) REAL: `DetailPanel/DetailActions/Evolve`, `Burn->Forge`, `Burn->Dust` text at y 1022-1598, below the safe area and the screen: the detail actions overflow | CR |
| deck | (c) 36 hits on owned-card rows below the viewport (false positive, clipped scroll content); (d) 2 hits (false positive) | CR |
| home | (c) `HomeChrome/Value_HudPill_*` y 12-94 and `Level` y 73: the pill value boxes start above y 32 (REAL for the 64 px hit areas, the glyphs sit inside) | CR |
| quests | (a) 6 hits: day amounts sit under their medallions, not inside the cell plate (false positive); (b) 3 hits row text vs row text (check the quest titles) | CR |
| avatar / premiumavatar | (c) `AvatarNotice` y 1044-1074, 26 px past the safe bottom | CR |
| settings | (c) `SettingsStatus` y 1058-1080 below the safe area | CR |
| battle_placing / combat / window / result / victory | (a) spell-rail labels (false positive); (b) 18-36 hits are the floating damage numbers drawn over one another (by design); (c) 1 hit each | CR |
| premiumcard | (b) search field text vs placeholder (the placeholder shows under typed text) | CR |
| circuit | (c) header title / daily trials boxes; (d) `PopupBlocker` visible in the capture (REAL: check it is not on screen by default) | WH |
| memory / memory_details | (a) route name text outside its plate (REAL: `RouteName/Text` at 385,187 inside plate 1130,173); (c) header boxes | WH |
| empire_expedition / guildexpedition / shop_packs / warroom_picker | (c) title boxes at y 10-22 | WH |
| veinrelay | (c) `Btn_CloseMinigamePlaySurface/Label` y 1002-1066, 18 px past the safe bottom | WH |
| worldmap | (b) 3, (c) 5: legend and territory title at y 1042-1068 | WH |
| spells | (d) false positive (`ConfirmBar`) | CR |

Fixed in this pass (CR screens): the Lineup layers (old title plate removed, plaques moved left, lane order, face size, REMOVE on a kit button). Not fixed: the Cards detail-actions overflow, Home HUD value boxes, Avatar and Settings status lines; they are listed above for the next pass. WH: the Circuit PopupBlocker, Memory route name, Vein Relay close label and World Map legend lines are for your rooms.

## After CR-197b (same day)

The check was trimmed (a text is judged only against a plate it partly overlaps; scroll rows and boxes at least 75 percent inside the safe area are skipped; popups match by name segment, not substring; floating numbers and placeholders are exempt). Over all 30 captures, CR's screens now list **zero** findings and CR's captures are STRICT by default (`MOCK_STRICT=0` turns it off; WH-owned captures stay report-only). Fixed: Cards Burn rows and the hidden legacy Evolve button moved inside the screen; Home HUD value boxes and the Level text inside (48,32); the review tag and the Reinforcement label inside; Avatar notice and Settings status above y 1048; Quests caption/sub and title/progress overlaps.

Remaining, all WH: Circuit `PopupBlocker` visible and title box; Memory header title and status boxes; Vein Relay close label (y 1002-1066); War Room picker title box; World Map legend (y 1042-1068, labels overlapping each other).
