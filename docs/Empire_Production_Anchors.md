# P1323 production anchors

World overview: 5760x3240. Building anchors are overview pixels; scale is the intended world scale from P1306.

| building | tile | x | y | name-chip anchor | NPC path polyline | FX anchors |
|---|---|---:|---:|---|---|---|
| Castle | T5 | 2880 | 1500 | (2880,1770) | central plaza -> south bridge | lion flags, gate torches |
| Barracks | T1 | 1290 | 810 | (1290,1080) | west road -> castle | blue flags, yard torches |
| Gate | T3 | 4440 | 825 | (4440,1095) | east road -> river | gate flags, wall torches |
| Storage | T6 | 4440 | 1560 | (4440,1830) | east market road | red awnings, brazier |
| Training Grounds | T4 | 1170 | 1950 | (1170,2220) | southwest road -> plaza | practice banners |
| Quarry | T4 | 750 | 1170 | (750,1440) | quarry road -> west gate | lift crane, dust FX |
| Academy | T3 | 3780 | 645 | (3780,915) | northeast road -> castle | dome glow, lanterns |
| Tree of Knowledge | T2 | 2160 | 525 | (2160,795) | north steps -> castle | teal pool glow, hanging lanterns |
| Embassy | T8 | 3120 | 2160 | (3120,2430) | south road -> castle | fountain FX, flags |
| Prison | T9 | 4500 | 2160 | (4500,2430) | southeast road -> bridge | orange windows, wall torches |

NPC path polylines are authored on the connected ground plate and can be split at tile boundaries. Reward NPCs use 96px minimum tap targets at default zoom; the “!” and off-screen arrow are UI overlays.

## Layer/package map

- `GroundTiles/`: nine 1920x1080 painted ground tiles with empty stone building pads, streets, terraces, river, bridge, walls and landscaping.
- `BuildingsTransparent/`: ten transparent building cutouts, reused from the approved Empire V2 art.
- `Foreground_Occluders_TreeCanopies_BridgeArches_WallFronts.png`: foreground occlusion layer for camera parallax and depth ordering.
