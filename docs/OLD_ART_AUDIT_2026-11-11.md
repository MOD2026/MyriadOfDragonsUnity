# Old-art audit, 2026-11-11 (read-only, from code)

Tree: `C:\Users\zihan\.codex\worktrees\cr-616`, HEAD 180345931. Static grep only; no Unity run. Paths are under `Assets/Scripts/UI` unless shown.
Method: literal `"UI/..."` loads plus prefix-built loaders (`Guild3D.Get/Piece` = `UI/<kit>/pieces/<piece>`, `UtilityPieceKit`, `EmpireSpriteLoader`). "Newest" is judged from folder version, manifest `note`/`source`, and code comments; where those do not settle it the cell says `unclear`.

Ordering facts used throughout:
- `Battle4DV1` (manifest: "UX250 Battle V4 pieces (owner approved Placing mock)") is NEWER than `Battle3DV1` (source `UX194_BattleArena_MissingPieces_Magenta_3D.png`). `BattleArenaV3` (BA_*) is the oldest 2D kit. `UI/BattlePlate/Plate_Final` (`Resources/Config/battle_plate_slots.json`, id `final_clean_2026_11_04`) is the newest floor.
- The Battle HUD chain is already `Battle4DV1 ?? Battle3DV1 ?? BattleArenaV3`. Swapping 4DV1 -> 3DV1 would be a downgrade; the real gaps are sites that still load the older tier first or only.
- "Unreferenced" = stem string not found in any `Assets/Scripts/**/*.cs`. Prefix-built names (`"Deck_Slot_" + n`, `plate + "_Normal"`) can hide a live use; those are marked `(prefix?)`.

## Summary (tour order)

| Screen | Route (HomePagePresenter.Tour.cs:15-60) | Main art | Newest approved kit? |
|---|---|---|---|
| Home | in place | `RevampV2Approved/Home` + `HomeV3` + `Home3DV1` | NO: backdrop/rail/tiles are RevampV2 (2D) |
| Quests | `HomeRail_Quests` -> OpenDailyLoginQuests | `UtilityPieces4DV1/DailyLoginQuests` + `PassKit` backdrop | partly; backdrop old |
| Events | OpenEvents | `EventsV3_3DV1` + `UtilityPieces4DV1/Events` | yes, 11/17 pieces unused |
| Shop | `HomeRail_Shop` | `Shop4DV1/plates` | yes |
| Chat | `HomeRail_Chat` | `MailChat3DV1` + `SocialKit` rows | partly |
| WorldMap | `HomeRail_WorldMap` | `WorldMap3DV1` | yes |
| GuildHall | `HomeRail_Guild` | `Guild4DV1` + `GuildPieces4DV2` + `GuildLanding3DV1` | yes |
| Story | `Pillar_0_STORY` | `Campaign3DV1` + `Result3DV1` + `Story3DV1` | yes (frames) |
| Cards | `Pillar_1_CARDS` | `Cards3DV1` | yes, 2 old strays |
| Deck | OpenDeckBuilder | `Cards3DV1` + `Chrome3DV1` | yes |
| Formation | OpenLineup | `Lineup3DV1` + `CleanPlates3DV1` | yes |
| Vanguard | `Pillar_3_ACTIVITIES` | `ActivitiesHub3DV1` + `FieldOperations` | FieldOperations unclear |
| VeinRelay | OpenVeinRelay | `VeinRelay3DV1` | yes |
| CommandCircuit | OpenCommandCircuit | `UtilityPieces4DV1/CommandCircuit` + `SoloCircuitV1` backdrop | pieces yes, backdrop old |
| Expedition(Missions) | OpenCargo -> Missions | `Missions4DV1` + `MissionsV2` + `Tavern3DV1` | plate yes, buttons older |
| WarRoom | OpenWarRoom | `UtilityPieces4DV1/WarRoom` | yes |
| Spells | `HomeRail_Spells` | `SpellLibrary3DV1` (battle picker `SpellLoadoutKit`) | library yes, in-battle old |
| Avatar | `IdentityRoot` | `Avatar3DV1` (fallback `AvatarKit`) | yes |
| Tavern | FrontierSectionLauncher | `Tavern3DV1` + `CC10` atlases | 3DV1 yes, CC10 old |
| BattlePass | OpenBattlePass | `UtilityPieces4DV1/BattlePass` | yes |
| Settings | `HomeRail_Menu` | `Settings3DV1` + `SettingsKit3DV1/SET_Frame` | yes, toggles old |
| Building_* | OpenBuildingDetailForTests | `EmpireBuildingSheet3DV1` + `EmpireBuildingDetailV1` | partly |
| Battle strip | launch | see Battle sections | partly |
| Result overlay | post-battle | `Result3DV1` + `ResultKit` | partly |

## Home (EmpirePresenter + EmpireHomeChrome + HomeArtBoundLayout)

| Old piece | file:line | New candidate on disk |
|---|---|---|
| `RevampV2Approved/Home/home_v2` backdrop | HomeArtBoundLayout.cs:21 | `Home3DV1/pieces/Startup_Backdrop_Finished` (role unverified: unclear) |
| `Home_Rail_Background_Clean_186x800` | HomeArtBoundLayout.cs:113 | `Home3DV1/pieces/Rail_Left_Body` (unreferenced) |
| `Home_Rail_Quests/WorldMap/Guild/Shop_*_96x96` | HomeArtBoundLayout.cs:124-127 | none |
| `Home_Empire_Tile_LabelClear`, `Home_Activities_Tile_LabelClear` | HomePagePresenter.cs:1232 | `Home3DV1/pieces/Tile_Hero_Empire` etc. (unreferenced) |
| `Home_ChatBar_EmptyShell_634x133` | HomePagePresenter.cs:2096 | `Home3DV1/pieces/Bar_Chat` (unreferenced) |
| `HomeV3/home_resource_gold_pill_v3` | HomePagePresenter.cs:2131 | `Home3DV1/pieces/Pill_Resource_Gold` (Piece() loader EmpireHomeChrome.cs:126) |
| `HomeV3/home_icon_story/cards/battle_v3` | EmpireHomeChrome.cs:266 | `Home3DV1/pieces/Nav_Plate_Story/Cards/Battle` (exist) |
| `HomeV3/home_tile_*_hero_v3`, `home_identity_frame_v3` | HomeV3UiLibrary.cs:13 | `Home3DV1/pieces/Tile_Hero_*`, `Identity_Frame` (unreferenced) |
| `UI/Backdrops/Zihan_City_NO NAMES` (tab hub) | HomePagePresenter.cs:2369 | unclear |

Home3DV1 unreferenced (23/36): Bar_Bottom_7, Bar_Bottom_Cap_L/R, Bar_Bottom_Ring_Tile, Bar_Chat, Button_Build_*, Card_Chapter, Identity_Frame, Medallion_Arrow/Lock, Nav_Plate_Build/Shop, Pills_Resources_3, Profile_Ring_Plate, Rail_Left_Body, Startup_Backdrop_Finished, Strip_Resources_Wide, Tile_Hero_*.

## Quests (DailyLoginQuestsPresenter.Kit.cs)

| Piece | file:line | Note |
|---|---|---|
| `PassKit/DailyLogin_Backdrop_Clean_1920x1080` (old) | Kit.cs:16 | `DailyLogin3DV1/Quests_Backdrop_1920x1080` exists; it is only referenced as a presence probe (`PassKit.Available || Resources.Load(...Quests_Backdrop...)`); which one is drawn: unclear |
| `UtilityPieces4DV1/DailyLoginQuests/*` | Kit.cs:56 | newest, in use |
| `Badges3DV1/Medal_Login7`, `ActivitiesHub3DV1/Icon_*`, `Shop3DV1/Chest_Featured_*` | Kit.cs:21-23,231-232 | cross-kit strays |
| `PassKit/DL_*` | PassKit.cs:10 | older twin of `UtilityPieces4DV1/DailyLoginQuests/DL_*` |

Unreferenced: `UtilityPieces4DV1/DailyLoginQuests` 16/34 (DL_Button_Blue_*, DL_Pill_*, DL_Plate_Square_*, DL_Row_*); `DailyLogin3DV1/pieces` 20/29 (Medallion_Day*, Button_Go_*, Row_Quest_*; some prefix?).

## Events (EventsPresenter.cs)

| Piece | file:line | Note |
|---|---|---|
| `EventsV3_3DV1/Event_Backdrop_1920x1080`, `EventsV3_3DV1/pieces/` | :211, :161 | current |
| `UtilityPieces4DV1/Events/EV_*` (UtilityPieceKit :323) | :325 | newest; EV_Button_Gold/GoldGlow/Grey used |
| `SpellObjects3DV1/<spell>` | :233 | icons |

Unreferenced (11/17): EV_Header_Banner, EV_Pass_Bar_Fill/Track, EV_Pass_Rail_Milestones, EV_Pedestal_* (6), EV_Time_Chip.

## Shop (ShopPresenter.Plates*.cs, ShopGemsPresenter.cs)

| Piece | file:line | Note |
|---|---|---|
| `Shop4DV1/plates/*` (10/10 referenced) | ShopPresenter.Plates.cs:13,91; PlatesFeatured.cs:51; PlatesSupplies.cs:88,140 | newest |
| `ShopKit/Shop_BackButton_Empty` (old) | ShopPresenter.Plates.cs:193; ShopGemsPresenter.cs:112 | candidate: `UtilityPieces4DV1/Small/SP_Back_Plate_Normal` (exists, unreferenced) |
| `Cards3DV1/Frame_Rarity*`, `CardBack_Full` | Plates.cs:122-123 | fine |
| Gems tab `Shop3DV1` | ShopGemsPresenter.cs:22 | dark panel over the 4DV1 plate (:44) |

## Chat (ChatSocialPresenter.cs, SocialBoardShell.cs, SocialKit.cs)

| Piece | file:line | Note |
|---|---|---|
| `MailChat3DV1/pieces/Backdrop_Chat_1920x1080`, `Row_Channel_Dark` | ChatSocialPresenter.cs:258,262 | newest; panel sprite set null (flat colour) |
| `SocialKit/Chat_ChannelRow_*`, `Chat_ChannelRow_Arrow`, `Mail_UnreadDot`, channel icons | ChatSocialPresenter.cs:821,862,863,875 (SocialKit.cs:15) | OLD 2D rows; per docs/ART_WIRING_2026-10-24.md `MailChat3DV1` has Row_Read/Unread, Field_Input, Button_Send_* (names not re-verified on disk here) |
| `ChatSocialV1/*` shells | HomeArtBoundLayout.cs:296; SocialBoardShell.cs | old; still drawn: unclear |

## WorldMap (WorldMapReviewKit.cs, WorldMapRealmScreen/View, Cc10 WorldMap)

| Piece | file:line | Note |
|---|---|---|
| `WorldMap3DV1/pieces/Backdrop_World_Clean`, `node_positions_ux74` | WorldMapReviewKit.cs:164,63; Cc10FrontierPresenter.cs:142 | current |
| `CC10/WorldMap/*` | Cc10FrontierPresenter.cs:313-314,2618-2705 | OLD CC10 atlas; no 3DV1 same-role atlas found: unclear |
| `WorldMapGround`, `Empire/` | WorldMapRealmView.cs:258,839 | ground art |

## GuildHall

| Piece | file:line | Note |
|---|---|---|
| `Guild4DV1/backdrops/*` (3) | GuildHallEntryPresenter.cs:12,953; GuildHallManagementPresenter.cs:50 | newest |
| `GuildPieces4DV2/{Members,Expedition,Store,...}` | GuildHallManagementPresenter.cs:81; GuildExpeditionPresenter.cs:448 | newest |
| `GuildLanding3DV1`, `GuildDonationsEmbassy3DV1` | GuildHallEntryPresenter.cs:208,822 | 3DV1, partly superseded by 4DV2 (unclear per tab) |
| `GuildV1`, `GuildOfficesV1`, `GuildLandingV1` | GuildKit.cs:12,29 | OLD 2D V1 |
| `GuildHallV1`, `GuildExpeditionV1` libs | GuildHallUiLibrary.cs:8; GuildExpeditionUiLibrary.cs:8 | old V1 |

## Story / Campaign

| Piece | file:line | Note |
|---|---|---|
| `Campaign3DV1/pieces/*` | CampaignMapPresenter.TwoLevel.cs:51; FlatMap.cs:103 | current |
| `Result3DV1` (stage clear) | TwoLevel.cs:247; CampaignMapPresenter.cs:2827 | current |
| `Campaign/Level2/UX36..UX53_CH1_*_Master_3840x2160` | TwoLevel.cs:408-471 | unclear |
| `CampaignMapV1`, `CampaignKit` | CampaignMapUiLibrary.cs:19,64 | old fallbacks |
| `Story3DV1` frames, cutouts, ring | Story/StoryOverlayPresenter.cs:68,671,1041,1099 | current; `Panel_Story_Dark_Wide` fused by design (docs/ART_WIRING_2026-10-24.md) |
| `RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2` | Story/StoryOverlayPresenter.cs:16 | OLD const; `Story3DV1/Frame_Dialogue` is used at :671 |

## Cards / Deck / Formation

| Screen | Piece | file:line | Note |
|---|---|---|---|
| Cards | `Cards3DV1/pieces` | CollectionPresenter.Cards3D.cs:28 | current |
| Cards | `DeckBuilderKit/Collection_TrayArrow_Right` | CollectionPresenter.cs:598 | OLD 2D; no Cards3DV1 arrow found: unclear |
| Cards | `CC10/CardTraining/ActionStates_4State_*` | CollectionPresenter.cs:716 | OLD CC10 atlas; `Cards3DV1/Evolution_*` exist (unreferenced) |
| Deck | `Cards3DV1`, `Chrome3DV1/TabTrio_*` | DeckBuilderPresenter.Cards3D.cs:24; DeckShellKit.cs:392 | current |
| Deck/Formation | `DeckBuilderKit/Collection_TrayArrow_Right` | DeckBuilderPresenter.cs:1373 | same old arrow |
| Formation | `Lineup3DV1/pieces` | DeckBuilderPresenter.cs:620; DeckShellKit.cs:90 | current |
| Formation | `Battle3DV1/Backdrop_Arena_Dark_NoGrid ?? BattleKit/Battle_Backdrop_Clean` | DeckBuilderPresenter.cs:819 | 3DV1 first, BattleKit fallback |
| Formation | `Battle4DV1/AvatarPlate_Left`, `Energy_Orb` | DeckBuilderPresenter.cs:830,865 | newest |
| Formation | `CleanPlates3DV1/Plate_Hall_Clean` | DeckShellKit.cs:337 | current |

Unreferenced: `Lineup3DV1/pieces` 19/45 (Banner_Left/Right, Cell_Frame_1..9 (prefix?), Class_Socket, NamePlate_Selected, Panel_Totals, Plate_Title_*); `Cards3DV1/pieces` 72/125 (Card_Tile_*, Class_*, Evolution_*, Deck_Tab_*, Chip_Filter_*, Gem_Element*; `Deck_Slot_01..12` is live via prefix at DeckBuilderPresenter.Cards3D.cs:605, so the real count is lower).

## Vanguard

| Piece | file:line | Note |
|---|---|---|
| `ActivitiesHub3DV1/pieces` | ActivitiesHubRevisedKit.cs:73 | current |
| `FieldOperations/FO_Backdrop_Clean`, `FO_TileFrame_9Patch`, `FO_Tile_*_Picture`, `FO_TitleStrip_Empty` | FieldOperationsHubKit.cs:12; ActivitiesHubRevisedKit.cs:25,87 | 2D approved plates, no 3D twin found: unclear |
| `HowItWorks3DV1` | FieldOperationsHubKit.cs:120 | current |

## VeinRelay

| Piece | file:line | Note |
|---|---|---|
| `VeinRelay3DV1/pieces/*` (16 refs) | Cc10FrontierPresenter.cs:2143,2380; VeinRelayPlay.cs:18; Cc10FrontierBoards.cs:756 | only kit, current |
| `CC10/VeinRelay/ResultStates_4State_*` | Cc10FrontierPresenter.cs:222 | OLD CC10 atlas |

## CommandCircuit (SoloCircuitPresenter.cs)

| Piece | file:line | Note |
|---|---|---|
| `UtilityPieces4DV1/CommandCircuit/*` | :290 | newest |
| `SoloCircuitV1/solo_circuit_backdrop_landscape_v1` | :44 | old; `CommandCircuit3DV1` has no backdrop per docs/ART_WIRING_2026-10-24.md: unclear |
| `CommandCircuit3DV1/pieces/Icon_Lock_Grey` | Cc10FrontierBoards.cs:407 | stray |
| `FeatureCircuit`, `FieldOperations` | SoloCircuitPresenter.cs | old |

Unreferenced (4/13): CC_Button_Blue/Green/Grey, CC_Plate_Wide_Medallion.

## Expedition (Missions) / Tavern

| Piece | file:line | Note |
|---|---|---|
| `Missions4DV1/Missions_CleanPlate_1920x1080` | Cc10FrontierBoards.cs:948 | newest, referenced |
| `MissionsV2/pieces/MV2_*` | Cc10FrontierBoards.cs:948 (`MvPieces`) | 25/25 not found literally (prefix?); older buttons |
| `Tavern3DV1/pieces` (Backdrop_Tavern_Clean, Row_Normal, Frame_Modal) | Cc10FrontierPresenter.cs:138-141; Boards.cs:794,1335,1354 | current |
| `ExpeditionScreens3DV1` | CargoReviewKit.cs:81; MemoryExpeditionPresenter.cs:468; EmpireExpeditionPresenter.cs:197 | current |
| `ExpeditionKit/*_Backdrop_Normal`, `*_SelectionShell` | ExpeditionKit.cs:12 | OLD 2D plates |
| `MemoryExpeditionV1`, `Backdrops` | MemoryExpeditionUiLibrary.cs:8; EmpireExpeditionPresenter.cs:86 | old |
| `CC10/{Tavern,MissionBoard,NPCEncounter,Cargo,Research,GuildTerritory}` atlases | Cc10FrontierPresenter.cs:215-221 | OLD |

## WarRoom (TacticalPuzzlePresenter.cs; route HomePagePresenter.cs:2329)

| Piece | file:line | Note |
|---|---|---|
| `UtilityPieces4DV1/WarRoom/{WR_Board_Tilted,WR_Frame_Brief,WR_Chip_Slot_1..3}` + prefix | :53-57,639 | newest |
| `UI/Backdrops/*` | TacticalPuzzlePresenter.cs | 2D backdrop |
| `WarRoom3DV1/Token_Unit_Crossed` | Cc10FrontierBoards.cs:1213 | stray |

Unreferenced (21/35): WR_Bar_*, WR_Button_{Blue,Gold,Green}_*, WR_Cost_Badge_*, WR_Order_Button_* (some prefix?).

## Spells

| Piece | file:line | Note |
|---|---|---|
| `SpellLibrary3DV1`, `SpellObjects3DV1` | SpellLoadoutPickerPresenter.Library3D.cs:18; LibraryV2.cs:19; Picker.cs:203,238 | current |
| `SpellLoadoutV1`, `SpellLoadout` shells | SpellLoadoutUiLibrary.cs:9,17; Picker.cs:88 | old bg, dimmed at LibraryV2.cs:84 |
| `SpellLoadoutKit` (in-battle picker) | GameBootstrap.cs:8239 | OLD; same role as `SpellLibrary3DV1` |
| `AvatarSpells3DV1/Spell_Orb_*, Spell_Tile_*` | GameBootstrap.cs:14864 | current |

## Avatar

| Piece | file:line | Note |
|---|---|---|
| `Avatar3DV1/pieces` (Piece3D) | AvatarPresenter.Kit3D.cs:48,71 | current; gate :75-76 |
| `Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080` | Kit3D.cs:49 | current |
| `AvatarKit/*` | AvatarPresenter.cs:60 | OLD fallback when kit3D is false |
| `RevampV2Approved/AvatarProfile/avatar_profile_states_v1` | AvatarPresenter.cs:95 | OLD fallback backdrop |
| `Settings3DV1` Rail_Row_Normal | AvatarPresenter.SummaryV2.cs:107,108,132 | cross-kit reuse |

## BattlePass

| Piece | file:line | Note |
|---|---|---|
| `UtilityPieces4DV1/BattlePass/BP_*` | BattlePassPresenter.Kit3D.cs:38 (16 uses) | newest |
| `EventsV3_3DV1/Event_Backdrop_1920x1080` | BattlePassPresenter.cs:98 | review build only |
| `PassKit/BP_*` | PassKit.cs:10 | OLD twin |
| `BattlePass3DV1` | Kit3D.cs (Guild3D.BattlePass); DailyLoginQuestsPresenter.Kit.cs:231 | older sibling |

Unreferenced (51/61): BP_Button_*, BP_Reward_Tile_{Claimed,Locked}_1..8, Normal_2..8 (prefix? likely built from an index).

## Settings

| Piece | file:line | Note |
|---|---|---|
| `Settings3DV1` via `Guild3D.Settings` | SettingsPresenter.cs:341,468,521,552,949 | current |
| `SettingsKit3DV1/SET_Frame` (+ SET_Rail_Plate_1..6) | :301-303 | current frame |
| `SettingsKit/Settings_Toggle_*_Empty` | :250 (KitRoot) | OLD; the comment at :271 says the Settings3DV1 `Toggle_On/Off` pieces are the target (existence on disk not verified) |

## Building_Castle / Barracks / Academy / Gate (EmpireBuildingDetailPresenter.cs)

| Piece | file:line | Note |
|---|---|---|
| `EmpireBuildingSheet3DV1/pieces` | :699 | newest |
| `EmpireBuildingDetailV1/Buildings/*_isometric_v1` | :489-493 | OLD; `Empire/Buildings3D` exists (EmpireBaseMap.cs:83); which wins here: unclear |
| `Empire/BuildingDetail/Embassy_Detail_Shell_Normal_1920x1080` | :183 | OLD 2D shell |
| `RevampV2Approved/BuildingDetail/building_detail_v2` | :280 | OLD 2D plate |

## Battle HUD: pair table (Battle4DV1 loads vs Battle3DV1 / BattleArenaV3)

Battle4DV1 is the newer kit. The 3DV1/V3 column is the fallback chained with `??` unless noted.

| Battle4DV1 piece | file:line | Battle3DV1 / BattleArenaV3 on disk | Verdict |
|---|---|---|---|
| `AvatarPlate_Left` | BattleArenaV3View.cs:510; DeckBuilderPresenter.cs:830 | `Plate_Name_Player_Blue`, `Avatar_Player`; V3 `BA_NamePlate_You_HP` | 4DV1 wins, 3DV1 fallback |
| `AvatarPlate_Right` | BattleArenaV3View.cs:511 | `Plate_Name_Enemy_Red`, `Avatar_Enemy`; V3 `BA_NamePlate_Enemy_HP` | same |
| `Timeline_Strip_Empty` | BattleArenaV3View.cs:537 (then `.enabled = false`) | `Bar_Timeline` (3DV1), V3 `BA_Timeline_Bar_Frame_Empty` | loaded then hidden |
| `ReinforceColumn_Frame` | BattleArenaV3View.cs:583 | `Rail_Reserve` (3DV1), V3 `BA_HandRail` | GAP: GameBootstrap.cs:8328 loads `Rail_Reserve` directly |
| `HandCard_Frame` | GameBootstrap.cs:14892,14948 | `Frame_Hand_Card` (3DV1, GameBootstrap.cs:14947) | 4DV1 overrides :14947; first load redundant |
| `HpGauge_Empty/Blue/Red` | BattleArenaV3View.cs:787; CombatStageParts.cs:17 | none (3DV1 `Gauge_*` are ATK/OVF, unreferenced) | no replacement |
| `Orb_Dark/Blue/White` | BattleArenaV3View.cs:548,549 | V3 `BA_Orb_Empty/Lit` (fallback :548); 3DV1 `Orb_Energy_Ring` | 4DV1 wins; `Orb_White` has no fallback |
| `Energy_Orb` | DeckBuilderPresenter.cs:865 | 3DV1 `Orb_Energy_Ring` | GAP: BattleCombatHud.cs:41 uses `Orb_Energy_Ring` (3DV1) for the enemy orb |
| `Button_Confirm_{Dim,Glow}`, `Button_Undo_{Normal,Dim}` | GameBootstrap.cs:14735 (`SkinBattle4Button`, call :14684) | 3DV1 `Button_Confirm_*`, `Button_Cancel_*` via `SkinBattleButton` (:14586-14606; calls :14632-14633) | Confirm uses 4DV1 at :14684 only; Cancel/Home/Auto/Speed/Reset stay 3DV1 (:14633-14637,14684), 4DV1 has no Home/Speed/Reset |
| `Toggle_On/Off` | GameBootstrap.cs:14747 | 3DV1 `Toggle_AutoBattle` (unreferenced), `Button_Auto` (:14635) | 4DV1 wins |
| `CardStack_Icon` | BattleArenaV3View.cs:621 | none | no replacement |
| `Arena_Floor_Close` | BattleOvals.cs:6 (measure only) | `BattlePlate/Plate_Final` is the floor (BattlePlateSlots.cs:46,136) | superseded; `Board_Plate` named in manifest and BattleArenaV3Layout.cs:38 is NOT on disk |

Other Battle loads still on an older tier:

| Old load | file:line | Newer file on disk |
|---|---|---|
| `BattleKit/Battle_Backdrop_Clean_1920x1080` (fallback) | BattleArenaV3View.cs:471; GameBootstrap.cs:4359,4381 | `Battle3DV1/Backdrop_Arena_Dark_NoGrid` (already first) |
| `BattleKit` `Battle_LevelBadge_Empty`, `Battle_AutoBattle_Locked_Empty` | GameBootstrap.cs:5467,7285 | `Battle3DV1/Button_Auto`; no level-badge twin found |
| `BattleKitV2` `B2_HandTray_Cradle_FrameRing`, `B2_GoldButton_Empty`, `B2_TrayArrow_L/R`, `B2_ReinforcePlus_Button` | GameBootstrap.cs:4482,4544,6744,8372,9682 | `Battle3DV1/Marker_Reinforcements` (GameBootstrap.cs:14664), `Frame_Hand_Tray` (OptionalBattleArt.cs:15, only if present), `Battle4DV1/HandTray` (unreferenced). The pre-V3 strip is hidden once the V3 view builds, so check whether these still draw before touching them |
| `SpellLoadoutKit/*` | GameBootstrap.cs:8239 | `AvatarSpells3DV1/Spell_Tile_*` (GameBootstrap.cs:14864) |
| `Battle3DV1/Plaque_Lane_*_Blue`, `Plate_Lane_Player` | BattleLaneLegend.cs:16,24 | `_Red` plaques and `Plate_Lane_Enemy` exist, unreferenced |

## Battle: dead files (stem not found in Assets/Scripts)

- `Battle4DV1/pieces` (19): Button_Confirm_{BluePressed,Grey,Normal}, Button_Undo_{Blue,BluePressed,Glow,Grey}, SkillColumn_Frame, SpellSlot_1..4, Timeline_Strip_Lit (HpGauge_*, Button_Confirm_Glow/Dim, Button_Undo_Normal/Dim are live via prefix). `HandTray`, `Slot_Empty`, `Orb_Purple` also have no load (docs/ART_WIRING_2026-10-24.md agrees).
- `Battle3DV1/pieces` (39): Base_Unit_{Blue,Red,Wide}, Board_Tiered_3Lane, Button_Start, Decal_Selected_{Blue,Red}, Frame_Hand_Tray_EmptySlot, Gauge_{Attack_Sword,Overflow}_{Fill,Frame}, Marker_Cell_* (6), Pips_{Cost,Energy}_*, Plaque_Lane_*_Red (3), Plate_Attack_Red, Plate_Lane_Enemy, Plate_Unit_{Enemy,Player}, Rail_Hand_{Banner,Right}, Rail_Spells_Orb, Toggle_AutoBattle. (Button_Cancel/Confirm/Home/Auto/Speed/Reset are live via `SkinBattleButton` prefix.)
- `BattleArenaV3` (8): BA_AvatarRing_{Enemy_Red,Player_Blue}, BA_HandRail_DownChevron, BA_HandRail_ScrollTrack_Empty, BA_NamePlate_{Enemy,You}_HP, BA_SlotFrame_{Blue,Red}_NearSquare.
- `BattleKit` (15): EnemyDeckFan, HandCard_CostDiamond_Empty, HandCard_Crown, HandCard_Frame_Ring, Icon_Heart, Icon_Sword, NextDots_*, PlayerPortrait_Ring, ReinforcePlus_Button, SelectedCard_GlowFrame_Ring, SpellOrb_Small_1..3, TokenRow_FiveSlots_Emblem.
- `BattleKitV2` (2): B2_HandCard_Flat_FrameRing, B2_HandCard_Selected_Gold_FrameRing.

## Result overlay (GameBootstrap.cs 9494-10150, 12825; BattleResultRewards.cs)

| Piece | file:line | Newest? / pair |
|---|---|---|
| `Result3DV1` Banner_Victory_Green / Banner_Defeat (+Banner_Victory) | GameBootstrap.cs:9868,9874 | current |
| `Result3DV1` Star_Arc_Plate, Star_Earned, Star_Unearned | :9797,9804 | current |
| `Result3DV1` Reward_Tile_L/M/S | :10089 | current |
| `Result3DV1` Button_Retry/NextStage/CampaignMap, Emblem_Swords/MapPin | :10146-10148 (`Style`, :10120) | current |
| `Tavern3DV1/Button_Danger_Normal` (Retry on Defeat) | :10120 | borrowed from Tavern kit |
| `ResultKit/Victory_Backdrop_Clean`, `Defeat_Backdrop_Clean` | :9867; kit gate :12825 | OLD 2D; no Result3DV1 backdrop on disk |
| `ResultKit/RES_Chest_Open` | :9903 | OLD 2D; no Result3DV1 chest |
| `RES_RewardTile1_Gold/2_Green/3_Bronze` | :10063 | OLD 2D art beneath the Result3DV1 tile frames |
| `ResultKit/RES_Banner_Victory` | :12825 | presence probe only |
| `Battle/Runtime/BattleRevealChrome_Approved` -> `RevampV2Approved/BattleResult/battle_result_v2` | :9496,9497,9543,9560 | OLD approved plate; whether Result3DV1 covers it: unclear |
| `Chrome3DV1/Toast_Plate`, `Tooltip_Frame` | :9879,9880 | current |
| `KeepResultTextOnTop` | call :9875, definition :9979 | z-order helper, no art |
| BattleResultRewards.cs | :45-50 | data only (GOLD/MATERIALS formats), no art |

Result dead files: `PassKit/RES_Banner_Defeat`, `RES_Button_*`, `RES_Icon_*` (0 refs), `Result3DV1/Reveal_Card_Frame`.

## Worst offenders

1. Battle HUD mixes four eras (4DV1/3DV1/BattleKitV2/BattleKit) with about 80 unreferenced Battle pieces; GameBootstrap.cs:14632-14637 still skins Cancel/Home/Auto/Speed/Reset from 3DV1 and :8328 loads `Rail_Reserve` (3DV1).
2. Home binds `RevampV2Approved/Home` backdrop, rail, tiles, chat bar (HomeArtBoundLayout.cs:21,113,124-127; HomePagePresenter.cs:1232,2096) while 23 of 36 `Home3DV1` pieces are unreferenced.
3. Result overlay: `ResultKit` backdrop, `RES_Chest_Open`, `RES_RewardTile*` are 2D under the Result3DV1 frames (GameBootstrap.cs:9867,9903,10063).
4. Cards/Deck/Formation: `DeckBuilderKit/Collection_TrayArrow_Right` (CollectionPresenter.cs:598, DeckBuilderPresenter.cs:1373) and the `CC10/CardTraining` atlas.
5. Frontier: `CC10/*` atlases (Cc10FrontierPresenter.cs:215-222,313-314) and `MissionsV2` buttons are older than `Missions4DV1`/`Tavern3DV1`.
6. Chat: `SocialKit` 2D rows (ChatSocialPresenter.cs:821-875) next to `MailChat3DV1`.
7. Settings: `SettingsKit` toggles (SettingsPresenter.cs:250) vs `Settings3DV1`.
8. Buildings: `EmpireBuildingDetailV1` isometrics, `RevampV2Approved/BuildingDetail`, `Empire/BuildingDetail/Embassy_*` (EmpireBuildingDetailPresenter.cs:183,280,489-493) beside `EmpireBuildingSheet3DV1`.
9. Large unused 4DV1 sets: BattlePass 51/61, WarRoom 21/35, DailyLoginQuests 16/34, Events 11/17, Small 8/8 (some prefix-built; verify before deleting).
10. Quests backdrop: `PassKit/DailyLogin_Backdrop` (Kit.cs:16) while `DailyLogin3DV1/Quests_Backdrop_1920x1080` exists.
