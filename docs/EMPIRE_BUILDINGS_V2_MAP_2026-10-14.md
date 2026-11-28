# Empire buildings V2 map (2026-10-14)

The 11 approved buildings keyed to transparent PNGs at full resolution (not downscaled) in `Assets/Resources/UI/Empire/BuildingsV2/`. Sources: BUILDINGS_V2 (UX42/45/46) with a baked dark ground, and BUILDINGS_V3 `UX88_Gate` (already RGBA, alpha kept). Sprite metas: bottom-centre pivot (alignment 9 = custom, pivot 0.5,0), bilinear, no mipmaps, alphaIsTransparency, md5 GUIDs; hand-written, not yet imported by Unity.

Cut method (V2 sources): foreground = local texture, saturation, colour distance or brightness above the smooth dark ground, closed with a 21 px ellipse, largest component, holes filled, 1 px shrink + 1 px feather, edge colour un-mixed from the ground. Each sprite is cropped to the tight box + 8 px. Checked on a bright and a dark background: no dark halo; the round bases keep their dark rim, which is part of the base.

Anchor = centre of the round base in the sprite's own pixel coordinates (x = centre of the widest extent, y = the widest row of the lower 40 percent, i.e. the ellipse middle); measured by code, accurate to a few pixels.

| building | size px | anchor (x,y) px | footprint tiles | source |
|---|---|---|---|---|
| Castle | 970x984 | (484, 767) | 3x3 | UX42_Castle_1024x1024.png |
| Barracks | 1024x781 | (512, 468) | 2x2 | UX42_Barracks_1024x1024.png |
| Academy | 1003x997 | (501, 746) | 2x2 | UX42_Academy_1024x1024.png |
| Storage | 1020x796 | (504, 518) | 2x2 | UX42_Storage_1024x1024.png |
| Embassy | 1010x903 | (504, 605) | 2x2 | UX45_Embassy_1024x1024.png |
| Gate | 994x903 | (496, 629) | 3x2 | UX88_Gate_1024x1024.png |
| Quarry | 1019x829 | (509, 523) | 3x3 | UX45_Quarry_1024x1024.png |
| TrainingGrounds | 1007x824 | (503, 494) | 3x3 | UX45_TrainingGrounds_1024x1024.png |
| GuildHall | 1015x885 | (507, 618) | 2x2 | UX46_GuildHall_1024x1024.png |
| Prison | 989x937 | (494, 656) | 2x2 | UX46_Prison_1024x1024.png |
| TreeOfKnowledge | 924x975 | (462, 695) | 2x2 | UX46_TreeOfKnowledge_1024x1024.png |

Footprints: 2x2 assumed for all; four need more (the brief named four): Castle 3x3, Gate 3x2, Training Grounds 3x3, Quarry 3x3. Those larger values are my reading of the art size, not a decision.

Total size 17.99 MB (cap 20 MB).

Pivot: bottom-centre (custom pivot 0.5, 0); the anchor above is the base centre inside the sprite, so offset the sprite by (anchor_y - height) to put the base centre on a tile centre.