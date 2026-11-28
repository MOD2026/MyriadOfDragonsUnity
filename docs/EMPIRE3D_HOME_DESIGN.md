# Empire 3D Home: design (CR-406, phase 1)

Owner direction: the Home goes 3D; the pilot (EmpireWorldPilot) proves the scene. This page maps the LIVE Home logic onto that scene without changing it. Status: phase 1 is code behind a flag, default OFF.

## The rule
Nothing about the Home's rules changes: the layout store, the saved placements, the levels, the construction slot, EmpireBuildingDetail, the chrome (identity, currency, rail, bottom nav). Only three things change: where a building stands, how a tap reaches it, and what draws behind the chrome.

## Switch
`EmpireHomeStyle.World3D` (default **false**). `EmpireHomeStyle.World3DActive(tier)` = flag on AND tier is not Low. **Low = today's sprite Home** (the living scene), untouched. One flag, one tier rule, no per-tier models: **one model per building for the beta**; the tier of a building shows in its level tag and (later) small props, never in a different mesh.

## Buildings: grid to terrain
- Positions come from `Config/empire_grid.json` through the existing layout rules: a new profile gets the grid file's default layout (Castle, Gate, Barracks); otherwise the fixed Castle and Gate plus the saved placements (authoritative, inside the grid). `EmpireWorld3DMapping.Layout` mirrors `EmpireBaseMap.Resolve` for this.
- A building's footprint centre in scene pixels maps to the ground with the pilot's fixed camera axes: scene x -> camera right, scene y -> camera forward stretched by 1 / sin(pitch). A building therefore lands where the 2D scene drew it as seen from the fixed camera. `EmpireWorld3DMapping.ScenePxToWorld`; 44 world units across the 1920 px scene, inside the pan area.
- Models: Castle, Barracks, Gate use the pilot's loaded models (Editor / `MOD_PILOT3D` only, CR-402; the best one that fits the tier's triangle budget, CR-403). Every other building, and all buildings in a release build, is a **billboard of its painted art** (`UI/Empire/BuildingsV2/<Kind>`) on the lit quad (normal map from the picture, sun and torch lights). Heights: the three keep the pilot's; others `2.6 + 1.2 * max(footprint)`.

## Tap = ray, not hit-area
Each building gets an invisible pick box (`HomeBuildingTag`). A press that did not drag (under 14 px) and did not start on the Home chrome (EventSystem check) raycasts from the pilot camera; the hit tag calls the SAME callback the sprite scene calls (`EmpirePresenter.OnLivingBuildingTapped`, which shows the name and opens EmpireBuildingDetail / Guild Hall). The 2D tap polygons are replaced, not duplicated.

## Build mode and plots (phase 2)
Ground-plane raycast against the terrain: screen point -> ground point -> `scene px` (inverse of the mapping) -> `EmpireGrid.CellOf` -> the existing build mode state machine (snap, mask, overlap, Set). The terrain draws the mask cells as flat tint only when building. No new rules.

## Tags and timers
Level tag = the number "Lv N" at the building's top, projected to the screen each frame (`Camera.WorldToScreenPoint`), text with a shadow, **no plate, no frame**. Ready bubbles and construction timers (phase 2) follow the same rule: one small icon plus a number, projected.

## Camera and look
The pilot's fixed camera (yaw -43, pitch 32, FOV 24): drag-pan with inertia, limited zoom 50-70. Mood, sun and torches as the pilot; in the Home the day stays at a steady early dusk (the 3-minute drift is a capture option). Reduced Motion: static cloth, steady lights, still figures (CR-392).

## Integration seam (one place)
`EmpirePresenter.BuildLivingScene`: with the flag active it opens the world, hides the painted backdrop and the living sprite scene, and keeps the Home chrome. `TeardownUI` closes the world. The pilot is `OpenHome(onTap)`: no pilot HUD, no free-standing banners.

## Not in phase 1
Build mode, plots, ready bubbles, construction timers, walkers, per-building life anchors beyond Castle/Barracks/Gate, the Guild Hall and Embassy models. Phase 1 acceptance: flag on shows the real layout in 3D, a tap opens the right detail, the camera pans and zooms, tags show levels, Low shows the sprite Home, flag off is byte-for-byte today's Home.
