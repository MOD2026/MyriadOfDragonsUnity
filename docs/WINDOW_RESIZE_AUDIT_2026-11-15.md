# Window resize audit: 1280x720 and 1920x1080 (CR-619 / P619 item 3), by source

## Findings
- Every gameplay and metagame canvas is `ScaleWithScreenSize`, reference 1920x1080, `MatchWidthOrHeight` with the aspect-aware value (`UISharedFoundation.MatchWidthOrHeight` / `CanvasFit.Match`: 0.5 at exactly 16:9, 1 on wider screens, 0 on narrower ones). Created through `UISharedFoundation.CreateScreenCanvas` (which also attaches `CanvasFitSafeArea` and the `CanvasFit` driver that re-fits on resize) or configured by hand with the same values: Cc10 Frontier, Story overlay, Campaign map, Guild Hall management, Battle (`ComputeBattleCanvasMatchWidthOrHeight`).
- 1280x720 is exactly 16:9, so the scale is a uniform 0.667 of the 1920x1080 layout: every screen that fits at 1920x1080 fits at 1280x720 with the same proportions.
- Nested canvases (the Home tab bars, the world-map HUD, the FTUE hint canvas) take their scaler from the root or set the same reference.
- Player settings: `resizableWindow: 0`, default 1920x1080, `fullscreenMode: 1` (fullscreen window), so a 1280x720 case arises only from a chosen lower resolution or a launch flag, never from dragging a window edge.

## Screens that do not conform
1. `ShowcaseMode` (`ShowcaseCanvas`, the dev-only showcase for the video): a Canvas with no `CanvasScaler`, so it is pixel-sized: at 1280x720 its content is 1.5x too large in reference terms. Dev-only; not changed (adding a scaler would shift its pixel positions at 1920x1080). Add `CanvasScaler` (reference 1920x1080) if the showcase must run in a small window.

## Legibility note (not a fit problem)
At 0.667 scale the 18 px text floor draws at 12 physical px and the 88 px touch targets at 59 px. Proportions are right; the physical size is small for a desktop window at 1280x720. The text-size option (parked until after the tour) is the fix for that.
