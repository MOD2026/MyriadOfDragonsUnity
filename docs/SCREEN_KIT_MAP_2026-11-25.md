# Screen kit map — 2026-11-25

This is the current intended one-kit-per-screen map. `3DV1` is preferred where the screen is already wired to it. The cited older-generation bindings are migration work, not additional approved art versions.

| Screen | One kit folder to retain | Older-generation binding still present |
|---|---|---|
| Home | `UI/Home3DV1` | `HomePagePresenter.cs` contains legacy/demo chrome fallbacks |
| Empire | `UI/EmpireTerrain3DV1` | `EmpireWorldHome.cs` fallback backdrop paths |
| Building detail | `UI/EmpireBuildingDetailV1` + `Baked3D` | `EmpireBuildingDetailPresenter.cs` legacy `BuildingDetail` illustration fallback |
| Cards | `UI/Cards3DV1` | `CollectionPresenter.Cards3D.cs` legacy card fallbacks |
| Formation | `UI/Battle3DV1` / `UI/Battle4DV1` | `DeckBuilderPresenter.cs` legacy formation-piece fallbacks |
| Deck | `UI/Cards3DV1` | `DeckBuilderPresenter.cs` Evolution/legacy button fallbacks |
| Battle | `UI/Battle4DV1` | `BattleArenaV3View.cs` `Battle3DV1` fallbacks |
| Result | `UI/Result3DV1` | `GameBootstrap.cs` procedural fallback plates |
| Level-up | `UI/Progress3DV1` | legacy procedural modal fallback |
| Shop | `UI/Shop4DV1` (card packs) + `UI/Shop3DV1` (gems/supplies chrome) | `GuildHallEntryPresenter.cs` older store-piece fallbacks |
| Chat | `UI/MailChat3DV1` | procedural chat plates |
| Friends | `UI/Friends3DV1` | procedural fallback rows |
| Guild landing | `UI/GuildLandingV1` | `GuildHallEntryPresenter.cs` GuildPieces fallback |
| Guild members/offices | `UI/GuildMembers3DV1` | `GuildHallManagementPresenter.cs` legacy GuildPieces fallback |
| Guild expedition | `UI/GuildResearchExpedition3DV1` | `GuildExpeditionPresenter.cs` `GuildPieces4DV2/Expedition` |
| Guild embassy/help | `UI/GuildDonationsEmbassy3DV1` | `GuildHallEntryPresenter.cs` GE2 fallback pieces |
| Guild rankings | `UI/GuildRankings3DV1` | `Cc10FrontierPresenter.cs` `GuildPieces4DV2/Rankings` |
| War Room | `UI/ActivitiesHub3DV1` | `ActivitiesHubRevisedKit.cs` procedural fallback |
| Avatar | `UI/AvatarKit` | `AvatarPresenter.cs` portrait fallbacks |
| Spells | `UI/SpellLibrary3DV1` | `GameBootstrap.cs` procedural spell-rail fallbacks |
| Settings | `UI/SettingsKit3DV1` | `SettingsPresenter.cs` procedural fallback plates |
| Story | `UI/Story3DV1` | `StoryOverlayPresenter.cs` portrait/backdrop fallbacks |
| Campaign | `UI/Campaign3DV1` | `Cc10FrontierBoards.cs` and `CampaignMapPresenter.cs` fallback plates |

## Candidate parking audit

The requested candidate names were checked against exact `UI/<name>` paths, `Resources.Load`/`Resources.LoadAll`, `GetFiles`, editor import rules, and tests.

| Candidate | Result |
|---|---|
| `MailInboxV1`, `StoryKit` | Empty/absent folder; no tracked art to move |
| `LoadingSigilV1`, `Popups` | Empty/absent folder; generic/3DV1 paths are used instead |
| `Slots` | Not safe: editor importer and `BattleArtLoadContractTests` reference `UI/Slots` |
| `SoloCircuit` | Not safe: runtime/test references exist; current runtime kit is `SoloCircuitV1` |
| `TacticalPuzzle` | Not safe: runtime/test backdrop contract references the puzzle kit |
| `SettingsKit` | Not safe: editor importer and `SettingsPresenter` use `SettingsKit3DV1` |
| `EmpireExpedition` | Not safe: static references remain in assets/tests |
| `Beta113` | Not safe: Home source still documents the legacy shell and needs migration review |
| `Borders` | Not safe: non-zero asset folder and importer/reference review required |
| `GuildExpedition` | Not safe: `GuildExpeditionUiLibrary` uses the expedition resource family |
| `MemoryExpedition` | Not safe: `MemoryExpeditionUiLibrary` uses the resource family |
| `PermitWeekKey` | Not safe: `PermitWeekKeyUiLibrary` uses the resource family |
| `TacticalPuzzleV1` | Not safe: `ZeroChromeBackdropIntegrityTests` references it |

No folders were moved. The integration checkout reports `fatal: this operation must be run in a work tree`, so `git mv` cannot be executed here; moving by raw filesystem operation would bypass Git’s required rename tracking.


CC14 CORRECTION 2026-11-25: three kit names in the first draft did not exist (BattleResult3DV1, LevelUp3DV1, Chat3DV1) and Shop pointed at the Guild store kit; fixed against the code (Result3DV1, Progress3DV1, MailChat3DV1, Shop4DV1/Shop3DV1). RESULT OF THE PARKING AUDIT: 13 of 15 candidates are NOT safe to move (still referenced); MailInboxV1, StoryKit, LoadingSigilV1, Popups are empty: nothing to archive. The old-art problem is therefore in the BINDINGS (the fallback paths in the table), not in loose folders: migrating each older-generation binding to its kit is the work.

## AD-81 (2026-11-25) SUPERSEDES THE TABLE ABOVE (art ruling; authority: latest approved direction, not just folder dates)

| Screen | Winning kit | Losing kits |
|---|---|---|
| Guild Landing, Members/Offices, Expedition, Embassy/Donations, Rankings, Store | GuildPieces4DV2 (canonical Guild family, 2026-11-09) | GuildLanding3DV1, GuildMembers3DV1, GuildOfficesV1, GuildResearchExpedition3DV1, GuildDonationsEmbassy3DV1, GuildRankings3DV1, GuildStore3DV1: keep unique content artwork, fallback for missing pieces, archive superseded shells after the reference inventory |
| Home | Home3DV1 | older flat-blue/painted treatments retired |
| War Room | WarRoom3DV1 (CC14 flag: the code binds ActivitiesHub3DV1, 2026-11-17, newer: AD to confirm) | Lineup3DV1 content elements only |
| Battle HUD, arena | Battle4DV1 | Battle3DV1 compatible art and effects kept, BattleArenaV3 reference |
| Battle spell rail | Chrome3DV1 controls, spell artwork SpellObjects3DV1 | older spell-rail styling retired |
| Shop | Shop4DV1 | Shop3DV1 and ShopKit: archive shells, keep unique product art |
| Settings | SettingsKit3DV1 | Settings3DV1 fallback for missing pieces |
| Empire / terrain | Empire3DV1 / EmpireTerrain3DV1 | older painted Empire retired as primary |
| Avatar / spells | Avatar3DV1 / SpellObjects3DV1 | AvatarKit fallback |
| Cards, Deck | Cards3DV1 | older card frames archived |
| Mail, Chat | MailChat3DV1 | older flat-blue shells retired |
| Friends | Friends3DV1 | fallback only |
| Story / Campaign | Story3DV1 / Campaign3DV1 | older shells fallback or archive |
| Result / Progression | Result3DV1 / Progress3DV1 | older panels fallback only |
| Shared controls | Chrome3DV1 | UtilityPieces4DV1 only for unmatched utility pieces |

Protection: never delete unique Guild illustrations, SpellObjects3DV1 art, approved card and character art, or any component still referenced by a live screen; archive only after the reference inventory.
