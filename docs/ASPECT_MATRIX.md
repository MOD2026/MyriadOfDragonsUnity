# Aspect matrix: Windows capture at six window shapes

Purpose: find layout breaks (cut, off-screen or stretched UI) at the shapes real phones have, before the device test. **The run waits for CR-489.** This page is the plan and the route list; nothing has been captured yet.

## What this can and cannot prove

- It shows how the 1920x1080-designed UI scales and anchors at other window shapes: stretched art, text or buttons pushed off an edge, elements that overlap when the width changes.
- It cannot show a phone's notch or cut-out: on Windows the game's safe area equals the whole window (`Screen.safeArea`), so the code's safe insets (`CanvasFit.SafeInsetsNow`) are zero. Notch behaviour is only checked on the phone (see `docs/DEVICE_TEST_SHEET.md`). For this matrix the "safe area" is treated as the window minus a 5% margin on each side, drawn as an overlay when reviewing (see the pass rule).
- Windows may clamp a window larger than the desktop. Always read the PNG size and compare with the expected one; a clamped shot does not count.
- The named routes (`route NAME`) stop with "window is WxH, not 16:9" at any other shape, so these captures use plain autopilot commands (`click`, `clickany`, `wait`, `shot`, `dump`, `quit`) written below, not `route`.

## The six shapes

| Id | Width x height | Aspect | Stands for |
|---|---|---|---|
| A1 | 1920 x 1080 | 16:9 | the design shape (reference) |
| A2 | 2160 x 1080 | 18:9 | many 2018 to 2020 phones |
| A3 | 2340 x 1080 | 19.5:9 | common modern phones |
| A4 | 2400 x 1080 | 20:9 | tall modern phones |
| A5 | 1600 x 1200 | 4:3 | tablets |
| A6 | 2560 x 1600 | 16:10 | large tablets, laptops |

## Launch

One capture build (the RC5 or newer Development build with a `Pilot3D` folder and `autopilot.txt` next to the exe), one resolution per run. Rules of the capture room apply: `capture.lock` first, copy-first save backup and byte-check restore after, consent DECLINE, English language.

```powershell
& 'C:\Users\zihan\Builds\<capture build>\MyriadOfDragons.exe' -autopilot `
  -screen-width 2340 -screen-height 1080 -screen-fullscreen 0 `
  -logFile artifacts\ui_sweep_<date>\aspect\log_2340x1080.txt
```

Repeat with each pair: `1920 1080`, `2160 1080`, `2340 1080`, `2400 1080`, `1600 1200`, `2560 1600`.

## The seven screens and their routes

Autopilot script for one run (replace `<WxH>` in the shot names; the file is the same for every shape). Button names are the ones verified in earlier capture runs (`docs/UI_QA_BOARD.md`, MT-155 notes).

```
# boot: decline consent, continue, switch to English, back to Home
wait 25
clickany Btn_Decline
wait 6
clickany Btn_Continue
wait 12
click MenuHit
wait 3
click Nav_3
wait 2
click Btn_Language_0
wait 3
clickany Btn_Back
wait 4
# 1 Home
shot ar_<WxH>_home
# 2 Stage popup (campaign map, stage 1-3)
click Nav_Story
wait 5
shot ar_<WxH>_campaign_map
clickany Stage_1-3|StageNode_1-3
wait 3
shot ar_<WxH>_stage_popup
clickany Btn_ClosePopup
wait 2
clickany Btn_Back
wait 4
# 3 Cards
click Nav_Cards
wait 4
shot ar_<WxH>_cards
# 4 Lineup
click Tab_Formation
wait 3
shot ar_<WxH>_lineup
clickany Btn_Back_Rail|BackButton
wait 3
clickany Btn_Back|BackButton
wait 3
# 5 Shop (Card Packs tab)
click RailHit_SHOP
wait 4
click TabPlateV2_1
wait 3
shot ar_<WxH>_shop
clickany Btn_Back|BackButton|Btn_Back_Rail
wait 3
# 6 Settings (Display)
click MenuHit
wait 3
click Nav_1
wait 2
shot ar_<WxH>_settings
clickany Btn_Back
wait 3
quit
```

| # | Screen | Route (after the boot block) | Shot name | Needs |
|---|---|---|---|---|
| 1 | Home | boot ends on Home | `ar_<WxH>_home` | none |
| 2 | Battle placing | `Nav_Cards`, deck AUTO-FILL (`OpenDeckBuilderButton`, `Btn_Recommended`, `Btn_Confirm`), `Nav_Story`, stage 1-1 (`StageNode_1-1`, `Btn_Launch`), then the placing screen shot `ar_<WxH>_battle_placing` (taken before START) | `ar_<WxH>_battle_placing` | the CR-465/CR-489 steps (`AutopilotSteps.LaunchStage11`, `PlaceAndStart`); **waits for CR-489** |
| 3 | Stage popup | `Nav_Story`, `Stage_1-3` | `ar_<WxH>_stage_popup` | none |
| 4 | Cards | `Nav_Cards` | `ar_<WxH>_cards` | none |
| 5 | Lineup | `Nav_Cards`, `Tab_Formation` | `ar_<WxH>_lineup` | none |
| 6 | Shop | `RailHit_SHOP`, `TabPlateV2_1` | `ar_<WxH>_shop` | none |
| 7 | Settings | `MenuHit`, `Nav_1` | `ar_<WxH>_settings` | none |

Battle placing is the only screen that needs the CR route work; the other six can run as soon as a capture build with the autopilot is available. If a battle shot cannot be taken, record "not captured" for that cell; do not fill it.

Output: `artifacts/ui_sweep_<date>/aspect/<WxH>/ar_<WxH>_<screen>.png` (42 images: 6 shapes x 7 screens), plus one log per shape.

## Pass rule (per image)

A cell PASSES only if all five hold:

1. **No HUD element** (wallet, avatar, back button, timeline, hand tray, rails) is outside the safe area, defined here as the window minus 5% on each side, or hidden by the window edge.
2. **No text** is cut, outside its plate, or outside the safe area.
3. **No button** is outside the safe area or overlapped by another control.
4. **Nothing is cut** that the 1920x1080 reference shows whole (frames, plates, cards, the board).
5. **No stretched art**: round things stay round, portraits keep their proportion, frames show no smeared corners or visible tiling seams.

A cell FAILS if any one breaks; write which rule and what (one line). A cell is NOT CAPTURED if the PNG is not the expected size or the route did not reach the screen.

## Result grid (fill after the run)

| Screen | A1 1920x1080 | A2 2160x1080 | A3 2340x1080 | A4 2400x1080 | A5 1600x1200 | A6 2560x1600 |
|---|---|---|---|---|---|---|
| Home | | | | | | |
| Battle placing | | | | | | |
| Stage popup | | | | | | |
| Cards | | | | | | |
| Lineup | | | | | | |
| Shop | | | | | | |
| Settings | | | | | | |

Reporting: the grid, the failing cells with the rule and one line, and the image path. The board rows stay as they are; a FAIL goes to CC13 for the owning room. Never mark a row FIXED from this matrix.
