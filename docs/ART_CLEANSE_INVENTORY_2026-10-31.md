# Art cleanse inventory (MT-163, 2026-10-31)

Read-only. Nothing was deleted, moved or changed; no Unity run. Integration HEAD at the scan: see the commit of this file. Scanned: `Assets/Resources` (4069 files, 1505 MB on disk).

**Assets/Resources ships in the Android build.** Everything under it is packed into the app whether or not any code loads it (Unity includes the whole Resources folder). The last measured packed size of Resources is 202 MB of a 179.7 MB Play download (`docs/MT119_PACKED_ASSETS_BY_FOLDER.md`), so a file that code never loads still costs download size. The packed MB below are ESTIMATES: the file's share of its folder's measured packed size (MT-119, two folder levels) or the overall ratio 0.13 where the folder was not measured.

**Correction (MT-166 re-check, 2026-10-31):** the first version of this file listed five `UI/*/Runtime` backdrop folders (EmpireExpedition, MemoryExpedition, TacticalPuzzle, SoloCircuit, PermitWeekKey) as unreferenced. They are loaded by `RuntimeBackdropLibrary`, which builds the path at run time as `$"UI/{folder}/Runtime/{surface}_Finished_Backdrop_1920x1080"`; the scan did not read interpolated paths. Presenters call it with those names (`EmpireExpeditionPresenter.cs:90`, `MemoryExpeditionPresenter.cs:121`, `PermitWeekKeyPresenter.cs:89`, `TacticalPuzzlePresenter.cs`) and `RuntimeBackdropLibraryTests` loads all five. The scan now reads interpolated and formatted path patterns, so those folders are PREFIX-BUILT and the A-lines are renumbered: old A7 (Home/Backgrounds) is now A2, old A8 to A3, A9 to A4, A10 to A5, A11 to A6, A15 to A10. Totals below are the corrected ones. Anyone who approved line ids from the first version must re-approve against this version.

## How a file is classified

| Class | Meaning |
|---|---|
| REFERENCED | its path, or its file name (6+ characters), appears as a string literal in runtime code (`Assets/Scripts`), or in a runtime data file under Resources (Config JSON and similar), or a material/asset references its GUID |
| PREFIX-BUILT | no literal names it, but code builds the name at run time: a directory root concatenated with a variable (`"UI/Standees/" + id`), a name prefix (`"Icon_" + n`), or `LoadAll`; the prefix and its code line are given |
| TEST-ONLY | named only in `Assets/Tests` or `Assets/Editor` |
| NAMED-IN-JSON | named only in a `plate_text_fields_*.json` or kit manifest (a measured text plate for a screen; no code loads it) |
| UNREFERENCED | none of the above |
Limits: a file loaded through a name read from a savegame, a server answer or a string table that is not under Resources would look UNREFERENCED. A piece used inside a baked sheet (one picture) cannot be seen. The older `artifacts/unused_resources_scan.csv` marks 3,941 of 3,956 files USED because it counts any dynamic directory load as using the whole directory; this scan is stricter, so it finds more unused files. Its 15 CANDIDATE rows are all UNREFERENCED here too (see A-lines).

## Totals

| Class | Files | MB on disk | Est. packed MB |
|---|---:|---:|---:|
| REFERENCED | 1809 | 869.9 | 113.4 |
| PREFIX-BUILT | 1807 | 568.1 | 75.2 |
| TEST-ONLY | 19 | 9.2 | 1.9 |
| NAMED-IN-JSON | 220 | 23.0 | 3.2 |
| UNREFERENCED | 214 | 35.2 | 6.3 |
| **All** | **4069** | **1505.4** | **202.0** |

## 1. Every folder under Assets/Resources

Top-level folders, and the folders under `UI`. 'Unref' = UNREFERENCED + TEST-ONLY + NAMED-IN-JSON.

| Folder | Files | MB | REFERENCED | PREFIX-BUILT | Unref files | Unref MB | Est. packed MB (folder, MT-119) |
|---|---:|---:|---:|---:|---:|---:|---:|
| `UI/StoryBackdrops` | 53 | 117.6 | 28 | 24 | 1 | 0.0 | 7.4 |
| `UI/Empire` | 117 | 114.6 | 84 | 22 | 11 | 2.5 | 13.9 |
| `UI/Standees` | 120 | 93.2 | 81 | 39 | 0 | 0.0 | 24.6 |
| `UI/Icons` | 21 | 86.6 | 7 | 14 | 0 | 0.0 | 1.1 |
| `UI/Effects` | 19 | 66.5 | 0 | 19 | 0 | 0.0 | 4.0 |
| `UI/Campaign` | 6 | 64.1 | 6 | 0 | 0 | 0.0 | 0.8 |
| `CardArt` | 85 | 39.8 | 85 | 0 | 0 | 0.0 | 6.3 |
| `UI/CC10` | 36 | 39.6 | 21 | 15 | 0 | 0.0 | 2.4 |
| `Audio` | 75 | 32.3 | 54 | 21 | 0 | 0.0 | - |
| `UI/Story3DV1` | 51 | 31.8 | 36 | 14 | 1 | 0.0 | 3.3 |
| `UI/Lineup3DV1` | 47 | 28.9 | 20 | 27 | 0 | 0.0 | 2.6 |
| `UI/WorldMap3DV1` | 117 | 28.4 | 89 | 28 | 0 | 0.0 | 3.6 |
| `UI/RevampV2Approved` | 19 | 23.9 | 13 | 1 | 5 | 10.3 | 1.6 |
| `UI/WarRoom3DV1` | 39 | 23.1 | 21 | 17 | 1 | 0.0 | 1.3 |
| `UI/ExpeditionKit` | 6 | 23.0 | 0 | 6 | 0 | 0.0 | 1.0 |
| `UI/CardTiles` | 87 | 21.8 | 1 | 86 | 0 | 0.0 | 8.9 |
| `UI/Portraits` | 20 | 19.1 | 13 | 7 | 0 | 0.0 | 2.7 |
| `UI/Cards3DV1` | 127 | 17.9 | 49 | 78 | 0 | 0.0 | 4.3 |
| `UI/Battle3DV1` | 69 | 15.0 | 19 | 49 | 1 | 0.0 | 2.3 |
| `UI/VFX` | 45 | 14.8 | 16 | 29 | 0 | 0.0 | 4.0 |
| `UI/EmpireBuildingDetailV1` | 6 | 13.8 | 5 | 0 | 1 | 2.1 | 1.9 |
| `UI/Shop3DV1` | 68 | 13.4 | 32 | 35 | 1 | 0.0 | 2.4 |
| `UI/ShopV1` | 44 | 12.4 | 20 | 24 | 0 | 0.0 | 2.4 |
| `UI/Frames` | 14 | 11.7 | 7 | 7 | 0 | 0.0 | 1.5 |
| `UI/HomeV3` | 12 | 11.4 | 6 | 6 | 0 | 0.0 | 2.2 |
| `UI/SpellLoadout` | 4 | 11.3 | 4 | 0 | 0 | 0.0 | 1.4 |
| `UI/PassKit` | 36 | 10.9 | 13 | 23 | 0 | 0.0 | 1.3 |
| `UI/TacticalPuzzleV1` | 7 | 10.9 | 5 | 0 | 2 | 4.2 | 2.0 |
| `UI/SpellObjects3DV1` | 73 | 10.9 | 48 | 25 | 0 | 0.0 | 1.9 |
| `UI/RewardFx` | 18 | 10.5 | 18 | 0 | 0 | 0.0 | 2.5 |
| `UI/MailChat3DV1` | 39 | 10.1 | 21 | 17 | 1 | 0.0 | 1.2 |
| `UI/DailyLogin3DV1` | 31 | 10.0 | 17 | 8 | 6 | 1.2 | 1.2 |
| `UI/Home` | 7 | 9.8 | 6 | 0 | 1 | 4.3 | 1.4 |
| `Baked3D` | 44 | 9.7 | 43 | 1 | 0 | 0.0 | - |
| `UI/GuildDonationsEmbassy3DV1` | 41 | 9.6 | 23 | 7 | 11 | 0.5 | 1.1 |
| `UI/BattleArenaV3` | 24 | 9.6 | 10 | 14 | 0 | 0.0 | 0.7 |
| `UI/CampaignMapV1` | 9 | 9.5 | 9 | 0 | 0 | 0.0 | 1.4 |
| `Cinematics` | 6 | 9.4 | 6 | 0 | 0 | 0.0 | - |
| `UI/ExpeditionScreens3DV1` | 52 | 9.2 | 28 | 23 | 1 | 0.0 | 1.9 |
| `UI/SpellLibrary3DV1` | 33 | 9.2 | 28 | 4 | 1 | 0.0 | 0.8 |
| `UI/QuestsSettingsV1` | 38 | 8.2 | 1 | 37 | 0 | 0.0 | 0.7 |
| `UI/Battle4DV1` | 39 | 8.0 | 17 | 17 | 5 | 0.4 | 0.8 |
| `UI/ResultKit` | 7 | 8.0 | 7 | 0 | 0 | 0.0 | 0.5 |
| `UI/Battle` | 26 | 7.9 | 2 | 24 | 0 | 0.0 | 2.9 |
| `UI/GuildMembers3DV1` | 42 | 7.6 | 23 | 15 | 4 | 0.8 | 1.3 |
| `Diorama` | 6 | 7.4 | 6 | 0 | 0 | 0.0 | - |
| `UI/LoginOnboarding3DV1` | 37 | 7.0 | 16 | 20 | 1 | 0.0 | 1.4 |
| `UI/DeckBuilderKit` | 94 | 6.9 | 19 | 75 | 0 | 0.0 | 1.6 |
| `UI/Borders` | 10 | 6.6 | 0 | 0 | 10 | 6.6 | 2.2 |
| `UI/SpellLoadoutKit` | 46 | 6.5 | 29 | 17 | 0 | 0.0 | 0.9 |
| `UI/VeinRelay3DV1` | 40 | 6.5 | 11 | 25 | 4 | 0.9 | 0.8 |
| `UI/ShopV2` | 66 | 6.2 | 24 | 42 | 0 | 0.0 | 0.8 |
| `UI/Campaign3DV1` | 32 | 6.2 | 20 | 11 | 1 | 0.0 | 1.1 |
| `UI/GuildLandingV1` | 30 | 6.1 | 6 | 24 | 0 | 0.0 | 0.4 |
| `UI/SocialKit` | 61 | 6.0 | 24 | 37 | 0 | 0.0 | 1.4 |
| `UI/EmpireExpedition` | 2 | 5.9 | 0 | 2 | 0 | 0.0 | 0.3 |
| `UI/AcademyResearch3DV1` | 36 | 5.8 | 0 | 18 | 18 | 5.0 | 0.5 |
| `UI/Avatar3DV1` | 34 | 5.7 | 12 | 21 | 1 | 0.0 | 1.0 |
| `UI/Shop` | 3 | 5.7 | 2 | 1 | 0 | 0.0 | 0.4 |
| `Fonts` | 24 | 5.5 | 9 | 15 | 0 | 0.0 | 5.5 |
| `UI/MemoryExpedition` | 1 | 5.4 | 0 | 1 | 0 | 0.0 | 0.1 |
| `UI/Beta113` | 3 | 5.4 | 1 | 1 | 1 | 0.2 | 0.5 |
| `UI/GuildMembersOffices` | 1 | 5.3 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/SpellLoadoutV1` | 4 | 5.3 | 4 | 0 | 0 | 0.0 | 0.5 |
| `UI/Backdrops` | 21 | 5.3 | 15 | 0 | 6 | 0.8 | 0.8 |
| `UI/PermitWeekKeyV1` | 4 | 5.3 | 4 | 0 | 0 | 0.0 | 0.5 |
| `UI/TacticalPuzzle` | 1 | 5.3 | 0 | 1 | 0 | 0.0 | 0.1 |
| `UI/GuildExpeditionV1` | 4 | 5.3 | 4 | 0 | 0 | 0.0 | 0.5 |
| `UI/SoloCircuit` | 1 | 5.2 | 0 | 1 | 0 | 0.0 | 0.1 |
| `UI/CampaignKit` | 29 | 5.2 | 18 | 0 | 11 | 0.2 | 0.4 |
| `UI/GuildHall` | 2 | 5.2 | 0 | 2 | 0 | 0.0 | 0.3 |
| `Localization` | 17 | 5.2 | 2 | 15 | 0 | 0.0 | 4.5 |
| `UI/AvatarKit` | 24 | 5.1 | 8 | 16 | 0 | 0.0 | 0.5 |
| `UI/EmpireStatesKit` | 48 | 5.0 | 13 | 35 | 0 | 0.0 | 0.7 |
| `UI/DailyLoginQuests` | 2 | 5.0 | 2 | 0 | 0 | 0.0 | 0.3 |
| `UI/PermitWeekKey` | 1 | 5.0 | 0 | 1 | 0 | 0.0 | 0.1 |
| `UI/Home3DV1` | 37 | 5.0 | 2 | 34 | 1 | 0.0 | 1.0 |
| `UI/ActivitiesHub3DV1` | 62 | 4.9 | 15 | 46 | 1 | 0.0 | 0.8 |
| `UI/Friends3DV1` | 17 | 4.9 | 11 | 0 | 6 | 0.5 | 0.5 |
| `UI/StartupSoftLanding` | 3 | 4.8 | 3 | 0 | 0 | 0.0 | 0.4 |
| `UI/MissionsV2` | 26 | 4.7 | 2 | 24 | 0 | 0.0 | 0.5 |
| `UI/BattleKit` | 23 | 4.7 | 8 | 15 | 0 | 0.0 | 0.3 |
| `UI/FeatureCircuit` | 1 | 4.6 | 0 | 1 | 0 | 0.0 | 0.1 |
| `UI/Avatar` | 1 | 4.6 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/GuildExpedition` | 2 | 4.6 | 1 | 1 | 0 | 0.0 | 0.3 |
| `UI/CommandCircuit3DV1` | 29 | 4.6 | 11 | 17 | 1 | 0.0 | 0.9 |
| `UI/Tavern3DV1` | 41 | 4.6 | 11 | 18 | 12 | 3.1 | 0.5 |
| `VFX` | 7 | 4.5 | 3 | 4 | 0 | 0.0 | 1.1 |
| `UI/EmpireBuildingSheet3DV1` | 17 | 4.4 | 9 | 7 | 1 | 0.0 | 0.7 |
| `UI/FrontierV3_3DV1` | 75 | 4.4 | 30 | 3 | 42 | 0.8 | 0.9 |
| `UI/MemoryExpeditionV1` | 3 | 4.3 | 2 | 1 | 0 | 0.0 | 0.5 |
| `UI/Progress3DV1` | 14 | 4.2 | 8 | 5 | 1 | 0.0 | 0.8 |
| `UI/ChatSocialV1` | 4 | 4.2 | 4 | 0 | 0 | 0.0 | 0.6 |
| `UI/BattleLaunchV1` | 1 | 4.0 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/Settings3DV1` | 43 | 3.9 | 27 | 8 | 8 | 1.3 | 0.7 |
| `UI/FieldOperations` | 12 | 3.8 | 8 | 4 | 0 | 0.0 | 0.4 |
| `UI/GuildHallV1` | 6 | 3.4 | 1 | 5 | 0 | 0.0 | 0.3 |
| `UI/EventsV3_3DV1` | 33 | 3.4 | 17 | 15 | 1 | 0.0 | 0.5 |
| `UI/VipSubscriptionV1` | 2 | 3.3 | 2 | 0 | 0 | 0.0 | 0.6 |
| `UI/SharedFoundation` | 8 | 3.0 | 8 | 0 | 0 | 0.0 | 0.7 |
| `UI/PackOpen` | 4 | 3.0 | 4 | 0 | 0 | 0.0 | 0.8 |
| `UI/Result3DV1` | 22 | 2.9 | 11 | 10 | 1 | 0.0 | 0.5 |
| `UI/FrontierV2` | 38 | 2.8 | 0 | 0 | 38 | 2.8 | 0.4 |
| `UI/Empire3DV1` | 40 | 2.8 | 20 | 19 | 1 | 0.0 | 0.6 |
| `UI/Bazaar3DV1` | 17 | 2.8 | 0 | 4 | 13 | 2.4 | 0.5 |
| `UI/AvatarSpells3DV1` | 32 | 2.7 | 5 | 26 | 1 | 0.0 | 0.4 |
| `UI/GuildV1` | 30 | 2.7 | 2 | 28 | 0 | 0.0 | 0.4 |
| `UI/GuildResearchV2` | 30 | 2.7 | 0 | 0 | 30 | 2.7 | 0.4 |
| `UI/StatusIcons` | 35 | 2.6 | 7 | 0 | 28 | 2.0 | 0.8 |
| `UI/EmptyStatesV1` | 12 | 2.4 | 5 | 0 | 7 | 2.1 | 0.8 |
| `UI/AvatarStory` | 1 | 2.2 | 0 | 0 | 1 | 2.2 | 0.4 |
| `UI/GuildResearchExpedition3DV1` | 59 | 2.2 | 28 | 0 | 31 | 1.1 | 0.4 |
| `UI/Story` | 1 | 2.1 | 1 | 0 | 0 | 0.0 | 0.4 |
| `UI/LoginAvatarEventsV2` | 42 | 2.1 | 0 | 0 | 42 | 2.1 | 0.4 |
| `UI/StoryMapV2` | 24 | 2.1 | 0 | 0 | 24 | 2.1 | 0.3 |
| `UI/DailyLoginQuestsV1` | 1 | 2.0 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/BattlePass3DV1` | 13 | 2.0 | 10 | 0 | 3 | 0.3 | 0.3 |
| `UI/GuildRankings3DV1` | 29 | 2.0 | 13 | 9 | 7 | 0.1 | 0.4 |
| `UI/GuildLanding3DV1` | 12 | 2.0 | 11 | 0 | 1 | 0.0 | 0.4 |
| `UI/CardKitV2` | 23 | 2.0 | 11 | 12 | 0 | 0.0 | 0.5 |
| `UI/GuildStore3DV1` | 30 | 1.8 | 12 | 12 | 6 | 0.2 | 0.4 |
| `UI/Chrome3DV1` | 17 | 1.8 | 6 | 10 | 1 | 0.0 | 0.3 |
| `UI/FrontierHub3DV1` | 38 | 1.6 | 9 | 21 | 8 | 0.6 | 0.4 |
| `UI/GuildMarks` | 60 | 1.4 | 4 | 56 | 0 | 0.0 | 0.5 |
| `UI/SoloCircuitV1` | 1 | 1.4 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/EnemyCrestsV1` | 5 | 1.3 | 0 | 5 | 0 | 0.0 | 0.3 |
| `UI/Tutorial3DV1` | 13 | 1.2 | 5 | 7 | 1 | 0.0 | 0.3 |
| `UI/Badges3DV1` | 20 | 1.1 | 13 | 6 | 1 | 0.0 | 0.2 |
| `UI/ShopKit` | 53 | 1.1 | 35 | 18 | 0 | 0.0 | 0.9 |
| `UI/Icons3D` | 40 | 1.0 | 3 | 37 | 0 | 0.0 | 0.2 |
| `UI/CleanPlates3DV1` | 9 | 1.0 | 1 | 7 | 1 | 0.0 | 0.3 |
| `UI/PackOpenKit` | 21 | 0.9 | 14 | 7 | 0 | 0.0 | 0.7 |
| `UI/HowItWorks3DV1` | 22 | 0.9 | 9 | 12 | 1 | 0.0 | 0.2 |
| `UI/Buttons` | 4 | 0.7 | 3 | 0 | 1 | 0.2 | 0.2 |
| `UI/GuildCrests3DV1` | 7 | 0.6 | 0 | 6 | 1 | 0.0 | 0.1 |
| `UI/Slots` | 10 | 0.6 | 0 | 1 | 9 | 0.5 | 0.1 |
| `UI/Splash` | 1 | 0.5 | 1 | 0 | 0 | 0.0 | 0.1 |
| `UI/CurrencyIcons` | 32 | 0.4 | 0 | 32 | 0 | 0.0 | 0.2 |
| `UI/SettingsKit` | 18 | 0.4 | 2 | 16 | 0 | 0.0 | 0.6 |
| `UI/GuildOfficesV1` | 27 | 0.4 | 5 | 22 | 0 | 0.0 | 0.3 |
| `UI/StoryKit` | 5 | 0.3 | 3 | 0 | 2 | 0.0 | 0.1 |
| `UI/Popups3DV1` | 3 | 0.3 | 2 | 0 | 1 | 0.0 | 0.1 |
| `UI` | 58 | 0.3 | 30 | 28 | 0 | 0.0 | 0.3 |
| `UI/BattleKitV2` | 8 | 0.2 | 5 | 3 | 0 | 0.0 | 0.1 |
| `UI/Popups` | 3 | 0.2 | 0 | 1 | 2 | 0.1 | 0.0 |
| `UI/LoadingSigilV1` | 8 | 0.1 | 0 | 0 | 8 | 0.1 | 0.4 |
| `Config` | 20 | 0.1 | 20 | 0 | 0 | 0.0 | 0.1 |
| `UI/Bars` | 3 | 0.1 | 3 | 0 | 0 | 0.0 | 0.0 |
| `UI/VipSubscriptionV2` | 1 | 0.1 | 1 | 0 | 0 | 0.0 | 0.0 |
| `UI/EvolutionIcons` | 2 | 0.1 | 2 | 0 | 0 | 0.0 | - |
| `UI/MicroIcons` | 16 | 0.1 | 2 | 14 | 0 | 0.0 | 0.0 |
| `Data` | 6 | 0.0 | 6 | 0 | 0 | 0.0 | 0.0 |
| `Shaders` | 12 | 0.0 | 6 | 6 | 0 | 0.0 | 0.3 |
| `BillingMode.json` | 1 | 0.0 | 0 | 0 | 1 | 0.0 | - |

### Runtime-built name prefixes (PREFIX-BUILT), with the code line

| Prefix | Files it covers | MB | Code line |
|---|---:|---:|---|
| `dir UI/Icons/` | 14 | 75.7 | `Assets/Scripts/UI/HomeV3UiLibrary.cs:256` |
| `dir UI/Effects/An7b/` | 15 | 55.4 | `Assets/Scripts/UI/An7bEffects.cs:24` |
| `dir UI/StoryBackdrops/Story_CH` | 24 | 54.6 | `Assets/Scripts/UI/BattleArenaV3View.cs:146` |
| `pattern UI/{folder}/Runtime/{surface}_Finished_Backdrop_1920x1080` | 8 | 41.2 | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:34` |
| `dir UI/Standees/Figures3D/` | 20 | 26.3 | `Assets/Scripts/UI/ChatSocialPresenter.cs:362` |
| `dir UI/Standees/Anim/Standee_Anim_` | 16 | 26.3 | `Assets/Scripts/UI/StandeeAnimation.cs:117` |
| `dir UI/ExpeditionKit/` | 6 | 23.0 | `Assets/Scripts/UI/ExpeditionKit.cs:12` |
| `dir UI/CardTiles/V1/` | 86 | 21.8 | `Assets/Scripts/UI/CardTileCompositionV1.cs:20` |
| `dir UI/Empire/BuildingDetail/` | 12 | 18.5 | `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:242` |
| `dir UI/Lineup3DV1/pieces/` | 26 | 11.1 | `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:92` |
| `dir UI/WarRoom3DV1/pieces/` | 17 | 9.5 | `Assets/Scripts/UI/TacticalPuzzlePresenter.cs:611` |
| `dir UI/Battle3DV1/pieces/` | 49 | 9.4 | `Assets/Scripts/UI/BattleHud3D.cs:30` |
| `pattern UI/Frames/{tier}` | 6 | 9.2 | `Assets/Scripts/UI/GameBootstrap.cs:5157` |
| `dir UI/Story3DV1/pieces/` | 14 | 8.8 | `Assets/Scripts/Story/StoryOverlayPresenter.cs:992` |
| `dir UI/HomeV3/` | 6 | 8.4 | `Assets/Scripts/UI/HomeV3UiLibrary.cs:13` |
| `dir UI/QuestsSettingsV1/` | 37 | 7.9 | `Assets/Scripts/UI/DailyLoginQuestsPresenter.Kit.cs:457` |
| `dir UI/Effects/An12/` | 2 | 7.6 | `Assets/Scripts/UI/An7bEffects.cs:113` |
| `dir UI/Cards3DV1/pieces/` | 77 | 7.1 | `Assets/Scripts/UI/CardFaceKitV2.cs:150` |
| `dir UI/VFX/` | 17 | 6.9 | `Assets/Scripts/UI/GameBootstrap.cs:10870` |
| `pattern {permits}/{CollectionSchemaRules.AscensionPermitHoardCap}` | 65 | 6.6 | `Assets/Scripts/UI/CollectionPresenter.cs:229` |
| `dir UI/Shop3DV1/pieces/` | 35 | 6.2 | `Assets/Scripts/UI/ShopPresenter.Kit.cs:121` |
| `dir UI/MailChat3DV1/pieces/` | 17 | 4.8 | `Assets/Scripts/UI/ChatSocialPresenter.cs:271` |
| `dir UI/Home3DV1/pieces/` | 34 | 4.7 | `Assets/Scripts/UI/EmpireHomeChrome.cs:124` |
| `pattern UI/{folder}/Runtime/{surface}_Backdrop_Normal_1920x1080` | 1 | 4.6 | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:61` |
| `dir UI/SpellLibrary3DV1/pieces/` | 4 | 4.2 | `Assets/Scripts/UI/SpellLoadoutPickerPresenter.Library3D.cs:38` |
| `dir UI/Empire/Buildings/` | 2 | 4.0 | `Assets/Scripts/UI/EmpirePresenter.cs:33` |
| `dir UI/LoginOnboarding3DV1/pieces/` | 20 | 3.9 | `Assets/Scripts/UI/StartupSoftLandingPresenter.cs:284` |
| `dir UI/PassKit/` | 23 | 3.9 | `Assets/Scripts/UI/PassKit.cs:10` |
| `name Home_` | 1 | 3.6 | `Assets/Scripts/UI/EmpireWorldHome.cs:273` |
| `pattern UI/VFX/{SpellEffectFamilyAssetBaseName(effect)}` | 12 | 3.6 | `Assets/Scripts/UI/GameBootstrap.cs:13430` |
| `dir UI/Effects/An17/` | 2 | 3.5 | `Assets/Scripts/UI/An7bEffects.cs:41` |
| `dir UI/DeckBuilderKit/` | 75 | 3.1 | `Assets/Scripts/UI/DeckShellKit.cs:17` |
| `dir UI/CommandCircuit3DV1/pieces/` | 17 | 3.0 | `Assets/Scripts/UI/SoloCircuitPresenter.cs:398` |
| `dir UI/ExpeditionScreens3DV1/pieces/` | 23 | 3.0 | `Assets/Scripts/UI/EmpireExpeditionPresenter.cs:196` |
| `dir UI/WorldMap3DV1/pieces/` | 11 | 2.7 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:2531` |
| `pattern UI/ShopV1/product_art_{skuId}` | 4 | 2.6 | `Assets/Scripts/UI/PackOpenOverlayPresenter.cs:539` |
| `dir UI/ActivitiesHub3DV1/pieces/Tile_Art_` | 7 | 2.6 | `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:73` |
| `dir UI/GuildV1/` | 28 | 2.5 | `Assets/Scripts/UI/GuildKit.cs:29` |
| `dir UI/Battle/States/` | 18 | 2.5 | `Assets/Scripts/Battle/BattleArtSet.cs:31` |
| `name Throne_Tall_` | 5 | 2.5 | `Assets/Scripts/UI/GuildHallManagementPresenter.cs:475` |
| `dir UI/SpellObjects3DV1/` | 25 | 2.3 | `Assets/Scripts/UI/SpellLoadoutPickerPresenter.Library3D.cs:38` |
| `dir UI/ShopV2/pieces/` | 42 | 2.3 | `Assets/Scripts/UI/ShopPresenter.Kit.cs:13` |
| `dir UI/GuildHallV1/` | 5 | 2.3 | `Assets/Scripts/UI/GuildHallUiLibrary.cs:8` |
| `dir UI/BattleArenaV3/` | 14 | 2.1 | `Assets/Scripts/UI/BattleArenaV3Layout.cs:13` |
| `dir UI/SocialKit/` | 37 | 2.0 | `Assets/Scripts/UI/SocialKit.cs:15` |
| `name Icon_` | 86 | 2.0 | `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:1145` |
| `dir UI/MissionsV2/` | 24 | 1.9 | `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:881` |
| `dir UI/Avatar3DV1/pieces/` | 21 | 1.9 | `Assets/Scripts/UI/AvatarPresenter.Kit3D.cs:44` |
| `name Row_` | 13 | 1.8 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:1133` |
| `dir UI/WorldMap3DV1/` | 17 | 1.7 | `Assets/Scripts/UI/EmpireLivingSceneView.Plots.cs:257` |
| `name Medallion_` | 6 | 1.7 | `Assets/Scripts/UI/GuildHallEntryPresenter.cs:691` |
| `dir UI/ActivitiesHub3DV1/pieces/` | 39 | 1.6 | `Assets/Scripts/UI/EmpireLivingSceneView.Plots.cs:296` |
| `dir UI/MemoryExpeditionV1/` | 1 | 1.6 | `Assets/Scripts/UI/MemoryExpeditionUiLibrary.cs:8` |
| `dir UI/Progress3DV1/pieces/` | 5 | 1.5 | `Assets/Scripts/UI/LevelProgressKit.cs:16` |
| `dir UI/SpellLoadoutKit/` | 17 | 1.5 | `Assets/Scripts/UI/GameBootstrap.cs:8010` |
| `dir UI/Campaign3DV1/pieces/` | 11 | 1.4 | `Assets/Scripts/UI/CampaignMapPresenter.TwoLevel.cs:51` |
| `dir UI/Empire3DV1/pieces/` | 19 | 1.4 | `Assets/Scripts/UI/EmpireBasePlates.cs:140` |
| `dir UI/ShopV1/pieces/` | 12 | 1.4 | `Assets/Scripts/UI/ShopPresenter.Kit.cs:811` |
| `name Plate_` | 11 | 1.3 | `Assets/Scripts/UI/EmpireBasePlates.cs:176` |
| `pattern UI/EnemyCrestsV1/{crestName}` | 5 | 1.3 | `Assets/Scripts/UI/GameBootstrap.cs:5337` |
| `dir UI/EmpireStatesKit/` | 35 | 1.3 | `Assets/Scripts/UI/EmpireBasePlates.cs:141` |
| `dir UI/GuildMarks/` | 56 | 1.3 | `Assets/Scripts/UI/GuildSocialActionsPresenter.cs:135` |
| `dir UI/VeinRelay3DV1/pieces/Pedestal_` | 6 | 1.2 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:2080` |
| `dir UI/Standees/Standee_` | 3 | 1.2 | `Assets/Scripts/UI/StandeeVisual.cs:16` |
| `dir Audio/Battle4/` | 13 | 1.1 | `Assets/Scripts/UI/UiAudio.cs:40` |
| `dir UI/Result3DV1/pieces/` | 10 | 1.0 | `Assets/Scripts/UI/GameBootstrap.cs:9520` |
| `dir UI/GuildLandingV1/` | 24 | 0.9 | `Assets/Scripts/UI/GuildHallEntryPresenter.cs:75` |
| `dir UI/ShopV1/` | 8 | 0.9 | `Assets/Scripts/UI/ShopV1UiLibrary.cs:12` |
| `dir UI/Chrome3DV1/pieces/` | 9 | 0.9 | `Assets/Scripts/UI/DeckShellKit.cs:420` |
| `dir UI/Empire/Living/` | 2 | 0.8 | `Assets/Scripts/UI/EmpireLivingSceneView.cs:850` |
| `dir UI/FieldOperations/` | 4 | 0.8 | `Assets/Scripts/UI/SoloCircuitPresenter.cs:344` |
| `pattern UI/Portraits/{portraitName}` | 7 | 0.6 | `Assets/Scripts/UI/GameBootstrap.cs:5545` |
| `dir Audio/Packs4/` | 8 | 0.6 | `Assets/Scripts/UI/UiAudio.cs:64` |
| `dir UI/AvatarSpells3DV1/pieces/Spell_Tile_` | 12 | 0.6 | `Assets/Scripts/UI/GameBootstrap.cs:14216` |
| `name Card_` | 4 | 0.6 | `Assets/Scripts/UI/BattleArenaV3View.cs:587` |
| `dir UI/GuildCrests3DV1/pieces/Crest_` | 6 | 0.6 | `Assets/Scripts/UI/GuildHallEntryPresenter.cs:692` |
| `dir UI/Badges3DV1/pieces/` | 6 | 0.6 | `Assets/Scripts/UI/LevelProgressKit.cs:172` |
| `dir UI/AvatarSpells3DV1/pieces/Spell_Orb_` | 5 | 0.6 | `Assets/Scripts/UI/GameBootstrap.cs:14216` |
| `name Tile_` | 7 | 0.5 | `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:63` |
| `dir UI/AvatarSpells3DV1/pieces/` | 9 | 0.5 | `Assets/Scripts/UI/SpellLoadoutPickerPresenter.LibraryV2.cs:16` |
| `dir UI/Tutorial3DV1/pieces/` | 7 | 0.5 | `Assets/Scripts/UI/GameBootstrap.cs:14867` |
| `dir UI/Empire/States/` | 4 | 0.5 | `Assets/Scripts/UI/EmpireStateArtSet.cs:25` |
| `dir UI/CurrencyIcons/CI_` | 32 | 0.4 | `Assets/Scripts/UI/GuildKit.cs:282` |
| `name Podium_Portrait_` | 3 | 0.4 | `Assets/Scripts/UI/FrontierRankingsBoardKit.cs:116` |
| `dir UI/CardKitV2/` | 12 | 0.4 | `Assets/Scripts/UI/CardFaceKitV2.cs:40` |
| `dir UI/BattleKit/` | 15 | 0.4 | `Assets/Scripts/UI/GameBootstrap.cs:4241` |
| `name Connector_` | 9 | 0.4 | `Assets/Scripts/Frontier/Cc10MissionsPopup.cs:116` |
| `dir UI/Empire/Buildings3D/` | 2 | 0.4 | `Assets/Scripts/UI/EmpireBaseMap.cs:83` |
| `name Badge_` | 17 | 0.4 | `Assets/Scripts/UI/EmpireLivingSceneView.cs:913` |
| `dir UI/SettingsKit/` | 16 | 0.4 | `Assets/Scripts/UI/SettingsPresenter.cs:249` |
| `dir UI/Frames/` | 1 | 0.4 | `Assets/Scripts/UI/GameBootstrap.cs:5157` |
| `dir UI/EmpireBuildingSheet3DV1/pieces/` | 7 | 0.3 | `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:727` |
| `name Slot_` | 6 | 0.3 | `Assets/Scripts/UI/ShopSuppliesReviewKit.cs:43` |
| `name Seat_` | 5 | 0.3 | `Assets/Scripts/UI/GuildHallManagementPresenter.cs:478` |
| `dir UI/EventsV3_3DV1/pieces/` | 15 | 0.3 | `Assets/Scripts/UI/EventsPresenter.cs:147` |
| `dir UI/ShopKit/` | 18 | 0.3 | `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:606` |
| `dir UI/Battle4DV1/pieces/Button_` | 10 | 0.3 | `Assets/Scripts/UI/GameBootstrap.cs:14094` |
| `dir UI/GuildOfficesV1/` | 22 | 0.3 | `Assets/Scripts/UI/GuildKit.cs:12` |
| `dir UI/AvatarKit/` | 16 | 0.2 | `Assets/Scripts/UI/AvatarPresenter.cs:60` |
| `dir UI/PackOpenKit/` | 7 | 0.2 | `Assets/Scripts/UI/PackOpenKitView.cs:16` |
| `name Strip_` | 3 | 0.2 | `Assets/Scripts/UI/EmpireLivingSceneView.cs:272` |
| `pattern UI/{folder}/Runtime/{backdropName}` | 1 | 0.2 | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:91` |
| `dir UI/Chrome3DV1/pieces/TabTrio_` | 1 | 0.2 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:761` |
| `name SpellSlot_` | 4 | 0.2 | `Assets/Scripts/UI/AvatarPresenter.cs:379` |
| `name Price` | 1 | 0.2 | `Assets/Scripts/UI/ShopFeaturedKit.cs:30` |
| `dir UI/Battle4DV1/pieces/HpGauge_` | 2 | 0.2 | `Assets/Scripts/UI/BattleArenaV3View.cs:731` |
| `dir UI/VeinRelay3DV1/pieces/Bar_Progress_` | 4 | 0.2 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:2086` |
| `dir UI/HowItWorks3DV1/pieces/` | 12 | 0.2 | `Assets/Scripts/UI/FieldOperationsHubKit.cs:119` |
| `dir UI/CC10/` | 15 | 0.1 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:175` |
| `pattern UI/{folder}/Runtime/{surface}_Atmosphere_Overlay_RGBA_1920x1080` | 1 | 0.1 | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:48` |
| `name Tab_` | 3 | 0.1 | `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:631` |
| `name Star_` | 3 | 0.1 | `Assets/Scripts/UI/CampaignMapPresenter.FlatMap.cs:118` |
| `dir UI/BattleKitV2/` | 3 | 0.1 | `Assets/Scripts/UI/GameBootstrap.cs:4245` |
| `name Damage_` | 1 | 0.1 | `Assets/Scripts/WorldMap/WorldMapRealmView.cs:740` |
| `dir UI/MicroIcons/` | 14 | 0.0 | `Assets/Scripts/UI/MicroIcons.cs:12` |
| `name Card` | 1 | 0.0 | `Assets/Scripts/UI/ShopFeaturedKit.cs:25` |
| `name Empty_` | 1 | 0.0 | `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:290` |
| `name Switch_` | 1 | 0.0 | `Assets/Scripts/UI/ComplianceModals.cs:88` |
| `name Line` | 1 | 0.0 | `Assets/Scripts/UI/ShopOddsOverlay.cs:58` |
| `pattern UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_{0:00}` | 1 | 0.0 | `Assets/Scripts/UI/LoadingSigilOverlay.cs:24` |
| `dir UI/Battle/Interaction/` | 6 | 0.0 | `Assets/Scripts/Battle/BattleResultIconSet.cs:30` |
| `dir VFX/Combat/` | 4 | 0.0 | `Assets/Scripts/Combat/CombatPresentationBindings.cs:19` |

## 2. Exact duplicates inside the repo (same SHA-256)

Scanned image, audio, video and model files under `Assets`, `TO_REVIEW`, `handover` and `docs`. 110 groups of identical files; 99 groups have at least one copy in `Assets/Resources`; extra copies inside Resources (the part that ships): 24.2 MB on disk.

Groups with two or more copies INSIDE Resources, biggest first (the 'loaded' column says which copy code loads):

| Group | Size each (KB) | Copies | Wasted MB | Copies and what code does with each |
|---|---:|---:|---:|---|
| D1 | 4095 | 3 | 8.00 | `UI/BattleArenaV3/BA_Backdrop_Dark.png` [REFERENCED]; `UI/BattleKit/Battle_Backdrop_Clean_1920x1080.png` [REFERENCED]; `UI/BattleLaunchV1/battle_launch_backdrop_landscape_v1.png` [REFERENCED] |
| D2 | 5070 | 2 | 4.95 | `UI/GuildHall/Runtime/GuildHall_Finished_Backdrop_1920x1080.png` [PREFIX-BUILT]; `UI/GuildLandingV1/GuildLanding_Backdrop_Clean_1920x1080.png` [REFERENCED] |
| D3 | 4728 | 2 | 4.62 | `UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080.png` [REFERENCED]; `UI/AvatarKit/Avatar_Backdrop_Clean_1920x1080.png` [REFERENCED] |
| D4 | 1548 | 2 | 1.51 | `UI/Beta113/Shop_Shell_ApprovedWarmGold_OpenWells.png` [REFERENCED]; `UI/ShopV1/shop_catalog_grid_landscape_v1.png` [REFERENCED] |
| D5 | 238 | 5 | 0.93 | `UI/DailyLoginQuests/Runtime/DailyLogin_Atmosphere_Overlay_1920x1080.png` [REFERENCED]; `UI/GuildExpedition/Runtime/GuildExpedition_Atmosphere_Overlay_1920x1080.png` [REFERENCED]; `UI/GuildHall/Runtime/GuildHall_Atmosphere_Overlay_1920x1080.png` [PREFIX-BUILT]; `UI/Shop/Runtime/Shop_Atmosphere_Overlay_1920x1080.png` [REFERENCED]; `UI/Shop/Runtime/Shop_Atmosphere_Overlay_ReducedMotion_1920x1080.png` [REFERENCED] |
| D6 | 525 | 2 | 0.51 | `UI/VFX/Draw_Movement.png` [REFERENCED]; `UI/VFX/Draw_Movement_Static.png` [PREFIX-BUILT] |
| D7 | 513 | 2 | 0.50 | `UI/VFX/Heal_Ring.png` [REFERENCED]; `UI/VFX/Heal_Ring_Static.png` [PREFIX-BUILT] |
| D8 | 469 | 2 | 0.46 | `UI/VFX/Area_Damage.png` [REFERENCED]; `UI/VFX/Area_Damage_Static.png` [PREFIX-BUILT] |
| D9 | 438 | 2 | 0.43 | `UI/VFX/Lightning_Strike.png` [REFERENCED]; `UI/VFX/Lightning_Strike_Static.png` [PREFIX-BUILT] |
| D10 | 437 | 2 | 0.43 | `UI/VFX/Shield_Bubble.png` [REFERENCED]; `UI/VFX/Shield_Bubble_Static.png` [PREFIX-BUILT] |
| D11 | 436 | 2 | 0.43 | `UI/VFX/Cleanse_Dispel.png` [REFERENCED]; `UI/VFX/Cleanse_Dispel_Static.png` [PREFIX-BUILT] |
| D12 | 425 | 2 | 0.42 | `UI/VFX/Mark_Silence.png` [REFERENCED]; `UI/VFX/Mark_Silence_Static.png` [PREFIX-BUILT] |
| D13 | 366 | 2 | 0.36 | `UI/VFX/Fire_Explosion.png` [REFERENCED]; `UI/VFX/Fire_Explosion_Static.png` [REFERENCED] |
| D14 | 20 | 11 | 0.20 | `Baked3D/Textures/Barracks_T1_tex0.png` [REFERENCED]; `Baked3D/Textures/Barracks_T2_tex0.png` [REFERENCED]; `Baked3D/Textures/Castle_S1_tex0.png` [REFERENCED]; `Baked3D/Textures/Castle_S2_tex0.png` [REFERENCED]; `Baked3D/Textures/Castle_S3_tex0.png` [REFERENCED]; `Baked3D/Textures/Gate_T1_tex0.png` [REFERENCED]; `Baked3D/Textures/Gate_T2_tex0.png` [REFERENCED]; `Baked3D/Textures/TreeAutumn_tex0.png` [REFERENCED]; `Baked3D/Textures/TreeDead_tex0.png` [REFERENCED]; `Baked3D/Textures/WagonCrates_tex0.png` [REFERENCED]; `Baked3D/Textures/Well_tex0.png` [REFERENCED] |
| D15 | 157 | 2 | 0.15 | `UI/VFX/Firestorm_Impact.png` [PREFIX-BUILT]; `UI/VFX/Firestorm_Impact_Static.png` [PREFIX-BUILT] |
| D16 | 123 | 2 | 0.12 | `UI/VFX/Magic_Circle.png` [REFERENCED]; `UI/VFX/Magic_Circle_Static.png` [REFERENCED] |
| D17 | 121 | 2 | 0.12 | `UI/Battle3DV1/pieces/BA_DamagePlate_Red.png` [REFERENCED]; `UI/BattleArenaV3/BA_DamagePlate_Red.png` [PREFIX-BUILT] |
| D18 | 50 | 2 | 0.05 | `UI/Battle3DV1/pieces/BA_Badge_Multiplier_Gold.png` [REFERENCED]; `UI/BattleArenaV3/BA_Badge_Multiplier_Gold.png` [PREFIX-BUILT] |
| D19 | 17 | 2 | 0.02 | `UI/LoadingSigilV1/loading_ember_sigil_v3_frame_01.png` [TEST-ONLY]; `UI/RevampV2Approved/LoadingSigil/loading_sigil_v3_frame_01.png` [PREFIX-BUILT] |
| D20 | 14 | 2 | 0.01 | `UI/CC10/VeinRelay/LaneControls_3Lane_5State_Normal.png` [REFERENCED]; `UI/CC10/VeinRelay/LaneControls_3Lane_5State_ReducedMotion.png` [REFERENCED] |
| D21 | 11 | 2 | 0.01 | `UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_RGBA_1920x1080.png` [REFERENCED]; `UI/StartupSoftLanding/Runtime/Startup_Contrast_Overlay_v2_ReducedMotion_Static_RGBA_1920x1080.png` [REFERENCED] |
| D22 | 6 | 2 | 0.01 | `UI/CC10/WorldMap/CentralContestTreatment_v2_Normal.png` [REFERENCED]; `UI/CC10/WorldMap/CentralContestTreatment_v2_ReducedMotion.png` [REFERENCED] |
| D23 | 4 | 2 | 0.00 | `UI/FrontierV3_3DV1/pieces/FR_W_RewardSlot_Empty.png` [NAMED-IN-JSON]; `UI/FrontierV3_3DV1/pieces/FR_W_RewardSlot_Empty_EmptySlot.png` [NAMED-IN-JSON] |
| D24 | 3 | 2 | 0.00 | `UI/CC10/WorldMap/PlacementWellStates_128px_4State_Normal.png` [REFERENCED]; `UI/CC10/WorldMap/PlacementWellStates_128px_4State_ReducedMotion.png` [REFERENCED] |
| D25 | 3 | 2 | 0.00 | `UI/CC10/VeinRelay/RoundProgress_4State_Normal.png` [REFERENCED]; `UI/CC10/VeinRelay/RoundProgress_4State_ReducedMotion.png` [REFERENCED] |
| D26 | 3 | 2 | 0.00 | `UI/CC10/WorldMap/HotspotAtlas_ThreatTiers_Normal.png` [REFERENCED]; `UI/CC10/WorldMap/HotspotAtlas_ThreatTiers_ReducedMotion.png` [REFERENCED] |
| D27 | 3 | 2 | 0.00 | `UI/Battle/Interaction/BattleResult_Normal_Victory_256x256.png` [PREFIX-BUILT]; `UI/Battle/Interaction/ReducedMotion/BattleResult_ReducedMotion_Static_Victory_256x256.png` [PREFIX-BUILT] |
| D28 | 2 | 2 | 0.00 | `UI/CC10/VeinRelay/TimeoutOverlay_2State_Normal.png` [REFERENCED]; `UI/CC10/VeinRelay/TimeoutOverlay_2State_ReducedMotion.png` [REFERENCED] |
| D29 | 1 | 2 | 0.00 | `UI/CC10/WorldMap/GuildColorMarkerAtlas_128px_4Color_Normal.png` [REFERENCED]; `UI/CC10/WorldMap/GuildColorMarkerAtlas_128px_4Color_ReducedMotion.png` [REFERENCED] |

Duplicates between Resources and folders that do NOT ship (`_ArtTriage`, `TO_REVIEW`, `handover`, `docs`): 70 groups, 74.7 MB; they cost repository size, not build size.

## 3. Proposals for the owner (numbered)

Archive target for A-lines: `C:\Users\zihan\.codex\ART_ARCHIVE_2D\` with the same folder structure (`UI/...`); each moved file takes its `.meta` with it so GUIDs survive a later restore. Nothing is proposed that code loads (REFERENCED or PREFIX-BUILT). 'Risk' is the chance that moving the folder removes something a screen needs soon.

### A-lines: UNREFERENCED art that can be MOVED to the archive

| Id | Path (under `Assets/Resources`) | Files | MB on disk | Est. MB out of the build | Referenced by | Risk |
|---|---|---:|---:|---:|---|---|
| A1 | `UI/Borders/*` | 10 | 6.6 | 2.2 | none | Medium (file names under 6 characters such as Border, 1, 2: the scan could only match the full path; check by hand) |
| A2 | `UI/Home/Backgrounds/*` | 1 | 4.3 | 0.6 | none | Low (the whole folder has no reference) |
| A3 | `UI/RevampV2Approved/Collection/*` | 1 | 2.5 | 0.2 | none | Low (the whole folder has no reference) |
| A4 | `UI/RevampV2Approved/Empire/*` | 1 | 2.4 | 0.2 | none | Low (the whole folder has no reference) |
| A5 | `UI/AvatarStory/*` | 1 | 2.2 | 0.4 | none | Low (the whole folder has no reference) |
| A6 | `UI/EmpireBuildingDetailV1/*` | 1 | 2.1 | 0.3 | none | Low (the whole folder has no reference) |
| A7 | `UI/StatusIcons/*` | 27 | 1.9 | 0.6 | none | Medium (file names under 6 characters such as Border, 1, 2: the scan could only match the full path; check by hand) |
| A8 | `UI/TacticalPuzzleV1/*` | 1 | 1.9 | 0.3 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A9 | `UI/Empire/Fx/*` | 1 | 1.8 | 0.2 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A10 | `UI/RevampV2Approved/BattlePass/*` | 1 | 1.7 | 0.1 | none | Low (the whole folder has no reference) |
| A11 | `UI/GuildResearchV2/pieces/*` | 24 | 1.7 | 0.3 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A12 | `UI/FrontierV2/pieces/*` | 24 | 1.4 | 0.2 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A13 | `UI/StoryMapV2/pieces/*` | 16 | 0.9 | 0.1 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A14 | `UI/Backdrops/*` | 6 | 0.8 | 0.1 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A15 | `UI/LoginAvatarEventsV2/pieces/*` | 17 | 0.8 | 0.1 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A16 | `UI/Empire/Props3D/*` | 8 | 0.7 | 0.1 | none | Medium (file names under 6 characters such as Border, 1, 2: the scan could only match the full path; check by hand) |
| A17 | `UI/Slots/*` | 9 | 0.5 | 0.1 | none | Medium (siblings in this folder are used: the file may belong to a screen being built; check the UI QA board) |
| A18 | 5 small folders under 0.25 MB each (`UI/Beta113`, `UI/Buttons`, `UI/CampaignKit`, `UI/Popups` ...) | 17 | 0.7 | 0.1 | none | Medium (many small pieces; list in the appendix of the owner's approval) |

**A total: 166 files, 34.7 MB on disk, about 6.2 MB less in the Android build.**

### B-lines: exact duplicates where one copy can go (inside Resources)

Identical files (same SHA-256) under different names. Unity packs each file separately, so every extra copy costs download size. In this repo the copies are mostly all loaded under their own name, so removing one needs a ONE-LINE code change to point at the kept copy (the code line of the copy to remove is given): a room (WH or CR) makes that change, then the copy moves to the archive. 'keep' = the copy that stays.

| Id | Remove (path under Resources) | Keep | Files | MB | Code line(s) to repoint (referenced by) | Risk |
|---|---|---|---:|---:|---|---|
| B1 | `UI/BattleKit/Battle_Backdrop_Clean_1920x1080.png`; `UI/BattleLaunchV1/battle_launch_backdrop_landscape_v1.png` | `UI/BattleArenaV3/BA_Backdrop_Dark.png` [REFERENCED] | 2 | 8.00 | `Assets/Scripts/UI/GameBootstrap.cs:4166` (REFERENCED); `Assets/Scripts/UI/GameBootstrap.cs:4144` (REFERENCED) | Low (one code line to repoint) |
| B2 | `UI/GuildHall/Runtime/GuildHall_Finished_Backdrop_1920x1080.png` | `UI/GuildLandingV1/GuildLanding_Backdrop_Clean_1920x1080.png` [REFERENCED] | 1 | 4.95 | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:34` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B3 | `UI/AvatarKit/Avatar_Backdrop_Clean_1920x1080.png` | `UI/Avatar/Runtime/Avatar_HeroOnly_Backdrop_1920x1080.png` [REFERENCED] | 1 | 4.62 | `Assets/Scripts/UI/AvatarPresenter.cs:101` (REFERENCED) | Low (one code line to repoint) |
| B4 | `UI/ShopV1/shop_catalog_grid_landscape_v1.png` | `UI/Beta113/Shop_Shell_ApprovedWarmGold_OpenWells.png` [REFERENCED] | 1 | 1.51 | `Assets/Scripts/UI/ShopV1UiLibrary.cs:13` (REFERENCED) | Low (one code line to repoint) |
| B5 | `UI/GuildExpedition/Runtime/GuildExpedition_Atmosphere_Overlay_1920x1080.png`; `UI/Shop/Runtime/Shop_Atmosphere_Overlay_1920x1080.png`; `UI/Shop/Runtime/Shop_Atmosphere_Overlay_ReducedMotion_1920x1080.png`; `UI/GuildHall/Runtime/GuildHall_Atmosphere_Overlay_1920x1080.png` | `UI/DailyLoginQuests/Runtime/DailyLogin_Atmosphere_Overlay_1920x1080.png` [REFERENCED] | 4 | 0.93 | `Assets/Scripts/UI/GuildExpeditionPresenter.cs:242` (REFERENCED); `Assets/Scripts/UI/ShopPresenter.cs:478` (REFERENCED); `Assets/Scripts/UI/ShopPresenter.cs:478` (REFERENCED); `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:91` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B6 | `UI/VFX/Draw_Movement_Static.png` | `UI/VFX/Draw_Movement.png` [REFERENCED] | 1 | 0.51 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B7 | `UI/VFX/Heal_Ring_Static.png` | `UI/VFX/Heal_Ring.png` [REFERENCED] | 1 | 0.50 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B8 | `UI/VFX/Area_Damage_Static.png` | `UI/VFX/Area_Damage.png` [REFERENCED] | 1 | 0.46 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B9 | `UI/VFX/Lightning_Strike_Static.png` | `UI/VFX/Lightning_Strike.png` [REFERENCED] | 1 | 0.43 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B10 | `UI/VFX/Shield_Bubble_Static.png` | `UI/VFX/Shield_Bubble.png` [REFERENCED] | 1 | 0.43 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B11 | `UI/VFX/Cleanse_Dispel_Static.png` | `UI/VFX/Cleanse_Dispel.png` [REFERENCED] | 1 | 0.43 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B12 | `UI/VFX/Mark_Silence_Static.png` | `UI/VFX/Mark_Silence.png` [REFERENCED] | 1 | 0.42 | `Assets/Scripts/UI/GameBootstrap.cs:13430` (PREFIX-BUILT) | Medium (the removed copy is reached by a built name) |
| B13 | 16 further duplicate groups under 0.4 MB of waste each | one copy each | 16 | 1.06 | see section 2 | Low |

**B total: 41 files, 24.2 MB on disk, about 2.6 MB less in the Android build. These need a code line changed first; they do not overlap the A-lines.**

### C-lines: KEEP although they look unused

| Id | Path or pattern | Files | MB | Why keep | Referenced by |
|---|---|---:|---:|---|---|
| C1 | `UI/TacticalPuzzleV1/*` (test-only files) | 1 | 2.3 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/ZeroChromeBackdropIntegrityTests.cs:22 |
| C2 | `UI/EmptyStatesV1/*` (test-only files) | 6 | 2.1 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/ImportedArtSetsIntegrityTests.cs:28; Assets/Tests/Editor/ImportedArtSetsIntegrityTests.cs:29 |
| C3 | `UI/RevampV2Approved/Startup/*` (test-only files) | 1 | 2.0 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/StartupSingleEntryActionTests.cs:65 |
| C4 | `UI/RevampV2Approved/Bazaar/*` (test-only files) | 1 | 1.8 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/BazaarUiGapRegressionTests.cs:110 |
| C5 | `UI/Bazaar3DV1/pieces/*` (test-only files) | 1 | 0.9 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/BazaarShellTests.cs:63 |
| C6 | `UI/LoadingSigilV1/*` (test-only files) | 8 | 0.1 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/ImportedArtSetsIntegrityTests.cs:38; Assets/Tests/Editor/ImportedArtSetsIntegrityTests.cs:39 |
| C7 | `UI/StatusIcons/*` (test-only files) | 1 | 0.1 | a test loads them (`Assets/Tests`), so removing them breaks or changes a test | Assets/Tests/Editor/FxSpecBindingTests.cs:153 |
| C8 | `UI/AcademyResearch3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 17 | 5.0 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C9 | `UI/Tavern3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 11 | 3.1 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C10 | `UI/Bazaar3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 11 | 1.5 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C11 | `UI/FrontierV2/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 14 | 1.5 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C12 | `UI/LoginAvatarEventsV2/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 25 | 1.4 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C13 | `UI/Settings3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 7 | 1.2 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C14 | `UI/StoryMapV2/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 8 | 1.2 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C15 | `UI/DailyLogin3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 5 | 1.2 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C16 | `UI/GuildResearchExpedition3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 30 | 1.1 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C17 | `UI/GuildResearchV2/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 6 | 1.0 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C18 | `UI/VeinRelay3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 3 | 0.9 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C19 | `UI/GuildMembers3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 3 | 0.8 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C20 | `UI/FrontierV3_3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 41 | 0.7 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C21 | `UI/FrontierHub3DV1/pieces/*` (named in a plate_text_fields JSON, no code loads it) | 7 | 0.5 | each has a measured text plate for a screen that is being wired (UI QA board); ask UX before moving; code does not load them today | plate_text_fields_*.json / kit manifest |
| C22 | 6 more folders named in JSON | 59 | 8.0 | same | plate_text_fields |
| C23 | `dir UI/Icons/` (built at run time) | 14 | 75.7 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/HomeV3UiLibrary.cs:256` |
| C24 | `dir UI/Effects/An7b/` (built at run time) | 15 | 55.4 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/An7bEffects.cs:24` |
| C25 | `dir UI/StoryBackdrops/Story_CH` (built at run time) | 24 | 54.6 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/BattleArenaV3View.cs:146` |
| C26 | `pattern UI/{folder}/Runtime/{surface}_Finished_Backdrop_1920x1080` (built at run time) | 8 | 41.2 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:34` |
| C27 | `dir UI/Standees/Figures3D/` (built at run time) | 20 | 26.3 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/ChatSocialPresenter.cs:362` |
| C28 | `dir UI/Standees/Anim/Standee_Anim_` (built at run time) | 16 | 26.3 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/StandeeAnimation.cs:117` |
| C29 | `dir UI/ExpeditionKit/` (built at run time) | 6 | 23.0 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/ExpeditionKit.cs:12` |
| C30 | `dir UI/CardTiles/V1/` (built at run time) | 86 | 21.8 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/CardTileCompositionV1.cs:20` |
| C31 | `dir UI/Empire/BuildingDetail/` (built at run time) | 12 | 18.5 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:242` |
| C32 | `dir UI/Lineup3DV1/pieces/` (built at run time) | 26 | 11.1 | code builds these names at run time (the files may be reached by an id); moving any of them can break a screen | `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:92` |
| C33 | `Fonts/*`, `Localization/*`, `Config/*`, `Shaders` | 73 | 10.8 | fonts, language tables and flags are loaded by name or by language code at run time | `StringTable`, `ReleaseFlags`, `CinzelScreenSkin` |
| C34 | `Standees` vs `Figures3D` vs `CardTiles` look-alikes | 0 | 0.0 | same-looking art in different folders is NOT a duplicate unless the SHA-256 matches (section 2); different sizes or crops are different files and are all loaded by different screens (card tile, standee in Deck, figure in Chat) | see section 2 |

## 4. Totals

| What | Files | MB on disk | Est. MB less in the Android build |
|---|---:|---:|---:|
| A: unreferenced art moved to the archive | 166 | 34.7 | 6.2 |
| B: duplicate copies (need one code line repointed first) | 41 | 24.2 | 2.6 |
| **Most that can leave the build (A + B)** | 207 | **59.0** | **about 8.8 of the 179.7 MB download** |

The estimate assumes the packed size follows the folder's measured packed size (ASTC-compressed textures are smaller than the PNGs on disk). The real number comes from one measured build after the move. Apart from the A-lines, the 331 files named only in plate_text_fields JSON (23.0 MB) and 41 test-only files (9.2 MB) are a second, larger decision for UX.


## Appendix: the files in the A-lines (per folder, file names without extension)

- `UI/Borders/`: Border 1, Border 2, battle_page_frame, battle_win_frame, border 3, border 4, guild, middle border, orb_dragon_logo, top border
- `UI/Home/Backgrounds/`: home_backdrop_bright_v3
- `UI/RevampV2Approved/Collection/`: collection_v2
- `UI/RevampV2Approved/Empire/`: empire_v2
- `UI/AvatarStory/`: Avatar_StoryPortrait
- `UI/EmpireBuildingDetailV1/`: empire_building_detail_popup_family_landscape_v1
- `UI/StatusIcons/`: Bleeding, Critical, Crystal, Curse, Dark, Death, Earth, Fire, Flying, Focus, Gold, Haste, Holy, Ice, Lifesteal, Light, Luck, Reflect, Shielded, Sleep, Stealth, Stun, Summoning, Taunt, Time, Water, Wind
- `UI/TacticalPuzzleV1/`: tactical_puzzle_entry_shell_v1_rgba
- `UI/Empire/Fx/`: Fx_banner
- `UI/RevampV2Approved/BattlePass/`: battle_pass_v2
- `UI/GuildResearchV2/pieces/`: GR2_Backdrop_Starfield_Constellation, GR2_Hub_Blue_Atom, GR2_Hub_Gold_Blocks, GR2_Hub_Green_Leaf, GR2_Hub_Purple_Sigil, GR2_Hub_Red_Sword, GR2_Hub_Teal_Wave, GR2_Icon_Book, GR2_Icon_CompassStar, GR2_Icon_Cube, GR2_Icon_Figures, GR2_Icon_Flask, GR2_Icon_Gear, GR2_Icon_Leaves, GR2_Icon_Shield, GR2_Icon_Sprout, GR2_Icon_Swirl, GR2_Icon_Sword, GR2_Icon_Wing, GR2_NodeState_Blue_Active, GR2_NodeState_Gold_Available, GR2_NodeState_Green_Completed, GR2_NodeState_Grey_Locked, GR2_Node_GuildDevelopment_Book
- `UI/FrontierV2/pieces/`: FR2_BannerTabs_Pair, FR2_Button_Blue_Doc, FR2_Compass_Medallion, FR2_MapMarker_Blue, FR2_MapMarker_Gold_Selected, FR2_MapMarker_Grey, FR2_MapMarker_Red_Locked, FR2_Map_FloatingIsland, FR2_PuzzleFrame_Locked, FR2_PuzzleFrame_Open, FR2_ResultBanner_Defeat, FR2_ResultBanner_Victory, FR2_Skyline_Drapes_End, FR2_StatusList_Panel, FR2_Tab_Home_Selected, FR2_Tab_Idle_Banner, FR2_Tab_Idle_Crystal, FR2_Tab_Idle_Guild, FR2_Tab_Idle_Swords, FR2_Tab_Idle_Target, FR2_TrialCard_1_Blue, FR2_TrialCard_2_Gold, FR2_TrialCard_3_Teal, FR2_WarRoom_RoundTable
- `UI/StoryMapV2/pieces/`: SM2_Button_Auto, SM2_Button_Close_Round, SM2_Button_Skip, SM2_ChapterBanner, SM2_FogBank_Right, SM2_Fog_Bank_TopRight, SM2_Node_Available, SM2_Node_Cleared, SM2_Node_Locked, SM2_PageDots_3, SM2_Road_Curve, SM2_Road_End_Node, SM2_Road_Junction_Cross, SM2_Road_Straight_A, SM2_Road_Straight_B, SM2_Road_Straight_C
- `UI/Backdrops/`: Ancient_Temple, Dark_Forest, Floating_Islands, Lava_Arena, Ocean_Battlefield, Underground_Cavern
- `UI/LoginAvatarEventsV2/pieces/`: LA2_AvatarRing_Portrait, LA2_Chip_Flame, LA2_Chip_Leaf, LA2_Chip_Moon, LA2_Chip_Star, LA2_Chip_Swirl, LA2_Hero_Banner_Permit, LA2_SpellOrb_Blue, LA2_SpellOrb_Empty, LA2_SpellOrb_Gold_Selected, LA2_SpellOrb_Green, LA2_SpellOrb_Orange, LA2_SpellOrb_Purple, LA2_SpellTile_Blue, LA2_SpellTile_Gold_Selected, LA2_SpellTile_Locked, LA2_SpellTile_Purple
- `UI/Empire/Props3D/`: fence, paving_arch, paving_corner, paving_straight, pine_2, pine_3, torch, wall
- `UI/Slots/`: Boss_Slot, Buff_Slot, Debuff_Slot, Disabled_Slot, Enemy_Slot, Friendly_Slot, Legendary_Slot, Reserved_Slot, Selected_Slot
- `UI/Beta113/`: Collection_EmptyDetailPanel_ApprovedShell_960x560
- `UI/Buttons/`: btn_home_nav_normal_v2
- `UI/CampaignKit/`: Campaign_BackButton_Empty, Campaign_ChapterRewards_Empty, Campaign_CurrencyPill_FrameRing, Campaign_Icon_Energy, Campaign_Icon_Gems, Campaign_Icon_Gold, Campaign_MailButton, Campaign_MenuButton, Campaign_Panel_CloseButton, Campaign_Tab_Hard_Locked_Empty, Campaign_Tab_Normal_Selected_Empty
- `UI/Popups/`: Critical_Popup, Heal_Popup
- `UI/StoryKit/`: ST_Progress_Marker_Active, ST_Progress_Marker_Idle

How to read the totals: A and B are the SAFE minimum (no code, test or JSON names the file). The much larger blocks in the C-lines marked built at run time (UI/Icons, Effects/An7b, StoryBackdrops, Standees, CardTiles, ExpeditionKit, Lineup3DV1 and others, about 350 MB on disk) are loaded by an id the scan cannot see; a second pass needs CR or WH to say which of those names a screen can really reach (for example the card ids that exist).
