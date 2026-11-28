# NAV BLUEPRINT V2 (CR-25, decision D50), 2026-10-12

Docs only. Written from a read of the presenters in `Assets/Scripts/UI/` (four parallel read-only audits, merged here). Nothing was run; every
"flag" below is a static reading of the handlers, not a runtime observation. Paths are under `Assets/Scripts/UI/` unless noted. Abbreviations:
HPP = `HomePagePresenter.cs`, EP = `EmpirePresenter.cs`, EBD = `EmpireBuildingDetailPresenter.cs`, GB = `GameBootstrap.cs`.

Authority: D50 (`handover/CC12_DECISIONS_CLEARED_2026-10-07.md`): (1) one button = one destination; two entry points may share one only with the same
label and meaning; (2) every plate, tile, chip or baked button opens a real screen or does not exist; (3) Back returns to the opener, Home is the root;
(4) a hub lists distinct destinations, never tabs that re-show the same page; (5) every screen reachable from Home is listed here.

Flags: **DUPLICATE** (another element opens the same destination with a different label), **DEAD** (no handler / does nothing / unreachable),
**TAB-SAME-PAGE**, **DEAD END** (no way back), **MISSING** (the label implies a screen that does not exist). One extra flag, **BACK** (Back goes somewhere
other than the opener), because it is the most common D50 violation found.

Status notes (what changed after the audit read, same day): CR-22 (`0a644f9b`) wires UPGRADE for every building and replaces the old REQUIREMENTS
button with a Requirements plate; CR-23 (`41313143`) moves FRONTIER onto the terrain and adds Guild Hall / War Room / Command Circuit / Memory
Expedition / Expedition markers on Empire; CR-24 (`99ba7757`) adds the Battle Result reward tiles. Rows touched by those commits are marked (CR-22/23/24).

## 1. Counts

| Flag | Count | Where (IDs in section 12) |
|---|---|---|
| DUPLICATE | 18 | DUP-1 .. DUP-18 |
| DEAD | 21 | DEAD-1 .. DEAD-21 |
| TAB-SAME-PAGE | 8 | TAB-1 .. TAB-8 |
| DEAD END | 0 | none found: every screen read has a Back (the six Empire detail popups that were read-only dead ends are fixed by CR-22) |
| MISSING | 9 | MISS-1 .. MISS-9 |
| BACK (extra) | 10 | BACK-1 .. BACK-10 |

## 2. Home (`HomePagePresenter`)

Home is the root; every other screen below returns here (directly or through a hub). In release builds the left rail shows only QUESTS, SHOP and the Menu
button (WORLD MAP and GUILD are `MOD_DEMO_DATA` only, HPP:830-842).

| Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|
| Identity plate | name + "Avatar L{n}" | `OpenAvatar()` | Home | none | HPP:815 |
| Gold pill | gold value | `OpenShop(false)` (Packs) | Home | DUP-1 | HPP:817 |
| Gems pill | gems value | `OpenShop(false)` | Home | DUP-1 | HPP:818 |
| Stamina pill | `{stamina}/{max}` | `OpenShop(true)` (Stamina refills) | Home | DUP-2 | HPP:819 |
| Materials pill | value | none (display only, intended) | n/a | none | HPP:804, 820 |
| "+" | baked plus | `OpenShop(true)` | Home | DUP-2 | HPP:821 |
| Events badge | baked "EVENTS" + timer | `OpenQuestsEventsHub(1)` then `OpenEvents()` | Home | DUP-3 | HPP:822 |
| Event banner | event name + "Ends in" | same route | Home | DUP-3 | HPP:209, 235-256 |
| Rail QUESTS | "Quests" | `OpenDailyLoginQuests()` | Home | MISS-1 (screen is "Daily Login / Daily Quests") | HPP:830, 838 |
| Rail WORLD MAP | "World Map" | Empire, then Frontier World Map | Home | demo only; MISS-5 | HPP:832, 840 |
| Rail GUILD | "Guild" | `OpenGuildHallEntry` | Home | demo only; MISS-5; label collides with chat tab GUILD | HPP:833, 841 |
| Rail SHOP | "Shop" | `OpenShop()` (Packs) | Home | DUP-1 | HPP:835, 843 |
| Rail badges 0-3 | counts | display only | n/a | DEAD-3 (badges 1-3 always 0, hidden) | HPP:128-144 |
| Rail Menu | baked | `OpenMenuHub` | Home | no runtime label | HPP:845 |
| Tile STORY | "Story" | `OpenCampaignFromHome` (tutorial if onboarding, else Campaign) | Home | none | HPP:882 |
| Tile CARDS | "Cards" | `OpenCollection` | Home | label vs destination (Collection) | HPP:882 |
| Tile EMPIRE | "Empire" | `OpenEmpire()` | Home | none | HPP:882 |
| Tile ACTIVITIES | "Activities" | `OpenActivitiesHub` | Home | none | HPP:882 |
| Chat tab GLOBAL | "Global" | `SelectHomeChatTab` + `OpenSocialDrawer(Chat,"Global")` | Home | none | HPP:1722 |
| Chat tab GUILD | "Guild" | social drawer Chat, Guild channel | Home | label collision with rail GUILD (different destination) | HPP:1722 |
| Chat tab FRIENDS | "Friends" | `OpenSocialDrawer(Friends)` | Home | same label as Menu FRIENDS: allowed by D50(1) | HPP:1724 |
| Chat tab PM | "PM" | none, `interactable=false` | n/a | DEAD-1 (disabled by design) | HPP:1725 |
| Chat lines | messages | `OpenSocialDrawer(Chat, tab, focusComposer)` | Home | none | HPP:1749 |
| Chat bar chevron | baked | no handler found | n/a | DEAD-22 (unverified, not counted) | HPP:1681 |

### 2.1 Hubs (`BuildTabHub`, HPP:1844). Only two hubs exist: ACTIVITIES and MENU.

A hub card tears the hub down and sets `_hubReturnName`; the leaf's Back re-shows Home and `ReturnToHubIfLeafClosed` (HPP:168, from `Update`) re-opens the
hub, so Back from a leaf returns to the hub (correct under D50(3)). Hub Back is `CloseTabHub` (HPP:1991) = Home. The `OpenMenuHub` comment at HPP:1513
("Back returns Home") is stale.

| Hub | Element | Label | Destination | Back | Flags |
|---|---|---|---|---|---|
| ACTIVITIES | card | COMMAND CIRCUIT | `OpenSoloCircuit` | hub | none |
| ACTIVITIES | card | MEMORY EXPEDITION | `OpenMemoryExpedition` | hub | none |
| ACTIVITIES | card | EMPIRE EXPEDITION | `OpenEmpireExpeditionFromHome` | hub | none |
| ACTIVITIES | card | GUILD EXPEDITION | `OpenGuildExpeditionFromHome` | hub | DUP-11 |
| ACTIVITIES | card | WAR ROOM | `OpenWarRoomFromHome` | hub | DUP-18 (also reachable from Command Circuit PLAY) |
| MENU | card | FRIENDS | `OpenFriends` = social drawer, Friends tab | hub | allowed duplicate of Home chat FRIENDS |
| MENU | card | SETTINGS | `OpenSettings` | hub | none |
| MENU | card | MAIL | `OpenMailInbox` = social drawer, Mail tab | hub | TAB-4 (same drawer container as FRIENDS) |
| both | Back | back icon | `CloseTabHub` | Home | none |

There is no QUESTS hub and no EVENTS hub: `OpenQuestsEventsHub(int)` (HPP:1477) is only a router (tab 0 = Daily/Quests, tab 1 = Events) and its
`"QuestsEventsHub"` case in `ReturnToHubIfLeafClosed` (HPP:178) is dead (DEAD-2, MISS-2).

### 2.2 Social drawer (Chat / Mail / Friends)

| Element | Label | Destination | Back | Flags |
|---|---|---|---|---|
| Tab CHAT / MAIL / FRIENDS | tabs | `SwitchSocialDrawerTab` | n/a | TAB-4 (one container, three presenters) |
| Hosted presenter Back | back | `CloseSocialDrawer` | opener (Home or Menu hub) | none |
| `Btn_CloseDrawer` | n/a | referenced at HPP:1436-1449, never created | n/a | DEAD-2b (dead code) |

## 3. Quests, Events, Battle Pass, VIP, Settings, Permit

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Daily Login / Quests | Back | icon | `_onBackToHome` | Home | none | Daily:422 |
| | `LoginWell_n` | baked DAY n | `TryClaimLogin(day)` | stays; closes to Home when nothing is left | claim side effect closes the screen | Daily:489, 90 |
| | quest `Btn_Claim` | CLAIM | `TryClaimQuest` | same | none | Daily:692 |
| | `Btn_Permit` | PERMIT | Permit Week Key | Home | BACK-1 | Daily:50-60, HPP:2230 |
| Events | Back | icon | `_onBack` | Home | none | Events:50 |
| | `EventCard` | name + countdown | none (no Button) | n/a | not interactive | Events:62 |
| | `Btn_BattlePass` | OPEN | `OpenBattlePass` | Home | BACK-2; generic label | Events:79 |
| Battle Pass | Back | icon | `_onBackToHome` | Home even from Events | BACK-2 | BP:192 |
| | `TierWell_n` | n GOLD | `AttemptClaim(tier, premium)` | n/a | claim action | BP:283 |
| | `Btn_UnlockPremium` | UNLOCK PREMIUM | `TryUnlockPremium` | n/a | action | BP:323 |
| VIP | Back | icon | `_onBack` | Home even from Shop | BACK-3 | VIP:103 |
| | `StateSocket_0..2` | plan (price) | `TrySubscribe(plan)` | n/a | DUP-4 (weekly socket vs SUBSCRIBE) | VIP:200 |
| | `Btn_Subscribe` | SUBSCRIBE | `TrySubscribe(Weekly)` | n/a | DUP-4 | VIP:324 |
| | `Btn_Restore` | RESTORE PURCHASE | `TryRestore` | n/a | none | VIP:338 |
| Settings | Back | icon | `HandleBackAsync` then home | Menu hub | none | Settings:210 |
| | Audio / Notifications / Reduced Motion | ON/OFF | toggles | n/a | none | Settings:66-68 |
| | `Btn_Language_{code}` | language | `SelectLanguage` | n/a | none | Settings:433 |
| | `Btn_ReplayTutorial` | REPLAY TUTORIAL | home, then `OnStartTutorialClicked` | tutorial battle | action with navigation | Settings:491 |
| | `Btn_Logout` | LOG OUT | `OnLogout` | Menu hub / Home | action | Settings:621 |
| | `Btn_RestoreDefaults` | RESTORE DEFAULTS | `RestoreDefaults` | n/a | none | Settings:610 |
| Permit Week Key | Back | icon | `_onBack` | Home | none | Permit:102 |
| | `Btn_RefreshStatus` | REFRESH STATUS | `RefreshStatusAsync` | n/a | none | Permit:150 |
| | `Btn_ClaimWeekly` | CLAIM WEEKLY | `ClaimWeeklyAsync` | n/a | DUP-17 (Home also auto-claims) | Permit:152 |
| Startup soft landing | `Btn_Continue` | CONTINUE | Home (+ tutorial first run) | none (root) | none | Startup:144 |

Hidden side effects in navigation: opening Permit runs a weekly-permit claim and only logs the result (HPP:2044-2047); Home open auto-claims weekly permits
(HPP:987-995). Both belong behind a visible control (D50(2)).

## 4. Campaign (two levels)

| Level | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| 1 chapter map | shared Back | BACK | map teardown, `onBackToHomeAction` | Home | none | CampaignMapPresenter.cs:2362 |
| 1 | `BigStage_N` medal | art + "STAGE N" | `OpenBigStagePanel(g, null)` | L2 X / Back | locked medals non-interactive (state) | TwoLevel.cs:164-183 |
| 1 | label plate `BigStageLabelPlate_N` | STAGE N | none (non-raycast) | n/a | plate-looking art that does nothing | TwoLevel.cs:190 |
| 1 | `Tab_Normal` | NORMAL | none | n/a | TAB-8 (inert selected-tab plate) | TwoLevel.cs:266 |
| 1 | `Tab_Hard` | HARD | none | n/a | DEAD-18, MISS-7 (the game has no hard mode) | TwoLevel.cs:268 |
| 1 | progress track milestones | none | none | n/a | decorative, look tappable | TwoLevel.cs:272 |
| legacy | `StageNode_*`, legacy modal `Btn_Launch` "LAUNCH BATTLE" | | `OpenStageDetails`, `AttemptLaunch` | Btn_Close | DEAD-17, DUP-16 (orphan, only test hooks reach it) | CampaignMapPresenter.cs:2746-3105 |
| 2 stage panel | `Btn_BigStageClose` | X | `CloseBigStagePanel` | L1 | BACK-5 (shared BACK leaves to Home instead) | TwoLevel.cs:365 |
| 2 | `ChapterStage_<id>` rows | id + title | re-renders panel (selection only) | n/a | none | TwoLevel.cs:380 |
| 2 | `Btn_Launch` | PLAY / UPGRADE GATE / CHAPTER LOCKED | `PressLaunchFromPanel`: Empire (gate blocked), pre-story then Battle, or Deck Builder redirect | Battle result | label changes with the destination: acceptable | TwoLevel.cs:490-523 |
| 2 | enemy / reward slots | text | none | n/a | frames look tappable, inert | TwoLevel.cs:469 |
| Story overlay | `Btn_Skip` | SKIP > | `EndSequence` then `AttemptLaunch` | none | SKIP starts the fight | Story:440, 810 |
| Story overlay | `AdvanceRegion`, `Btn_Continue` | next | `AdvanceDialogue` | n/a | same meaning, acceptable | Story:400-434 |

## 5. Battle

### 5.1 Pre-fight (Formation, `GameBootstrap`)

| Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|
| START BATTLE | START BATTLE | `OnPrimaryActionPressed` then Combat | n/a | none | GB:6432, 9120 |
| AUTO FORMATION | AUTO FORMATION | `PerformAutoFormation` (in place) | n/a | none | GB:6111 |
| Reset | Reset | `StartNewMatch` (in place) | n/a | none | GB:6083 |
| LEAVE | LEAVE | confirm overlay then `OnReturnToCityPressed` (Campaign Map or Home) | n/a | DUP-13 | GB:6486, 8844 |
| Leave-confirm | Leave / Stay | confirm / close | Stay | none | GB:8824 |
| `AutoBattle` + CONFIRM/CANCEL | label set at runtime | `OnAutoBattlePressed` (Avatar-level gated) | n/a | label blank at build, set later | GB:6501-6560 |
| `BattleSpeedButton` | SPEED x1 / x2 | `ToggleBattleSpeed` (session only) | n/a | none | GB:9378 |
| Hand cards | art | select/deselect (Formation); `ShowCardDetail` (Combat) | n/a | none | GB:11797, 8911 |
| Lane buttons + `LaneHit` proxies | none | `OnLanePressed`, lane picker | Done / dim | invisible hit areas, intended | GB:4758, 7002 |
| Card detail | action / Close | select, `CloseCardDetail` | Close | none | GB:8389 |
| Tray arrows | art | `ScrollHandTray` | n/a | none | GB:4170 |
| Spell tiles | icon | tap `OnSpellTapped`; hold `ShowSpellTooltip` | n/a | handled by `SpellIconPointerHandler` (no onClick) | GB:7300, SpellIconPointerHandler.cs |
| Spell orbs (empty slots, CR-24) | ring + plus | none | n/a | decorative, non-raycast | GB (CR-24) |
| `ReinforcementOrb` | + plate | `OnReinforcementOrbPressed` (hint line only) | n/a | explains, does not act | GB:7514 |
| Spell-target CANCEL | CANCEL | `CancelSpellTargeting` | n/a | none | GB:9986 |
| Tutorial `Continue`, `Skip`, `SKIP TUTORIAL`, narrative Next/Skip | | tutorial flow, `OnReturnToCityPressed` | Home | tutorial only | GB:6467, 2462, 7695 |

Spell Loadout is not reachable from the pre-fight screen, only from Avatar.

### 5.2 Battle Result

| Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|
| `Play Again` | Replay (win) / Retry (loss) / Retry Battle (tutorial) | `OnPlayAgainOrRetryPressed` (Campaign retry costs 1 Stamina; blocked shows a floating line) | n/a | one control, two labels, one handler | GB:8664, 10513 |
| `Return to City` | Campaign Map / Home | `OnReturnToCityPressed` then Campaign Map or Home canvas | n/a | DUP-13 | GB:8673, 10511 |
| `Next Stage` | Next Stage | `OnNextStagePressed` then `TryLaunchNextCampaignStage`, failing to Campaign Map with no message | n/a | mislabel on failure (lands on Campaign Map silently) | GB:8683, 10720, HPP:399 |
| Reward tiles (CR-24) | GOLD / MATERIALS / FIRST CLEAR | none (display) | n/a | none | GB (CR-24) |
| Baked RETURN HOME / RETRY plates | baked | covered by `BakedPlateCover` / `ResultBakedButtonRowMask`, non-raycast | n/a | depends on cover alignment | GB:8618-8632, 10570 |
| Result icons | none | none (decorative) | n/a | none | GB:8700 |

BACK-6: after a Campaign battle "Campaign Map" lands on Level 1, not on the Level 2 panel the fight was launched from (HPP:417 `OpenStoryCampaign()` without a stage).

## 6. Cards: Deck Builder (3 tabs) and Collection (`DeckShellKit.cs`, `DeckBuilderPresenter.cs`, `CollectionPresenter.cs`)

Both screens share one three-tab strip (CARDS / FORMATION / COLLECTION). The selected tab is non-interactive. The labels cross: Deck Builder is the screen whose
selected tab is COLLECTION; Collection is the screen whose selected tab is CARDS.

| Screen (selected tab) | Tab | Destination | Flags |
|---|---|---|---|
| Deck Builder (COLLECTION) | CARDS | `onOpenCollection` = the Collection screen | TAB-7: label crossing |
| Deck Builder | FORMATION | `ShowFormationTab` (same screen, summary page) | TAB-7 |
| Deck Builder | COLLECTION | `ShowCollectionTab` (selected state) | TAB-7 |
| Collection (CARDS) | CARDS | none (selected) | none |
| Collection | FORMATION | `onOpenFormation` = Deck Builder opened on its Formation tab | TAB-7 (not a Formation screen) |
| Collection | COLLECTION | `onOpenDeckBuilder` = Deck Builder (code still says OPEN DECK BUILDER) | TAB-7, mislabel |

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Deck Builder | `Btn_Back_Rail` | BACK | opener (Collection / Campaign / Home) | opener | none | DeckBuilderPresenter.cs:619 |
| | `Btn_OpenFormation` | OPEN FORMATION | pre-battle (Battle) | Battle LEAVE goes Home | BACK-8 | :430 |
| | `OpenCollectionButton` | OPEN COLLECTION | `onOpenCollection` | n/a | DEAD-19 (built then hidden; duplicates the CARDS tab) | :626 |
| | `Btn_Recommended` | RECOMMENDED DECK | `ApplyRecommendedDeck` (draft) | n/a | none | :641 |
| | `Btn_Confirm` | CONFIRM / SAVE DECK | `ConfirmDeck` | n/a | none | :647 |
| | grid card / deck row | card | add / remove | n/a | none | :679, 703 |
| Collection | `BackButton` | BACK | Home even when opened from Deck Builder / Shop | Home | BACK-9 | CollectionPresenter.cs:459 |
| | owned tile | card | `ShowDetail` (in place) | n/a | none | :642 |
| | class chips / sort / search | All..class, sort, field | filter (in place) | n/a | none | :1331, 1378, 256 |
| | Burn x4 | Burn > XP / Sacrifice / Forge / Dust | `AttemptBurn(path)` | n/a | four distinct actions | :904-936 |
| | Evolve | Evolve (cost) | `AttemptEvolve` | n/a | none | :949 |

## 7. Empire and building detail (CR-22 / CR-23 applied)

| Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|
| Back (`UiBackButton`) | back | `HandleBackToHome`: Home, or Campaign / Avatar when opened from them | opener | none | EP:222 |
| `OpenAvatarButton` | AVATAR | `_onOpenAvatar` | Avatar returns here | DUP-5 (when opened from Avatar it equals Back) | EP:254 |
| `OpenExpeditionButton` | EXPEDITION | Empire Expedition | Empire | DUP-11 (bare label, two destinations in the product) | EP:285 |
| `WorldMarker_<Building>` x9 | plate text, e.g. "CASTLE Lv 3" | `OpenBuildingDetail(kind)` (popup) | X / shared Back | none | EP (marker code) |
| `WorldMarker_Academy` | ACADEMY | `OpenCc10FrontierOnResearch` | Frontier Back returns to Empire | DUP-6 (label says building, opens the Frontier shell) | EP:1797 |
| `ActivityMarker_Frontier` (CR-23) | FRONTIER | `OpenCc10Frontier` (Tavern tab) | Empire | DUP-6 | EP (CR-23) |
| `ActivityMarker_Expedition` | EXPEDITION | `OpenExpedition` | Empire | DUP-11 | EP (CR-23) |
| `ActivityMarker_GuildHall` | GUILD HALL | `OpenGuildHallEntry` (popup over Empire) | Empire | none | EP (CR-23) |
| `ActivityMarker_WarRoom` | WAR ROOM | `OpenWarRoomReconstructions` (popup) | Empire | DUP-18 | EP (CR-23) |
| `ActivityMarker_CommandCircuit` | COMMAND CIRCUIT | `OpenSoloCircuit` (popup) | Empire | none | EP (CR-23) |
| `ActivityMarker_MemoryExpedition` | MEMORY | `OpenMemoryExpeditionFromEmpire` (popup) | Empire | none | EP (CR-23) |
| `Btn_ZoomIn` / `Btn_ZoomOut` (CR-23) | + / - | `SetEmpireZoom` | n/a | none | EP (CR-23) |
| `CollectConstructionButton` | COLLECT UPGRADE | `OnCollectConstruction` (in place; shown only when a project is ready) | n/a | none | EP:535 |
| `CastleRow` / `BarracksRow` / `GateRow` + UPGRADE buttons | UPGRADE | `TryStartUpgrade` | n/a | DEAD-4 (rows are `SetActive(false)`) | EP:602, 2022 |
| `BuildRailTile`, `BuildRemainingStructuresStrip`, `CreateStructureTile` | | never called | n/a | DEAD-5 (dead code) | EP:708, 1848, 1906 |
| `TryStartUpgrade` (Materials short) | n/a | silently calls `OpenExpedition` | n/a | hidden navigation; from the detail panel the quote now blocks first (CR-22) | EP:1139 |
| Building detail `Btn_Return` (shared Back) | back | `Close` | Empire | none | EBD |
| `Btn_Upgrade` / `Btn_Claim` (CR-22) | UPGRADE / CLAIM | quote pre-check, then `EmpireConstructionRules.TryStart` / claim | closes to Empire on start | none | EBD |
| Requirements plate (CR-22) | REQUIREMENTS | none (display) | n/a | replaces the old button that only rewrote the footer | EBD |
| CANCEL (kit plate) | CANCEL | not bound: no cancel rule exists | n/a | MISS-9 | EBD |
| `EmpireWorldMapPresenter` | CHUNK x,y, BACK, PLACE BASE | orphan, no caller | n/a | DEAD-10, duplicates the Frontier World Map tab | EmpireWorldMapPresenter.cs |

## 8. Avatar and Spell Loadout

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Avatar | `Btn_Back` | back | Home (or Empire) | opener | none | AV:119 |
| | `Btn_OpenEmpire` | OPEN EMPIRE | Empire (Back returns to Avatar when opened from Home) | Avatar / Empire | DUP-5 | AV:279 |
| | `Btn_SpellLoadout` | SPELL LOADOUT | Spell Loadout picker | Avatar | none | AV:304 |
| | `AvatarTab_Info` | INFO | none | n/a | DEAD-6 (inert selected-tab plate) | AV:200 |
| Spell Loadout (CR-21) | `Btn_Back` | BACK | Avatar | Avatar | none | SpellLoadoutPickerPresenter |
| | `Spell_<id>` cards | spell | `SelectSpell` (toggle, one per effect) | n/a | none | |
| | `Btn_ConfirmLoadout` | CONFIRM LOADOUT | `ConfirmSelection` (saves, stays on screen) | n/a | confirm does not navigate | |
| | orbs `Slot_i` (plus glyph) | Slot N / Choose a spell | none | n/a | DEAD-21 (look tappable, inert) | |

## 9. Shop, Bazaar, Pack Open

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Shop | `Btn_Back` | back | Home | Home | none | ShopPresenter:444 |
| | `Tab_Packs` / `Tab_Supplies` | PACKS / STAMINA REFILLS (kit) or SUPPLIES (fallback) | `SetCategory` | n/a | TAB-1; label differs between variants | :453 |
| | `Nav_Bazaar` | BAZAAR | `OpenBazaar(returnToShopOnBack:true)` | Shop | styled as a tab but navigates | :457 |
| | pack / stamina tile | name | `SelectItem` | n/a | none | :803 |
| | `Btn_BuySlot` / `Btn_Buy` / `Btn_StaminaNext` | BUY / BUY price / NEXT | `AttemptPurchase` | n/a | DUP-7; DEAD-8 (NEXT stays raycastable on BOUGHT / locked rows) | :985, Shop.Kit:447 |
| | `onOpenVip` | n/a | stored, never read | n/a | DEAD-9; VIP is reached only from the Home route | :60 |
| Pack open | `BtnContinue` | CONTINUE (Check Collection) | `Dismiss` only | Shop | DUP-8 (promises Collection) | PackOpen:94 |
| | `BtnOpenCollection` | OPEN COLLECTION | Collection | Collection Back = Home | BACK-7, DUP-8 | PackOpen:119 |
| | `BtnSkip`, tap layer | SKIP | reveal controls | n/a | none | PackOpen:148, 535 |
| Bazaar | Back | back | Shop | Shop | none | Bazaar:175 |
| | `Tab_Browse/Sell/MyListings/Wallet` | tabs | `SelectTab` | n/a | TAB-2 | :196 |
| | listing wells | card | `SelectListingWell` | n/a | none | :394 |
| | `Btn_PrimaryAction` | BUY / LIST / CANCEL | `RunPrimaryActionAsync` | n/a | DEAD-11 (LIST sends a placeholder item id and a fixed price 100) | :466, 687 |

## 10. Chat, Mail, Friends

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Chat (drawer) | Back | back | `CloseSocialDrawer` | Home / Menu hub | none | Chat:322 |
| | `Channel_*` x7 | Guild / Global / Trading / Event / Broadcast / System / DM | `SelectChannel` | n/a | TAB-3 (DM disabled, Broadcast/System read-only) | :352 |
| | `Btn_ComposerSend` | SEND | `SendComposedAsync` | n/a | disabled on read-only channels | :498 |
| Chat (standalone) | `OpenChatSocial` | n/a | test seam only | n/a | MISS-6 | HPP:2089 |
| Mail | Back, `MailRow_n` | subject | `SelectRow` | drawer | none | Mail:104, 135 |
| Friends | Back, `FriendRow_n` | name | `SelectFriendRow` | drawer | DEAD-7 (empty rows stay live: "Empty row N.") | Friends:139, 264 |
| | `Btn_Gift` | GIFT | `SendGiftAsync` | n/a | chat icon on a GIFT label | :418 |
| | `FriendsRailTab` | Friends | none | n/a | inert plate duplicating the drawer tab | SocialKit:137 |
| | add friend | n/a | `SendAddFriendAsync` has no caller | n/a | DEAD-12 | :433 |

## 11. Guild, Frontier, Expeditions, Command Circuit, War Room

Guild Landing, Management and Home World Map are demo-only entries (`MOD_DEMO_DATA`); in release builds Frontier is reachable only from Empire (MISS-5).
Back from Guild screens returns to the caller through `_onBack`.

| Screen | Element | Label | Destination | Back | Flags | file:line |
|---|---|---|---|---|---|---|
| Guild Landing | `Btn_Back` | back | `_onBack` | caller | none | GuildHallEntry:222 |
| | `Tile_Members` | MEMBERS | Management, Member Detail tab | Landing | DUP-9 | :272 |
| | `Btn_Management` | OFFICES | Management, Offices tab | Landing | DUP-9 | :306 |
| | `Tile_Research` | GUILD RESEARCH | Frontier, Guild Research tab | Landing (tab lost) | TAB-6, BACK-10, MISS-8 | :274 |
| | `Tile_Rankings` | RANKINGS | Frontier, Guild Rankings tab | Landing | TAB-6, MISS-8, label mismatch | :282 |
| | `Tile_GuildStore` | GUILD STORE | overlay `GuildStoreView` | overlay close | DUP-10, MISS-8 | :278, 448 |
| | `Tile_Donations` / `Btn_ContributionPlus` | DONATIONS / + | modal "Not available yet." (live data in demo only) | CLOSE | DEAD-13, DUP-12 | :276, 286 |
| | `Tile_EmbassyHelp` | EMBASSY HELP | modal "Not available yet." | CLOSE | DEAD-14 | :280 |
| | `Btn_OfficeInfo` | baked i | GUILD INFO modal ("Not available yet." live) | CLOSE | DEAD-15 | :295 |
| | `Btn_GuildChat` | baked chat | Home guild chat drawer | Home | only built with a Home presenter | :301 |
| | `Btn_EntryAction` | EXPEDITION | Guild Expedition | Landing | DUP-11 | :316 |
| | `Btn_Nav_Home/Quests/Events/Mail/More` | baked nav | `_onBack`, Quests hub, Events, Mail drawer, Menu hub | Home | baked-art hit areas; Nav Home = Back to the opener | :364-370 |
| Management | `Btn_Back` | back | `_onBack` | Landing | none | GuildHallManagement:280 |
| | `Btn_Tab_Offices/Announcements/MemberDetail/Roles` | tabs | re-render sections in place | n/a | TAB-5 | :323 |
| | `Seat_i` | office | selection | n/a | none | :394 |
| | dead helpers | `OpenRankings`, `OpenTerritory`, `OpenWorldMap`, `AddButton` | no callers | n/a | DEAD-20 | :450-623 |
| Frontier (12 tabs: Tavern, Missions, World Map, NPC Spots, Territory, Research, Guild Research, Rankings, Guild Rankings, Vein Relay, Cargo, Journal) | Back | back | `_onBack` | opener | none (the code comment says 13 tabs; there are 12) | Cc10FrontierPresenter:584 |
| | tabs | `Tab_<id>` | `SelectSection` | n/a | TAB-6 (scope variants share a renderer; Tavern / Missions / NPC Spots share a backdrop) | :599 |
| | in-tab controls | Row actions, `Btn_OpenMap`, `Btn_PlayMinigame`, Academy buttons, cargo, lanes | in-tab | tab / Academy | none | :923-973 |
| Guild Expedition | Back | back | `HandleBackAsync` | Home (hub) or Landing | none | GuildExpedition:357 |
| | `Btn_ObjectiveSelector` | OBJECTIVE | cycles | n/a | in page | :413 |
| | milestone chips | labels | onClick set but `interactable=false` | n/a | DEAD-16 | :484 |
| | `Btn_ConsumeAttempt/SubmitObjective/ClaimMilestone/Retry` | actions | server calls | n/a | actions | :524-531 |
| Memory Expedition | Back, tiles, `Btn_Claim` | | `_onBack`, `TapTile`, `ClaimRewards` | Home (hub) / Empire marker (CR-23) | none | MemoryExpedition:123, 349, 408 |
| Empire Expedition | Back, `Btn_Clear` per stage | CLEAR | `OnStageNodeClicked` | Empire / Home | "Not available yet." status when values pending | EmpireExpedition:105, 271 |
| Command Circuit | Back | back | `Close` | Home | none | SoloCircuit:210 |
| | `Btn_Play` Collection trial | PLAY | in-place check, no screen | n/a | mislabel | :320, 485 |
| | `Btn_Play` Tactical Brief trial | PLAY | War Room records list | circuit | DUP-18 | :491 |
| | `Btn_Play` Formation trial | PLAY | rebuilds the page only | n/a | DEAD-17 | :495 |
| War Room | `Btn_ExitPuzzles` | back | records list, then opener | records / Home | none | TacticalPuzzle:408 |
| | slot tiles | OPEN / LOCKED | `OpenSlot` | records | locked tiles carry no handler (state) | :523 |
| | orders / undo / reset / commit / lanes / hand | in-puzzle | in place | n/a | DUP-14 (RESET POSITION = STUDY IT AGAIN) | :617-781 |
| | `Btn_ResultBack` | RETURN TO RECORDS | `BackToEntry` | records | DUP-15 (= header BACK) | :831 |

## 12. Flagged elements and recommended fixes (D50)

### DUPLICATE (18)
- DUP-1 Gold pill, Gems pill, rail SHOP all open Shop Packs. Fix: pills open Shop with the same label ("Shop") or stay display-only; keep one SHOP entry.
- DUP-2 Stamina pill and "+" open Shop Stamina. Fix: keep the pill, drop the baked "+" hit area (or label both "Refill").
- DUP-3 Events badge and event banner open Events. Fix: one entry, or both labelled with the event name.
- DUP-4 VIP weekly socket and SUBSCRIBE call the same method. Fix: sockets select, SUBSCRIBE buys.
- DUP-5 Empire AVATAR and Avatar OPEN EMPIRE equal Back when they loop. Fix: hide the cross button when the opener is the other screen.
- DUP-6 Academy marker, FRONTIER marker and Frontier Research tab reach one shell. Fix: label the Academy marker "Research", or open the Academy building detail.
- DUP-7 Shop BUY slot / BUY price / NEXT. Fix: one buy control per detail panel, same label.
- DUP-8 Pack overlay "CONTINUE (Check Collection)" only dismisses. Fix: label it CONTINUE; keep OPEN COLLECTION.
- DUP-9 Guild MEMBERS and OFFICES open Management. Fix: one MANAGEMENT tile.
- DUP-10 Guild Store overlay and Management Store section. Fix: one surface.
- DUP-11 Bare "EXPEDITION" names two destinations (Empire Expedition vs Guild Expedition). Fix: "Empire Expedition" / "Guild Expedition" everywhere.
- DUP-12 Donations tile, "+" and modal. Fix: remove the "+" hit area.
- DUP-13 Battle LEAVE and Result Home / Campaign Map share a destination. Fix: same label ("Campaign Map" / "Home") on both.
- DUP-14 War Room RESET POSITION and STUDY IT AGAIN. Fix: one label.
- DUP-15 War Room header BACK and RETURN TO RECORDS. Fix: drop the second control or rename the header.
- DUP-16 Legacy Campaign LAUNCH BATTLE vs stage PLAY. Fix: delete the orphan modal.
- DUP-17 Permit claim: Home auto-claim and CLAIM WEEKLY. Fix: one visible claim.
- DUP-18 War Room reachable from Activities, Empire marker and Command Circuit PLAY. Fix: Circuit PLAY says "WAR ROOM" and returns to the Circuit.

### DEAD (21; plus DEAD-22 unverified)
- DEAD-1 chat tab PM (disabled by design): hide it until PM exists. DEAD-2 `Btn_CloseDrawer` reference and the `"QuestsEventsHub"` case: delete. DEAD-3 rail badges 1-3: remove.
- DEAD-4 hidden Castle/Barracks/Gate rows: delete. DEAD-5 `BuildRailTile`, `BuildRemainingStructuresStrip`, `CreateStructureTile`: delete.
- DEAD-6 Avatar INFO tab plate: remove or make it a tab. DEAD-7 Friends empty rows: deactivate. DEAD-8 Shop NEXT on BOUGHT: non-interactive.
- DEAD-9 Shop `onOpenVip`: remove or add the control. DEAD-10 `EmpireWorldMapPresenter`: delete (World Map is a Frontier tab). DEAD-11 Bazaar LIST placeholder: hide LIST until an item picker exists.
- DEAD-12 `SendAddFriendAsync`: delete. DEAD-13..15 Guild DONATIONS / EMBASSY HELP / info: hide in live builds. DEAD-16 Guild Expedition milestone chips: not chips.
- DEAD-17 Formation trial PLAY: show "Win a Formation battle" without a PLAY button, or launch the restricted battle. DEAD-18 Campaign HARD plate: remove. DEAD-19 hidden Deck Builder OPEN COLLECTION: delete.
- DEAD-20 Management helpers: delete. DEAD-21 Spell Loadout empty orbs: no plus glyph (or make the orb scroll the shelf).

### TAB-SAME-PAGE (8)
- TAB-1 Shop PACKS / STAMINA REFILLS (shared detail and BUY). TAB-2 Bazaar BROWSE / SELL / MY LISTINGS / WALLET (one grid). TAB-3 Chat's seven channels (filters of one stream).
- TAB-4 Social drawer CHAT / MAIL / FRIENDS, and Menu MAIL / FRIENDS cards opening the same container. TAB-5 Management OFFICES / ANNOUNCEMENTS / MEMBER DETAIL / ROLES.
- TAB-6 Frontier: Research / Guild Research, Rankings / Guild Rankings (scope variants), Tavern / Missions / NPC Spots (shared backdrop). TAB-7 Deck Builder / Collection crossed CARDS / FORMATION / COLLECTION.
- TAB-8 Campaign NORMAL plate. Fix (D50(4)): a hub card per destination, tabs only where the page really changes; rename the crossed Deck / Collection tabs (CARDS = Collection, DECK = Deck Builder).

### DEAD END (0)
None found. Historical: the six read-only Empire popups (Prison, Embassy, Storage, Training Grounds, Quarry, Tree of Knowledge) had only X and REQUIREMENTS; CR-22 gives them UPGRADE.

### MISSING (9)
- MISS-1 rail "Quests" opens "Daily Login / Daily Quests": rename the rail label "Daily". MISS-2 no Events hub: fine, drop the router case. MISS-3 MAIL is a drawer tab: label it "Inbox" in the drawer.
- MISS-4 Battle Pass only via Events OPEN: add a labelled entry or drop it from the Quests wording. MISS-5 release builds lack Guild / World Map / Management entries: add a Home path or Empire marker (Guild Hall marker exists since CR-23).
- MISS-6 standalone Chat is test-only. MISS-7 no hard mode: remove the plate. MISS-8 Guild Store / Research / Rankings / Members are an overlay and Frontier tabs: rename tiles to their real destination.
- MISS-9 construction CANCEL (kit plate) has no rule or refund policy: owner decision before it is wired.

### BACK (10)
- BACK-1 Permit from Daily returns Home. BACK-2 Battle Pass from Events returns Home. BACK-3 VIP from Shop returns Home. BACK-4 hubs opened from Guild Hall return Home.
- BACK-5 Campaign L2: shared BACK leaves to Home, panel X returns to L1. BACK-6 Battle result returns to Campaign L1, not the L2 panel. BACK-7 Pack Open > Collection: Back goes Home, not Shop.
- BACK-8 Deck Builder > OPEN FORMATION > LEAVE goes Home. BACK-9 Collection BACK goes Home even from Deck Builder or Shop. BACK-10 Frontier opened from the Landing loses its tab on return.
- Fix (D50(3)): one opener stack in the presenter host (push on open, pop on Back); each of these is a missing push.

## 13. Flow (text; Home is the root; Back arrows return one level)

```
HOME
 |- Identity plate -> AVATAR -> [SPELL LOADOUT] ; [OPEN EMPIRE -> EMPIRE(Back -> AVATAR)]
 |- Gold / Gems / SHOP rail -> SHOP(PACKS | STAMINA) -> [BAZAAR] ; [PACK OPEN -> OPEN COLLECTION]
 |- Stamina / "+" -> SHOP(STAMINA) -> [VIP (Back -> HOME)]
 |- Events badge / banner -> EVENTS -> [BATTLE PASS (Back -> HOME)]
 |- Rail QUESTS -> DAILY LOGIN / QUESTS -> [PERMIT (Back -> HOME)]
 |- Rail Menu -> MENU HUB -> FRIENDS | SETTINGS | MAIL        (leaf Back -> MENU HUB -> HOME)
 |- Tile STORY -> CAMPAIGN L1 -> CAMPAIGN L2 -> [story overlay] -> BATTLE (Formation -> Combat -> RESULT) -> Campaign Map | Next Stage | Replay
 |- Tile CARDS -> COLLECTION <-> DECK BUILDER (crossed tabs) -> [OPEN FORMATION -> BATTLE pre-fight]
 |- Tile EMPIRE -> EMPIRE (terrain, zoom DETAIL / OVERVIEW)
 |      |- building plates -> BUILDING DETAIL (UPGRADE / CLAIM)    ; Academy plate -> FRONTIER (Research)
 |      |- activity markers -> FRONTIER | EMPIRE EXPEDITION | GUILD HALL | WAR ROOM | COMMAND CIRCUIT | MEMORY EXPEDITION
 |      '- header AVATAR / EXPEDITION buttons
 |- Tile ACTIVITIES -> ACTIVITIES HUB -> COMMAND CIRCUIT | MEMORY EXPEDITION | EMPIRE EXPEDITION | GUILD EXPEDITION | WAR ROOM
 '- Chat bar -> SOCIAL DRAWER (CHAT | MAIL | FRIENDS)
[demo only] Rail GUILD -> GUILD LANDING -> MANAGEMENT | FRONTIER tabs | GUILD STORE overlay | GUILD EXPEDITION
[demo only] Rail WORLD MAP -> EMPIRE -> FRONTIER (World Map)
```

## 14. Not verified

Static read only. Not checked: each destination screen's own Back handler beyond those listed, `BattlePassOpenValues` actions, whether the chat-bar chevron has a hit
area anywhere, and runtime behaviour of the baked-art hit areas. The Home audit and the Guild / Frontier audit read every handler cited; line numbers are as of
the audit read and may drift as other seats edit.
