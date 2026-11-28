# Android aspect audit (CR-911 / P911), 2026-11-16

Method: by reading `CanvasFit`, `UISharedFoundation.CreateScreenCanvas`, `CanvasFitSafeArea`, `BackdropCoverFit`, `ProjectSettings.asset`, `AndroidManifest.xml` and the Battle canvas builder. Nothing was run on a device or in Unity; every "player sees" line below is derived from the code and has to be confirmed by a phone tour (the `[SAFEAREA]` log lines added in this change print what was applied).

## How the canvas behaves (answers to 1 to 3)

1. **Letterbox, stretch or extend?** It extends. Every screen canvas is `ScaleWithScreenSize` from 1920 x 1080 with `matchWidthOrHeight` = 1 on a screen wider than 16:9 (the scale follows the height) and 0 on a narrower one (the scale follows the width). So the canvas is never smaller than the frame; the leftover is extra width (phones) or extra height (4:3 tablets). Full-screen backdrops are covered by `BackdropCoverFit` (cover, never letterboxed, swept by `CanvasFitDriver` whenever the aspect is not 16:9). Screens are authored in 1920 x 1080 pixels from the top-left, so before this change their content stayed pinned to the left edge of the wider canvas (dead strip on the right), and content placed by fractions of 1920 was stretched.
2. **Safe area / cut-out?** `Screen.safeArea` was read by `CanvasFit.SafeInsets` and applied by `CanvasFitSafeArea`, but only once: the component ran when the inset changed and never again, so a child created later (a modal, a screen built after the first frame) was never inset, and a zero inset (no cut-out) meant it never re-ran. `androidRenderOutsideSafeArea: 1` means Unity draws UNDER the cut-out, so the inset is the only protection. The Battle canvas is built in `GameBootstrap.BuildCanvas`, not through `CreateScreenCanvas`, so it has no safe-area component at all.
3. **System bars:** `androidStartInFullscreen: 1`, `androidFullscreenMode: 1`, `androidSystemBarsBehavior: 2`, manifest without an immersive or cut-out mode override. The bars are hidden at start; the gesture-bar inset comes back through `Screen.safeArea` (bottom), which is now applied to every side.

## Per aspect (canvas size at the aspect's native height 1080; frame = the authored 1920 x 1080)

| Aspect (example) | Canvas | Before: what the player sees | Defect | Sev | After this change |
|---|---|---|---|---|---|
| 16:9 (1920x1080) | 1920 x 1080 | as authored | none (a rounded-corner phone has no 24 px margin) | S3 | 24 px minimum side inset on a landscape phone |
| 18:9 (2160x1080) | 2160 x 1080 | content at the left, 240 px empty on the right | off-centre frame | S2 | frame centred, 120 px per side |
| 19.5:9 (2340x1080) | 2340 x 1080 | content at the left, 420 px empty on the right; a left notch of about 130 px sits over the Back button | off-centre; control under the cut-out | S1 | 210 px per side; the 130 px notch is inside it |
| 20:9 (2400x1080) | 2400 x 1080 | 480 px dead strip right; pills authored at x 1856 sit mid-screen | off-centre; HUD not at the edges | S1 | 240 px per side |
| 21:9 (2520x1080) | 2520 x 1080 | 600 px dead strip right | same, worst | S1 | 300 px per side |
| 4:3 tablet (2048x1536) | 1920 x 1440 | content pinned to the top, 360 px empty below; fraction-anchored parts stretched 1.33 in height | off-centre; stretch | S2 | 180 px top and bottom, content exactly 1080 high |
| Any, a screen built after the first frame (modals, sub-screens) | | never inset | cut-out not respected | S1 | inset on the frame it first appears |

## What was implemented (kit / layout only)

- `CanvasFrameInsets` (plain methods, tested): the frame inset per side = half the extra room; combined per side with the device safe inset; minimum 24 canvas px left and right on a landscape phone; `AnchorShift` for point-anchored children.
- `CanvasFitSafeArea` now applies the combined inset to every direct child of a screen canvas that is not a backdrop (by name, by `BackdropCoverFit`, or `SafeAreaOptOut`): a stretched axis by its offsets, a point-anchored axis by its position. Applied per child and remembered, so later children are inset and a rotation moves them by the difference only. Logs `[SAFEAREA] aspect=A insetL=N insetR=N insetT insetB canvas=Name` once per canvas.
- Backdrops: already cover-fit; unchanged. HUD pills authored against the frame edges (right edge x 1856) now sit on the frame's edges, inside the safe area, on every aspect.

## Open (not changed, needs the owner or a phone tour)

| Item | Why open | Sev | Proposed fix |
|---|---|---|---|
| Battle canvas | own scaler (match from `ComputeBattleCanvasMatchWidthOrHeight`), no safe-area component; its HUD bands are edge-anchored | S1 on a notched phone | attach a safe-inset-only variant to the Battle root children after one tour shows the real band anchors |
| Empire Home world view (diorama / camera) | may be a full-bleed child that is not named like a backdrop; if so it is now inset | S2 if it shows a margin | carry `SafeAreaOptOut` on it (one line) |
| Children whose own script rewrites offsets every frame | would undo the inset | unknown | none found by reading |
| `androidMaxAspectRatio: 2.4` | a phone wider than 2.4:1 is letterboxed by the OS (black bars); 21:9 (2.33) is inside | S3 | none |
| Display cut-out larger than 190 px | `CanvasFit.SafeInsets` caps an inset at 192 canvas px | S3 | none needed for current phones |
