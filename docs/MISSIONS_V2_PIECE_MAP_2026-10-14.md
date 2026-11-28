# Missions V2 piece map (2026-10-14)

Approved UX-138 Missions (D354). Backdrop `Assets/Resources/UI/MissionsV2/Missions_CleanPlate_1920x1080.png` = the 1672x941 clean plate scaled x1.1483 with Lanczos to 1920x1080 (opaque, no alpha). Fields: `UI/plate_text_fields_missionsv2`, plate `MV2_Missions_CleanPlate_1920x1080` (fractions of the plate, top-left origin; 86 fields measured by eye on the image, about +-6 px; the reward chips of cards 2 and 3 sit slightly off the card-1 pattern, check them). Metas hand-written, not imported in Unity.

Compared with the approved reference UX74_Missions: layout, panels, house, card art and the tavern girl match; the clean plate has all text, numbers and the Upgrade/Assign labels removed and the plates left empty. The reference has the extra captions REQUIREMENTS / REWARDS (SAMPLE) and column heads; the plate keeps only the icons, so those captions are runtime too.

**Not on the states sheet:** the sheet holds card frames, tavern plates, ribbon medallions and results rows only. It has NO ASSIGN or UPGRADE buttons and no hover/disabled states for them. ASSIGN (green/purple/blue) and UPGRADE (blue) were therefore cut from the clean plate (normal state, rounded rectangle; a little parchment can touch the corners), and their Hover (x1.18 + 14) and Disabled (25 percent colour, x0.7) are DERIVED, not painted.

## Pieces

| piece | size px | position on the 1920 plate | note |
|---|---|---|---|
| MV2_MissionCard_Frame_Normal | 461x282 | free piece (not on the plate; for runtime composition) | cut |
| MV2_MissionCard_Frame_Selected | 459x288 | free piece (not on the plate; for runtime composition) | cut |
| MV2_MissionCard_Frame_Disabled | 461x281 | free piece (not on the plate; for runtime composition) | cut |
| MV2_TavernPlate_Normal | 446x174 | free piece (not on the plate; for runtime composition) | cut |
| MV2_TavernPlate_Selected | 452x175 | free piece (not on the plate; for runtime composition) | cut |
| MV2_TavernPlate_Disabled | 445x173 | free piece (not on the plate; for runtime composition) | cut |
| MV2_Ribbon_Medallion_Green | 231x112 | free piece (not on the plate; for runtime composition) | cut |
| MV2_Ribbon_Medallion_Purple | 231x113 | free piece (not on the plate; for runtime composition) | cut |
| MV2_Ribbon_Medallion_Blue | 230x113 | free piece (not on the plate; for runtime composition) | cut |
| MV2_Ribbon_Medallion_Gold | 231x113 | free piece (not on the plate; for runtime composition) | cut |
| MV2_ResultsRow_Empty_Socket | 1015x118 | free piece (not on the plate; for runtime composition) | cut |
| MV2_ResultsRow_Swords_Dark | 1035x121 | free piece (not on the plate; for runtime composition) | cut |
| MV2_ResultsRow_Chest_Gold | 1037x135 | free piece (not on the plate; for runtime composition) | cut |
| MV2_Assign_Green_Normal | 260x54 | (513,734) top-left | cut |
| MV2_Assign_Green_Hover | 260x54 | (513,734) top-left | derived state |
| MV2_Assign_Green_Disabled | 260x54 | (513,734) top-left | derived state |
| MV2_Assign_Purple_Normal | 267x54 | (945,734) top-left | cut |
| MV2_Assign_Purple_Hover | 267x54 | (945,734) top-left | derived state |
| MV2_Assign_Purple_Disabled | 267x54 | (945,734) top-left | derived state |
| MV2_Assign_Blue_Normal | 276x54 | (1387,734) top-left | cut |
| MV2_Assign_Blue_Hover | 276x54 | (1387,734) top-left | derived state |
| MV2_Assign_Blue_Disabled | 276x54 | (1387,734) top-left | derived state |
| MV2_Upgrade_Blue_Normal | 194x60 | (1127,109) top-left | cut |
| MV2_Upgrade_Blue_Hover | 194x60 | (1127,109) top-left | derived state |
| MV2_Upgrade_Blue_Disabled | 194x60 | (1127,109) top-left | derived state |

## Text fields on the 1920 plate (86)

- Header: tavern_title_text, upgrade_title_plate, upgrade_blue_plate, 3 cost chips x (icon, value) = 9.
- Cards (x3): title, description, power, heroes, 3 stat cells x (label, value), 3 rewards x (icon, value), assign plate = 17 each = 51.
- Results: header strip + 5 rows x 5 columns (status, mission, squad, duration, rewards) = 26.
- Total 86 (file has 86).