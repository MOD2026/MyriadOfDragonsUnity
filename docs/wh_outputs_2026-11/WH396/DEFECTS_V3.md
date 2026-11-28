# First-three-minutes defect review

Scope: read-only review of existing screenshots/logs under `ROOM_BRIEFS\tour_2026-11-11\`. Findings below are limited to visible evidence in the named file; no game run was performed.

| File | Visible defect | Severity | Evidence / owner |
|---|---|---|---|
| `tour43_4906147a9\01_Home.png` | The collapsed GETTING STRONGER chip is visibly cut after “SET YOUR”; its text does not fit the chip width | blocker | Screenshot lower-left; `QuestChainPanel` / `HomePagePresenter` |
| `tour43_4906147a9\01_Home.png` | Two UPGRADE plates at the upper-right float without their building labels in the visible crop | ugly | Screenshot x1427–1888, y118–174; `EmpireWorldHome*` |
| `tour43_4906147a9\02_Quests.png` | Login reward state/value clusters are visually tight under Day 5 and Day 7 | ugly | Screenshot day-card row; `DailyLoginQuestsPresenter.Kit` |
| `tour43_4906147a9\02_Quests.png` | Daily quest rows leave large dark unused areas while action/reward groups are concentrated at the right edge | nit | Screenshot rows y480–1005; `DailyLoginQuestsPresenter.Kit` |
| `tour43_4906147a9\03_Events.png` | Lower Battle Pass copy and XP/reward elements are visually detached from the reward carousel | nit | Screenshot lower-left panel; `EventsPresenter*` |
| `tour43_4906147a9\04_Shop.png` | Wallet pills crowd the tab/detail header band | ugly | Screenshot top-right/header; `ShopPresenter*` / `MetagameWalletStrip` |
| `tour43_4906147a9\05_Chat.png` | Empty dark square remains immediately left of the message input | blocker | Screenshot x646–734, y957–1028; `ChatSocialPresenter*` |
| `tour43_4906147a9\05_Chat.png` | QUICK and CLEAR are cramped against the input and each other | ugly | Screenshot input row; `ChatSocialPresenter*` |
| `tour43_4906147a9\06_WorldMap.png` | Coordinates text is visibly below/outside its bottom-right plate | blocker | Screenshot bottom-right; `WorldMapRealmScreen` |
| `tour43_4906147a9\06_WorldMap.png` | Chat ticker overlaps the lower-left legend area and is truncated | ugly | Screenshot bottom-left; `WorldMapRealmScreen` / chat overlay |
| `tour43_4906147a9\07_GuildHall.png` | Guild Hall title is visually left of the shared screen-title position | ugly | Screenshot header; `GuildHallEntryPresenter` |
| `tour43_4906147a9\08_Story.png` | Story/chapter composition has large chapter-card regions extending toward/through the safe boundary | ugly | Screenshot chapter cards; `CampaignChapterHubPresenter` |
| `tour43_4906147a9\09_Cards.png` | Selected-card name banner is empty while the warrior preview is visible | blocker | Screenshot centre detail panel; `CollectionPresenter*` |
| `tour43_4906147a9\09_Cards.png` | Several card stat labels are visibly too small for their stat fields | ugly | Screenshot selected/grid cards; `CollectionPresenter*` |
| `tour43_4906147a9\10_Deck.png` | One card stat label is visibly clipped/squeezed in the grid | ugly | Screenshot grid; `DeckBuilderPresenter*` |
| `tour43_4906147a9\11_Formation.png` | Front/Middle/Back plaques are tightly stacked and the formation information is visually dense | ugly | Screenshot left board; `DeckBuilderPresenter*` |
| `tour43_4906147a9\12_Vanguard.png` | VEIN RELAY uses a grey caption plate while peer destinations use blue plates | ugly | Screenshot bottom-right tile; `FieldOperationsHubKit` |
| `tour43_4906147a9\17_Spells.png` | Bottom hint wraps into two lines and competes with the centre panel bottom edge | ugly | Screenshot bottom centre; `SpellLoadoutPickerPresenter.LibraryV2` |
| `tour43_4906147a9\19_Tavern.png` | Tavern art reads noticeably dim behind the otherwise bright mission rows | ugly | Screenshot full room; `Cc10FrontierPresenter` / `BackdropTreatment` |
| `tour43_4906147a9\20_BattlePass.png` | Bottom Premium/opens/Claim controls are detached below the main track with a large dead gap | ugly | Screenshot bottom row; `BattlePassPresenter.Kit3D` |
| `tour43_4906147a9\21_Settings.png` | Settings content uses only a small upper portion of a large panel, leaving a conspicuous empty lower half | nit | Screenshot main content panel; `SettingsPresenter` |

No claim is made here about building sheets or the result screen beyond this older evidence set; those areas require the later build review.
