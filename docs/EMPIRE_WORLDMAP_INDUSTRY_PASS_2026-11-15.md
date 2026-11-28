# Empire map and World Map: inventory and industry gap list (CR-586 / P586 item 1)

Method: source read plus the tour43 screenshots (`01_Home.png`, `06_WorldMap.png`). References are described from general knowledge of Rise of Kingdoms, Clash of Clans (village) and Lords Mobile; I did not benchmark pixel values and none of the reference numbers below are measurements. Nothing was run.

## Inventory
| Screen | Files | What it draws | Assets |
|---|---|---|---|
| Empire map (the Home) | `UI/EmpirePresenter.cs` (canvas "EmpireCanvas", build), `UI/EmpireLivingSceneView.cs` + `.Plots.cs` (living 3D scene, plots), `UI/EmpireWorldHome.cs` (FR: building tags, UPGRADE plates), `UI/EmpireTerrainHome.cs` (terrain), `UI/EmpireHomeChrome.cs` (CR: HUD) | Top-down terrain with 8 to 10 3D building plots round a central castle; HUD: identity + level, 4 wallet pills + stamina, menu; 6-entry round rail; 4-entry bottom nav; chat ticker; objective chip; building UPGRADE plates | Home3DV1 round icons, ActivitiesHub3DV1, baked 3D building models, terrain tiles, `Nav_Round_*_256` |
| World Map (realm) | `WorldMap/WorldMapRealmScreen.cs` (HUD, legend, icon row, popups), `WorldMap/WorldMapRealmView.cs` (isometric cell view), `WorldMap/*Gateway*.cs` (data), `Frontier/Cc10FrontierWorldMap.cs` (20-node static overview) | Isometric terrain with resource nodes, own base + banner, marches; HUD: Missions / World Map / Rankings tabs, Frontier Action pill, minimap + OVERVIEW, compass, legend panel, 4-icon row (Home, Layers, Search, Guild), chat feed, march timer | WorldMap3DV1 kit, Guild3D pieces, ActivitiesHub3DV1 badges, terrain and node sprites |

## Gaps (S1 blocks the genre read, S2 clearly below the genre, S3 polish)
Empire map
1. S1 Buildings carry no name or level. The UPGRADE plates float beside the model with no building name, level or cost (CoC and Lords Mobile show a level badge on the building and an arrow when upgradable). One plate runs off the right edge ("UPGRADE I"). FR's file.
2. S1 The upgrade affordance is a word on a plate, not an icon with a resource cost and a timer; no "building / upgrading" progress bar. FR's file plus art (see candidates).
3. S2 Rail (6) + nav (4) + 3 pills + stamina + menu + ticker + chip: about 17 controls compete; RoK and CoC keep two clusters (a build/shop cluster and a social cluster).
4. S2 No camera or zoom affordance (pinch hint, zoom buttons, reset-to-castle). Both genre references let the player pan and zoom the village and show a recentre button.
5. S2 The chat ticker sits over the guild building at the lower left and its text is clipped; CoC and RoK dock chat in one corner with a fixed height.
6. S3 Resource HUD is in the right place and readable; stamina "+1 in" sub-label is small.
World Map
7. S1 No region or sector labels over the terrain (RoK names kingdoms, provinces and lands; coordinates shown on a persistent badge). Only the own base has a label.
8. S1 The legend panel was open by default: 540 x 310 px over the lower-left, about 8 percent of the screen and the area where the player's eye goes after the base.
9. S2 Icon row: four round icons at 72 px (under the 88 px gate) and the label sat inside the icon's bottom edge at 16 to 18 px (hard to read).
10. S2 Minimap is small (250 x 140), top right, with no viewport coordinates readout; RoK places a bigger minimap with an X / Y readout bottom left.
11. S2 March timers (the "1:35" at the right edge) have no label or owner; RoK shows the march name and target on the line.
12. S3 The compass top right is large and has no function; it competes with the minimap.
13. S3 Frontier Action pill overlaps a caravan sprite at the top centre.
14. S3 The chat feed is one clipped line over the legend area.

## Art-dependent gaps (named candidates, no request)
- 1, 2: a level badge and an upgrade arrow for buildings. Existing candidates: `Home3DV1/pieces/Badge_*` (level disc), `ActivitiesHub3DV1/pieces/Icon_Gear`, `Icon_Crown`, `Bar_Progress_Gold`, `Bar_Progress_Blue`; the tag plate `Plate_NodeName_Long`. Likely enough to compose a level + progress tag with no new art.
- 4: zoom buttons: `Nav_Round_*_256` family round plates plus a text glyph (+ / minus).
- 7: region labels: `WorldMap3DV1` `Plate_NodeName_Long` plus the existing sector names (Grasslands, Forest, Frostlands, Desert, Ashlands, Sea) already in `WorldMapRealmScreen.SectorName`.
- 10: a larger minimap frame: the current `Panel_Detail` / `Frame_Modal` 9-slices.

## Status after CR-595, CR-602, CR-688, CR-689, CR-695, CR-720 (updated 2026-11-15, for the next tour)
Evidence to look for in the tour is in the last column. "FR" = needs a change in `EmpireWorldHome*` (FR's file); not done by CR.

| # | Item | Status | Commit / evidence |
|---|---|---|---|
| 1 | Empire: buildings carry no name or level | OPEN (FR) | the UPGRADE plates still float; look for a name + level tag on each building |
| 2 | Empire: upgrade affordance is a word on a plate | OPEN (FR) | composable from existing pieces (see candidates above), not built |
| 3 | Empire: about 17 competing controls | PARTLY | rail and bottom nav each on a soft backing (`f4b4abb27`); in the first-session window the badges and the chat ticker are hidden (`e28244591`) and Story is the dominant nav entry (`50cfafa0c`); nothing removed. Look for: two clear groups |
| 4 | Empire: no zoom / recentre | FIXED | three 88 px round buttons on the right edge (`f4b4abb27`). Look for: + / - / star at x 1768, y 520 to 740 |
| 5 | Empire: chat ticker over the guild building, clipped | PARTLY | hidden in the first-session window; one clipped line otherwise (unchanged) |
| 6 | Empire: stamina sub-label small | FIXED | 24 px, best-fit floor 18 (`b634f6a21`) |
| 7 | World map: no region labels | FIXED | live region banner, 26 px, left of the Frontier Action pill (`c86c30c89`). Look for: the sector name under the camera centre |
| 8 | World map: legend open by default | FIXED | starts collapsed (`b1a1bb673`) |
| 9 | World map: 72 px icon row, label inside the icon | FIXED | 88 px hit areas, labels under the icons (`b1a1bb673`) |
| 10 | World map: small minimap, no coordinates | FIXED | 320 x 180, live X / Y in the caption (`a2b8741f3`); the caption drops the word OVERVIEW when a translation is too long (CR-739) |
| 11 | World map: march timers unlabelled | FIXED | each row: timer, owner > destination sector, X / Y (`94b4034b9`); row width 250 (CR-739) |
| 12 | World map: compass has no function | FIXED | 88 px tap-to-recentre on the base (`b634f6a21`) |
| 13 | World map: Frontier Action pill near the caravan | FIXED | 440 wide (`d54c8148c`) |
| 14 | World map: chat feed one clipped line | FIXED | cut by the width model with an ellipsis, 640 wide (`c262ccdb0`) |
| + | Tap-info panel inside the safe area; march stack collapses under it | FIXED | `19b99ac96`, `5330eed5e` |
| + | "Still image moving": procedural walk, escort walk at march speed, contact shadow, route dots, FOLLOW, 3D figures for the commander march | BUILT, UNSEEN | `79bffb5f5`, `f31d24bad`, `43b2f4e5c`, `4a076eba7`, `7b505857e`, `177f1b7f3`. Look for: the commander as an animated figure (needs `hooded_rogue` loadable; the clip is `clip_fighting_idle` until `clip_walk` is placed), dotted route, shadow, FOLLOW below the stack |

(The hashes are the `cr-494` branch hashes; CU applies them with new hashes.)

### Next-tour checklist (what a screenshot or log must show)
1. Home: the zoom pair and the recentre star at the right edge, two backed groups, no UPGRADE plate cut at the right edge (FR).
2. World map: region banner text, minimap caption with X / Y, legend collapsed, icon labels under the icons, march rows with a destination, FOLLOW button under the stack.
3. A marching unit: hop and tilt (sprite) or the 3D figure; the escort soldiers moving; route dots fading behind the unit; no dust under Reduced Motion.
4. Logs: `[BILLBOARD] created` / `disposed`, `[TOUCH88]` with no World map or Home line under 88, `[TEXTFIT]` `below18` only real violations (card names are excepted).
