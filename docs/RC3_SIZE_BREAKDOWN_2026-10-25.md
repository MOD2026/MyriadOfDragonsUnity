# RC3 Android size breakdown

Evidence: `artifacts/packed_assets.csv` and `artifacts/cu154_rc3.log`; no rebuild performed.

| Measure | Value |
|---|---:|
| RC3 AAB | 220,293,553 bytes |
| RC3 Play download | 218.3 MB |
| Previous CU-152 Play download | 184.7 MB |
| Delta | +33.6 MB |
| Play limit | 200 MB |

The RC3 log contains no glTFast import errors, but does contain the two known icon PPtr warnings. The retained packed-assets CSV contains zero `Baked3D` rows, so exact per-model mesh/texture/material packed sizes are unavailable and are not inferred from raw GLB sizes.

## Top 30 retained packed-assets rows

| # | Source path | Type | Packed bytes | MB |
|---:|---|---|---:|---:|
| 1 | Built-in Texture2D: Splash Screen Unity Logo | Texture2D | 2,796,376 | 2.67 |
| 2 | Assets/Resources/Audio/UI/HOME_THEME_90s_loop.wav | AudioClip | 1,557,632 | 1.49 |
| 3 | Assets/Resources/Audio/Music/Battle_Theme.wav | AudioClip | 1,248,416 | 1.19 |
| 4 | Assets/Resources/UI/Standees/Anim/Standee_Anim_idle_warrior.png | Texture2D | 1,182,092 | 1.13 |
| 5 | Assets/Resources/Fonts/NotoSansSC-Regular.otf | Font | 1,097,850 | 1.05 |
| 6 | Assets/Resources/Fonts/NotoSansJP-Regular.otf | Font | 1,040,790 | 0.99 |
| 7 | Assets/Resources/UI/Standees/Anim/Standee_Anim_select_archer_elf.png | Texture2D | 935,856 | 0.89 |
| 8 | Assets/Resources/UI/Standees/Anim/Standee_Anim_idle_archer_elf.png | Texture2D | 837,356 | 0.80 |
| 9 | Assets/Resources/UI/Standees/Anim/Standee_Anim_idle_goblin.png | Texture2D | 809,992 | 0.77 |
| 10 | Assets/Resources/UI/Standees/Anim/Standee_Anim_select_warrior.png | Texture2D | 722,444 | 0.69 |
| 11 | Assets/Resources/UI/Standees/Figures3D/ancient_dragon_premium.png | Texture2D | 696,296 | 0.66 |
| 12 | Assets/Resources/UI/Standees/Figures3D/archangel_premium.png | Texture2D | 692,340 | 0.66 |
| 13 | Assets/Resources/UI/Standees/Figures3D/abyssal_horror_premium.png | Texture2D | 692,184 | 0.66 |
| 14 | Assets/Resources/UI/Standees/Figures3D/dragonqueen_premium.png | Texture2D | 680,132 | 0.65 |
| 15 | Assets/Resources/UI/Standees/Figures3D/wolf_king_premium.png | Texture2D | 670,596 | 0.64 |
| 16 | Assets/Resources/UI/Standees/Figures3D/phoenix_premium.png | Texture2D | 665,408 | 0.63 |
| 17 | Assets/Resources/UI/Standees/Figures3D/elfangel_premium.png | Texture2D | 664,976 | 0.63 |
| 18 | Assets/Resources/UI/Standees/Figures3D/dragon_premium.png | Texture2D | 663,712 | 0.63 |
| 19 | Assets/Resources/UI/Standees/Figures3D/titan_axe_premium.png | Texture2D | 661,476 | 0.63 |
| 20 | Assets/Resources/UI/Standees/Figures3D/guardian_premium.png | Texture2D | 648,192 | 0.62 |
| 21 | Assets/Resources/UI/Standees/Figures3D/fire_golem.png | Texture2D | 646,020 | 0.62 |
| 22 | Assets/Resources/UI/Standees/Figures3D/titan_chief_premium.png | Texture2D | 645,828 | 0.62 |
| 23 | Assets/Resources/UI/Standees/Figures3D/leah_premium.png | Texture2D | 628,492 | 0.60 |
| 24 | Assets/Resources/UI/Standees/Figures3D/novice_knight.png | Texture2D | 625,616 | 0.60 |
| 25 | Assets/Resources/UI/Standees/Figures3D/princess_premium.png | Texture2D | 614,576 | 0.59 |
| 26 | Assets/Resources/Fonts/NotoSansKR-Regular.otf | Font | 611,646 | 0.58 |
| 27 | Assets/Resources/UI/Standees/Figures3D/dragon_rider_premium.png | Texture2D | 605,700 | 0.58 |
| 28 | Resources/unity_builtin_extra | Cubemap | 524,492 | 0.50 |
| 29 | Assets/Resources/UI/Standees/Figures3D/giant_worms.png | Texture2D | 446,332 | 0.43 |
| 30 | Assets/Resources/UI/Standees/Figures3D/fire_worm.png | Texture2D | 440,620 | 0.42 |

## Baked3D table

| Assets | Mesh packed size | Texture packed size/format | Material/shader/animation overhead |
|---|---:|---|---|
| Barracks_T1, Barracks_T2, Castle_S1, Castle_S2, Castle_S3, Gate_T1, Gate_T2, TreeAutumn, TreeDead, WagonCrates, Well | NOT AVAILABLE | NOT AVAILABLE | NOT AVAILABLE |

The retained report has no Baked3D rows and no KTX2 rows, so raw GLB size cannot be used as packed size. The CU-152 folder-growth report is also not present; exact top-10 growth attribution is therefore `NOT VERIFIED`.

Cause line: the extra ~22 MB beyond the 11.7 MB estimate is not provable from the retained reports; the estimate omitted imported/runtime overhead such as mesh data, generated materials/shaders, or other player data.
