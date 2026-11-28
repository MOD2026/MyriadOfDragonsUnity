# NAV BLUEPRINT V4, 2026-10-14 (CR-103), regenerated from the code as built

Supersedes `docs/NAV_BLUEPRINT_V3_2026-10-12.md`. Every row below was regenerated from the CURRENT source by five parallel read-only audits (CR seat); none of V3's file:line numbers were reused. The audits ran against HEAD about `263f2788` on fr-integration (the tree moved to `ba71e28d` while they ran; only art/doc commits landed in between). Nothing was run: this is a static reading of the code. Items that need a Play run are labelled NOT VERIFIABLE in each part.

## How to read this document
- Part A: Home, Startup, Settings, Quests, Events, Battle Pass, VIP, Social drawer, Shop, Field Operations hub, ScreenMotion hooks.
- Part B: Campaign, Story, Battle (formation, combat, result), and the four mini-game routes (Command Circuit / SoloCircuit, War Room / TacticalPuzzle, Memory Expedition, Vein Relay) with their gates.
- Part C: Deck Builder, Collection incl. the Evolution entry, Avatar and Spell Loadout, Pack Open, Purchase Success, Permit, Age, Bazaar.
- Part D: Empire (living scene), the NEW build/move mode (EmpireBuildMode, CR-101), the ambient / weather / micro-motion layers (EMP-7, CR-100), the building detail popup, routes out.
- Part E: Field Operations hub as a destination, Frontier shell, World Map / Territory, Guild Landing / Management / Expedition, other activity screens.
- Each part carries its own legend, tables (Element / label / handler / destination / conditions / REAL vs MOD_DEMO_DATA / size and safe-area / Back target / file:line), its own GAPS and its own NOT VERIFIABLE list.
- Safe area used throughout: (48,32)-(1872,1048); text at least 22 px; tap targets at least 64 px.

## 1. Headline facts (the ones that change what a real player sees)
1. **A real (non-demo) build is much smaller than the editor.** `ReleaseFlags.SocialAndNetworkEnabled` is true only under MOD_DEMO_DATA / the editor, or if `Resources/Config/release_flags.json` sets it. That file does not exist in the repo (checked: `Assets/Resources/Config` has no release_flags.json). Both Frontier Cloud Code gateways also have `ModuleDeployed = false` (`Cc10FrontierGateway.cs:33,92`). Consequences: no chat bar or Social drawer, Guild and World Map rail items absent, Mail has no entry, the Vanguard hub shows only COMMAND CIRCUIT and MEMORY EXPEDITION. Missions, Guild Expedition, War Room (except through the Circuit), Cargo, Vein Relay, Frontier, Guild Landing and Guild Management are unreachable. Editor walkthroughs overstate what players get.
2. **Empire is now one living scene** (Part D): taps are polygons from `Config/empire_paths.json`; the old map markers, zoom control, activity chips (EXPEDITION, Memory, Circuit, War Room, World Map) are gone from it.
3. **Build/move mode (CR-101) is real, not demo-only**: BUILD/DONE button, pick-up by click-drag (PC) or 0.45 s long-press (touch), Esc/Enter, Castle and Gate fixed. Placement is held in memory only (lost on leaving Empire); a confirmed move shifts tap areas, badges and walker anchors but not the painting; the Placing entry (a building with no cell) has no UI.
4. **Evolution entry (Collection):** one tap on Evolve spends gold, copies, Sacrifice Credits and Permit with no confirm sheet; the three-line step disclosure is one line (Part C).
5. **Weather / ambient / micro-motion** (Empire) and the ScreenMotion hooks (Shop, Quests, Settings, Events, Guild Hall entry, Collection, Deck Builder) all gate on `MotionPolicy.ReduceMotion` (Part A section 11, Part D 2b, Part C Motion).

## 2. GAPS (consolidated; each item has its file:line in the part named)

### 2.1 Two likely severe flow bugs (static reading; need a Play check)
- **Next Stage can launch into a dead board** (Part B GAPS): `OnToBattleClicked` calls `SetBattleCanvasVisible(true)` while the Battle canvas is already visible and that method returns early without starting a match (`GameBootstrap.cs` around 12209-12214). Stamina is already spent, Result is hidden, LEAVE is hidden for a Resolved match: no visible exit.
- **Command Circuit's Tactical Brief can never be credited** (Part B): `ReportBriefOutcome` reads the puzzle session after War Room has already cleared it in `BackToEntry`; the Circuit also never says which puzzle counts as today's brief.

### 2.2 Buttons that lead nowhere / do nothing / look dead
- Quests GO button has `raycastTarget=false` on image and label (`DailyLoginQuestsPresenter.Kit.cs:238`, `PassKit.cs:53`) (Part A; needs runtime check).
- Daily Login and Quests claims return "unavailable" in a real build while Home's Quests badge still counts completed quests (Part A).
- Command Circuit trial 1 PLAY does nothing; Rankings board chips only change a caption; Guild Research START/COMPLETE/CANCEL and Guild Management actions are always disabled outside demo (Part E).
- AUTO BATTLE CONFIRM only flips a flag and relabels; nothing reads it (Part B). Chapter arrows rebuild the map but the header title and progress hint stay on the original chapter (Part B).
- Battle Pass: premium bar hidden outside demo so taps give no feedback; tier cells do not refresh after a claim (Part A). Guild Expedition `Btn_ClaimMilestone` likely re-shown in a real build, then only shows "available later" (Part E).
- Missions / Materials: nothing routes to them; "EARN MATERIALS" and the blocked-upgrade text point to a screen no one can open (Part D).

### 2.3 Dead ends / no Back / no explanation
- Gate-blocked Campaign launch lands on Empire but nothing opens or highlights the Gate (Part D). Castle and Gate cannot be picked up in build mode and nothing says why (Part D).
- Command Circuit trials 2 and 3 stay locked until a Campaign win under the day's formation rule, and the Circuit has no button to Campaign (Part B).
- Spell Loadout Back silently discards unconfirmed picks; Deck Builder the same for an unconfirmed draft deck; the LINEUP board is session-only; "AUTO-FILL BY STATS" fills the deck, not the formation (Part C).
- Empire building popup: no cancel, no speed-up, no tap-outside dismiss; upgrade failure text goes nowhere in the living scene (Part D).
- Vein Relay "Open Play Surface" sits at content y 672, below the 664 content / 656 viewport, so it is likely clipped and Vein Relay may be unplayable even when reachable (Part E; runtime check).

### 2.4 Two buttons to the same place
- Home Gold pill, Gems pill and rail SHOP all open Shop PACKS; Stamina pill and "+" both open Shop STAMINA; Events badge and top banner both open Events (Part A).
- Home Field Operations cards vs the removed Empire chips: Circuit, Memory, War Room now live only in the hub (Parts A, D). War Room is also a Circuit trial card (Part B).

### 2.5 Unreachable in a real build
- Screens/code with no caller or no real-build route: `EmpireExpeditionPresenter` (orphan), VIP, standalone Chat / Friends / Mail / Bazaar, Permit screen ("EXPEDITION PERMIT"; claiming moved to Shop SUPPLIES), `OnToBattleClicked()` no-arg, `BuildTabHubCards`, legacy stage nodes and modal, EmpireActivityMarkers and old building markers, Tavern / NPC Spots / Journal / season bar in Frontier, World Map and Territory (demo only) (Parts A-E).
- Settings as shipped: `settings_links.json` empty and no `account_link.json`, so no Help / Legal links, no Request Data Deletion button, Link Account never built, language chips built but hidden (Part A).
- Mail has no entry point at all in a real build; in a demo build a fresh profile has no chat bar because the age screen is skipped (Part A).

### 2.6 Motion and size defects
- `ScreenMotion.Attach` checks for its ambient driver on the wrong object, so each call adds another 20-mote layer; Collection calls it on every search, filter and sort change. Press feedback only reaches buttons that already exist when it is attached, so Settings, Events, Deck Builder and Guild Hall get none (Part A section 11).
- Tap targets under 64 px: Empire AVATAR 140x56, Home pills 55 px, chat-bar tabs 34 px (text 15 px, the only text under 22 on Home), Hub info 56, Settings toggles 56, quest CLAIM/GO 63, Collection Burn buttons 292x56, search 56, sort 56, chips 48, Deck Builder REMOVE FROM BOARD 62, Frontier tabs 50 and generic buttons 56 (parts list every instance with file:line). Text under 22 px: best-fit minimums 14 / 16 (Deck Builder rail, Avatar loadout label), Pack Open fallback tile text 12 / 14 / 18, Frontier generic labels 12-20 before the runtime skin scan, Guild Management seat names (min 16). Safe-area overruns: Home tile hit area 1 px over, Territory panel and button, Empire demo DEBUG button (150x44) past the bottom edge (Parts A, C, D, E).

## 3. Not verified (whole document)
No build was run and no screen was captured. Hit-testing and z-order, the real Back-key behaviour, runtime-skinned font sizes, server flows (Cloud Code, Vein Relay), and anything depending on data files not in the repo are labelled NOT VERIFIABLE in each part. The Frontier part notes that the Read tool's line count for `Cc10FrontierPresenter.cs` is off by one after about line 600; its numbers there are `grep -n` numbers, spot-corrected, not fully re-checked.

---

<!-- ===== PART A ===== -->
# NAV V4 audit A: Home + metagame shell screens (Home, Startup, Settings, Quests, Events, Battle Pass, VIP, Social drawer, Shop, Field Ops hub, ScreenMotion)

Repo: `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`, HEAD at audit time `263f2788` (the brief said ~2454fe4f). Static read only; nothing run. All paths below are relative to `Assets/Scripts/` unless noted. `UI/Home` = `UI/HomePagePresenter.cs` (abbrev **HP**).

## 0. Build-mode legend (applies to every "build" column)

| Tag | Meaning | Source |
|---|---|---|
| **DEMO** | `MOD_DEMO_DATA` defined | per `#if` blocks |
| **REAL** | no `MOD_DEMO_DATA`, no `Resources/Config/release_flags.json` (the file does NOT exist in the repo; `Assets/Resources/Config/` holds only empire_*.json + settings_links.json) | Metagame/ReleaseFlags.cs:19-31 |
| **REAL+SN** | real build with `release_flags.json` = `{"social_network":true}` | ReleaseFlags.cs:25-31 |
| `SN` | `ReleaseFlags.SocialAndNetworkEnabled`: TRUE in DEMO and in the Unity Editor; FALSE in REAL | ReleaseFlags.cs:25 |
| `AGE` | `AgeGate.SocialAllowed = HasAnswered && !IsUnder13`. `AgeGate.RequiresAgeScreen` is false in DEMO, true otherwise | UI/AgeGate.cs:16-31 |

**Consequence of the AGE rule (verified in code, finding F-1):** in a DEMO build the age screen is skipped (StartupSoftLandingPresenter.cs:204 requires `RequiresAgeScreen`), so `HasAnswered` stays false, so `SocialAllowed` is false. That makes `BuildChatBar` return early (HP:1683) and the Social drawer open only the INBOX tab (HP:1342, 1379, 1430) in a fresh-PlayerPrefs DEMO build. Chat/Friends are then unreachable in DEMO unless PlayerPrefs already has `myriad.age_band`.

Safe area = (48,32)-(1872,1048). Tap target >= 64 px. Text >= 22 px. "px" below are 1920x1080 canvas px, top-left origin. Art-space Home rects are scaled x1.1483 (art 1672x941 -> canvas, HomeArtBoundLayout.cs:22,97).

---

## 1. Startup (StartupSoftLandingPresenter.cs, "StartupSoftLandingCanvas")

| Element | Label | Handler | Destination / action | Enabled / hidden conditions | Build | Size / safe-area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Continue | CONTINUE | `OnContinuePressed` | Writes StartupConsent=true (:202); if `AgeGate.RequiresAgeScreen && !HasAnswered` -> `AgeScreenPresenter.Show(..., ContinueToHome)` (:204-207), else `ContinueToHome` (:213) -> loading sigil -> `FinishTransitionToHome` (:234) = `AddComponent<HomePagePresenter>()` + `RequestTutorialAutoStartIfOnboardingIncomplete()` (:238). Fresh player (no match played, `HP:103-113`) is routed straight into the tutorial Story (`HP:329-334`), returning player lands on Home (+ Daily Login auto-open only if `LoginClaimAvailable`, HP:340-348) | always live; no disabled state | both. Age branch REAL only | 476x86 at (788,820): >=64, inside safe | none (root screen). After Log Out the same screen reappears with a notice (HP:2279-2289) | :153-159 (build), :200-210 |
| Disclaimer / GuestProgressNote / Title / Subtitle / SignOutNotice | text | none (all `raycastTarget=false`) | n/a | n/a | both | text 22-48 px, in safe | n/a | :143, 167, 188 |

Notes: no Sign In / Create Account / social-login buttons (by design, file header comment and BuildLoginAndConsent doc, :180-187). Age screen (`AgeScreenPresenter`) is outside my scope; it has no Back (NOT VERIFIABLE here).

---

## 2. Home (HP) - what is on screen

### 2.1 Identity / HUD pills / Events badge / banner (top HUD)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe-area (canvas px, from HomeArtBoundLayout.cs:60-80 x1.148) | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| `IdentityRoot` hit | Player name + "Avatar Ln" (not a button label) | `OpenAvatar()` | AvatarPresenter (`OpenAvatar` HP:1285-1320) | always; `profile.ApplyDataToEmpire()` runs at build | both | x 21-473, y 21-220 (452x200). Top edge 21 < safe top 32 (hit region only; art is baked) | Avatar Back -> `homeCanvasObj` re-shown + `RefreshTopHUD` (HP:1304-1306). If Avatar was opened from Empire: Back -> `OpenEmpire()` (HP:1297-1302) | HP:874 |
| `HudPill_Gold` hit | gold number | `OpenShop(false)` | Shop on CARD PACKS | always | both | x 1020-1192, y 25-80: **55 tall (<64)** | Shop Back -> `LeaveToOpenerOrHome` (HP:2665-2671) | HP:876 |
| `HudPill_Gems` hit | gems number | `OpenShop(false)` | same as Gold (duplicate) | always | both | x 1215-1378, y 25-80: **55 tall** | same | HP:877 |
| `HudPill_Stamina` hit | "n/max" | `OpenShop(true)` | Shop on SUPPLIES (stamina refills; `shop.SelectCategoryForTests(true)`, HP:2689) | always | both | x 1394-1564, y 25-80: **55 tall** | same | HP:878 |
| 4th pill (Materials) | number | none | display only, no hit region (HP:879) | n/a | both | text via `FitValueToSlot` min 22 (HomeArtBoundLayout.cs:433-434) | n/a | HP:863-864 |
| `HudPlus` control | "+" | **no listener built** | declared in `ActiveControls` but `AddHit` never called (MS-60) | n/a | both | n/a | n/a | HomeArtBoundLayout.cs:80,87; HP:880 |
| `HomeEvents` hit | baked "EVENTS" badge | `OpenQuestsEventsHub(1)` -> `OpenEvents()` | EventsPresenter | always live. In REAL there is never an active event, so the Events screen is titled "BATTLE PASS" and holds only the pass card (EventsPresenter.cs:68-69) | both | x 1736-1890 (right edge **1890 > safe 1872**), y 115-340 | Events Back -> `SafeDestroy(events); LeaveToOpenerOrHome` (HP:1542-1546) | HP:881, 1527-1558 |
| `HomeBanner` (top event banner) | event name + "Ends in {t}" | `OpenQuestsEventsHub(1)` (same as Events badge: duplicate) | EventsPresenter | `SetActive(false)` unless `_bannerSource.TryGetActive` with a server-clock sample and remaining > 0 (HP:277-298). REAL source = `NoActiveHomeBannerSource` (HP:118) -> **never visible in REAL**. DEMO source = `DemoHomeBannerSource` (HP:116) | DEMO only (visible) | x 484-860, y 16-76: 376x60 (**<64 tall**, top 16 < safe 32); texts 22 px | same as Events | HP:230-275 |

### 2.2 Left rail

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| `HomeRail_Quests` | Quests (+ red count badge) | `OpenQuestsEventsHub(0)` -> `OpenDailyLoginQuests()` | DailyLoginQuestsPresenter (section 5) | always. Badge = unclaimed Daily Login (only if `LoginClaimAvailable`, false in REAL) + completed-unclaimed quests (counted in every build) (HP:129-145) | both | x 32-175, y 266-404 (142x138) | Quests Back -> opener or Home | HP:889,895-897 |
| `HomeRail_WorldMap` | World Map | `OpenWorldMapFromHome` -> `OpenEmpire()` then `EmpirePresenter.OpenWorldMapReturningTo(back to Home)` | Empire -> Cc10 Frontier world map | `#if MOD_DEMO_DATA` only (drawn + hit, HP:890-892, 898-900); also `SN` | **DEMO only** (not built in REAL/REAL+SN) | x 32-175, y 422-560 | World Map Back -> Home, `empire.TeardownUI()` (HP:962-970) | HP:891,899,956-971 |
| `HomeRail_Guild` | Guild | `OpenGuildHallEntry` | GuildHallEntryPresenter | `#if MOD_DEMO_DATA` only; `SN` (HP:2118). `GuildHallEntryPresenter.Initialize` also bails with `onBack` when `!SN` (GuildHallEntryPresenter.cs:22) | **DEMO only** from Home. In REAL it is reachable only via an Empire "GuildHall" building, and that path is also SN-gated (EmpirePresenter.cs:135) | x 32-175, y 579-716 | Guild Hall Back -> Home (HP:2120-2125); if opened via the opener stack from Social/Quests/Settings/Events, those return to the Guild Hall (HP:1560-1570) | HP:892,900,2116-2126 |
| `HomeRail_Shop` | Shop | `OpenShop` (== `OpenShop(false)`) | Shop on CARD PACKS | always. Third route to the same Shop view (Gold pill, Gems pill, Shop rail) | both | x 32-175, y 735-872 | Shop Back -> opener or Home | HP:894,902 |
| `HomeRail_Menu` | baked menu button (no runtime label) | `OpenSettings` | SettingsPresenter | always | both | x 60-147, y 932-1019 (87x87) | Settings Back -> opener or Home | HP:904 |

### 2.3 Four tiles (content panel), `BuildPrimaryPillarRail` HP:932-950, each 400x370 at x 195/597/999/1401, y 679-1049 (bottom 1049 vs safe 1048: 1 px over, hit area only), all `BuildPillarTile` HP:985-1037

| Element | Label | Handler | Destination | Enabled / hidden | Build | Back | file:line |
|---|---|---|---|---|---|---|---|
| `Pillar_0_STORY` | STORY (baked art) | `OpenCampaignFromHome` | if `IsOnboardingIncomplete()` -> `OnStartTutorialClicked` (opening Story, `intro_prologue`); else `OpenStoryCampaign()` (CampaignMapPresenter) | always | both | Campaign Back -> Home (`onExit` null, HP:2357-2369) | HP:941,1069-1073 |
| `Pillar_1_CARDS` | CARDS (baked art) | `OpenCollection` | CollectionPresenter (peer tabs Collection / Deck Builder / Formation via `OpenDeckBuilder`) | always | both | Collection Back -> `LeaveToOpenerOrHome` (HP:2628-2634) | HP:941,2618-2649 |
| `Pillar_2_EMPIRE` | Empire | `() => OpenEmpire()` | EmpirePresenter | always | both | Empire Back -> Home (HP:1271-1274); Empire's Avatar button -> `OpenAvatar(returnToEmpireOnBack:true)` | HP:941,1242-1283 |
| `Pillar_3_ACTIVITIES` | VANGUARD | `OpenActivitiesHub` | Field Ops / Vanguard hub (section 4) | always; hub contents depend on `SN` | both (REAL: 2 tiles) | `CloseTabHub` -> Home | HP:941,1851-1869 |

No battle tile exists: the no-arg `OnToBattleClicked()` (HP:2728) has no production caller (only `OnToBattleClickedForTests`, HP:392). The only production caller passes a stage (`TryLaunchCampaignStage`, HP:2546).

### 2.4 Compact chat bar (HP:1680-1846), x 224-704, y 366-672

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | file:line |
|---|---|---|---|---|---|---|---|
| Whole bar | n/a | n/a | not built at all when `!SN` (HP:1682) or `!AgeGate.SocialAllowed` (HP:1683) | | **hidden in REAL**; DEMO only after an age answer (F-1); REAL+SN after an adult answer | | HP:1682-1683 |
| `ChatTab_GLOBAL` | GLOBAL | `SelectHomeChatTab("Global")` | selects the bar channel, refreshes 3 lines (read-only fetch with 15 s timeout) | live | SN | x 293-370, y 399-433: **77x34**, label font **15 px (<22)** | HP:1761-1762,1768 |
| `ChatTab_GUILD` | GUILD | `SelectHomeChatTab("Guild")` | same | live | SN | 70x34, font 15 | HP:1761-1762 |
| `ChatTab_FRIENDS` | FRIENDS | `OpenSocialDrawer(Friends)` | Social drawer on FRIENDS | live | SN | 87x34, font 15 | HP:1764 |
| `ChatTab_PM` | SOON | none; `interactable=false`, greyed | disabled forever (by design, D61) | disabled | SN | 57x34, font 15 | HP:1765, HomeCopy 49 |
| `ChatLines` | 3 message lines (22 px) | `OpenSocialDrawer(Chat, _homeChatTab, focusChatComposer:true)` | Social drawer CHAT on the selected channel, composer focused | live (also when the bar shows "Chat is offline.") | SN | 480x172 at (224,470) | HP:1789 |
| `Translate_i` (3) | translate glyph | toggles "DEMO translation:" prefix | in-place | only when line has text | **DEMO only** (`#if`), 44x36 (<64) | | HP:1807-1829 |
| `ChatPmNote` | "Private messages are unavailable." | none | n/a | hidden text in DEMO | SN | 22 px | HP:1833-1838 |

### 2.5 Opener stack / navigation plumbing (HP)

| Item | Behaviour | file:line |
|---|---|---|
| `_openers` stack | a screen pushes "reopen me"; the opened screen's Back pops it (`LeaveToOpenerOrHome`), else Home. `ShowHomeFromScreen` clears the stack | HP:185-216 |
| Hub return | `PickHubTab` records `ActivitiesHub`; `Update()` -> `ReturnToHubIfLeafClosed` re-opens the hub when Home is re-shown | HP:164-181, 2013-2020 |
| Screens that do NOT use the stack (go straight to Home on Back): Empire, Avatar (unless chained), Memory Expedition, Command Circuit, Guild Hall, Guild/Empire Expedition, War Room, Chat standalone | they call `homeCanvasObj.SetActive(true)` themselves | HP:2108-2113, 2120-2125, 2202-2207, 1906-1939 |

---

## 3. Social drawer (HP:1327-1516) and its three hosted screens

Open routes: chat-bar tabs/lines (section 2.4), Guild Hall (chat button, Mail nav: HP:1564-1566). `OpenChatSocial`, `OpenMailInbox`, `OpenFriends` (HP:2176-2197) have **no production caller** (tests only), so the standalone (non-drawer) Chat screen is unreachable.

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Drawer open | n/a | `OpenSocialDrawer` | returns early if `!SN` (HP:1340); if `!AGE` forces INBOX tab | | SN | | | HP:1338-1386 |
| `Dest_CHAT` tab | CHAT | `SwitchSocialDrawerTab(Chat)` | ChatSocialPresenter | built only if `AgeGate.SocialAllowed` (HP:1379-1380) | SN + AGE | idle 228x60 centred (734,108) (**60<64**); selected 282x70 | n/a (tab) | HP:1380, 1389-1391 |
| `Dest_MAIL` tab | INBOX | `SwitchSocialDrawerTab(Mail)` | MailInboxPresenter | always (even under-13) | SN | 228x60 centred (989,105) | | HP:1381 |
| `Dest_FRIENDS` tab | FRIENDS | `SwitchSocialDrawerTab(Friends)` | FriendsPresenter | only if `SocialAllowed` | SN + AGE | 242x60 centred (1251,108) | | HP:1382 |
| Drawer exit | each hosted screen's shared `< BACK` (UiBackButton 160x96 at (48,32)) | `CloseSocialDrawer` | destroys the three presenters + drawer; `PopOpener()` (Guild Hall) else `ShowHomeFromScreen` + chat refresh | | SN | OK | = target | HP:1384, 1502-1512 |

### 3.1 ChatSocialPresenter (hosted, canvas order 22)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | file:line |
|---|---|---|---|---|---|---|---|
| `Btn_Back` | back arrow | calls `_onBack` = `CloseSocialDrawer` | Home / opener | | SN | 160x96 | ChatSocialPresenter.cs:360-365 |
| `Channel_Guild/Global/Trading/Event/Broadcast/System/DM` (7) | channel names | `SelectChannel(i)` | switches channel, fetches history | all tappable. DM -> "Unavailable" locked state, no history call (:636-644). Broadcast/System read-only | SN | 100 px tall rows | :380-428, 605-652 |
| `Btn_ComposerSend` | SEND (SendLabel) | `SendComposedAsync` | posts to `UnityCloudCodeChatSocialGateway` | `interactable=false` and composer read-only on DM/Broadcast/System (disabled forever for those) | REAL+SN gateway; DEMO uses DemoChatSocialGateway (:223-227) | | :538-548, 672-703 |
| `Btn_Report` per other-player message | report glyph | `ReportBlockModal.Show` | report/block modal (fail-closed until BE-09 per comment :883) | only for non-own messages | SN | **40x40** (<64) | :886, 898-909 |
| `Btn_Translate` | translate glyph | demo string prefix | | | **DEMO only** | 40x40 | :887-893 |
| Composer input | placeholder | InputField | | read-only when locked | SN | | :520-536 |

### 3.2 FriendsPresenter (hosted)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | file:line |
|---|---|---|---|---|---|---|---|
| `Btn_Back` | back | `_onBack` (= CloseSocialDrawer) | | | SN | 160x96 | FriendsPresenter.cs:138-145 |
| `FriendRow_0..5` (6) | friend name | `SelectFriendRow(i)` | selects counterpart for GIFT | `interactable` + raycast only if a friend exists in that slot (DEAD-7 fix) (:305-313) | SN | 104 px rows | :163-180, 305-313 |
| `RowMenu` per friend | report glyph | `ReportBlockModal.Show(aliasId)` | | only when a friend is in the row | SN | **48x48** | :194-206 |
| `Btn_Gift` | GIFT | `SendGiftAsync` | gateway `SendDailyGiftAsync`; "Gift: no friend selected." if none | always live | SN | 400x66 | :452-458, 383-405 |
| Add Friend | none (UI retired) | n/a | `AddFriendForTests` only (:26-39, 64-68) | n/a | **no player-facing way to add a friend** | | |

### 3.3 MailInboxPresenter (hosted)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | file:line |
|---|---|---|---|---|---|---|---|
| `Btn_Back` | back | `_onBack` | | | SN | 160x96 | MailInboxPresenter.cs:105-112 |
| `MailRow_0..5` (6) | subject | `SelectRow(i)` | fetches detail, marks read once | `interactable=false` until `Render()` has a message behind the row (:146, 275-281, 326) | SN | 104 px rows | :133-157 |
| detail pane | subject/meta/body | read-only; no claim/delete/attachment (MailInboxPresenter header :13-14, 168-169) | | | SN | | :160-185 |

Only 6 fixed rows with no scroll/paging in this file (`MailInboxOpenValues.VisibleRowCount = 6`, same for Friends `VisibleRowCount=6`, FriendsPresenter.cs:18): a 7th mail/friend is unreachable (NOT VERIFIABLE whether the gateway ever returns more than 6).

---

## 4. Vanguard / Field Operations hub (HP:1851-2090 + UI/FieldOperationsHubKit.cs)

Built by `BuildTabHub("ActivitiesHub")` -> `FieldOperationsHubKit.Build` (HP:1966, 1993). Tile exists only if a route for its label was supplied (FieldOperationsHubKit.cs:158-162).

| Tile (frame px) | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| (116,95,403x442) | COMMAND CIRCUIT | `OpenSoloCircuit` | SoloCircuitPresenter | always listed | both | 403x442 | circuit Back -> Home then `ReturnToHubIfLeafClosed` re-opens hub (HP:2108-2113, 169-181) | HP:1856, FOHK:26 |
| (544,95) | MEMORY EXPEDITION | `OpenMemoryExpedition` | MemoryExpeditionPresenter | always listed | both | | same | HP:1857, 2199-2208 |
| (972,95), art key "EmpireExpedition" | MISSIONS | `OpenMissionsFromHome` -> `FrontierSectionLauncher.OpenMissions(gameObject, OpenActivitiesHub)` | Frontier Missions shell | only `if SN` (HP:1859-1861); `OpenFrontierSectionFromHome` re-checks SN (HP:1893) | **hidden in REAL**; DEMO, REAL+SN | | Frontier Back -> `OpenActivitiesHub` | HP:1861, 1873-1897, FOHK:28 |
| (1401,95) | GUILD EXPEDITION | `OpenGuildExpeditionFromHome` | GuildExpeditionPresenter | `if SN` | hidden in REAL | | Home then hub | HP:1862, 1919-1928 |
| (188,562,509x434) | WAR ROOM | `OpenWarRoomFromHome` | TacticalPuzzlePresenter | `if SN` and `!TacticalPuzzleLibrary.IsEmpty` (HP:1864; data file `Resources/Data/tactical_puzzles.json` has 6 puzzles, so shown when SN) | hidden in REAL | | Home then hub | HP:1864, 1930-1940 |
| (722,562) | CARGO | `OpenCargoFromHome` -> `OpenCargo` | Cc10 Frontier Cargo | `if SN` | hidden in REAL | | `OpenActivitiesHub` | HP:1865, 1879-1883 |
| (1224,562) | VEIN RELAY | `OpenVeinRelayFromHome` -> `OpenVeinRelay` | Frontier Vein Relay | `if SN` | hidden in REAL | | `OpenActivitiesHub` | HP:1866, 1885-1889 |
| `Btn_Info` per tile | "i" glyph | `ShowInfo(root, label)` | HOW IT WORKS modal (`HowItWorksCopy.For(label)`; all 7 labels have entries, HowItWorksCopy.cs:19-55) | always | both | **56x56** (<64) | FOHK:215-228 |
| `Btn_CloseInfo` (modal) | CLOSE | destroys modal | | | both | 260x76 | FOHK:113-114 |
| shared `Btn_Back` | < BACK | `CloseTabHub` | Home | reordered above the kit (`SetAsLastSibling`, HP:1994) so it also sits above the HOW IT WORKS dimmer (Back stays tappable under the modal) | both | 160x96 | | HP:1988, 2092-2099 |

REAL hub = 2 tiles (COMMAND CIRCUIT, MEMORY EXPEDITION), re-centred (FOHK:133-156). Cargo has no standalone route other than this hub (HP:1850 comment).

---

## 5. Quests = DailyLoginQuestsPresenter (+ .Kit.cs). Opened by rail Quests, Guild Hall nav, Home auto-open, and (GO from) Campaign

Kit path is used whenever `PassKit.Available` (sprites DL_TitlePlaque + BP_TitlePlate present) (DailyLoginQuestsPresenter.cs:173-180; PassKit.cs:21); the legacy path (BuildHeader/BuildLoginPanel/BuildQuestsPanel :192-197) is therefore dead whenever the kit art ships.

| Element | Label | Handler | Destination / action | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| `DailyLoginHeader/Btn_Back` | back arrow | tears down, `_onBackToHome` = `SafeDestroy(daily); LeaveToOpenerOrHome` | opener (Guild Hall) or Home | | both | 160x96 at (48,32) | = | Kit.cs:44; HP:2319-2322 |
| `LoginWell_0..5` (6 day cards, scroll viewport 452..1568 x 288..550) | DAY n / CLAIMED / TODAY / LOCKED + "{gold} Gold" | `ClaimFromButton(DailyLoginQuestsOpenValues.TryClaimLogin(i))` | **REAL: `TryClaimLogin` returns NotComplete + "unavailable" (D3: no device-clock credit) and nothing is credited.** DEMO: `DailyLoginQuestsService.ClaimLogin` | live (raycast on) only for TODAY's card while today not claimed (RefreshKitDays :177-179); other 5 inert | claim works **DEMO only**; REAL tap is a no-op with message | 180x262 each | | Kit.cs:94-129,177-179; DailyLoginQuestsOpenValues.cs:60-83 |
| `QuestRow_0..2 / Btn_Claim` | CLAIM | `ClaimFromButton(TryClaimQuest(i))` | claim a completed quest; on success with nothing else claimable, auto Back (:89-96) | `SetActive(canClaim)` only when quest complete & unclaimed (DailyLoginQuestsPresenter.cs:775-793) | claim works **DEMO only**; REAL tap returns "unavailable" (TryClaimQuest :85-92) | x 1524-1680, y (row 578/726/874)+42: **156x63 (<64 by 1)** | | Kit.cs:225-232 |
| `QuestRow_i / Btn_Go` | GO | `TeardownUI(); _onGoCampaign()` = (onboarding incomplete ? `OnStartTutorialClicked` : `OpenStoryCampaign(onExit: OpenDailyLoginQuests)`) | Campaign map; Campaign Back returns to Quests | `SetActive(!complete && !claimed && _onGoCampaign != null)` (:778-779) | both | x 1364-1520: 156x63 (<64 by 1). **F-2: its Image has `raycastTarget=false` (Kit.cs:238), its label `PassKit.Label` also `raycastTarget=false` (PassKit.cs:53), and nothing re-enables either, so the button has no raycast-target graphic and appears unclickable** (static reading, not run) | Campaign Back -> Quests (re-open) | Kit.cs:234-244 |
| `Btn_Permit` (EXPEDITION PERMIT) | EXPEDITION PERMIT | `_onOpenPermit` | PermitWeekKeyPresenter | built only if `onOpenPermit != null`; Home passes **null** (HP:2323 comment, MS-60) -> never built | not reachable | n/a | | DailyLoginQuestsPresenter.cs:52-71 |
| Reset clock | "Resets in HH:MM:SS" (DEMO) / "Resets at 00:00 UTC" (REAL) | none | | | | 24 px | | :798-815 |

---

## 6. Events (EventsPresenter.cs; opened by Events badge, banner, Guild Hall nav)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| `Btn_Back` | back | `_onBack` = `SafeDestroy(events); LeaveToOpenerOrHome` | opener or Home | | both | 160x96 | = | EventsPresenter.cs:59-64; HP:1542-1546 |
| `Btn_BattlePass` | OPEN BATTLE PASS | `_onOpenBattlePass` = `SafeDestroy(events); PushOpener(OpenEvents); OpenBattlePass()` | BattlePassPresenter; its Back returns to Events | always live | both | 420x84 at (x 96+312, y top+h-110): inside safe | Battle Pass Back -> Events (BACK-2) | EventsPresenter.cs:112-124; HP:1557 |
| Event hero card | event name + countdown | none | | drawn only if `hasEvent` (banner source active) -> never in REAL | DEMO | 22+ px | | EventsPresenter.cs:74-89 |

Battle Pass is reachable ONLY through this button (no Home/rail route); Events is reachable from the Events badge, banner, Guild Hall.

---

## 7. Battle Pass (BattlePassPresenter.cs + .Kit.cs)

| Element | Label | Handler | Destination / action | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| `BattlePassHeader/Btn_Back` | back | `_onBackToHome` = `SafeDestroy(pass); LeaveToOpenerOrHome` | Events (opener) | | both | 160x96 | = | Kit.cs:39; HP:2303-2307 |
| `FreeTrackRow/TierWell_0..7` | tier reward "{n} GOLD", NEXT / CLAIMED | `AttemptClaim(tier,false)` -> `BattlePassOpenValues.TryClaimTier` | grants `FreeTierGold[tier]` gold locally, in order only (tier must equal claimed count); saves; telemetry | always tappable. **No MOD_DEMO_DATA / ReleaseFlags gate and no season-XP requirement: works in REAL** (BattlePassOpenValues.cs:112-163) | **REAL and DEMO** | 160x140 each | | Kit.cs:116-153; BattlePassPresenter.cs:43-59 |
| `PremiumTrackRow/TierWell_0..7` | "COMING SOON" (grey gold cell) | `AttemptClaim(tier,true)` -> always `PremiumLocked` | no effect | tappable but always refuses | both | 160x131 | | Kit.cs:140; OpenValues.cs:136-141 |
| `Btn_UnlockPremium` (wing plate) | COMING SOON | `TryUnlockPremium` -> refuses ("not available in this build") | no effect | the whole `PremiumBar` object (plate, access copy, **StatusLine**) is `SetActive(false)` when `!MOD_DEMO_DATA` | built but hidden in REAL; visible DEMO | 520x76 | | Kit.cs:84-103; OpenValues.cs:167-182 |

Findings: **F-3** in REAL the status line is inside the hidden `PremiumBar` (`bar.SetActive(false)`, Kit.cs:101-103) and `SetStatus` writes only to it (BattlePassPresenter.cs:357-363), so no feedback at all for any tier tap. **F-4** after a successful free claim only the XP bar is refreshed (`RefreshBound` :240-247 is called from Initialize only); the cell still reads NEXT/CLAIMED from build time until the screen is reopened. Tier cells show a 22 px label; wells hold two text lines only.

---

## 8. Settings (SettingsPresenter.cs; opened by rail Menu, Guild Hall More)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| `Btn_Back` | back | `HandleBackAsync` (fade 0.18 s, 0 if ReduceMotion) -> `_onBackToHome` = `SafeDestroy(settings); LeaveToOpenerOrHome` | opener or Home | `_backInFlight` guard | both | 160x96 at (48,32) | = | :214; HP:2257-2261 |
| `AudioRow/Btn_Toggle` | ON/OFF halves | `ToggleAudio` | writes `PlayerSettingsService` audio flag + `Persist` | `SettingsUnavailable` text if no profile | both | 347x56 (**56<64**) | | :322, 397-412, 717-723 |
| `ReducedMotionRow/Btn_Toggle` | Reduced Motion ON/OFF | `ToggleReduceMotion` | sets profile flag + `MotionPolicy.ReduceMotion` globally (PlayerSettingsService.cs:43-47, 83-85) | | both | 347x56 | | :323, 734-741 |
| `NotificationsRow/Btn_Toggle` | ON/OFF | `ToggleNotifications` | flag only (no OS permission flow in this file; NOT VERIFIABLE elsewhere) | | both | 347x56 | | :328, 725-732 |
| `Btn_Language_*` (one per `SupportedLanguages`) | language names | `SelectLanguage(code)` | sets language code | **container `options.SetActive(false)`** (MS-45 N-23), "More languages soon" caption shown instead -> buttons exist but cannot be tapped | built, **hidden forever** | n/a | | :436-518 (hide at :508) |
| `Btn_Link_i` (TERMS OF SERVICE / PRIVACY POLICY / SUPPORT) | link labels | `Application.OpenURL(url)` | external browser | built only for non-empty http(s) URLs in `Config/settings_links.json`. **Checked-in file has all four keys empty -> no HELP AND LEGAL section in the current repo state** | REAL needs config; `ReleaseLinksComplete()` is the release gate | 360x78 | | :538-553; Assets/Resources/Config/settings_links.json |
| `Btn_Logout` | LOG OUT | `OnLogout` -> modal LOG OUT? | confirm -> `PerformLogout` -> `AccountSessionService.TryLogout` -> `onLogoutCompleted` -> `ReturnToSignIn` (destroys Home, shows Startup with notice) | always | both | 340x78 at x 1492 | modal CANCEL | :607, 776-813; HP:2262-2266, 2279-2289 |
| `Btn_LogoutCancel` / `Btn_LogoutConfirm` | CANCEL / LOG OUT | `DestroyConfirm` / `PerformLogout` | | modal (dim blocks input beneath) | both | 400x78 each | | :795-796 |
| `Btn_ReplayTutorial` | REPLAY TUTORIAL | teardown + `onReplayTutorial` -> `ShowHomeFromScreen(); DestroyPresenterNow(settings); OnStartTutorialClicked()` | opening Story (no reset) | shown iff `_onReplayTutorial != null` (Home always passes it) | both | 460x78 at x 1008 | | :621-630; HP:2267-2275 |
| `Btn_DeleteAccount` | DELETE ACCOUNT | `OnDeleteAccount` -> `DeleteAccountFlow.Show` (4-step) | DeleteAccountFlow | `#if MOD_DEMO_DATA` | **DEMO only** | 380x78 at x 604 | flow's own Cancel/Close | :608-609, 571-582 |
| `Btn_RequestDataDeletion` | REQUEST DATA DELETION | `Application.OpenURL(deletion_request)` | external | `#else` branch: only if `SettingsLinks.DeletionRequestUrl()` non-empty. **Empty in checked-in config -> not built** | REAL needs config | 440x78 at x 544 | | :610-617 |
| `Btn_LinkAccount` | LINK ACCOUNT | `AccountLinkPrompt.Show` | link prompt | only if `AccountLinkConfig.AnyEnabled` (reads `Config/account_link`; **no such file exists** -> never built) | not reachable as shipped | 340x78 at x 408 (would overlap DELETE/REQUEST buttons: 408-748 vs 544/604-984) | | :618-619; AccountLinkPrompt.cs:12-34 |
| `Btn_RestoreDefaults` | RESTORE DEFAULTS | `RestoreDefaults` | audio on, notifications on, reduce-motion off, default language | | both | 560x114 at (48,930), bottom 1044 (inside safe) | | :620 |
| `SettingsStatus` | message | none | | | | 22 px at y 856-892; when HELP AND LEGAL exists the ABOUT panel moves to y 830-930 and overlaps it (rect math, :552-554 vs :338) | | |

---

## 9. VIP (VipSubscriptionPresenter.cs)

`HP.OpenVipSubscription` (HP:2210-2218) has **no production caller** (Grep: only `OpenVipSubscriptionForTests`, HP:2150). The Shop comment states VIP is unsupported (ShopPresenter.cs:461). So the whole screen is unreachable. Rows kept for completeness:

| Element | Label | Handler | Action | Build | Size | file:line |
|---|---|---|---|---|---|---|
| `Btn_Back` (own button, not UiBackButton) | < BACK | `TeardownUI(); _onBack` -> `LeaveToOpenerOrHome` | | unreachable | 160x56 (**<64**), x starts 30 (<48 safe) | VipSubscriptionPresenter.cs:109-124 |
| 3 plan sockets | plan labels | `SelectPlan(i)` | highlights | unreachable | | :212 |
| `Btn_Subscribe` | SUBSCRIBE | `TrySubscribe(_selectedPlan)` | gem purchase of VIP | unreachable | bar 0.04-0.14 H; button 0.12-0.88 of ~108 px = ~78 | :328-338 |
| `Btn_Restore` | RESTORE PURCHASE | `TryRestore` | | unreachable | | :342-352 |

---

## 10. Shop (ShopPresenter.cs + .Kit.cs; opened by Gold/Gems pill, Stamina pill, rail Shop)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| `HeaderBar/Btn_Back` | back | `onBackToHomeAction` = save, teardown, `SafeDestroy(shop)`, `LeaveToOpenerOrHome` | opener or Home | | both | 160x96 | = | ShopPresenter.cs:449; HP:2665-2671 |
| `Tab_Featured` | FEATURED | `SetTab(0)` | 3 cache cards (Scout/Warband/Legion) | always (hit rect 12,128 380x90; left 12 < safe 48) | both | 90 tall | | :458; Kit.cs:95 |
| `Tab_Packs` | CARD PACKS | `SetTab(1)` | 4 pack cards (default tab from `SetCategory(false)`, :676) | always | both | 380x83 at (400,130) | | :459; Kit.cs:96 |
| `Tab_Supplies` | SUPPLIES | `SetTab(2)` | stamina ladder + Evolution Permit panel | always | both | 380x83 at (788,130) | | :460; Kit.cs:97 |
| `FeaturedHit_<sku>` (3) | card | `SelectItem` | fills detail panel | `_featuredLayer` active only on tab 0 | both | 346x668 each | | :1030-1036 |
| `ShopCard_<sku>` (up to 4 packs) | card | `SelectItem(item)` via `MakeSelectable` | detail panel | `interactable=false` if no approved product art (all four art files exist) | both | ~278x683 | | :1134-1142, 1370-1372 |
| `Btn_BuySlot` on pack cards | SELECT | `SelectItem(item)` (explicitly NOT a purchase, N-56) | duplicate of the card tap | only if approved art | both | kit: 0.88 W x 0.075 H = **~245x51 (<64)** | | :1335-1345 |
| Stamina tier tile (4, 1112x142) | tier row | `SelectItem` | detail | tiers 1-4 | both | | | :1227-1228; Kit.cs:378 |
| `Btn_StaminaNext` (per tier) | BUY (next tier) / BOUGHT / lock | selects + `AttemptPurchase(item)` immediately if it is the next tier, else ignored | stamina purchase (gems) | only reacts for the next purchasable tier | both | 170x85 | | Kit.cs:502-521 |
| `Btn_Buy` (detail) | BUY | `AttemptPurchase(selectedItem)` | spends gems/gold, grants pack/stamina; pack -> `PackOpenOverlayPresenter`, else `PurchaseSuccessRevealPresenter` | `interactable=canBuy` (art missing, ladder block, no selection) | both | 424x88 at (1392,944), bottom 1032 | | :733-743, 1105-1117 |
| `Btn_PermitClaim` (SUPPLIES only) | CLAIM WEEKLY | `ClaimPermitAsync` -> `PermitGateway.ClaimWeeklyAsync` | credits permit once per server week key | `interactable=!claimedThisWeek`. REAL gateway = `UnityCloudCodePermitWeekKeyGateway`, fail-closed `NETWORK_DISABLED` when `!SN` (PermitWeekKeyGateway.cs:58,71) -> status "Claim unavailable right now."; button stays enabled but can never succeed | works DEMO (DemoPermitWeekKeyGateway) and REAL+SN; **REAL: always fails** | 508x72 at (1264,800) | | :782-794, 858-882; ShopPresenter.cs:824-828 |
| Pack-open overlay `BtnContinue` | CONTINUE | dismiss + `onDismiss` | | `interactable=false` until reveal ends | both | 360x64 | n/a | PackOpenOverlayPresenter.cs:96-111,183 |
| `BtnOpenCollection` | OPEN COLLECTION | dismiss, `TeardownUI()`, `onOpenCollection` (Home: `PushOpener(OpenShop); OpenCollection()`) | Collection; Back returns to Shop | `success && onOpenCollection != null` (Home always passes) | both | 320x64 | Collection Back -> Shop (HP:2673-2679) | PackOpenOverlayPresenter.cs:94,119-133; ShopPresenter.cs:1597-1604 |
| `BtnSkip` | SKIP | `runner.Skip()` | | | both | 200x64 | | :151-153 |
| `TapToRevealNext` | (none) | advance | | | both | 90%x58% region | | :546-560 |

Dead / unreachable in Shop: the Bazaar route. `onOpenBazaarAction` and `onOpenPermitAction` are stored (ShopPresenter.cs:59-60,107-108) but never invoked anywhere in Shop (grep); `HP.OpenBazaar` (HP:2164) is only called from the Shop's `onOpenBazaar` lambda (HP:2680-2686), so BazaarPresenter is unreachable from Home/Shop. Stamina purchases and gem packs have no `MOD_DEMO_DATA` / ReleaseFlags gate in the presenter (grep: only the two permit `#if`s at :824,836).

---

## 11. ScreenMotion / MotionPolicy hooks

`MotionPolicy.ReduceMotion` (UI/MotionPolicy.cs:23) is set from the profile by `PlayerSettingsService.ApplyFromProfile` (called at Home build HP:912-913 and at Settings build SettingsPresenter.cs:79-80) and by the Settings toggle (PlayerSettingsService.cs:43-47, 83-85).

| Hook | What it animates | Reads `ReduceMotion`? | Screens that attach it (file:line, and the order problem) |
|---|---|---|---|
| `ScreenMotion.Attach(root, preset)` (ShineSweepDriver.cs:98-111) | (a) a first-sibling `AmbientParticles` layer of 20 drifting 3-6 px motes (`AmbientParticlesDriver`, :116-155); (b) `PressFeedback` (0.96 scale on pointer down, :159-165) added to every `Button` that exists AT ATTACH TIME | (a) layer is not created if `ReduceMotion` at attach (:103), and `Update` early-returns each frame if toggled later (:142), leaving motes frozen on screen; (b) scale suppressed when `ReduceMotion` (:163) | Settings SettingsPresenter.cs:87 WarmDust, **called before BuildHeader/BuildForm -> none of Settings' buttons get PressFeedback**; Events :46 GoldDust, **before Back and Btn_BattlePass are built -> no PressFeedback**; Shop ShopPresenter.cs:677 GoldDust, at the end of `BuildShopGrid` (after Back, tabs, Btn_Buy, permit) -> OK; Quests DailyLoginQuestsPresenter.Kit.cs:89 GreenEmbers, after quests built -> OK; Collection CollectionPresenter.cs:615 WarmDust, inside `ApplySearchFilterSortAndRender` after `RenderGrid` (controls exist -> OK, but see F-5); DeckBuilder DeckBuilderPresenter.cs:269 WarmDust (**before any control is built -> no PressFeedback**); GuildHallEntry GuildHallEntryPresenter.cs:40 BlueEmbers (first thing in BuildUI -> no PressFeedback) |
| `ShineSweepDriver.AttachToMatching` (:18-26, 28-33) | a diagonal shine band over named Images | returns null/no-op if `ReduceMotion` at attach (:20,30); `Update` also checks (:60) | Shop :678 (ShopCard_/FeaturedCard_/PrimaryPlate/SelectPlate/PillRing_); Quests Kit.cs:90 (Btn_Claim, QuestRow_, RewardIcon_); Collection CollectionPresenter.cs:616 (OwnedCard_, CurrencyPillGroup, Reward*, StateChip_) |
| `UITransitionDriver.Begin` (UI/UITransitions.cs:50-64) | open fade/slide of the canvas | yes: `Resolve(..., MotionPolicy.ReduceMotion)` and stops immediately (:55,63,64) | Settings :85, Quests :165, Events :43, Battle Pass :76, Shop :385, DeckBuilder :268 |
| `FadeCanvasToAsync` (SettingsPresenter.cs:130-168) | Settings open/close fade 0.18 s | yes: `ResolveTransitionDurationSeconds(.., MotionPolicy.ReduceMotion)` -> 0 (:137-139) | Settings |
| `ScreenTransitionPresentation.FadeInGated(..., MotionPolicy.ReduceMotion)` | Shop entry fade + input gating | yes, parameter passed | ShopPresenter.cs:391-393 |
| `HomeAmbientLayer` | Home shafts/dust | yes (`_logic.Step(..., ReduceMotion)`, static shafts when reduced) | UI/HomeAmbientLayer.cs:58-59; HP:832 |
| `RuntimeBackdropLibrary.TryInsertBehind(... overlayReducedMotionName ...)` | picks the static Reduced-Motion overlay art | yes (variant) | Shop ShopPresenter.cs:432-433; Startup StartupSoftLandingPresenter.cs:113 |

**F-5 (bug, static):** `ScreenMotion.Attach` guards duplicates with `root.GetComponent<AmbientParticlesDriver>() == null` (:103) but the driver is added to the CHILD `AmbientParticles` layer (:107), never to `root`, so the guard is always true. `CollectionPresenter` calls `ScreenMotion.Attach` inside `ApplySearchFilterSortAndRender` (CollectionPresenter.cs:615), i.e. again on every search / filter / sort change, creating another 20-mote layer each time (other screens call it once per build).

---

## 12. GAPS (my scope)

Legend: **DEAD** = leads nowhere / can never succeed; **UNREACH** = UI built or code present but no player route; **DUP** = two controls to same place; **NOBACK**; **A11Y** = size/safe-area/text.

### 12.1 Real-build reachability (REAL = no flags)

1. **UNREACH (REAL)** Chat bar, Social drawer, Friends, Chat, Mail, Guild rail, World Map rail, Missions, Guild Expedition, War Room, Cargo, Vein Relay are all gated by `SocialAndNetworkEnabled` (ReleaseFlags.cs:25; HP:1340,1682,958,2118,1859). With no `release_flags.json` in the repo (Assets/Resources/Config/ lacks it) a REAL build shows: rail = Quests, Shop, Menu; tiles = Story, Cards, Empire, Vanguard (2 tiles: Command Circuit, Memory Expedition). **Mail therefore has no entry point in REAL** (it is a tab inside the gated drawer).
2. **UNREACH** `VipSubscriptionPresenter` / `HP.OpenVipSubscription` (HP:2210): no production caller. Whole screen + VipSubscriptionOpenValues UI is dead code.
3. **UNREACH** `HP.OpenBazaar` (HP:2164) and the Shop's `onOpenBazaar`/`onOpenPermit` hooks (ShopPresenter.cs:59-60,107-108): stored, never invoked; Shop has no Bazaar tab. BazaarPresenter has no route from Home/Shop.
4. **UNREACH** `HP.OpenPermitWeekKey` / `OpenPermitClaimEntry` (HP:2138-2142, 2220): `OpenPermitClaimEntry` has no caller; Quests' `Btn_Permit` is built only when `onOpenPermit` non-null and Home passes null (HP:2323). PermitWeekKeyPresenter unreachable (the SUPPLIES panel in Shop is the only permit UI).
5. **UNREACH** `HP.OpenChatSocial`, `OpenMailInbox`, `OpenFriends` (HP:2176-2197): tests only; standalone Chat screen unreachable.
6. **UNREACH** `HP.OpenEmpireExpeditionFromHome` (HP:1902): no caller in Home (hub tile slot is MISSIONS now). Reachability from Empire not in my scope (NOT VERIFIABLE).
7. **UNREACH** `HP.OnToBattleClicked()` no-arg (HP:2728), `CreateDestinationButton` (HP:1078), `RefreshHomeFeed` (HP:1110), `BuildTabHubCards` + `TabHubSubtitle` fallback (HP:2044-2090): no production call sites (`BuildTabHub` is only called for "ActivitiesHub", which always takes the `fieldOps` branch, HP:1966-1996). `HomePrimaryLayout.ShopButton/CollectionButton/SocialButton/SecondaryRects` retired (HomeArtBoundLayout.cs:531-556).
8. **UNREACH** Legacy (non-kit) Daily Login / Battle Pass builders (DailyLoginQuestsPresenter.cs:192-197; BattlePassPresenter.cs:92-97): used only if kit sprites are missing.
9. **UNREACH (as shipped)** Settings: `Btn_LinkAccount` (no `Config/account_link.json`), HELP AND LEGAL links and REQUEST DATA DELETION (config values empty in `settings_links.json`). In REAL the Account row therefore holds only LOG OUT + REPLAY TUTORIAL, and there is **no data-deletion path at all** until the config is filled (`SettingsLinks.ReleaseLinksComplete()` is the intended gate).
10. **UNREACH (hidden)** Settings language chips (`options.SetActive(false)`, SettingsPresenter.cs:508): built, never tappable; `SelectLanguage` is dead until localisation exists.
11. **UNREACH** Home banner in REAL (`NoActiveHomeBannerSource`, HP:118) and the Events hero card: no event source exists, so Events screen is effectively "Battle Pass" only.

### 12.2 Dead-end / no-feedback taps

12. **DEAD (REAL)** Daily Login day card and every quest CLAIM: `TryClaimLogin`/`TryClaimQuest` return "unavailable" in REAL (DailyLoginQuestsOpenValues.cs:60-92). Yet Home's rail badge still counts completed-unclaimed quests (HP:138-142), so a REAL player can see a badge for a reward that cannot be taken. `TryAutoOpenDailyLogin` is correctly off in REAL (HP:344).
13. **DEAD (static)** Quests `Btn_Go`: Image and label both `raycastTarget=false` (Kit.cs:238; PassKit.cs:53), so the only interactive-looking button for an incomplete quest likely cannot be tapped (F-2). Needs a runtime check (NOT VERIFIABLE statically that no other graphic re-enables raycast; none found by grep).
14. **DEAD** Battle Pass premium wells (always `PremiumLocked`) and UNLOCK PREMIUM wing (always refuses); in REAL the `PremiumBar` (and its StatusLine) is hidden, so every refusal is silent (F-3). Free-track claim works in REAL with no XP gate and no visual update after the claim (F-4); it is also the only place in my scope where gold is credited on-device in REAL.
15. **DEAD** Chat bar `ChatTab_PM` ("SOON") disabled by design; ChatSocial DM channel, Broadcast, System: composer/send disabled forever.
16. **DEAD (REAL)** Shop `Btn_PermitClaim`: gateway returns NETWORK_DISABLED when `!SN`, so the button always ends in "Claim unavailable right now." (PermitWeekKeyGateway.cs:58,71; ShopPresenter.cs:867).
17. **DEAD** Friends: no Add Friend UI (FriendsPresenter.cs:26-39), so the 6 rows can only list existing friends; GIFT works only after a row is selected. Mail and Friends cap at 6 rows with no scroll (MailInboxOpenValues.VisibleRowCount, FriendsPresenter.cs:18).
18. **F-1 (DEMO)** Chat bar and Chat/Friends drawer tabs missing in a DEMO build because `AgeGate.SocialAllowed` needs an answered age gate that DEMO skips (AgeGate.cs:16-31; Startup :204; HP:1379, 1683).
19. HOW IT WORKS modal in the Vanguard hub dims the screen but the shared Back is re-raised above it (HP:1994), so Back stays tappable under the modal (it closes the whole hub). Minor.

### 12.3 Duplicates

20. **DUP** Gold pill (HP:876), Gems pill (HP:877) and rail Shop (HP:902) all open Shop/PACKS. Stamina pill opens Shop/SUPPLIES (distinct).
21. **DUP** Events badge (HP:881) and top banner (HP:249): both `OpenQuestsEventsHub(1)` (banner hidden in REAL).
22. **DUP** Chat bar FRIENDS tab (HP:1764) and the drawer's FRIENDS tab; chat lines tap and GLOBAL/GUILD select are different but both open the same drawer chat.
23. **DUP** Settings reached by rail Menu and by Guild Hall More (HP:904, 1570) - intended.
24. **DUP** Shop: pack card tap and its SELECT slot both only select (ShopPresenter.cs:1142,1345); stamina tile tap vs `Btn_StaminaNext` (select+buy) vs detail `Btn_Buy` are three paths to the same purchase (Kit.cs:515-520).
25. Quests and Events both display the Battle Pass facts; only Events can open Battle Pass (no Quests route), so a player in Quests cannot reach the pass directly.

### 12.4 Back / flow

26. **NOBACK** Startup has no Back (root); age screen not audited. Home is the root (no Back, correct).
27. **Back quirks** Screens that bypass the opener stack and call `homeCanvasObj.SetActive(true)` directly (Memory, Circuit, Guild Hall, Guild Expedition, War Room, Chat standalone, Empire Expedition): if one is opened from a screen that pushed an opener (e.g. Guild Hall -> Home screens), Back goes to Home, not to the pusher. Guild Hall itself is fine because it pushes its own opener (HP:1560-1570).
28. Settings -> REPLAY TUTORIAL tears down Settings and runs `ShowHomeFromScreen` (clears the opener stack) before the Story (HP:2272-2274): a Settings opened from the Guild Hall loses its Guild Hall return.
29. Quests `GO` returns to Quests via `OpenStoryCampaign(onExit: OpenDailyLoginQuests)` (HP:2329) rather than through the opener stack; works, but a second Quests Back then pops the original opener correctly.

### 12.5 Size / safe area / text (A11Y)

30. Under 64 px: Gold/Gems/Stamina pill hits (55), banner (60), Social drawer idle tabs (60), chat-bar tabs (34), chat message report icon (40), Friends RowMenu (48), Hub `Btn_Info` (56), Settings toggles (56), quest CLAIM/GO (63), pack SELECT slot (~51), VIP Back (56), Home translate icons (DEMO, 36).
31. Under 22 px text: chat-bar tab labels 15 px (HP:1768). (`CinzelScreenSkin`/`Label` helpers floor most other text at 22.)
32. Outside safe area (hit regions only, art is baked): Identity top 21 (<32), Events right edge 1890 (>1872), banner top 16, VIP Back left 30 (<48), shop tabs left 12 (<48), tiles bottom 1049 (>1048).
33. Settings: when HELP AND LEGAL is present the ABOUT panel (y 830-930) overlaps `SettingsStatus` (y 856-892); LINK ACCOUNT x-range would overlap REQUEST/DELETE buttons if ever enabled.

---

## 13. NOT VERIFIABLE statically

- Whether `Btn_Go` is truly unclickable at runtime (relies on uGUI GraphicRaycaster needing a raycast-target Graphic; all graphics on it are off).
- Actual `DemoHomeBannerSource` output and whether `AgeScreenPresenter` offers a Back.
- Whether Empire / Avatar / Frontier have additional routes to Guild Hall, Bazaar, Empire Expedition, Cargo (outside this scope).
- Whether the Social gateways return more than 6 mails/friends.
- Whether Notifications toggle drives any OS notification plumbing (only the profile flag is written in this file).
- Exact rendered text sizes where `resizeTextForBestFit` is used (Settings action buttons min 22, PlateTextField sets min = size/2, so Quests/Settings plate labels can shrink below 22: PlateTextField.cs:62-66 sets `resizeTextMinSize = fontSize/2`).
- Layout results of the kit pieces (rect numbers above are computed from code constants, not from a rendered frame).


<!-- ===== PART B ===== -->
# nav_v4 B - Campaign, Story, Battle, Mini-games (static audit of CURRENT code)

Repo: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity, branch ms/beta-metagame-surfaces-2026-09-29. Nothing run, nothing edited. All line numbers regenerated from the working tree on 2026-10-14; V3 numbers are discarded.
Paths under `Assets/Scripts/`. Short names: CMP = UI/CampaignMapPresenter.cs, CMP2 = UI/CampaignMapPresenter.TwoLevel.cs, HP = UI/HomePagePresenter.cs, GB = UI/GameBootstrap.cs, SOP = Story/StoryOverlayPresenter.cs, MEP = UI/MemoryExpeditionPresenter.cs, TPP = UI/TacticalPuzzlePresenter.cs, SCP = UI/SoloCircuitPresenter.cs, FSL = Frontier/FrontierSectionLauncher.cs, FP = Frontier/Cc10FrontierPresenter.cs, FOK = UI/FieldOperationsHubKit.cs, UBB = UI/UiBackButton.cs (the shared Back: 160x96 at (48,32), label "< BACK" 22 px, UBB:12-15,38-40).
Rules used: safe area (48,32)-(1872,1048); text >= 22 px; tap target >= 64 px. Battle canvas is 1920x1080 reference (GB:128-129, 3925). The Battle canvas does NOT carry CinzelScreenSkin (no 22 px floor enforced, grep of GB), so declared font sizes stand.
Build column: REAL = no `MOD_DEMO_DATA` branch in the code path. `grep MOD_DEMO_DATA` over CMP, CMP2, GB, SOP, MEP, TPP, SCP returns nothing. MOD_DEMO_DATA is defined only by Assets/Editor/WhWindowsPlayerBuild.cs:170 (ProjectSettings scriptingDefineSymbols is empty). Mini-game gating that differs per build comes from `ReleaseFlags.SocialAndNetworkEnabled` (Metagame/ReleaseFlags.cs:19-29): TRUE in editor and DEMO, FALSE in a player build because Resources/Config has no release_flags.json (listing: empire_*.json, settings_links.json only).

## 0. What changed since V3 (resolved, do not re-report)
- Tutorial loop: STORY now stops replaying the tutorial once the opening Story is seen (HP:111, 2822-2835 marks `intro_prologue` seen on Skip and on natural end); `_storyCompletionConsumed` re-armed (GB:1716); tutorial win records `tutorial_battle_complete` (GB:11698-11702).
- L1 chapter selector exists (CMP2:138-158). L2 sheet close X removed (CMP2:583). Gate path now sets ReturnStageId first (CMP2:770). Blocked-launch messages are a toast above the map (CMP:2893-2917). Reset hidden inside a Campaign stage (GB:12600). Reinforcement "+" orb is hidden (GB:7892). Replay on a win re-arms the same stage at 1 stamina (GB:11920-11930). Next Stage failures show a reason on the Result (GB:11962-11977) and set ReturnStageId (GB:11981). Result "Campaign Map" label matches destination. Deck Builder opened from Campaign pushes Campaign as opener (HP:2592-2596). Legacy `OpenCampaignWithReturnTo` is gone. Memory/War Room/Circuit Empire markers are gone (EmpirePresenter.cs:1434-1438).

## 1. Entry points into Campaign / Story / Battle

| Entry | Label | Handler | Destination | Conditions | Build | Back target | file:line |
|---|---|---|---|---|---|---|---|
| Home pillar 0 | STORY (art label, `PillarLabels` HomeArtBoundLayout.cs:541) | `OpenCampaignFromHome` | onboarding incomplete -> opening Story; else Campaign L1 | `IsOnboardingIncomplete`: false if any stage claimed or `intro_prologue` in seenChapters, else `totalMatches==0` | REAL | Campaign L1 Back -> Home | HP:941, 1069-1073, 103-113 |
| Startup Continue auto-start | n/a | `_autoStartTutorialWhenReady` | opening Story if onboarding incomplete, else Daily Login | set by `RequestTutorialAutoStartIfOnboardingIncomplete` | REAL | Home | HP:329-335 |
| Quests GO on an incomplete quest | GO | Quests `onGo` | Story if onboarding incomplete, else Campaign with `onExit: OpenDailyLoginQuests` | any | REAL | Campaign L1 Back -> Quests (onExit), not Home | HP:2323-2329, 2344-2368 |
| Settings REPLAY TUTORIAL | REPLAY TUTORIAL | `onReplayTutorial` | Home shown, then opening Story, then tutorial battle | always passed by Home | REAL | tutorial exit -> Home | HP:2267-2274 |
| Deck Builder Back (opened by a deck-blocked launch) | BACK | opener `OpenStoryCampaign` | Campaign L1, auto-opens L2 of ReturnStageId | `returnToCampaignOnBack` | REAL | L1 Back -> Home | HP:2581-2596, 2599-2606 |
| Empire Back (opened by a Gate-blocked launch) | BACK | `onBackToHome` with `returnToCampaignOnBack` | Campaign L1 -> L2 of ReturnStageId | Gate block | REAL | L1 Back -> Home | HP:1242-1262, CMP2:770 |
| Battle result / LEAVE | Campaign Map | `HandleReturnToCityRequested` | Campaign, L2 of ReturnStageId | `_returnToCampaignAfterBattle` or `currentActiveStage` | REAL | L1 Back -> Home | HP:451-463 |
| `BeginCampaignOnboarding` | n/a | forces `initialStageId "1-1"` | no production caller (test seam only) | `campaignOnboardingActive` is never true in production | REAL (unreachable) | n/a | HP:2841-2851, 2386, 473 |
| Battle from anywhere else (Home tile, Deck Builder, Empire, Circuit) | none exists | `OnToBattleClicked` is called only from `TryLaunchCampaignStage` | n/a | n/a | n/a | n/a | HP:2546, 2728 |

## 2. Opening Story + tutorial battle path

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Opening Story (`intro_prologue`) | see section 3 | `OnStartTutorialClicked` -> `StoryOverlayPresenter.PlaySequence` | on complete/Skip: marks seen, saves, fires `TutorialStoryCompleted` | second tap ignored while `StoryOverlayHost` exists | REAL | see sec. 3 | none | HP:2788-2813, 2822-2835 |
| Story completion consumer | n/a | `ConsumeTutorialStoryCompleted` | `StartApprovedTutorialBattle(showOpeningCinematic:false)` + `SetBattleCanvasVisible(true)` | skipped if `IsTutorialMatch` or battle already shown | REAL | n/a | n/a | GB:1175-1184, 1715-1716 |
| Cinematic SKIP (video overlay) | Skip | `OnCinematicSkipPressed` | drains the cinematic chain to Formation | only while a cinematic is active | REAL | frameless link 120x56 at top -28 right -32: top edge 28 (< 32), right edge 1888 (> 1872), height 56 (< 64), label 22 | none | GB:2587, 2153-2169, 8186-8197 |
| Cinematic SKIP TUTORIAL (video overlay) | SKIP TUTORIAL | `OnSkipTutorialPressed` | `OnReturnToCityPressed` -> Home | cinematic active | REAL | 230x56, top 84, right edge 1888 | Home | GB:2588, 3498-3511 |
| Layered cinematic Skip / SKIP TUTORIAL (older builder) | Skip / SKIP TUTORIAL | same handlers | same | `BuildCinematicOverlay` | REAL | 140x56 and 190x56, font 18 (< 22, < 64 tall) at top-right offset 24 | Home | GB:2501-2523 |
| Guided teaching overlay SKIP TUTORIAL | SKIP TUTORIAL | `OnSkipTutorialPressed` | Home | during guided steps | REAL | frameless 230x56, top 28 (< 32), right 1888 | Home | GB:8184, 3498 |
| Continue (guided steps 6 and 8) | Continue | `OnTutorialContinuePressed` | next guided step / finishes the scripted combat | only `FirstCombatResult` and `Finish` steps | REAL | primary-action well, 130 tall, font 30 | none | GB:6800-6815, 3446-3472 |
| Tutorial hand card / lane / START BATTLE | n/a | normal handlers with `_tutorialStep` gates | gated to the one highlighted card / lane / spell | interactable only for the allowed target | REAL | see sec. 7 | SKIP TUTORIAL | GB:9596-9640, 9660-9680, 12561-12564 |
| Tutorial result: Home (win) / Retry Battle (loss) | Home / Retry Battle | `OnReturnToCityPressed` / `OnPlayAgainOrRetryPressed` -> `StartApprovedTutorialBattle(false)` | Home / restart tutorial | exactly one shown | REAL | 22 px labels | Home | GB:11686-11702, 11893-11905 |
| Legacy JSON prologue narrative (Next / Skip / tap-dim) | Next / Skip | `AdvanceNarrative` / `CloseNarrative` | marks `SeenIntro`, `prologue` seen | `MaybeShowTutorial` runs at battle `Initialize` when `!SeenIntro` and playing | REAL | speaker 18, body 16, progress 13 px; buttons via `CreateButton` | none (CloseNarrative) | GB:8051-8130, 8243-8277, 8577-8591, 1387 |

## 3. Story overlay (SOP) - used for opening Story, per-stage `{id}_pre` (before launch) and `{id}_post` (after first clear, over the Result)

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Advance region (tap the dialogue box) | none | `AdvanceDialogue` | next line; after last line: choice panel (if any) then `EndSequence` | always | REAL | box rect | Skip | SOP:665-678, 911, 1176 |
| Continue plate (transparent hit over the backdrop's baked plate) | none (art) | `AdvanceDialogue` | same as tap | only when `backdropBound` | REAL | `ContinuePlatePx` rect (value not read) | n/a | SOP:681-697 |
| Choice A / B | choice text 28 px | `OnChoicePicked(i)` | shows the authored result line, then continues | only when the sequence has a choice | REAL | each (panel w - 56) x 80 | Skip | SOP:200-228, 244-258 |
| SKIP | SKIP (24 px) + icon | `EndSequence` | ends the WHOLE sequence, fires `onCompleted` exactly once, destroys host | always | REAL | 160x56 at bottom-right (48,44): height 56 (< 64), inside safe area | itself | SOP:701-733, 1176-1190 |
| AUTO | AUTO / AUTO ON (24 px) | `ToggleAuto` | timed advance; never answers a choice | always | REAL | 180x56 left of Skip: height 56 (< 64) | n/a | SOP:735-757, 157-162, 144-155 |
| Sequence dispatch from Campaign | n/a | `PlaySequence(seq, () => AttemptLaunch(stage))` | pre-story then launch; Skip also launches | stage has a `{id}_pre` sequence | REAL | n/a | n/a | CMP2:777-780 |
| Post-victory story | n/a | `TryPlayCampaignPostVictoryStory` | plays over the Result on first clear only, callback null | first clear only | REAL | n/a | Skip | HP:716, 776-782 |

Not in editor/EditMode: `PlaySequence` completes immediately when `!Application.isPlaying` (SOP:383-387).

## 4. Campaign Level 1 (chapter map) - CMP.BuildCampaignMapUI -> OpenChapterView -> CMP2.BuildLevelOneMap

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Shared Back (topBar) | "< BACK" | lambda: if `_selectedBigStage>=0` `CloseBigStagePanel` else clear `ReturnStageId`, destroy map, `onBackToHomeAction` | L2 -> L1; L1 -> Home (or the `onExit` target: Quests when entered from Quests GO) | always (hidden under the opaque Level2Map in map view) | REAL | 160x96 at (48,32) OK | Home | CMP:2375-2385, HP:2357-2368 |
| Header TitleText / ProgressHint | CHAPTER n: NAME / hint | text | none | always | REAL | 28 / 22 px | n/a | CMP:2403-2407 |
| Header StatusText plate | stamina line | text | none | plate `SetActive(false)` always, so the onboarding guidance text (`SetOnboardingGuidance`) can never show | REAL | n/a | n/a | CMP:2433, 2027-2031 |
| Wallet strip (compact: Gold, Stamina) | pills | `MetagameWalletStrip.Mount` | none (non-interactive) | always | REAL | decorative | n/a | CMP:2467 |
| Chapter arrow prev / next | `<` / `>` (36 px) | `OpenChapterView(target)` | rebuilds L1 for chapter +/-1 | each arrow exists only if target in [1, highest chapter the Gate and unlocked stages allow] | REAL | 60x60 (< 64) at x 672 / 740, y 142-202 | L1 Back | CMP2:138-158, 140-146 |
| Chapter crest / banner / banner text | CHAPTER n / name | decor | none | always | REAL | 22 / 28 px | n/a | CMP2:169-177 |
| BigStage_1..6 medal | medal + "n-g" + CLEARED/PLAYABLE/LOCKED plate (24 / 22 px) | `OpenBigStagePanel(g, null)` | L2 (stage panel) | Locked: `interactable=false`, tap gives no feedback | REAL | medal = sprite native size (fallback 145x133, art not measured) | L1 | CMP2:188-220 |
| Route + shadow | none | `CampaignRouteGraphic` | none (raycast off) | always | REAL | decor | n/a | CMP2:179-185, 267-282 |
| Progress track (start, bar, 6 milestones, end) | none | decor | none | always | REAL | decor | n/a | CMP2:322-336 |
| Auto-open of a stage | n/a | `initialCampaignStageId` or static `ReturnStageId` | opens that stage's L2 on build; clears `ReturnStageId` | when the id exists in this chapter's groups | REAL | n/a | L1 | CMP2:225-231 |
| Legacy StageScrollView + stage nodes | stage ids | `OpenStageDetails` | legacy modal | built, then hidden (CanvasGroup alpha 0, no raycast) by `SetStageRouteLayerVisible(false)`; nothing re-shows it | REAL (dead) | n/a | n/a | CMP:2575-2576, 2972, 2992-3001, 2767 |

## 5. Campaign Level 2 (stage sheet) - CMP2.OpenBigStagePanel

Two renderings. MAP VIEW: big stages 1-6 of Chapter 1 only (needs `subs[0].stageId` starts "1-", the master sprite and a spot table; CMP2:439-443). PLAIN VIEW: Chapters 2-18 and any Chapter-1 stage lacking art (right-hand 544x845 panel).

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Level2Map (full-screen art) | none | raycast swallow | none | map view | REAL | full screen | n/a | CMP2:445-450 |
| Spot_{stageId} (2-5 per big stage) | ring + "1-1" (28 px) | `OpenBigStagePanel(big, id)` (selects, does NOT launch) | re-renders floating card for that sub-stage | `interactable = isUnlocked || cleared`; locked gives no feedback | REAL | 124 px (150 selected) OK | L1 via Level2 Back | CMP2:452-484 |
| NextStageMarker "TO STAGE n >" / "TO CHAPTER 2 >" | text | decor, raycast off | none | map view, Ch1 only | REAL | 250x56, 24 px; clamped inside (48..1872, 120..1048) | n/a | CMP2:486-502 |
| Level2Header | CHAPTER n - STAGE m (32 px) | text | none | map view | REAL | (232,36)-(1010,108) OK | n/a | CMP2:504-515 |
| Btn_Level2Back | "< BACK" | `CloseBigStagePanel` | L1 | map view | REAL | 160x96 at (48,32) | L1 | CMP2:518, 340-350 |
| Floating stage card | S-N label 44 px, title 24, reward wells (Gold / Materials / Gems), amounts 22 | text | none | map view; positioned by spot, clamped to safe area | REAL | 360x352 | n/a | CMP2:546-570, 720-743 |
| Btn_Launch (map view) | ENTER / LOCKED / UPGRADE GATE (32 -> min 22) | `PressLaunchFromPanel(stage)` | section 6 | `interactable = stage.isUnlocked` (Gate-blocked stays tappable) | REAL | 296x80 | L2 -> L1 | CMP2:745-764, 768 |
| Panel title / state (plain) | STAGE n / CLEARED, PLAYABLE, LOCKED | text | none | plain view | REAL | 30 / 24 px | n/a | CMP2:577-581 |
| ChapterStage_{id} rows (plain) | "{id} {title}" (22 px) + medal | `OpenBigStagePanel(big, id)` | selects the sub-stage | `interactable = unlocked || cleared` | REAL | 496x62 (rowH 62 < 64) | L1 | CMP2:586-622 |
| Stage detail (plain) | title 24, desc 22, enemy 22, rewards 22 | text | none | plain view | REAL | frames | n/a | CMP2:664-687 |
| Btn_Launch (plain) | PLAY / UPGRADE GATE / CHAPTER LOCKED (32 -> min 22) | `PressLaunchFromPanel(stage)` | section 6 | `interactable = stage.isUnlocked` | REAL | 442x96 | L2 -> L1 | CMP2:690-715 |
| Shared Back in plain view | "< BACK" | closes L2 (lambda above) | L1 | plain view | REAL | 160x96 | L1 | CMP:2377 |
| Hardware / Esc back | none | none in Assets/Scripts (grep: only EmpireLivingSceneView.cs:331) | n/a | n/a | n/a | n/a | n/a | grep |

## 6. PLAY / ENTER launch path - CMP2.PressLaunchFromPanel -> CMP.AttemptLaunch -> HP.TryLaunchCampaignStage

| Step / outcome | Visible result | Handler | Destination | Condition | Build | Back | file:line |
|---|---|---|---|---|---|---|---|
| Set ReturnStageId | none | `ReturnStageId = stage.stageId` before anything else | consumed when Campaign is rebuilt | always | REAL | n/a | CMP2:770 |
| Gate check | UPGRADE GATE, toast "This chapter requires a higher Gate level..." (28 px, 4 s) | `ShowGateBlocked` -> `onGateBlockedAction` | tears Campaign down, `OpenEmpire(returnToCampaignOnBack:true)` | `IsStageBlockedByGate` | REAL | Empire Back -> Campaign L1 -> L2 of stage | CMP2:771-775, CMP:2849-2859, HP:2372-2385, 1254-1262 |
| Pre-story | Story overlay | `PlaySequence(seq, () => AttemptLaunch)` | then launch | `{id}_pre` exists | REAL | Skip also launches | CMP2:777-780 |
| Invalid stage config | toast "This stage cannot launch because its battle setup is invalid." | `BlockedInvalidConfig` | stays on L2 | `IsCampaignStageBattleConfigValid` false | REAL | L2 | HP:2483-2487, CMP:2861-2917 |
| Stage locked (profile list) | toast "This stage is locked. Complete the previous stage first." | `BlockedLocked` | stays | `unlockedStageIds` lacks it | REAL | L2 | HP:2490-2495 |
| Gate (profile) | same as Gate check | `BlockedByGate` | stays then Empire (HP callback already ran) | chapter not allowed | REAL | n/a | HP:2500-2506 |
| No confirmed deck | none (Deck Builder opens with message) | `OpenDeckBuilder(returnToCampaignOnBack:true)`; `DestroyImmediate(campaign)` | Deck Builder | `!HasValidConfirmedDeckForNormalBattle` | REAL | Deck Back -> Campaign via opener | HP:2508-2531 |
| Insufficient stamina | toast "Need N Stamina to launch this stage." | `BlockedInsufficientStamina` | stays | `TrySpendCampaignStaminaForAttempt` false | REAL | L2 | HP:2536-2539 |
| Launch OK | Battle Formation | spends stamina, sets `currentActiveStage`, tears Campaign down, `OnToBattleClicked(stage)` | Battle | all above pass | REAL | LEAVE / Result return to Campaign | HP:2541-2547, 2728-2747 |

## 7. Battle (GameBootstrap) - Formation and Combat

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe area (code values) | Back / exit | file:line |
|---|---|---|---|---|---|---|---|---|
| Reset | Reset | `OnLineupButtonPressed(false)` -> `StartNewMatch(allowSavedDeck:false)` (re-rolls both decks) | new random match | hidden in tutorial and whenever `_pendingCampaignStage != null`. No production route starts a non-Campaign normal match, so in practice never visible | REAL | 96x36, font 22 | LEAVE | GB:6392-6411, 12600, 12245-12256 |
| AUTO FORMATION | AUTO FORMATION | `OnAutoFormationPressed` -> `PerformAutoFormation` | fills Front / Middle / Back from the hand | `ShouldOfferAutoFormation`: not tutorial, Formation, no deck error, no lane occupied | REAL | 144x36 (< 64), best-fit 12-22 | n/a | GB:6420-6445, 9939-9956 |
| START BATTLE | START BATTLE (30 px) | `OnPrimaryActionPressed` -> AI deploys, `ConfirmFormation` -> Combat | Combat | Formation and no deck error; tutorial: only at step BeginBattle; needs >= 1 deployed card (tutorial: all 3) | REAL | 350x100 | none in combat | GB:6765-6795, 9809-9870, 12561-12564 |
| LEAVE | built "LEAVE", relabelled "Campaign Map" in a Campaign match else "Home" | `RequestLeaveBattle` -> confirm | confirm overlay | `!resolved && !IsTutorialMatch` | REAL | 350x52 (< 64), font 22 | Campaign map (L2 of ReturnStageId) | GB:6819-6836, 12570-12583, 9529-9535 |
| Leave confirm: Leave / Stay | Leave / Stay (24 px) | `ConfirmLeaveBattle` / `CloseLeaveConfirm` | `LeaveBattle` -> `OnReturnToCityPressed` / close | shown by LEAVE only | REAL | 172x64 each in a 400x220 panel at screen centre | Stay | GB:9509-9545, 12080-12090 |
| AUTO BATTLE | AUTO BATTLE / "Unlocks at Avatar Level 12" / AUTO BATTLE ACTIVE | `OnAutoBattlePressed` -> confirm UI | CONFIRM / CANCEL | visible only in Formation, not tutorial; `interactable` only at avatar level >= 12 and not already active | REAL | 220x34 (< 64), label 16-22 | CANCEL | GB:6834-6870, 6894-6935 |
| AUTO BATTLE CONFIRM / CANCEL | CONFIRM / CANCEL | `ConfirmAutoBattle` / `CancelAutoBattleConfirmation` | CONFIRM only sets `_autoBattleActive = true` and relabels the control | shown after AUTO BATTLE | REAL | 108x34 each (< 64) | CANCEL | GB:6862-6879, 6904-6918 |
| AUTO BATTLE outside-tap catcher | none | `CancelAutoBattleConfirmation` | closes confirm | confirm visible | REAL | full screen | n/a | GB:6870-6879 |
| SPEED toggle | SPEED x1 / SPEED x2 | `ToggleBattleSpeed` | changes tick wait | always | REAL | 180x64 at (1262,972)-(1442,1036) | n/a | GB:10064-10088 |
| Spell orbs (<= 6) | icon + "n COST" / "CD n" + spell name | `SpellIconPointerHandler`: quick tap -> `OnSpellTapped(i)`; hold 0.35 s -> tooltip | cast, or arm lane targeting (enemy / friendly lanes highlighted) | shown for `Spellbook.Count`; castable only in Combat with Energy, off cooldown, clash-3 rule; tutorial: only the lesson spell | REAL | `SkillOrbSize` 72 (OK); tooltip text 14 px (GB:11242) | tap outside / CANCEL | GB:7634-7700, 7849, 10871-10916, SpellIconPointerHandler.cs:25 |
| Spell target CANCEL | CANCEL (18 px) | `CancelSpellTargeting` | back to Combat | only while a spell is armed | REAL | 120x64, font 18 (< 22) | n/a | GB:11205-11222, 11038-11060 |
| Spell target catcher + enemy / friendly lane buttons | none | `CancelSpellTargeting` / `OnSpellTargetLanePressed(lane)` | cast or cancel | while armed | REAL | lane rects | CANCEL | GB:11194-11203, 10985-10995, 11067 |
| Lane buttons FRONT / MIDDLE / BACK (player + enemy) | lane | `OnLanePressed(lane)` | Formation: picker if no card selected, else deploy; Combat: reinforce / friendly spell target | tutorial: only the allowed lane | REAL | lane rects | n/a | GB:4846-4856, 9660-9760 |
| Hand card | card face | `OnHandCardPressed` | Formation: select / deselect; Combat: card detail | `interactable` honours tutorial allowed card | REAL | card scale 0.3-full | n/a | GB:13105-13112, 13310, 9596-9609 |
| Hand tray arrows | < > | `ScrollHandTray` | scrolls the hand | shown only when content overflows | REAL | 26x56 (< 64) | n/a | GB:4230, 4236-4252, 13229 |
| Lane picker Done | Done | `CloseLanePicker` | closes | picker open | REAL | band-anchored, size not computed | Done | GB:8672-8676, 8693-8697 |
| Lane picker deployed card / available card | card | `TryRecallCard` / `TryPlayCard` | take back / deploy | Formation; dimmed when unaffordable or no room | REAL | 108x152 cards; captions 14 px (GB:8642, 8657) | Done | GB:8750-8756, 8776-8782 |
| Card detail action / Close | dynamic / Close | `OnCardDetailActionPressed` / `CloseCardDetail` | select card / close | Combat tap on a hand card | REAL | band-anchored; class tag 15, stats 18, skill 15 px (GB:8840, 8877, 8881) | Close | GB:8887-8899, 11537-11550, 13382 |
| Reinforcement orb ("+") | none | `OnReinforcementOrbPressed` | hint only | `orbGo.SetActive(false)` -> never visible | REAL (hidden) | 96x96 | n/a | GB:7886-7892, 7961-7967 |
| Reinforcement pips CLASH 4 / 8 | CLASH 4 / 8 | none | none | raycast off | REAL | decor | n/a | GB:7596-7640 (region) |
| Deck-blocked overlay | message text | none (no button) | none | shown instead of Formation when `_normalMatchStartError != null` | REAL | full-screen dim with raycast on | none | GB:9551-9575, 2903, 2995 |

## 8. Battle Result plate

Kit art (`RES_Banner_Victory` + backdrop) positions buttons by `PlaceResultKitButtons`: w 500-520, h 120, gap 30, y 900..1020 (inside safe area) (GB:9379-9391); otherwise panel fractions.

| Element | Label | Handler | Destination | Shown when | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Play-again | "Replay" (win) / "Retry" (loss, draw) / "Retry Battle" (tutorial loss) | `OnPlayAgainOrRetryPressed` | tutorial: restart tutorial. Campaign: re-arms the same stage if it was just won, charges 1 stamina (blocked message "Not enough Stamina to retry this stage." floats on the Result), then `StartNewMatch` | non-tutorial: always; tutorial: loss only | REAL | 22 px, 500-520x120 (kit) | Result stays | GB:9091-9098, 11893-11945, 11744-11745 |
| Return | "Campaign Map" (Campaign match) / "Home" | `OnReturnToCityPressed` | `OnReturnToCityRequested` -> Campaign L2 of ReturnStageId, or Home | non-tutorial: always; tutorial: win only | REAL | same | n/a | GB:9100-9107, 11989-12040, HP:451-463 |
| Next Stage | Next Stage | `OnNextStagePressed` | pre-checks unlock / Gate / stamina and shows the reason on the Result if blocked; else sets `ReturnStageId = next`, hides the Result, raises `OnNextStageRequested` -> `TryLaunchNextCampaignStage` | Campaign win and a next stage exists | REAL | same | HP falls back to Campaign map if the launch fails | GB:9110-9117, 11956-11983, 11748-11751, HP:445-449, 2554-2569 |
| Reward tiles (3) | Gold / Materials / first-clear | text | none | always | REAL | decor | n/a | GB:9303, 11755 |
| Dedicated Back | none | none | none | n/a | n/a | n/a | exits are the buttons above only | n/a |

## 9. Back-out / forfeit map

| Action | Where it lands | Cost / state | file:line |
|---|---|---|---|
| LEAVE -> Leave (Formation or Combat) | Campaign map, L2 of the stage | stamina already spent and not refunded; confirm panel shows no consequence text; match abandoned, nothing recorded | GB:9529-9545, 12080-12090, 12063-12078 |
| Result "Campaign Map" | same | n/a | GB:11989 |
| Tutorial SKIP TUTORIAL / win "Home" | Home | no progression change | GB:3498-3511, 11686-11702 |
| Campaign L1 Back | Home (or Quests when entered from Quests GO) | clears ReturnStageId | CMP:2375-2385 |
| Battle canvas hidden by Home (`SetBattleCanvasVisible(false)`) | abandons any live fight | n/a | GB:12189-12208, HP:315 |

## 10. Spell loadout (the spells used by the battle rail)

Battle rail icons come from the profile loadout (`Spellbook`); the picker screen is separate: SpellLoadoutPickerPresenter.cs, opened ONLY from Avatar's SPELL LOADOUT button (AvatarPresenter.cs:274-282 -> HP:1315-1318 -> HP:2230-2244). No other entry (grep).

| Element | Label | Handler | Destination | Conditions | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Avatar SPELL LOADOUT | SPELL LOADOUT | `NavigateAway(_onOpenSpellLoadout)` | picker | `_onOpenSpellLoadout != null` | REAL | text 280x40 box | picker Back -> Avatar | AvatarPresenter.cs:274-282 |
| Picker Back | "< BACK" | teardown + `_onBack` | Avatar (or Avatar -> Empire chain); unsaved selection is discarded without a prompt | always | REAL | 160x96 | Avatar | SpellLoadoutPickerPresenter.cs:271-275, HP:2233-2242 |
| Slot orb x N | slot | `SelectSlot(i)` | selects target slot | N = `RequiredSlotCount(avatarLevel)` | REAL | 234 x 300 cells | n/a | SLP:299-312, 618-622 |
| Spell card | name 22 px, lock bar 22 px | `SelectSpell(id)` | equip / unequip / (locked: status line with requirement) | locked ones are dimmed, tap shows reason | REAL | not computed | n/a | SLP:544-548, 614-650 |
| CONFIRM LOADOUT | CONFIRM LOADOUT (32 px) | `ConfirmSelection` | applies and saves if exactly N spells | exactly N picked | REAL | 580x102 at (1292,930) | stays on screen | SLP:590-598, 653-678 |

## 11. Mini-games: entry matrix and gates

| Mini-game | Entry point | Label | Gate (code) | Build availability | Back target | file:line |
|---|---|---|---|---|---|---|
| Command Circuit | Home pillar 3 (art label "VANGUARD") -> Field Operations hub tile | COMMAND CIRCUIT | none (always in `hubItems`) | REAL in every build | hub -> Home | HP:941, 1851-1858, 2105-2112, FOK:36 |
| Memory Expedition | same hub tile | MEMORY EXPEDITION | none | REAL in every build | hub | HP:1857, 2199-2208 |
| War Room (TacticalPuzzle) | hub tile | WAR ROOM | `SocialAndNetworkEnabled` AND `!TacticalPuzzleLibrary.IsEmpty` (6 valid puzzles ship in Resources/Data/tactical_puzzles.json: tac_w1_e01, e02, m01, m02, h01, h02) | hub tile: editor / DEMO / flag only. REAL build with no release_flags.json: tile absent | hub | HP:1859-1864, 1930-1938 |
| War Room via Command Circuit | Circuit Tactical Brief card button | WAR ROOM | the card's PLAY is active only when Formation and Collection trials are cleared today and the library is non-empty | REAL in every build (only route in a player build) | Circuit | SCP:395-430, 556-575 |
| Vein Relay | hub tile -> Frontier shell on Minigame | VEIN RELAY | `SocialAndNetworkEnabled` (hub) and again in `FSL.Open` and `OpenFrontierSectionFromHome`; server connection for any action | editor / DEMO (demo gateway) / flag on (live Cloud Code gateway). REAL player build as shipped: unreachable | hub (shell Back destroys the shell and calls `OpenActivitiesHub`) | HP:1865-1866, 1885-1898, FSL:12-35 |
| Empire markers / chips for Circuit, Memory, War Room | none | none | markers removed (only GUILD HALL remains in `EmpireActivityMarkers`); `ActivityRoute` entries for WarRoom / CommandCircuit / MemoryExpedition and the three `Open*` methods in EmpirePresenter are unreferenced | n/a | n/a | EmpirePresenter.cs:1434-1438, 1454-1458, 1567-1623 |
| Other hub tiles (out of scope, for completeness) | MISSIONS, GUILD EXPEDITION, CARGO | | same flag; EMPIRE EXPEDITION tile is not in the hub list at all | | | HP:1861-1866, 1902 (`OpenEmpireExpeditionFromHome` has no caller) |

Field Operations hub (kit title "VANGUARD", FOK:13): tiles are drawn only for labels present in `hubItems` and each row is re-centred (FOK:130-159). Player build (flag off) shows 2 tiles; editor / DEMO show 7. Tile `Tile_{Key}` hit area = the whole frame (e.g. 403x442) -> `PickHubTab` destroys the hub, records `_hubReturnName`, runs the route (HP:2013-2019). Leaves return to the hub through the polled `ReturnToHubIfLeafClosed` (HP:169-185, Update HP:219-222); the Vein Relay path calls `OpenActivitiesHub` directly.

| Hub element | Label | Handler | Destination | Conditions | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Hub Back | "< BACK" | `CloseTabHub` | Home | always | REAL | 160x96 | Home | HP:1988, 2092-2099 |
| Hub title | VANGUARD | text | none | always | REAL | 40 px | n/a | FOK:127 |
| Tile (per route) | label 26 px + subtitle 22 px + daily limit line 22 px | `choose(action)` | the route | tile exists only if route listed | see matrix | frames 403-509 x 434-442 | hub | FOK:161-198 |
| Btn_Info "i" on each tile | micro-icon | `ShowInfo` | HOW IT WORKS panel | per tile | REAL | 56x56 (< 64) | CLOSE | FOK:214-229, 78-114 |
| HOW IT WORKS CLOSE | CLOSE | destroy panel | hub | panel open | REAL | 260x76 | n/a | FOK:113-114 |

### 11.1 Command Circuit (SCP) - Initialize SCP:58, screen sortingOrder 40

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" | `Close` (fade) -> `_onBack` | Home -> hub | always | REAL | 160x96 | hub | SCP:220, 633-655 |
| Header title / framing / reset countdown | COMMAND CIRCUIT / "Three daily trials. Clear each once a day." / "Resets in Hh MMm" | text | none | always | REAL | 36 / 24 / 24 px | n/a | SCP:192-217 |
| Trial card 1: Order the Ranks (Formation) | status text only | none | none | when not cleared: NO play button; text "Win a Formation battle. <day's rule>". Cleared: CLEARED button | REAL | status 24 px | n/a | SCP:360-368, 396-430 |
| Trial card 2: Muster the Ranks (Collection) | PLAY / LOCKED / CLEARED | `AttemptTrial` -> `ReportCollectionChecked` (clears immediately if roster qualifies), rebuild | stays | active only when it is the next uncleared trial (Formation must be cleared first) | REAL | 220x72 nominal; banded 0.76 x 0.13 of a 560 tall card (~73 px) OK; label 22 / 28 px | hub | SCP:396-430, 480-505 |
| Trial card 3: Read the Field (Tactical Brief) | WAR ROOM / LOCKED / CLEARED | `AttemptTrial` -> `OpenTodaysBrief` | War Room over the Circuit (sortingOrder 45) | active only after Formation and Collection are cleared and the library is non-empty (`CanAttempt`) | REAL | same | Circuit | SCP:99-110, 505-521, 556-575 |
| Reward chips (Gold, Materials) | numbers | text | none | always | REAL | 168x44, 24 px | n/a | SCP:324-337 |
| 7-day cycle row | "7-DAY CYCLE n / m - a missed day resets it." | text | none | always | REAL | 24 px | n/a | SCP:450-480 |
| Not progress: Formation clear path | n/a | `TryClearSoloCircuitFormation` at match end | win a Campaign battle whose deployments obey the day's rule | non-tutorial matches only | REAL | n/a | n/a | GB:11593-11618, 11658 |

### 11.2 War Room / TacticalPuzzle (TPP) - sortingOrder 45; views Entry -> Board -> Result

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Header Back `Btn_ExitPuzzles` | "< BACK" | Entry view: `Exit`; Board / Result view: `BackToEntry` (drops the session without confirmation) | Entry: caller (hub -> Home -> hub, or Circuit); Board / Result: Entry | always | REAL | 160x96 | as left | TPP:411-413, 356-371 |
| Intro panel + 3 HOW IT WORKS steps | text | none | none | Entry | REAL | 22 px steps | n/a | TPP:473-495 |
| Empty state | "NO RECORDS HAVE BEEN RECOVERED YET." | text | none | zero slots | REAL | title role | n/a | TPP:498-505 |
| Record tile `Slot_i` | record label 22 px + state | `OpenSlot(i)` | Board for that puzzle | Button exists only if not Locked; Locked = inert dimmed tile; only solved + current + next sealed tile are shown, rest summarised in one line | REAL | up to 0.308 x 0.67 of the content area (~540x600) | Entry | TPP:547-578, 507-545 |
| OPEN / SOLVED plate on the tile | OPEN / solved line | `OpenSlot(i)` | same destination as the tile | raycast only when Available | REAL | ~0.72 x 0.16 of tile (~390x95) | Entry | TPP:610-624 |
| Locked tap | n/a | none (no Button) | `OpenSlot` would show `TacticalPuzzleCopy.LockedLine` but is unreachable by tap | Locked | REAL | n/a | n/a | TPP:136-142 |
| Player lane buttons x3 | lane contents text | `TapLane(lane)` | deploy selected hand card / complete a pending reposition order | Board; enemy lanes `interactable=false` | REAL | ~0.16 x 0.25 of 1920x1080 | Entry | TPP:716-770 |
| Unit target rows in a lane | unit text | `SelectBoardUnit` | picks a unit for Windstep / Swap | rows inside a lane | REAL | 0.24 of lane height (~64) | Entry | TPP:773-800 |
| Hand card | name, A/H, cost | `SelectHandCard(i)` | selects card to deploy | Board | REAL | ~0.111 x 0.144 (213x155) | Entry | TPP:822-858 |
| ORDER: WINDSTEP / ORDER: SWAP | same | `BeginWindstepOrder` / `BeginSeismicSwapOrder` | starts a two-pick reposition order | dimmed when the attempt is finished | REAL | 0.19 x 0.065 (~365x70) | Entry | TPP:674-692 |
| CANCEL ORDER | CANCEL ORDER | `CancelOrder` | clears the pending order | exists only while an order is pending | REAL | same | Entry | TPP:693-699 |
| TAKE BACK / RESET POSITION | same | `UndoLastOrder` / `ResetPosition` | undo / reset | dimmed with no orders | REAL | same | Entry | TPP:700-713 |
| COMMIT | COMMIT | `ShowResult` | Result view; records the attempt; saves the profile only if solved | always on Board | REAL | same | Entry | TPP:714-720, 334-352 |
| Result: RESET POSITION | RESET POSITION | `ResetPosition` | new attempt on the same puzzle | Result view | REAL | 0.20 x 0.10 (~384x108) | Entry via Back | TPP:890-895 |
| Result: next puzzle | none | no control | n/a | n/a | n/a | n/a | n/a | TPP:865-896 |

### 11.3 Memory Expedition (MEP) - sortingOrder 12; no ReleaseFlags / level gate in the presenter or `MemoryExpeditionService`

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" | teardown + `_onBack` | Home -> hub | always | REAL | 160x96 | hub | MEP:134-138 |
| Title / status line / round line | MEMORY EXPEDITION / short status / "Round r/3 - Cleared n" | text | none | always | REAL | 30 / 22 / 22 px | n/a | MEP:140-156, 235-249, 510-519 |
| Tile grid (3 rounds: 12, 16, 20 tiles) | "?" or number (28 px) | `TapTile(i)` -> `MemoryExpeditionService.TapTile`, saves | flips / matches / advances round (grid rebuilt on round clear) | `interactable = !runOver` (run over = failed or 3 rounds cleared) | REAL | cells inside the 3 arched windows (windows 222x430, 206x410, 220x430): e.g. 98-194 px wide, ~95-143 tall by computation | hub | MEP:336-429, 454-474, 253-258 |
| Btn_Claim | CLAIM REWARDS (24 px) | `ClaimRewards` -> Gold / stamina / medals / XP | stays; button hides after claim ("REWARDS CLAIMED" label constant exists but is never shown) | visible only when the run is over and not yet claimed (`claimable = over && !RewardClaimed`) | REAL | 482x83 (norm) | hub | MEP:431-452, 476-486, 491-508 |
| Gate / limit | none in code | `EnsureRun` resumes or starts the day's run | n/a | `MemoryExpeditionOpenValues` (daily entry cost null) is not referenced by the presenter | REAL | n/a | n/a | MEP:90-92, Metagame/MemoryExpeditionService.cs:25-33 |

### 11.4 Vein Relay (FP + FSL) - only through the Frontier shell, `SelectSection(Minigame)`

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Shell Back | "< BACK" | `HandleBack` -> destroy shell, `onBack` = `OpenActivitiesHub` | hub | always | needs flag | 160x96 | hub | FP:607, 765-775, FSL:24-28 |
| Header title | "Vein Relay" (non-tab section shows its own title) | text | none | always | needs flag | 40 px | n/a | FP:725-726 |
| Tabs (Missions; World Map only in DEMO; My Rankings) | Missions / World Map / My Rankings | `SelectSection(id)` | switches the shell away from Vein Relay (Back still exits to the hub) | always drawn | needs flag | 236x50 (< 64), 22 px | hub | FP:42-49, 609-632 |
| Banner / status | connection / disabled copy | text | none | offline or `IsSystemDisabled(Minigame)` | needs flag | 24 px | n/a | FP:2606-2615, 1206 |
| Row "Vein Relay (optional)" action | Play / Start / Abandon / Claim / Play again | `RunRow` -> Cloud Code `CreateMinigameSession` / `StartMinigameSession` / `AbandonMinigameSession` / `ClaimMinigameResult` | server state change; no auto-open of the play surface after Start | `ActionEnabled` per status; server enforces 10-minute cooldown | needs flag | 240x56 (< 64) | hub | Cc10ViewModels.cs:522-583, FP:1187-1196, 562-567 |
| Btn_PlayMinigame | Open Play Surface | `OpenMinigamePlaySurface(session)` | full-screen play surface | status Started/Active and `!vm.ReadOnly` | needs flag | 260x56, label 17 chars so best-fit 12 px | Close | FP:1206-1213, 1979 |
| Play surface: lane buttons x3 | lane name (AddButton caps at 20 px) | `OnLaneSelected(lane)` -> after the last round `SubmitVeinRelayResult` (closes surface, submits) | 12 rounds | `interactable` only when online and system enabled; countdown timer locks input at expiry | needs flag | 420x140 | Close | FP:2040-2062, 2106-2113 |
| Btn_AbandonMinigame | Abandon | `AbandonMinigameSession` -> close + `AbandonMinigameSession` | back to shell rows | online / enabled | needs flag | 260x56 at (48,930) | n/a | FP:2080-2083, 2192-2206 |
| Btn_CloseMinigamePlaySurface | Close | `CloseMinigamePlaySurface` (session stays Active on the server until it expires) | shell rows | always | needs flag | 220x56 at (1652,930) | n/a | FP:2084-2085, 2569-2581 |
| SeedInfo debug line | "Vein Relay - session ... - seed ... - ruleset ..." | text | none | always on the surface | needs flag | label y 1030-1066 (bottom beyond 1048), 22 px | n/a | FP:1993-1995 |
| Title / round / timer panels | VEIN RELAY, "Round r / 12", countdown | text | none | always | needs flag | (48,32), (700,32), (1480,32) panels | n/a | FP:1989-2020 |

"needs flag" = reachable in editor, DEMO, or a player build with `{"social_network":true}` in Resources/Config/release_flags.json; with the shipped config the hub tile does not exist and `FSL.Open` returns to the caller without opening anything (FSL:14-15).

## 12. GAPS (this scope)

Severity: H = player stuck or feature cannot complete; M = wrong/missing navigation; L = polish.

1. **H - NEXT STAGE probably launches into a dead Result board (static, high confidence, NOT RUN).** `OnNextStagePressed` hides the Result and raises `OnNextStageRequested` (GB:11979-11983). Home's handler calls `TryLaunchCampaignStage(next, null)` which spends the stamina and calls `OnToBattleClicked` -> `SetBattleCanvasVisible(true)` (HP:2541-2547, 2746). `SetBattleCanvasVisible` returns early without calling `StartNewMatch` when the canvas is already visible (`if (visible == !wasHidden) { ...; return; }`, GB:12209-12214), and the canvas is still visible on the Result. So no new match starts, the controls are hidden for the Resolved phase (LEAVE hidden GB:12570, Result hidden), and the player has no visible exit. No test references `OnNextStagePressed` / `NextStageButton` (grep Assets/Tests). Verify in Play first; fix = call `StartNewMatch` on the Next Stage path or hide-then-show the canvas.
2. **H - Command Circuit Tactical Brief can never be credited (static, high confidence, NOT RUN).** `SCP.ReportBriefOutcome` reads `host.SessionForTests` on War Room exit (SCP:580-593). TPP only calls its `onExit` from `Exit()`, reachable only from the Entry view (TPP:411-413), and `BackToEntry` sets `_session = null` (TPP:356-365). The session is therefore always null at exit, so `ReportPuzzleSolved` is never reached from production. Result: trial 3 and the 7-day cycle bonus cannot complete through the UI.
3. **M - Tactical Brief gives no pointer to "today's puzzle".** The Circuit opens the whole record list (SCP:556-575); credit is given only if the solved puzzle equals `SoloCircuitDailySeed.TacticalBriefFor(day, ids)` (SoloCircuitCompletion.cs:38-60), while the War Room slate unlocks records in order (TPP:507-545), so the day's brief may be a sealed record. The Circuit text only says "Complete today's tactical puzzle." (SCP:526-528).
4. **M - Circuit trials 2 and 3 are locked behind a Campaign win under a restriction.** Formation has no PLAY (SCP:360-368) and no route from the Circuit to a battle; `NextUnclearedTrial` keeps Collection and Brief LOCKED until it clears (SCP:99-110). The only way is an unprompted Campaign win whose deployments match the day's rule (GB:11594-11618). No button on the Circuit leads to Campaign.
5. **M - AUTO BATTLE does nothing after CONFIRM.** `_autoBattleActive` is set and the control relabels to "AUTO BATTLE ACTIVE" (GB:6904-6935), but the flag has no other reader (grep: only GB:526, 1075, 6897-6935). Locked below Avatar level 12 (GB:527). Either wire it to auto-start/auto-cast or hide it.
6. **M - Header title and progress hint do not follow the chapter arrows.** `TitleText` / `ProgressHint` are created once for `displayChapter` (CMP:2403-2411) while `OpenChapterView(target)` only rebuilds the view (CMP2:156, CMP:2972-2976); the banner shows the new chapter, the header keeps the old one.
7. **M - Mini-games after the release flag.** A player build (no release_flags.json) shows only COMMAND CIRCUIT and MEMORY EXPEDITION in the hub; War Room is reachable only through the Circuit's third card (after trials 1-2); Vein Relay, Missions, Guild Expedition and Cargo are unreachable (HP:1859-1866). Editor and DEMO show 7 tiles, so editor walkthroughs overstate the player build.
8. **M - Memory Expedition claim is hidden until the whole run is over.** `claimable = over && !RewardClaimed` (MEP:501); a player who clears rounds 1-2 and stops cannot claim; no "REWARDS CLAIMED" state (constant `ClaimedLabelText` unused, MEP:42).
9. **M - Vein Relay Close leaves the session Active on the server** with no confirmation or hint (FP:2569-2581); only Abandon is explicit. Debug-style `SeedInfo` line is player-visible and extends past the safe-area bottom (FP:1993-1995).
10. **M - Deck-blocked overlay has no exit.** Full-screen raycast dim plus text only (GB:9551-9575) built after LEAVE (GB:1363 vs primary-action build), so it covers LEAVE; shown for `_normalMatchStartError` in Formation (GB:2903, 2995). Practically only reachable if the deck becomes invalid after the Campaign pre-check; sibling order not verified at runtime.
11. **L - Duplicate controls to the same place.** War Room record tile and its OPEN plate both call `OpenSlot` (TPP:574, 619); Story advance region vs Continue plate both advance (SOP:673, 693); SKIP TUTORIAL exists in the cinematic overlay and the teaching overlay (same handler, GB:2588, 8184); two skip builders exist, one 18 px (GB:2501-2523) and one frameless link (GB:2587-2588). Chapter map: shared Back and Btn_Level2Back both exist (shared one is covered in map view, CMP:2375 vs CMP2:518).
12. **L - Tap targets below 64 px (code values).** Chapter arrows 60x60 (CMP2:148); plain-view stage rows 62 high (CMP2:586); Story SKIP 160x56 and AUTO 180x56 (SOP:718, 745); AUTO FORMATION 144x36, Reset 96x36, AUTO BATTLE 220x34, CONFIRM / CANCEL 108x34, LEAVE 350x52 (GB:6401, 6438, 6824, 6839, 6887); tray arrows 26x56 (GB:4223); cinematic skip links and buttons 56 high (GB:8186-8197, 2501-2523); hub Info "i" 56x56 (FOK:216); Frontier buttons and tabs `MinTouch` 56 and tab 236x50 (FP:21, 609-632).
13. **L - Text below 22 px.** Spell CANCEL 18 (GB:11218); cinematic Skip buttons 18 (GB:2509, 2522); narrative overlay 13-18 (GB:8105-8116); lane picker captions 14 (GB:8642, 8657); card detail 15 / 18 (GB:8840, 8877, 8881); spell tooltip 14 (GB:11242); Frontier `AddButton` labels capped at 20 px and 12 px for labels over 12 characters (FP:2688-2695, e.g. "Open Play Surface").
14. **L - Safe-area overruns.** Frameless skip links right edge 1888 and top 28 (GB:8189-8191, 8184); Vein Relay SeedInfo bottom 1066 (FP:1993).
15. **L - Onboarding guidance text is dead.** Campaign `SetOnboardingGuidance` writes to a status plate that is permanently hidden (CMP:2433, 2027-2031), and `campaignOnboardingActive` is never true in production (HP:2844 only in an unreachable method).
16. **L - Legacy Campaign code kept alive but unreachable:** StageScrollView nodes, `StageDetailModal` (Btn_Launch "LAUNCH BATTLE", Btn_Close), AttemptLaunch modal branch (CMP:2733-2796, 3008-3175, 2872-2876), `HomePagePresenter.BeginCampaignOnboarding` (HP:2841), EmpirePresenter `Open*` for Circuit / Memory / War Room (EmpirePresenter.cs:1567-1623), HomePagePresenter `OpenEmpireExpeditionFromHome` (HP:1902).
17. **L - Locked big stage / locked spot taps give no feedback** (`interactable=false`, CMP2:208, 467). No toast explains the lock.
18. **L - Returning from Campaign to Quests.** Campaign opened from Quests GO returns to Quests with `onExit` (HP:2328-2329), but Deck Builder / Empire detours rebuild Campaign through `OpenStoryCampaign()` with `onExit=null`, so the Quests origin is lost and Back goes Home (HP:2595, 1260).
19. **L - Back from War Room Board / Result drops an unsaved attempt without confirmation** (TPP:356-365), and spell loadout Back discards unsaved picks (SLP:271-275).
20. **L - Leave confirm has no consequence text** (stamina is not refunded, GB:9507 comment) - product decision, unchanged since V3.

## 13. NOT VERIFIABLE statically
- GAP 1 and 2 are reasoned from control flow; both need a Play check (Next Stage after a win; solve a puzzle from the Circuit and watch the trial state).
- Runtime z-order and hit-testing: shared Back under Level2Map, deck-blocked overlay vs LEAVE, Level2 floating card vs spots.
- Medal sprite sizes (`Campaign_Node_*` native rect), `ContinuePlatePx`, lane picker / card detail / Done / Close absolute sizes (band fractions of panels not measured).
- Memory Expedition tile pixel sizes beyond the window-width computation above (rows / columns per round assumed from the doc comment "3x4/6/8, 4x4/8/7, 4x5/10/6" in Empire/MemoryExpedition.cs:6).
- Whether `MaybeShowTutorial` (legacy JSON prologue, GB:8243) actually shows over the first Battle: depends on the battle canvas visibility at `Initialize` and the profile's `SeenIntro`.
- Cloud Code behaviour of Vein Relay create / start / submit / claim and the demo gateway data; connection state copy.
- Hardware / Android Back key: no handler in Assets/Scripts (only EmpireLivingSceneView.cs:331 uses Escape); platform layer not inspected.
- Replay after a win: the second result's reward attribution relies on Home's `currentActiveStage` staying set (HP:665-675 comment); not run.


<!-- ===== PART C ===== -->
# NAV v4 audit, section C: Cards / Deck / Avatar / Pack Open / Permit / Age / Bazaar

Source: worktree fr-integration, branch ms/beta-metagame-surfaces-2026-09-29, regenerated from CURRENT code (2026-10-14). All paths under `Assets/Scripts/UI/` unless prefixed. `HP` = HomePagePresenter.cs. Safe area (48,32)-(1872,1048), text >= 22 px, tap >= 64 px.
Build column: REAL = no `#if MOD_DEMO_DATA` in that presenter (grep-verified for DeckBuilder, Collection, Avatar, SpellLoadoutPicker, PackOpen, PurchaseSuccess); DEMO = changes only under MOD_DEMO_DATA.
Shared Back (UiBackButton.cs:11-16) = 160x96 at (48,32), label "< BACK" 22 px. Fine on size/safe area everywhere it is used.

## 0. Entry map (who opens what)

| Screen | Opened from | file:line |
|---|---|---|
| Collection (CARDS) | Home pillar tile #2 (`OpenCollection`); DeckBuilder CARDS tab; Pack Open "OPEN COLLECTION" (via Shop callback, pushes Shop as opener) | HP:941, HP:2618, HP:2672-2678, DeckBuilderPresenter.cs:342 |
| Deck Builder (DECK / LINEUP) | Collection DECK tab and LINEUP tab; Campaign launch with no valid deck (Back goes to Campaign); Home OnToBattleClicked with no deck | HP:2635-2647, HP:2526, HP:2734, HP:2581 |
| Avatar | Home top-HUD identity hit; Empire "Avatar" button | HP:874, HP:1268-1282, HP:1285 |
| Spell Loadout picker | Avatar "SPELL LOADOUT" only (production). `OpenSpellLoadoutPickerForTests` is the only other caller | HP:1318, HP:2152, HP:2230 |
| Pack Open overlay | Shop pack purchase success only | ShopPresenter.cs:1593 |
| Purchase Success toast | Shop non-pack purchase success only | ShopPresenter.cs:1624 |
| Permit (screen title "EXPEDITION PERMIT") | NOTHING in production (see GAPS) | HP:2220 |
| Age screen | StartupSoftLanding Continue, real builds, first run | StartupSoftLandingPresenter.cs:203-207, AgeGate.cs:16-26 |
| Bazaar | NOTHING in production (see GAPS) | HP:2164 |

## 1. Deck Builder (DeckBuilderPresenter.cs + DeckShellKit.cs)

Init: `Initialize(onBackToHome, entryStatusMessage, onOpenCollection, startOnFormation)` :79. Canvas 1920x1080 scaler :274-277. `startOnFormation` jumps to LINEUP tab :90. When opened by a "need a deck" redirect and owned cards exist and deck is empty, it pre-stages the recommended deck as an UNCONFIRMED draft :95-100.

| Element | Label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" (name Btn_Back_Rail) | lambda: TeardownUI + onBackToHome -> HP: SaveManager.Save, destroy, LeaveToOpenerOrHome | opener (Campaign if entered by deck redirect, Shop, Home) | always; stays visible on LINEUP tab (:360) | REAL | 160x96 OK | opener or Home | DeckBuilderPresenter.cs:871-875, HP:2594-2602 |
| Tab CARDS | "CARDS" | `onOpenCollection` -> TeardownUI, destroy presenter, `OpenCollection()` | Collection | non-selected only; if callback null it does nothing (:343) | REAL | 296x66 (h < 64? no: 66 OK), label 26 px OK; x 224-520 | Collection Back -> opener/Home (peer tab, no push) | :342-344, DeckShellKit.cs:26,168, HP:2605-2611 |
| Tab LINEUP (code name Formation) | "LINEUP" | `ShowFormationTab` | in-place embedded 3x3 preview board | selected state is non-interactive (`btn.interactable=!selected` DeckShellKit.cs:203) | REAL | 296x66 at x 532-828 OK | Back (above) goes to opener/Home, NOT to DECK tab | :382, :344, DeckShellKit.cs:27,170 |
| Tab DECK | "DECK" | `ShowCollectionTab` (null when already selected) | in-place | non-interactive when selected | REAL | 296x66 at x 840-1136, clear of wallet strip x 1148 | n/a | :364, :345, DeckShellKit.cs:28,173 |
| Owned card tile (grid) | card art (no text label) | `AddCardToDeck(card)` :916 | adds to draft | `interactable = CanAddCard` (deck full or already in deck -> greyed) :917 | REAL | 176x264 tile :665,1242 OK | stays | :910-918, :961 |
| Deck card tile (right panel) | card art | `RemoveCardFromDeck(index)` :940 | removes from draft | always | REAL | compact 136x204 :1187 OK | stays | :937-941, :973 |
| Empty deck slot | slot number 1..N, 28 px | none (non-raycast) | n/a | shown for unfilled slots | REAL | n/a | n/a | :944-957 |
| AUTO-FILL BY STATS | "AUTO-FILL BY STATS" (this is the only "auto" action; it fills the DECK, there is no auto-FORMATION) | `ApplyRecommendedDeck` :982 | replaces draft with top ATK+HP, cheap first (take N) | `interactable = ownedCollectionCards.Count>0` :1052 | REAL | rail 800x72; button = 0.485w x 0.92h = ~388x66 OK; label best-fit min 14 (:1394-1396 `resizeTextMinSize=14`) may fall under 22 px for long text (NOT VERIFIABLE without render) | stays | :881-883, :1394 |
| CONFIRM / SAVE DECK | "CONFIRM / SAVE DECK" | `ConfirmDeck` :998 | writes `profile.activeDeckCardIds`, `SaveManager.Save()`, refreshes status; does NOT leave screen | `interactable = CanConfirmDeck()` = owns cards AND count == limit AND unique owned :1050, :1060-1075 | REAL | ~388x66 OK; same best-fit caveat | stays | :888-890, :998-1018 |
| Empty owned list | "No owned cards available." 26 px | none | n/a | enabled only when 0 cards :898 | REAL | OK | n/a | :684-685,:898 |
| Empty deck | "No cards in the deck yet. Tap an owned card to add it." 22 px | none | n/a | when deck empty :925 | REAL | OK | n/a | :746-747 |
| Status line | dynamic: "Add N more cards (x/y)" / "Deck complete - tap Confirm..." / "Deck confirmed and ready..." | none | n/a | text only | REAL | 22 px; box (1072,896,800x50) overlaps RecommendedRule text box (1096,932,752x56) by 14 px and rail top (976) by 12 px; non-raycast, so cosmetic overlap only | n/a | :789, :773-790, :1136-1163 |
| LINEUP: lane tile (9: Front/Middle/Back x 3) | none (frame art) | tile onClick: occupied -> select card; empty + selected card -> `DropFormationCard` | place card in lane or message "No room in the X lane" | rarity 5+ occupies 2 slots | REAL | 200x168 OK | stays | :539-562, :564-570 |
| LINEUP: deck tray card (10) | card art | onClick selects `_fpSelected`; also drag (FormationCardDrag) to a tile | selects / places | placed cards dimmed 0.4 alpha :528 | REAL | 120x180 OK (:518) | stays | :510-535, :1432-1470 |
| LINEUP: REMOVE FROM BOARD | "REMOVE FROM BOARD" | lambda `_preview.Remove` + rebuild | removes from preview board | only when selected card is placed :484 | REAL | **360x62: height 62 < 64** | stays | :484, :586-602 |
| LINEUP: save | NONE. Note text states "this session only, never saved" | `FormationSession.Capture` on every rebuild :413 | pre-places next battle | n/a | REAL | note is 22 px | n/a | :419-421 |

Ambient / motion (DeckBuilder): `UITransitionDriver.Begin(true,false)` :268 (screen-in fade; duration forced 0 under ReduceMotion, UITransitions.cs:12,55,64). `ScreenMotion.Attach(WarmDust)` :269 (ambient particle driver; skipped entirely when `MotionPolicy.ReduceMotion`, ShineSweepDriver.cs:100-103). No direct `MotionPolicy.ReduceMotion` reference in DeckBuilderPresenter.cs (grep: none). Drag ghost (FormationCardDrag) is pointer-driven, not time animation; ReduceMotion hook: none.

## 2. Collection / CARDS (CollectionPresenter.cs)

Init `Initialize(onBackToHome, onOpenDeckBuilder, onOpenFormation)` :76. Auto-selects first filtered card so detail + EVOLVE panels are never empty :86. Canvas 1920x1080 :96-103.

| Element | Label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" (name BackButton) | `_onBackToHomeAction` (HP: Save, destroy, LeaveToOpenerOrHome) | opener (Shop after pack open) or Home | always | REAL | 160x96 OK | Shop (if from Pack Open) else Home | :478, HP:2625-2631 |
| Tab CARDS | "CARDS" | null (selected, `interactable=false`) | n/a | state accent | REAL | 296x66 | n/a | :167-172, DeckShellKit.cs:203 |
| Tab LINEUP | "LINEUP" (DeckShellKit label; code/comments say FORMATION) | `_onOpenFormationAction` -> destroy Collection, `OpenDeckBuilder(startOnFormation:true)` | DeckBuilder LINEUP tab | callback may be null (then no-op :171) | REAL | 296x66 | DeckBuilder Back -> opener/Home | :171, HP:2640-2647 |
| Tab DECK (button name OpenDeckBuilderButton, label overwritten "DECK" 28 px) | "DECK" | `_onOpenDeckBuilderAction` | DeckBuilder DECK tab | always | REAL | placed on CollectionSlot 296x66 (:482 creates 420x80 then re-rects) OK | DeckBuilder Back -> opener/Home | :480-499, HP:2635-2641 |
| Search field | placeholder (InputField) | `onValueChanged` -> `ApplySearchFilterSortAndRender` | filters name / id / archetype | always | REAL | 380x56: **height 56 < 64** | n/a | :265-267, :1315, :587-600 |
| Sort button | "Sort: Default" / "Sort: Name A-Z" / "Sort: Rarity" | `CycleSortMode` :1509 | cycles 3 modes, re-render | always | REAL | 170x56: **height 56 < 64** | n/a | :1485-1506, :1523-1531 |
| State chips x4 | "All" / "In deck" / "Can evolve" / "New" (22 px) | set `_stateFilter`, re-render | filter | always (empty result -> empty state) | REAL | h 48 (call :312 `BuildStateChips(...,598f,48f)`; widths 90/150/192/100): **48 < 64** | n/a | :801-826 |
| Type (class) chips: All + one per CardClass | class names (22 px) | set `_classFilter`, re-render | filter; strip scrolls horizontally | always | REAL | chip 48 high (:1450): **48 < 64**; strip 598x56 | n/a | :1396-1469 |
| Card tile (grid) | art + (3-4 cols) state/type label lines; 5-6 cols labels dropped, "in deck" diamond only | `ShowDetail(card)` | detail column + EVOLVE panel | always | REAL | 3 cols ~185x277; 6 cols ~88x132 (ColumnsFor :741-756, GridViewW 580). width >= 64 OK | n/a | :646, :687-735, :741 |
| Empty grid | "no owned" or "no match" copy via UIEmptyState (Waiting kind, no button) | none | n/a | when `_filteredCards` empty | REAL | n/a | n/a (dead end by design: no clear-filter button, :652-662 comment) | :666-684 |
| Evolve | `Evolve (Ng [+ N Sacrifice] [+ Permit])` or `Evolve (Ng (was Mg))` or `Evolve (max step)` | `AttemptEvolve` :1205 -> `CollectionEvolutionService.TryEvolve` immediately | step +1 in place; status text "Evolved to step N (-G Gold)." | `interactable = ev.CanEvolve`; disabled = grey plate; reason printed in status line (`ev.Reason`) :1057. Whole panel absent if `!profile.UsesCollectionV1` or no record :1031 | REAL | 374x80 OK, 22 px | stays | :1044-1057, :1123-1143, :1205-1228 |
| Burn -> XP ("Training") | "Burn -> XP" | `AttemptBurn(TrainingXp)` | burns 1 spare copy, adds training XP | only if `CopyCount >= 2` :1061 | REAL | 292x56: **56 < 64** | stays | :1065-1068, :1183 |
| Burn -> Sacrifice | "Burn -> Sacrifice" | `AttemptBurn(GenericSacrifice)` | +Sacrifice Credit | CopyCount >= 2 | REAL | 292x56 **<64** | stays | :1089 |
| Burn -> Forge | "Burn -> Forge" | `AttemptBurn(ForgeCredit)` | +Forge credit | CopyCount >= 2 | REAL | 292x56 **<64** | stays | :1091 |
| Burn -> Dust | "Burn -> Dust" | `AttemptBurn(Dust)` | +Dust | CopyCount >= 2 | REAL | 292x56 **<64** | stays | :1093 |
| Permits pill | "Permits n/cap" | none (display) | n/a | always | REAL | 52-520 x 988-1044 OK | n/a | :218-221 |
| Wallet strip | Gold / Gems / Stamina / Materials | none (MetagameWalletStrip.Mount) | n/a | always | REAL | not re-measured here | n/a | :214 |

### Evolution flow, exactly as coded

- Information disclosure is ONE static text block in the right panel `_evolutionInfoText` (not a sheet, not a dialog). Lines: `EVOLUTION` header 28 px, `Step n / max`, **`Steps 1–2: look only. Step 3: battle enhancement, disclosed before the spend.`** (:953), then `Requires:` with HAVE/NEED rows `Copies`, `Gold`, `Sacrifice Credit` (only if needed), `Evolution Permit` (only if needed) (:955-961), then `Next form: ATK / HP / skill changes are not defined by the current evolution rules yet.` (:962), or `Max step reached.` (:964). If no record: `Copies: n` only (:967-969).
- HAVE/NEED row format (`ReqLine` :997-1002): green check + `HAVE n / NEED m` when met, red cross when short.
- The old three-line disclosure "Step 1 look only / Step 2 look only / Step 3 battle enhancement" no longer exists as three lines; it is the single sentence at :953.
- NO confirm sheet exists. The Evolve button calls `AttemptEvolve` directly (:1044 -> :1205); the money (gold, copies, sacrifice, permit) is spent on one tap. The sentence "disclosed before the spend" at :953 refers only to the always-visible info block; there is no step-3-specific disclosure or confirm. (Grep for "Step 3" / "battle enhancement" across Assets/Scripts finds only :953.)
- Enabled rule: `CollectionEvolutionPreview.Evaluate(...).CanEvolve` (DeckFormationLogic.cs:133-166). Reasons in priority order: fully evolved (:148), needs spare copy (:156), needs gold (:158), needs Sacrifice Credits (:160), needs Evolution Permit (:162). The same service re-checks at tap time; on rejection the status line shows `EvolutionShortage` / `EvolveUnavailable` and sets `_lastEvolveWasShortage` (retry icon cell) :1207-1215.
- Evolve button state art: `evolveActionCell` computed :1038 but only the plate tint is applied (disabled grey :1052-1055); the CC10 state-icon sprite is not passed to the Evolve button (no `stateIcon` arg at :1044). Only the Burn->XP button takes a CC10 icon (:1065-1068). NOT a bug, but the cell value `evolveActionCell` is unused.
- Text-fit risk: `_evolutionInfoText` box is 616x196 (:421 area, placed :PlaceLocal 36,324) with `verticalOverflow=Truncate`. Max content (header + step + 2-line disclosure + Requires + up to 4 rows + 2-3 line "Next form") is roughly 11-12 lines at 22 px (~26 px/line) = ~290 px vs 196 px box. Likely truncation at steps 1-2 for rarer cards (NOT VERIFIABLE without a render).

### Pack-open entry from Collection
Collection has NO pack-open control. Pack Open is a Shop-owned overlay; its OPEN COLLECTION button is the only pack-to-Collection route (section 4).

### Motion (Collection)
| Hook | What it does | file:line |
|---|---|---|
| `UITransitionDriver.Begin(true,false)` | screen-in fade/slide, 0 ms under ReduceMotion | :95, UITransitions.cs:12,55-64 |
| `ScreenMotion.Attach(WarmDust)` | ambient dust; called on EVERY `ApplySearchFilterSortAndRender` (each chip/search/sort tap), idempotent (checks existing driver, ShineSweepDriver.cs:103); skipped under ReduceMotion | :615 |
| `ShineSweepDriver.AttachToMatching` | shine sweep on `OwnedCard_*`, `CurrencyPillGroup`, `Reward*`, `StateChip_*`; early return under ReduceMotion | :616, ShineSweepDriver.cs:20,30,60 |
| `MotionPolicy.ReduceMotion` -> `Cc10ArtSuffix()` | picks "ReducedMotion" vs "Normal" atlas for CC10 Training action/XP icons | :1102, :1067,:1073 |
| `InteractionStateController` on detail buttons | per-button state tween (Tier2Section) | :1163, :498 |
No hit/press tween is gated separately inside CollectionPresenter. Evolve success has no animation hook (text-only status, :1223).

## 3. Avatar and Spell Loadout

### Avatar (AvatarPresenter.cs)
Init `Initialize(onBackToHome, onOpenEmpire(obsolete, ignored :44), onOpenSpellLoadout)` :45. Calls `PlayerSettingsService.ApplyFromProfile` (ReduceMotion/audio) :71. Exit goes through `NavigateAway` with `PresentationTransitionRunner.AnimateOutAndComplete` (:712-727); `_exitRequested` guards double-tap.

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" (Btn_Back) | `NavigateAway(_onBackToHome)` | Empire (if Avatar opened from Empire) else Home | always | REAL | 160x96 OK | Home or Empire | :140, HP:1291-1306 |
| Title | "AVATAR" 32 px | none | n/a | text | REAL | OK | n/a | :142 |
| SPELL LOADOUT button (CR-72) | "SPELL LOADOUT" (22 px bold, best-fit 16..22 :293) | `NavigateAway(_onOpenSpellLoadout)` -> HP destroy Avatar, `OpenSpellLoadoutPicker(returnToAvatar:true)` | Spell Loadout picker | built only when callback non-null (always, from Home) :274; plate sprite `Avatar_ManageButton_Empty` else nav tile | REAL | kit rect (1032,919)-(1701,1034) = 669x115, inside safe area; best-fit min 16 px **may go below 22 px** (NOT VERIFIABLE) | Avatar (Back from picker -> OpenAvatar) | :274-297, HP:1313-1318 |
| Deck strip / synergy / lane boosts / level bar | text + icons | none (display); spell icons read from `SpellLoadoutPickerPresenter.SpellIcon` :381 | n/a | display only | REAL | n/a | n/a | :368-440 |
| Story well (`AvatarStoryWell`) | `AvatarStoryCopy.Resolve(state, ReduceMotion)` | none; `SetStoryState` copy only | n/a | Ready if portrait bound else Unavailable; "No story feed exists" :692 | REAL | no tap target | n/a | :611-707 |

Findings: no `AvatarStory` presenter exists (grep: only AvatarPresenter.cs). The "story" is a display well, not navigation. Comment at :285 calls the loadout plate a "STORY plate"; label is SPELL LOADOUT. Motion: `PresentationTransitionRunner` (in/out), ReduceMotion read for story copy `AvatarStoryCopy.Resolve(state, MotionPolicy.ReduceMotion)` :706 and via `PlayerSettingsService`; no other animation.

### Spell Loadout picker (SpellLoadoutPickerPresenter.cs)
Init `Initialize(onBack)` :41. Back via `OpenSpellLoadoutPicker` closure: returns to Avatar when `returnToAvatar` (HP:2236-2241), else shows Home (no opener pop, HP:2242-2243), but the non-Avatar path has only a test caller.

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" | TeardownUI + `_onBack` | Avatar (unsaved selection silently discarded; no prompt) | always | REAL | 160x96 OK | Avatar | :271-275 |
| Title | "Spell Loadout (N Slots · Ln)" 40 px | none | n/a | text | REAL | OK | n/a | :281 |
| Slot cells x N (N = required slots by avatar level, up to 6) | "Slot k\nChoose a spell" or spell name (22 px) | `SelectSlot(i)` :603 | selects slot, status "Slot k selected..." | N from `_requiredSlots` | REAL | 234x300 OK | stays | :295-340 |
| Spell card (library, by effect type) | spell name 22 px; locked ones show unlock requirement bar 22 px | `SelectSpell(id)` :614 | owned: equip into selected slot / unequip if already equipped; one per effect type auto-evicts same-effect spell in another slot; locked: shows requirement, no equip | locked = greyed but still tappable (shows requirement) | REAL | 168x220 OK (:453) | stays | :534-582, :614-656 |
| CONFIRM LOADOUT | "CONFIRM LOADOUT" 32 px | `ConfirmSelection` :670 | `SpellLoadoutSelection.TryApply`; `SaveManager.Save()` on Applied; does NOT leave the screen | always tappable; shows "Pick exactly N spells..." if count wrong; no `interactable` gating | REAL | bar (1292,930)-(1872,1032) = 580x102 OK | stays (player must tap Back) | :584-600, :670-691 |
Motion: `PresentationTransitionRunner` added at :74-76 area (in-transition); no explicit ReduceMotion read in this file (grep none).

## 4. Pack Open overlay, Purchase Success, Permit, Age, Bazaar

### PackOpenOverlayPresenter.cs (modal inside Shop canvas)
`Show(shopCanvasRoot, result, onDismiss, onOpenCollection, ownershipProfile)` :26. Panel 920x760 modal :46-54. Dim blocks everything beneath (`ScreenInputGuard.ApplyRaycastOwnership` :207).

| Element | Label | Handler | Destination | Enabled / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| CONTINUE | "CONTINUE" | Dismiss overlay + `onDismiss` (Shop `RefreshResourceDisplay`); sets Shop status "next step" copy on success | back to Shop (pack grid) | **`interactable=false` until all cards revealed** :109; re-enabled in `onAllRevealed` :183 | REAL | geometry from `PackOpenGeometry.PrimaryAction` (halved when two buttons) :168-172; 360x64 base; actual rect from PackOpenGeometry.cs (NOT VERIFIABLE here) | Shop | :96-110 |
| OPEN COLLECTION | "OPEN COLLECTION" | Dismiss, then Shop callback: TeardownUI Shop, `PushOpener(OpenShop)`, `OpenCollection()` | Collection | only if `result.Success && onOpenCollection != null` :95; disabled until reveal complete :133 | REAL | 320x64 base | Collection Back -> Shop (pushed opener, HP:2674-2678) | :121-135, ShopPresenter.cs:1597-1603 |
| SKIP | "SKIP" | `runner.Skip()` | jumps to final reveal state | visible during reveal, hidden when done :186; auto-skipped under ReduceMotion (PackOpenRevealRunner.cs:148-152) | REAL | 200x64 at geo.CloseBack | stays | :152-159 |
| Tap-to-advance layer | invisible, 90% x 58% of panel | `runner.RequestRevealNext` | reveals next card | hidden when all revealed :185 | REAL | large | stays | :546-563 |
Notes: failed result (title "PACK NOT OPENED" :59) still goes through the same Continue-disabled-until-revealed gate; with zero draws `onAllRevealed` fires from the runner (ReduceMotion path calls `Skip()` at once; non-ReduceMotion path NOT VERIFIABLE). No Escape/outside-tap dismiss.
Fonts in `CreateDrawTile`: Meta 14 px (:454), Ownership 14 (:468), pity Tag 12 (:482), progress text 18 (:84). `PackOpenKitView.Bind` (:204) restyles progress to 22 (PackOpenKitView.cs:96) and sets ownership/tag tags to 22 (:216-219), so on the kit path they meet 22; the fallback (no kit) path stays under 22 (NOT VERIFIABLE which is live).
Motion: `RewardEffectDriver.OnPackOpen/OnCardReveal` (:37-39, :191); chest wobble/burst coroutine in PackOpenRevealRunner (skipped, static frame, under `MotionPolicy.ReduceMotion` PackOpenRevealRunner.cs:148; chest left visible static :188 in ReduceMotion).

### PurchaseSuccessRevealPresenter.cs
Toast 760x84 at bottom center y 112, `blocksRaycasts=false`, `interactable=false` :24-39. NO buttons. Auto-dismissed by `PresentationRevealRunner` (lifecycle NOT VERIFIABLE here). Called only for non-pack purchases (ShopPresenter.cs:1624). Headline "PURCHASE CONFIRMED" role Body, item role Caption (22 px, UISharedFoundation.cs:30). REAL. Back: n/a (toast). Motion: PresentationRevealRunner.

### PermitWeekKeyPresenter.cs (screen title "EXPEDITION PERMIT", not "PERMIT WEEK KEY")
UNREACHABLE in production (see GAPS). If opened:

| Element | Label | Handler | Destination | Enabled | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" | TeardownUI + `_onBack` -> HP LeaveToOpenerOrHome | opener/Home | always | REAL (gateway differs) | OK | opener/Home | :102-106, HP:2223-2227 |
| REFRESH STATUS | "REFRESH STATUS" | `RefreshStatusAsync` | gateway `GetStatusAsync` | busy-guarded (:183) | gateway = `DemoPermitWeekKeyGateway` under MOD_DEMO_DATA, else `UnityCloudCodePermitWeekKeyGateway` (:48-53); real build also returns `NETWORK_DISABLED` when `ReleaseFlags.SocialAndNetworkEnabled` false (PermitWeekKeyGateway.cs:58) | 0.43 x 0.18 of panel (~627x132) OK | stays | :150-151 |
| CLAIM WEEKLY | "CLAIM WEEKLY" | `ClaimWeeklyAsync` | gateway `ClaimWeeklyAsync` | dimmed + disabled once claimed (`SetClaimedState` :174) | same | OK | stays | :152-154 |
| Status line | "Ready." etc. | none | n/a | text | REAL | right edge 0.98*1920 = 1882 > 1872: **10 px outside safe area** (right-aligned caption 22 px) | n/a | :112-114 |

### AgeScreenPresenter.cs
Shown from StartupSoftLanding Continue when `AgeGate.RequiresAgeScreen && !HasAnswered` (real builds only; MOD_DEMO_DATA returns false, AgeGate.cs:19-24). Sort order 150.

| Element | Label | Handler | Destination | Enabled | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Month field | "Month" label, digits only, 2 chars | `onValueChanged -> Refresh` | n/a | always | REAL | 240x70 OK | none | :41,:44 |
| Year field | "Year", 4 chars | `Refresh` | n/a | always | REAL | 320x70 OK | none | :42,:45 |
| CONTINUE | "CONTINUE" 30 px | `Submit` :118 -> `AgeGate.TryAnswer`, destroy screen, `ContinueToHome` | Home | `interactable` only when plausible date (`TryRead` / `Refresh` :104-113) | REAL | 500x90 OK | none (no Back, intentional neutral gate) | :48-58 |
| Error text | ErrorCopy | none | n/a | when both filled and implausible :112 | REAL | 24 px | n/a | :46 |
Under-minimum-age answers still proceed to Home (`Under` is stored only; features gated via `AgeGate.SocialAllowed`, AgeGate.cs:31).

### BazaarPresenter.cs
`Initialize` :47. Release build: `ReleaseFlags.SocialAndNetworkEnabled` false unless `Resources/Config/release_flags.json` has `social_network:true` (ReleaseFlags.cs:19-28; that file does NOT exist in `Assets/Resources/Config`, listing: empire_*.json, settings_links.json). Then both `OpenBazaar` (HP:2166) and `Initialize` (:49) bail out (Initialize invokes onBack at once).

| Element | Label | Handler | Destination | Enabled | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | "< BACK" | TeardownUI + `_onBack` | Shop (pushed opener) or Home | always | REAL (but unreachable) | OK | opener | :176-180 |
| Tabs x4 | "BROWSE" / "SELL" / "MY LISTINGS" / "WALLET" 26 px | `SelectTab(i)` | in-place | always | REAL | 232x64 = 64 OK | n/a | :192-222 |
| Listing wells (6) | listing name/price | `SelectListingWell` | detail panel | filled by `RefreshBrowseAsync` | gateway Demo vs UnityCloudCode (:51-55) | frame ~377x318 OK | n/a | :381-440,:596 |
| Primary action | BUY (tab 0) / hidden (tab 1) / CANCEL (tab 2) / hidden (tab 3) | `RunPrimaryActionAsync` | BuyItemAsync / CancelListingAsync | tab 0: only if the server listing has card identity (`HasServerCardIdentity`) :500; tab 2: no listings ever loaded (no My-Listings fetch; `SelectListingWell` on tab 2 -> "No listing here.") :610-615 | gateway-dependent | 374x80 OK | stays | :442-512, :527-558, :688-711 |
| SELL tab | "Sell - not available yet." | none (action hidden) | n/a | n/a | REAL | n/a | n/a | :529-531, :576 |

## GAPS

1. Evolve has NO confirm sheet. One tap spends gold + copies + sacrifice credit + permit (`AttemptEvolve` :1205, wired :1044). The Step-3 "battle enhancement" is not specially disclosed or confirmed; only the always-on sentence at CollectionPresenter.cs:953. The sentence "disclosed before the spend" is therefore unsupported by a gate. Same for all four Burn buttons (:1065-1093): irreversible one-tap, no confirm, no check against the copy being in the active deck in this file (service behaviour NOT VERIFIABLE).
2. PermitWeekKeyPresenter ("EXPEDITION PERMIT") is UNREACHABLE: `OpenPermitClaimEntry` (HP:2138) has no callers; Quests passes null for `onOpenPermit` (HP:2323, comment MS-60) so `Btn_Permit` is never built (DailyLoginQuestsPresenter.cs:54); Shop passes no `onOpenPermit` (HP:2687) and never invokes it (ShopPresenter.cs:60,108 only assign). Permit claiming is the Shop SUPPLIES in-place `Btn_PermitClaim` (ShopPresenter.cs:782-792). The old audit's "PERMIT button" row and title "PERMIT WEEK KEY" are stale. Also a DUPLICATE claim path in code (Shop in-place claim vs this screen), the latter dead.
3. BazaarPresenter is UNREACHABLE in a real build: Shop has no Bazaar tab (ShopPresenter.cs:461, MS-50; `onOpenBazaarAction` is assigned :107 but never invoked; `_kitTabBazaar` field :Kit.cs:14 never given a handler); HP `OpenBazaar` is gated by `SocialAndNetworkEnabled` (HP:2166), false in release without `release_flags.json` (absent). Only HP:2685 (Shop callback that Shop never calls) and tests reach it. If it were reached: Sell tab is hidden/"not available yet", My Listings CANCEL can never get a selection (no data load), BUY needs server card identity.
4. SpellLoadoutPicker has exactly one production entry: Avatar SPELL LOADOUT. `OpenSpellLoadoutPickerForTests` (HP:2152) is the only other caller; its Back (HP:2242-2243) just re-shows Home without `LeaveToOpenerOrHome` (inconsistent, test-only path).
5. Spell Loadout CONFIRM stays on screen after a successful save; player must tap Back (no auto-return). Back with an unconfirmed selection discards silently (SpellLoadoutPickerPresenter.cs:271-275). Same pattern in Deck Builder: Back with an unconfirmed draft deck discards silently (:871-875; HP:2594-2602 only saves the profile, which does not include the draft). No "unsaved changes" prompt in either.
6. Deck Builder LINEUP tab Back goes to opener/Home, not to the DECK tab (one level up; tab switching is not a stack entry). Lineup is "session only, never saved" (DeckBuilderPresenter.cs:420) and there is NO auto-formation action; AUTO-FILL BY STATS fills the deck only. The LINEUP board has no button to start or apply to a battle.
7. Two routes to the same place: Collection DECK tab and (none other) -> DeckBuilder is single; DeckBuilder CARDS tab and Pack Open OPEN COLLECTION both -> Collection (different back stacks: the pack route pushes Shop, the tab route does not). Collection LINEUP tab and DeckBuilder LINEUP tab both reach the same board. Not true duplicates, but Back differs by route.
8. Tap-target and text sizes under limits (code-derived): Collection Burn buttons 292x56 (:1067,1089-1093); Collection search 380x56 (:265), sort 170x56 (:269); State chips 48 high (:312); Type chips 48 high (:1450); DeckBuilder REMOVE FROM BOARD 360x62 (:484). Best-fit minimum text below 22 px: DeckBuilder rail buttons min 14 (:1394), RecommendedRule min 16 (:786), Avatar loadout label min 16 (:293). Pack Open fallback tile text 12/14/18 px (PackOpenOverlayPresenter.cs:84,454,468,482) unless PackOpenKitView restyles. Permit status line right edge 1882 > 1872 (PermitWeekKeyPresenter.cs:112-114, unreachable screen).
9. Deck Builder text boxes overlap: DeckStatus (1072,896,800x50) vs RecommendedRule (1096,932,752x56) vs ActionRail top at y 976 (DeckBuilderPresenter.cs:789,786,866). All non-raycast; visual overlap only.
10. Collection evolution info box likely truncates (616x196, Truncate) for cards at steps 1-2 with Sacrifice/Permit rows plus the long "Next form..." line (:953-962). NOT VERIFIABLE without a render. The "Next form: ... not defined by the current evolution rules yet" string (:962) is a player-facing placeholder admission.
11. Whole EVOLVE/BURN panel is absent when `!profile.UsesCollectionV1` or the card has no progression record (:1031-1034): the Collection then shows card details with no action buttons and no explanation (dead end for legacy-schema profiles; whether such profiles still occur NOT VERIFIABLE).
12. Burn buttons only appear with `CopyCount >= 2` (:1061); with 1 copy there is no hint that burning exists. Evolve requires a spare copy too (DeckFormationLogic.cs:156), so burn can undercut a pending evolve with no warning.
13. `evolveActionCell` (:1038) is computed but unused for the Evolve button (no icon passed :1044); only Burn->XP receives a CC10 state icon.
14. Pack Open: CONTINUE and OPEN COLLECTION are disabled until all reveals finish; SKIP / tap-advance are the only way forward. If a reveal ever stalls (coroutine fault) there is no Back/Escape (PackOpenOverlayPresenter.cs:109,133, modal dim eats input :207). Recoverable only via Skip. Failed pack result path uses the same gate.
15. Avatar: no navigation from the story well or deck strip; "AvatarStory" has no presenter (only AvatarStoryCopy / state enum inside AvatarPresenter.cs). Comment at AvatarPresenter.cs:285 ("STORY plate") conflicts with the SPELL LOADOUT label.
16. Age screen has no Back and no skip by design; an under-minimum answer still proceeds to Home (AgeGate.cs:49-50). Not a bug, but there is no way to correct a mis-entered age afterwards in this file (stored once, "a later call does not overwrite it", AgeGate.cs:42).
17. MOD_DEMO_DATA differences within scope: AgeScreen skipped in demo (AgeGate.cs:19-24); Permit/Bazaar swap gateways to Demo* and tag the screen with DemoDataTag (PermitWeekKeyPresenter.cs:48-58, BazaarPresenter.cs:51-59); `ReleaseFlags` is forced true in demo and editor. DeckBuilder, Collection, Avatar, SpellLoadoutPicker, PackOpen, PurchaseSuccess have no demo branch.


<!-- ===== PART D ===== -->
# NAV v4 - D: EMPIRE audit (read-only, regenerated from CURRENT code)

Repo: C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity, HEAD 263f2788. Paths are under Assets/Scripts/UI unless noted.
Abbrev: EP = EmpirePresenter.cs, LV = EmpireLivingSceneView.cs, BD = EmpireBuildingDetailPresenter.cs, BM = EmpireBuildMode.cs, GH = GuildHallEntryPresenter.cs, HP = HomePagePresenter.cs.
Build keys: REAL = player build (no MOD_DEMO_DATA). DEMO = `#if MOD_DEMO_DATA` only (define set at Assets/Editor/WhWindowsPlayerBuild.cs:170 for the Windows demo build; where else it is defined is NOT VERIFIABLE).
Release gate: `ReleaseFlags.SocialAndNetworkEnabled` (Assets/Scripts/Metagame/ReleaseFlags.cs:19-33) is TRUE in editor/DEMO; in a plain player build it reads Resources/Config/release_flags, which does NOT exist in Assets/Resources/Config (ls) -> FALSE. So "REAL" below = flag false unless I say "flag on".
Safe area (48,32)-(1872,1048); text >= 22; tap >= 64.

## 0. How Empire is entered / left (context)
| Route | From | Code | Back lands on |
|---|---|---|---|
| EMPIRE pillar tile | Home | HP:941 `() => OpenEmpire()` -> HP:1242-1282 | Home (HP:1265-1269) |
| Gate-blocked Campaign launch | Campaign | HP:2384 `OpenEmpire(returnToCampaignOnBack:true)` | Campaign map (HP:1254-1261) |
| OPEN EMPIRE | Avatar | HP:1308-1313 (`returnToAvatarOnBack` or plain) | that Avatar (HP:1262-1269) |
| Home World Map pillar | Home | HP:957-969 -> `EP.OpenWorldMapReturningTo` EP:1530 (flag-gated HP:957) | Home (Empire shell torn down, HP:966) |
| Empire AVATAR button | Empire | EP:366-370 -> HP:1276-1282 | Avatar -> Back returns to Empire (HP:1296-1300 `returnToEmpireOnBack`) |

## 1. EmpirePresenter - HUD / header (both living-scene and fallback)
| Element | Label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | UiBackButton (label NOT VERIFIED here; name `Btn_Back`) | `HandleBackToHome` (exit fade then TeardownUI + `_onBackToHome`) | Home / Campaign / Avatar per section 0 | always; instant (no fade) in EditMode or if no CanvasGroup | REAL | 160x96 at (48,32) (UiBackButton.cs:12-15) OK | n/a | EP:320, 256-273 |
| AVATAR | "AVATAR" 28px Cinzel | lambda: TeardownUI then `_onOpenAvatar` | Avatar screen | hidden when `Initialize(onBack)` overload used (no avatar callback); Home always passes one (HP:1276) | REAL | **140x56 -> height 56 < 64 tap**; x 830..970; text 28 OK | Avatar Back returns to Empire (HP:1296-1300) | EP:352-385 (size EP:376) |
| Title "EMPIRE" | text only | none | none | - | REAL | 32px | - | EP:322-331 |
| Avatar summary (D112 header, e.g. "Avatar L1 ...") | text only | none (not a button) | none | "Avatar unavailable" when profile null | REAL | 22px | - | EP:333-350, 1105-1117 |
| Gold pill / Materials pill | numbers + kit icons | none (non-interactive; CreateResourcePill 52 high, no Button) | none | refreshed by RefreshLiving | REAL | 52 high, display only; strip 592x64 right-aligned (-48) | - | EP:389-416, 164-165 |
| Header bar | transparent in living mode | none | none | header Image forced clear when living scene built | REAL | 144 high | - | EP:228-229, 302-317 |
| DEBUG | "DEBUG" 22px | `_living.ToggleDebug()` (roads/nodes/polygons overlay) | none | MOD_DEMO_DATA only | **DEMO only** | **150x44 (<64); spans y~1018..1062, bottom 1062 > 1048 safe edge** | - | EP:121-129 (rect EP:124), LV:620-632 |

Note: there are NO EXPEDITION / Memory / Circuit / War Room / World Map / Frontier chips on the living Empire. See section 6.

## 2. EmpireLivingSceneView - the living scene (used when scene art + paths exist)
Entry gate `EmpireLivingSceneView.Available()` = SceneResource `UI/Empire/Living/EmpireScene_1920x1080` AND `Config/empire_paths` both load (LV:131, EP:224). Otherwise fallback (section 5).
| Element | Visible label | Handler | Destination / effect | Enabled / hidden | Build | Size / safe-area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Pan | drag on empty ground | HandleInput: press only if `!OverUi()`, pan after 12 px move | camera pan, clamped to scene | disabled while pinch or build-ghost drag | REAL | n/a | n/a | LV:765-802, 813-819 |
| Zoom | mouse wheel / 2-finger pinch | ZoomAbout | scale 1.2x..2x (MinZoom/MaxZoom) | wheel ignored over UI | REAL | no +/- buttons in living mode | n/a | LV:21, 768-779, 804-811 |
| Reset view | icon only (ring+dot, no text) `Btn_ResetView` | `ResetView(true)` | glide to Castle/Gate area at DefaultZoom 1.5 (comment at LV:887 still says 1.8: stale) | always; glide snaps under Reduced Motion | REAL | 64x64 at (-56,56) bottom-right: x1800..1864,y960..1024 OK | n/a | LV:915-931, 888-902 |
| Building tap (11 kinds) | none (name plate appears after tap) | `Tap` -> `HitBuilding` (point-in-polygon from Config/empire_paths.json TapPolygon) -> glow+ripple, camera `GlideTo(FocusZoom 1.8)`, `OnBuildingTapped` -> `EP.OnLivingBuildingTapped` | detail popup (section 3) for all kinds; **GuildHall -> Guild Hall landing when flag on** | ignored when `_build.Enabled`; keys in paths file: Castle, Barracks, Gate, TrainingGrounds, Storage, Quarry, TreeOfKnowledge, Prison, Academy, Embassy, GuildHall | REAL | polygon sizes NOT VERIFIABLE (JSON not parsed); tap move limit 12 px | popup X returns to Empire | LV:863-872, 850-855; EP:132-137 |
| Name plate | building DisplayName upper-case, 28px (best-fit 22-28) | none (non-raycast) | shown 2.5 s on tap | - | REAL | plate 330x64, counter-scaled to constant screen size | - | LV:581-594, 610-618; EP:134 |
| Badge: upgrade arrow | red arrow icon (no text) | none: Badge root has no Image/Button, icon raycastTarget false | n/a | state UpgradeAvailable | REAL (DEMO shows dummy states, EmpireDemoBuildings) | 52x52, not a target; clamped inside safe area and below header (LV:833-847) | - | EP:181; LV:561-579, 600-608 |
| Badge: hammer + timer | hammer + remaining time, 24px | none | n/a; bubble pulses unless Reduced Motion | state Construction | REAL (DEMO: demo.SecondsLeft, EP:186-188) | label 140x30, 24px OK | - | EP:183-190; LV:448-449 |
| Badge: collect box | collect-box icon | none (collecting is done inside popup `Btn_Claim`) | n/a | state ReadyToCollect | REAL | 52x52 | - | EP:182 |
| Badge: lock | locked cut-out icon | none | n/a | building has ladder and `EmpireUpgradeQuote.Block == CastlePrerequisite` and no other icon | REAL | 52x52 | - | EP:192-193 |
| Badge refresh | - | `TickLiving` every 1 s: `AdvanceIfDue` while Building; on completion `PlayUpgradeComplete` (RewardFx burst + floating "+Lv N") then RefreshLiving | n/a | - | REAL | - | - | EP:139-156; LV:425-443 |
| BUILD / DONE | "BUILD" <-> "DONE" 24px | `SetBuildMode(!Enabled)` | toggles build/move mode; turning off calls `Cancel()` and silently discards any held ghost | always visible | REAL (not MOD_DEMO_DATA gated) | 150x64 at (-136,56): x1634..1784,y960..1024 OK | n/a | LV:386, 295-300; BM:104 |
| CONFIRM | "CONFIRM" 24px | `ConfirmBuild` -> `EmpireBuildMode.Confirm` | writes in-memory store, fires `OnBuildConfirmed` | shown only while a building is held; interactable only if `CanConfirm` | REAL | 210x64 at centre+120 OK | n/a | LV:387, 366, 302; BM:124, 145-152 |
| CANCEL | "CANCEL" 24px | `CancelBuild` | drops ghost, building stays | shown only while a building is held | REAL | 210x64 at centre-120 OK | n/a | LV:388, 367, 303 |
| Reason text | e.g. "Another building is there" 26px | none | red feedback above buttons | only for invalid ghost | REAL | 760x40, y 130 above bottom | - | LV:389-394; EmpireBuildModeLayer.cs:94-107 |

### 2a. Build / move mode details (CR-101)
| Item | Behaviour | file:line |
|---|---|---|
| Entry | BUILD button only (no gesture/key enters it) | LV:386 |
| Pick up (mouse) | press on a non-fixed building then drag > 12 px | LV:338, 350 |
| Pick up (touch) | hold <= 12 px for 0.45 s (`LongPressSeconds`); a touch drag > 12 px cancels the candidate and pans the camera | LV:61, 349, 351 |
| While held | ghost follows pointer snapped to 64 px cells (grid 30x17, default footprint 2x2, Castle 4x3, Gate 3x2 from Config/empire_grid.json); press elsewhere re-grabs ghost; green/red tint, pulse off under Reduced Motion | LV:336, 341-345, 359; BM:12-16; EmpireBuildModeLayer.cs:92 |
| Keys | Escape: cancel held ghost, else leave build mode. Enter/KeypadEnter: confirm. Only active while build mode is on. No other Escape/Back-key handling found in Assets/Scripts/UI (grep) | LV:331-332 |
| Fixed | Castle and Gate: `IsFixed` -> never picked up; no message shown (the `FixedBuilding` reason is unreachable because BeginMoving is never called for them) | BM:17-19, 109, 134; LV:338 |
| Validity | OutOfGrid / Overlap / OnFixed -> CONFIRM disabled + reason | BM:106-121 |
| What is saved | Only `InMemoryEmpirePlacementStore`, created fresh in every `Build` (resets whenever Empire is rebuilt or left). No PlayerProfile write (TODO at BM:70). Confirm moves tap polygon, badge, plate, work spots and rebuilds walkers; **the painted art does not move** | LV:283, 306-312; BM:61-82 |
| Taps in build mode | A building tap never opens detail (LV:867); Back/AVATAR still work; leaving Empire discards everything | LV:867 |
| BeginPlacing | `EmpireBuildMode.BeginPlacing` has no caller outside BM (grep): "place a new building" is dead code | BM:127 |

### 2b. Ambient / weather / micro-motion layers
| Layer | What | Gate (MotionPolicy.ReduceMotion) | file:line |
|---|---|---|---|
| Walkers (budget 60, 25-30 visible) | road walkers + cart | walker layer off, sim not updated | LV:20, 643, 666-670 |
| Ambient strips (torches max 4, banners, 2 birds, training/quarry strips) | looping sprites | every strip off | LV:254-267, 644 |
| Work stations | fixed worker/guard loops (Config/empire_ambient.json) | layer hidden | LV:467-489 |
| Sky ambient (mist, clouds, dragon fly-by) | EmpireAmbientLayer | `Tick` hides root and returns | LV:169, 658; EmpireAmbientLayer.cs:83-85 |
| Weather (rain, dust, embers), intensity 0..1 | EmpireWeatherLayer | root hidden; no player-facing intensity control (public property only) | LV:170, 447; EmpireMicroMotion.cs:150-156 |
| Tap glow + ripple | PlayTapFx | instant fixed highlight, no ripple | LV:415-422 |
| Upgrade-complete burst + float text | PlayUpgradeComplete | returns early, nothing shown | LV:425-443 |
| Timer bubble pulse | TickMicroMotion | scale held at 1 | LV:448-449 |
| Camera glide | GlideTo | snaps | LV:895-902 |
| Screen fade in/out | ScreenTransitionPresentation | receives ReduceMotion | EP:246-247, 266-267 |
| Debug overlay | roads/nodes/polygons | MOD_DEMO_DATA only | LV:70-72, 620-632 |

## 3. EmpireBuildingDetailPresenter (popup, canvas sortingOrder 40 over Empire)
Opened by `EP.OpenBuildingDetail` (EP:1224-1261): Empire GraphicRaycaster disabled + action lane hidden while open; `TornDown` restores both on any teardown. Kit shell `ES_Upgrade_Shell_StoneGreen` is used for all buildings (BD:172-176): opaque dimmer, **no tap-outside dismiss** (BD:216), X only. Side-sheet at x 1322..1838, y 36..1046 (BD:685-687).
| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe-area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Back / close | UiBackButton `Btn_Return` | `Close` (once; teardown then `_onClose`, which `DestroyImmediate`s the component) | Empire living scene | always | REAL | 160x96 at (48,32) OK | Empire | BD:767, 896-902; EP:1234-1241 |
| UPGRADE | "UPGRADE" 32px + sub line 22px ("Lv a > Lv b", or reason: "CASTLE L{n} FIRST", "NEED GOLD", "EARN MATERIALS", "LATER UPDATE", "BUSY", "MAX") | `OnUpgradePressed`: not startable -> block reason shown in Status, popup stays; startable -> Empire `onV1Upgrade` (`TryStartUpgrade` -> `EmpireConstructionService.TryStart` + `SaveManager.Save`) then `Close()` | Empire (hammer badge appears) | hidden when building has no ladder (GuildHall) (BD:764); dimmed but tappable when blocked (757); `NotYetAvailable` -> interactable=false (758); Castle prerequisite: "needs Castle L.. Upgrade the Castle first." (EmpireUpgradeQuote.cs:178-179, 197) | REAL | 480x100 at (1340,928): y 928..1028 OK | Empire | BD:754-764, 849-894; EP:1161-1193 |
| COLLECT | "COLLECT" + "Level N" | `OnClaimPressed` -> `TryClaimComplete`, Save, `OnStateChanged` (Empire refresh), rebuilds popup in place (stays open, now UPGRADE) | stays in popup | replaces UPGRADE when state ReadyToCollect | REAL | same plate 480x100 | Empire via X | BD:748-755, 818-830 |
| Info panels (CURRENT/NEXT EFFECT, GOLD/MATERIALS COST, REQUIREMENTS, DURATION, STATUS) | 22px labels | none; STATUS ticks each second while building | none | Next hidden without data; Gold hidden at 0 | REAL | 22-28px OK | - | BD:699-745, 835-847 |
| Speed-up / instant finish / cancel build | - | **none exists** (grep "speed", "cancel" in BD and EP: only a comment at EP:1848) | - | - | - | - | - | - |
| Fallback generic shell (only if kit sprite missing): `Btn_Return` (X), `Btn_ViewRequirements` (shows Castle interlock text), `Btn_Upgrade` (invisible hit regions) plus tap-outside dismiss | none | same handlers | same | `UpgradeIsWired` = HasUpgradeLadder | REAL (fallback) | hit sizes in art px, NOT VERIFIABLE vs 64 | Empire | BD:172-178, 216, 511-517, 586 |

Guild Hall entry gating: `OnLivingBuildingTapped` sends GuildHall to `OpenGuildHallEntry` only if `ReleaseFlags.SocialAndNetworkEnabled`, else to the ordinary detail popup (EP:135). `OpenGuildHallEntry` also returns early when the flag is off (EP:1265) and `GH.Initialize` invokes `onBack` immediately when off (GH:22).

## 4. GuildHallEntryPresenter (as reached from Empire; flag on only = editor/DEMO)
Popup canvas sortingOrder 40 with opaque dimmer; Empire stays alive underneath (EP:1275-1282). `Btn_Back` and nav `Btn_Nav_Home` both run TeardownUI + `_onBack`, which destroys the component and rebuilds Empire if needed (GH:224-228, 401; EP:1290-1310).
| Element | Label | Handler | Destination | Conditions | Build | Size note | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Back | UiBackButton | TeardownUI + onBack | Empire | - | flag on | 160x96 OK | Empire | GH:224-228 |
| MANAGEMENT tile | "MANAGEMENT / Manage Guild" | OpenGuildManagement(LastTab) | Guild management | always | flag on | hit 280 wide, caption 26px | Guild Hall | GH:275-276 |
| GUILD RESEARCH tile | "GUILD RESEARCH" | OpenFrontierSection(GuildResearch) | Frontier shell, Guild Research | flag on | flag on | same | Guild Hall (EP:1286-1309) | GH:277-278 |
| RANKINGS tile | "RANKINGS" | OpenFrontierSection(GuildRankings) | Frontier shell | flag on | flag on | same | Guild Hall | GH:287-288 |
| GUILD STORE tile | "GUILD STORE" | OpenGuildStore | in-presenter store (`Btn_StoreBack`) | flag on | flag on | same | Guild Hall | GH:282-283, 663 |
| DONATIONS / EMBASSY HELP tiles | - | OpenTilePanel | demo panel | `data.Demo` only | DEMO only | - | panel CLOSE | GH:279-286, 422-444 |
| Office "i" | - | OpenTilePanel("Info") | info panel | DEMO only | DEMO only | 84x63 hit | panel CLOSE | GH:298-299 |
| Guild chat | chat icon | LeaveThen -> Home `OpenGuildChatDrawerFromGuildHall` | chat drawer | needs HomePagePresenter on the same GameObject (`hasHome`) | flag on | 87x93 at (48,232) OK | back to Guild Hall via `Initialize(caller)` | GH:301-306, 411-420 |
| GUILD EXPEDITION | "GUILD EXPEDITION" 22px | OpenGuildExpedition | full-screen Guild Expedition | flag on | flag on | 270x72 at (48,790) OK | Guild Hall (GH:874-880) | GH:312-317, 866-881 |
| Nav Quests / Events / Mail / More | icons only | LeaveThen to Home destinations | Home hubs | `hasHome` | flag on | hit slots y 944..1048 (bar art drawn to 1074) | Guild Hall | GH:402-408 |

## 5. Fallback path (scene art missing) - REAL code but normally not shown
`BuildUI` else-branch builds `BuildBuildingArtWell` + `BuildConstructionPanel` (EP:231-235, 439-637).
| Element | Handler | Destination | Conditions | Build | file:line |
|---|---|---|---|---|---|
| World markers `WorldMarker_<Kind>` (Castle, Barracks, Gate, Storage, TrainingGrounds, Quarry, Academy, Embassy, TreeOfKnowledge, Prison) | OpenBuildingDetail; **Academy -> Frontier Research when flag on** | popup / Research | - | REAL | EP:1933-1934, 2045-2051 |
| `ActivityMarker_GuildHall` | OpenGuildHallEntry | Guild Hall | skipped when flag off; also `#if !MOD_DEMO_DATA` skip, so never present in a REAL build | DEMO+flag | EP:1936-1944, 1436-1439 |
| `Btn_ZoomIn` / `Btn_ZoomOut` ("+" / minus, 36px), double-tap toggle, wheel, pinch | ZoomBy / ToggleEmpireZoom | world zoom | - | REAL | EP:549, 1330-1358, 1955-1957 |
| CastleRow / BarracksRow / GateRow + `UpgradeXButton` | OpenBuildingDetail / upgrade handlers | inactive holders (`SetActive(false)`) | hidden | REAL | EP:694-701, 2424-2452 |
| `CollectConstructionButton` "COLLECT" | OnCollectConstruction | claim | shown only when ready | REAL | EP:633-634, 727-728, 1195-1216 |
Fallback `Update` runs TickAmbient/UpdateZoom/plate ticks (EP:2365-2376); living mode returns after TickLiving (EP:2367).

## 6. Routes OUT of Empire (current code)
| Destination | Reachable from Empire UI? | How | Back | file:line |
|---|---|---|---|---|
| Home | YES, Back | EP:320 | - | EP:256-273 |
| Avatar | YES, AVATAR | EP:366 | Empire | HP:1276-1282 |
| Campaign (Gate-blocked) | Empire is the DESTINATION; its Back returns to Campaign | HP:2384 | Campaign | HP:1254-1261 |
| Building detail | YES, tap building | EP:132-137 | Empire | section 3 |
| Guild Hall | YES, tap GuildHall, flag on only | EP:135 | Empire | section 4 |
| Frontier / World Map | **NO control on living Empire.** Home's World Map pillar uses `OpenWorldMapReturningTo` (flag on) | HP:957-969; EP:1530-1541 | Home | |
| Research (Cc10 IndividualResearch) | **NO on living Empire** (Academy tap -> plain detail). Only fallback Academy marker and tests call `OpenCc10FrontierOnResearch` | EP:2045-2048 | Empire | EP:741-746 |
| Expedition / Missions (`OpenExpedition` -> `FrontierSectionLauncher.OpenMissions`) | **NO live caller**: only caller is `TryStartUpgrade` NeedMaterials branch (EP:1171-1175), which BD never reaches (BD returns at 866-872 before `_onV1Upgrade`), and the row buttons are inactive. Flag off returns anyway (EP:99) | EP:97-106 | Empire (rebuilt) | |
| Empire Expedition screen (EmpireExpeditionPresenter) | **NO**: `OpenEmpireExpeditionFromHome` (HP:1902) has no caller in UI/*.cs; EP:94-96 says it is retired | - | - | HP:1902 |
| Memory Expedition, Command Circuit, War Room | **NO from Empire** (markers removed, EP:1434-1435). They live in Home's Activities hub | HP:1856-1864 | Activities hub | EP:1449-1461 (dead cases) |

## 7. Unreachable / dead code after the living scene
- `EmpireActivityMarkers` holds ONLY GuildHall (EP:1436-1439) and is only built in the fallback (`BuildEmpireWorldViewport` called only from EP:565). `ActivityRoute` cases Frontier, Expedition, WarRoom, CommandCircuit, MemoryExpedition (EP:1453-1458) and `OpenWarRoomReconstructions`, `OpenSoloCircuit`, `OpenMemoryExpeditionFromEmpire` (EP:1567-1618) have no production callers (only *ForTests).
- Old building markers `CreateEmpireWorldMarker` and plate widgets (EP:2019+), `RefreshWorldPlates`, well texts, `TickAmbient`: fallback only.
- Zoom control `BuildZoomControl`/`UpdateZoom`/`EmpireWorldZoom*` (EP:1330-1429): fallback only (living scene has its own zoom).
- `OpenExpedition` (no live caller); `OpenEmpireExpeditionFromHome` + whole `EmpireExpeditionPresenter` (no caller).
- `EmpireBuildMode.BeginPlacing` (BM:127) never called.
- In a plain player build (flag false) additionally dead/early-return: OpenGuildHallEntry, OpenCc10Frontier*, OpenExpedition, GH.Initialize.

## 8. GAPS
1. **Missions / Materials earning has no route from Empire.** Blocked-upgrade copy says "Materials come from Campaign stage first-clears, Empire Expedition clears and Daily Quests" (EmpireUpgradeQuote.cs:153-154), but the Empire Expedition screen is unreachable (HP:1902 no caller) and `OpenExpedition` is dead (section 6). The UPGRADE sub-label reads "EARN MATERIALS" (EmpireUpgradeQuote.cs:199) yet pressing only shows text (BD:866-872).
2. **Gate-blocked Campaign launch lands on Empire with no explanation.** HP:2375-2379 comment says the Gate row explains what is missing, but Gate rows are now inactive holders (EP:694-701) and nothing opens or highlights the Gate in the living scene. Back does return to Campaign.
3. **Research route lost.** Academy tap in the living scene opens a normal detail popup (EP:132-137); the Research entry (EP:2045-2048) exists only in the fallback.
4. **Guild Hall tap with flag off (REAL build) opens a near-empty detail popup** ("No upgrades: a flat building.", UPGRADE hidden; BD:651, 764): dead end with only X.
5. **Upgrade failure feedback lost in living scene.** `TryStartUpgrade` writes errors through `SetMessage` to `_empireMessageText`, null in living mode (EP:1181-1186, 1218-1222), and the popup has already closed (BD:892).
6. **Build mode is REAL but not persisted.** New in-memory store per view (LV:283): moves vanish on Back/re-enter. The painting does not move, so tap polygon/badge/plate/walkers detach from the painted building (comment LV:305).
7. **Build mode UX gaps:** Castle/Gate pick-up gives no message (BM:109 reason unreachable via LV:338); DONE silently discards a held ghost (BM:104); no way to place new buildings (BeginPlacing dead); Escape/Enter only in build mode; no global Android Back/Escape handler for Empire found (platform back key NOT VERIFIABLE).
8. **AVATAR button 140x56 < 64 px tap** (EP:376). DEBUG button 150x44 and bottom edge ~1062 outside safe area (DEMO only, EP:124).
9. **No tap-outside dismiss on the kit-shell detail popup** (BD:216): only X.
10. **No speed-up, instant-finish or cancel-construction control** anywhere in Empire/detail.
11. **Badges are not tap targets** (no Image/Button on badge root, LV:561-579). Arrow/hammer/lock/box look tappable; a tap works only if it lands inside the building polygon, and a badge clamped to the safe area (LV:833-847) can sit outside its polygon.
12. **Two entries to the same place:** from Guild Hall, `Btn_Back` and `Btn_Nav_Home` both call `_onBack` (GH:224, 401). Avatar<->Empire (OPEN EMPIRE / AVATAR) is mutual by design.
13. **Stale comments:** ResetView doc says 1.8x but DefaultZoom is 1.5 (LV:21 vs 887); EP:94-96 describes an EXPEDITION entry that no longer exists; SoloCircuitPresenter comment cites EmpirePresenter.cs:596.
14. **Dead-code volume (section 7):** the fallback map/plates/zoom/activity code and the retired expedition presenter remain compiled; only `Available()==false` or tests reach them.
15. Under flag-off REAL builds, Empire is a closed island: Home -> Empire -> {Avatar, building popups, build mode, Back}. World Map / Missions / Guild entries are absent by design (CR-71) with no placeholder or explanation.
16. NOT VERIFIABLE: tap-polygon sizes (JSON not parsed), `release_flags` content in shipped builds (file absent in repo), UiBackButton label text, whether MOD_DEMO_DATA is defined in any build other than WhWindowsPlayerBuild.


<!-- ===== PART E ===== -->
# nav_E (V4): Field Operations hub, Frontier shell, Guild Landing / Management / Expedition, other activity screens

Static audit of branch `ms/beta-metagame-surfaces-2026-09-29`, HEAD `263f2788`, worktree `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`. All file:line regenerated from current code (V3 numbers are stale; the Frontier shell went from six tabs to three, the hub got MISSIONS, Management lost its tabs). Nothing run, nothing edited.

Prefixes (all under `Assets/Scripts/`): HP=UI/HomePagePresenter.cs, HAB=UI/HomeArtBoundLayout.cs, FK=UI/FieldOperationsHubKit.cs, BK=UI/UiBackButton.cs, FSL=Frontier/FrontierSectionLauncher.cs, FP=Frontier/Cc10FrontierPresenter.cs, FB=Frontier/Cc10FrontierBoards.cs, FW=Frontier/Cc10FrontierWorldMap.cs, FVM=Frontier/Cc10ViewModels.cs, CG=Frontier/Cc10FrontierGateway.cs, RF=Metagame/ReleaseFlags.cs, GL=UI/GuildHallEntryPresenter.cs, GM=UI/GuildHallManagementPresenter.cs, GE=UI/GuildExpeditionPresenter.cs, GEV=Metagame/GuildExpeditionOpenValues.cs, SC=UI/SoloCircuitPresenter.cs, ME=UI/MemoryExpeditionPresenter.cs, TP=UI/TacticalPuzzlePresenter.cs, EE=UI/EmpireExpeditionPresenter.cs, EP=UI/EmpirePresenter.cs, CSS=UI/CinzelScreenSkin.cs.
Note: for FP only, use the grep line numbers quoted here (the file reads one line shifted in the Read tool after ~line 600; every FP number below is the `grep -n` number).

---------------------------------------------------------------------------------------------------

## 0. GATES: read this first (they decide what a real player can see)

| Gate | Value | file:line |
|---|---|---|
| `ReleaseFlags.SocialAndNetworkEnabled` | `true` if `MOD_DEMO_DATA` or `UNITY_EDITOR`; otherwise only if `Resources/Config/release_flags.json` has `{"social_network":true}` | RF:23-30 |
| `release_flags.json` | DOES NOT EXIST (`git ls-files` empty; `Assets/Resources/Config/` has only empire_*.json and settings_links.json). So every non-demo player build has the flag FALSE | RF:11, repo scan |
| `MOD_DEMO_DATA` | defined ONLY by `WhWindowsPlayerBuild` demo build (`extraScriptingDefines`); `AndroidReleaseBuild.cs` defines nothing; `ProjectSettings scriptingDefineSymbols` is empty | Assets/Editor/WhWindowsPlayerBuild.cs:170; ProjectSettings.asset:683 |
| Frontier Cloud Code module | `UnityCloudCodeCc10FrontierGateway.ModuleDeployed = false` (and `UnityCloudCodeFrontierGateway.ModuleDeployed = false` for Cargo eligibility): even with the flag ON every real call returns MODULE_NOT_DEPLOYED, so Frontier/Cargo/Guild screens open on offline/unavailable state | CG:33, 65, 92, 117 |
| Guild Expedition actions | `GuildExpeditionOpenValues.ActionsEnabled = null`, so `AreActionsConfigured` is false: USE ATTEMPT / Submit / Claim refuse in a non-demo build | GEV:37-38; GE:169, 860, 922, 977 |
| Guild Hall (Landing) text | clean build shows "Guild features are not available yet." in the name slot | GL:102; Metagame/GuildHallEntryOpenValues.cs:29 |
| Account age | under-13 has no Chat/Friends; Social drawer opens on Mail only (relevant to Landing Guild Chat) | HP:1342 |

Build key used in the tables:
- REAL = shown/usable in a shipped non-demo build with the flag as shipped (OFF).
- NET = code compiled into a non-demo build but the screen/route is gated by `SocialAndNetworkEnabled` (OFF as shipped). Even if the flag were ON the Cloud Code gateways are `ModuleDeployed=false`.
- DEMO = exists only under `#if MOD_DEMO_DATA` (the Windows demo build) or is fed only by demo data.

Consequence for a real (flag OFF) player: the hub shows only COMMAND CIRCUIT and MEMORY EXPEDITION (HP:1856-1857, 1859-1867). Frontier, Cargo, Vein Relay, Missions, Guild Landing, Management, Guild Expedition, World Map, Territory, Guild Rankings, Guild Research, Academy Research are all unreachable (each `Initialize` calls `onBack` and returns: FP:325, FSL:14, GL:22, GM:66, GE:147).

---------------------------------------------------------------------------------------------------

## 1. How a REAL player reaches each destination

| Destination | Route | Gates |
|---|---|---|
| Field Operations hub (title "VANGUARD") | Home pillar tile index 3 (label "VANGUARD", object `Pillar_3_ACTIVITIES`) -> `OpenActivitiesHub` | none (HAB:541, HP:941, 1851) |
| Command Circuit | hub tile COMMAND CIRCUIT | none; local profile; daily reset from device UTC (HP:2108) |
| Memory Expedition | hub tile MEMORY EXPEDITION | none; local profile, device UTC (ME:79-80) |
| Missions (Frontier shell on Missions) | hub tile MISSIONS (HP:1861); Empire upgrade "short on Materials" path (EP:1170-1173 -> EP:97-105) | NET |
| Guild Expedition | hub tile GUILD EXPEDITION (HP:1862); Guild Landing `Btn_EntryAction` (GL:313) | NET; actions further gated by GEV |
| War Room | hub tile WAR ROOM (HP:1864) if `TacticalPuzzleLibrary.IsEmpty` is false; Command Circuit third trial | NET for the hub tile; the puzzle json has 6 puzzles (Resources/Data/tactical_puzzles.json), validity at runtime NOT VERIFIABLE |
| Cargo | hub tile CARGO only (HP:1865, 1879); one entry point | NET |
| Vein Relay | hub tile VEIN RELAY only (HP:1866, 1885); one entry point | NET |
| Frontier "My Rankings" tab | only inside a Frontier shell already open (Missions/Cargo/Vein/Academy) | NET |
| Academy Research ("My Research") | Empire Academy marker (EP:2045-2048 -> EP:741-746) | NET |
| World Map | Home left-rail WORLD MAP (`#if MOD_DEMO_DATA`, HP:890-899) -> HP:956 -> EP:1530. World Map TAB is hidden outside demo (FP:42-48). No real-build route | DEMO |
| Territory | only from the World Map (map panel `Btn_OpenTerritory`, FW:163; fallback `Btn_TerritoryLayer`, FP:1222) | DEMO (via World Map) |
| Guild Landing | Home rail GUILD (DEMO, HP:890-900) or tapping the Guild Hall building in Empire's living scene (EP:135, NOT demo-gated) | NET (building tap), DEMO (rail) |
| Guild Management / Guild Store / Guild Research / Guild Rankings | Landing tiles only | NET |
| Empire Expedition screen | NO ROUTE (see GAPS) | orphan |

---------------------------------------------------------------------------------------------------

## 2. Field Operations hub (kit FieldOperationsHubKit)

Built by `OpenActivitiesHub` (HP:1851) -> `BuildTabHub("ActivitiesHub", ...)` (HP:1948) -> `FieldOperationsHubKit.Build` (HP:1993, FK:121). The shared Back is re-raised on top (HP:1988, 1994). Tab pick = `PickHubTab` (HP:2013): destroys the hub, remembers `_hubReturnName`, runs the route. A tile with no route is not drawn and its row re-centres (FK:133-166, 162). Return to hub from the Home-hosted leaves is the polled `ReturnToHubIfLeafClosed` (HP:169-180, `Update` HP:220); the Frontier launcher calls `OpenActivitiesHub` directly as its onBack (HP:1896).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Home pillar | VANGUARD | `OpenActivitiesHub` | hub | always | REAL | tile 348x322 art px scaled to ~400x370 canvas px | Home | HAB:541-548; HP:941, 1851 |
| Hub title | VANGUARD | none | none | text 40 px, gold | REAL | rect (560,32,800,56) | n/a | FK:13, 131; HP:38 |
| Shared Back | (icon, "< BACK" label disabled) | `CloseTabHub` | Home | always | REAL | (48,32) 160x96; label hidden, icon 44 px | Home | HP:1988, 2092; BK:20-22, 53 |
| Tile_CommandCircuit | COMMAND CIRCUIT | `OpenSoloCircuit` (HP:2105) | SoloCircuitPresenter | always drawn | REAL | frame (116,95,403,442) | Hub (poll) | FK:26; HP:1856 |
| Tile_MemoryExpedition | MEMORY EXPEDITION | `OpenMemoryExpedition` (HP:2199) | MemoryExpeditionPresenter | always drawn | REAL | frame (544,95,404,442) | Hub (poll) | FK:27; HP:1857 |
| Tile_EmpireExpedition (art key) | MISSIONS | `OpenMissionsFromHome` (HP:1873) | Frontier shell on Missions | hidden when flag OFF | NET | frame (972,95,404,442); art slot is the old Empire Expedition art | Hub (direct) | FK:28; HP:1861, 1873-1877 |
| Tile_GuildExpedition | GUILD EXPEDITION | `OpenGuildExpeditionFromHome` (HP:1919) | GuildExpeditionPresenter | hidden when flag OFF | NET | frame (1401,95,404,442) | Hub (poll) | FK:29; HP:1862 |
| Tile_WarRoom | WAR ROOM | `OpenWarRoomFromHome` (HP:1930) | TacticalPuzzlePresenter (records list) | hidden when flag OFF or puzzle library empty | NET | frame (188,562,509,434) | Hub (poll) | FK:30; HP:1864 |
| Tile_Cargo | CARGO | `OpenCargoFromHome` (HP:1879) | Frontier shell, section Cargo | hidden when flag OFF | NET | frame (722,562,476,434) | Hub (direct) | FK:31; HP:1865, 1879-1883 |
| Tile_VeinRelay | VEIN RELAY | `OpenVeinRelayFromHome` (HP:1885) | Frontier shell, section Minigame | hidden when flag OFF | NET | frame (1224,562,508,434) | Hub (direct) | FK:32; HP:1866, 1885-1889 |
| Btn_Info (per tile) | "i" icon | `ShowInfo(root, label)` | HOW IT WORKS modal (3 steps, limit, reward) | all 7 labels have copy | REAL | 56x56 hit at picture top-right: UNDER the 64 px tap minimum | modal CLOSE | FK:215, 228, 85-115; HowItWorksCopy.cs:19-55 |
| Info modal CLOSE | CLOSE | destroys `_infoPanel` | hub | n/a | REAL | 260x76 | hub | FK:113-114 |
| Tile title / subtitle / daily-limit plate | label 26, subtitle 22, plate 22 | none | none | subtitle from `HowItWorksCopy.Subtitle`; limit line for COMMAND CIRCUIT, MISSIONS, GUILD EXPEDITION | REAL | text floors at 22 (`Mathf.Max(22,size)`, FK:73); `TabHubSubtitle` fallback in HP:2022-2039 | n/a | FK:193-211 |

Real (flag OFF) hub: two tiles centred on the top row, bottom row empty (FK:151-156). Layout looks unbalanced: NOT VERIFIABLE visually.
Back while the info modal is open: Back is above the modal (HP:1994), so it leaves the whole hub instead of closing the modal (modal object is a child of the hub root, FK:91-92).

---------------------------------------------------------------------------------------------------

## 3. FrontierSectionLauncher and the Frontier shell (Cc10FrontierPresenter)

`FrontierSectionLauncher.Open` (FSL:12-31): flag OFF -> `onBack()` and returns null (FSL:14). Otherwise adds the presenter to the host, client = demo gateway (`#if MOD_DEMO_DATA`) else `UnityCloudCodeCc10FrontierGateway` (FSL:16-20), selects the section, on Back destroys the shell then runs the caller's onBack (FSL:21-26). `OpenMissions/OpenCargo/OpenVeinRelay` = FSL:34-36 (the V3 FSL:32/33 lines moved to 34-36).

Shell (canvas sorting 190): Title label (232,32,560x56) shows "Frontier" for the hub tabs else the section name (FP:604, 726); shared Back (48,32) -> `HandleBack` (FP:607, 765); tabs at y=86 from x=232 (FP:614-623); banner (48,190); content scroll (48,288,w1824,h656) (FP:670); status line (48,960,h56) (FP:694).

THREE tabs now (FP:31-35): Missions, World Map, My Rankings. World Map tab only when `MOD_DEMO_DATA` and client is demo (FP:42-48). Tavern, NPC Spots, Journal, Cargo, Vein Relay, Territory, My Research, Guild Research, Guild Rankings are non-tab sections (selectable only through `SelectSection`; callers listed in section 1).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | `HandleBack`: Territory-from-World-Map returns to World Map, else `_onBack` | caller (hub for Missions/Cargo/Vein; Empire for Academy/Missions-from-Empire; Landing for Guild Research/Rankings; Home for World Map from rail) | always | NET | (48,32) 160x96 | per caller | FP:607, 765-775 |
| Tab_Missions | Missions | `SelectSection(Missions)` | Missions screen | always | NET | 236x50 at (232,86): tap height 50 < 64; label set 22 (FP:632) | Opener | FP:35, 614-639 |
| Tab_WorldMap | World Map | `SelectSection(WorldMap)` | World Map screen | hidden unless demo client | DEMO | 236x50 at (232+240,86) | Opener | FP:42-48, 623 |
| Tab_IndividualRankings | My Rankings | `SelectSection(IndividualRankings)` | ranking board | always (3rd tab, or 2nd in non-demo) | NET | 236x50 | Opener | FP:35, 623 |
| Tab highlight | gold fill on active tab | `StyleTabs` | n/a | non-tab sections (Cargo, Vein Relay, Research, Territory, Guild Research/Rankings) show NO highlighted tab; title reads the section name | NET | n/a | n/a | FP:720-751 |
| Tab / generic `AddButton` label size | tabs 22; every other `AddButton` label coded 12-20 px | `AddButton` sets `labelSize = longLabel(>12 chars) ? 12 : min(fontSize,20)`, best-fit min 10; `CinzelScreenSkin` (attached via `GuildKitSkin.Attach`, FP:336) raises it to 22 on its 0.25 s scan | all generic buttons below | n/a | NET | text is below 22 in code and fixed up at runtime only: layout after the raise NOT VERIFIABLE; `MinTouch` is 56 (< 64) so every generic button is under the 64 px minimum | n/a | FP:21, 2676-2698; CSS:13, 56-64 |
| Btn_LoadSeason (SeasonBar) | Load Season | `LoadRankingSeason` | ranking fetch | `_seasonBar` is `SetActive(false)` at build and on every `Render` (never shown) | NET (dead) | 220x56 | n/a | FP:654-663, 956 |

### 3a. Missions screen (UX74, `RenderMissionsScreen`, FB:498; drawn on `_boardRoot`, scroll hidden)

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_TavernUpgrade | UPGRADE / COMPLETE (row label upper-cased) | `RunRow(upgrade)` | server command | `tr.ActionEnabled`; hidden if the Tavern row has no action | NET | 280x60 (60 < 64) at strip (860,18) in strip (48,144,1824,88) | n/a | FB:513-519 |
| Btn_Claim / Btn_Assign (x3 mission cards) | CLAIM or ASSIGN | `RunRow(act)` | server command | disabled when locked by Tavern level, cap blocked (claim) or no row | NET | width cardW-48 (or cardW-238 with Abandon) x 64 | n/a | FB:594-611 |
| Btn_Abandon | ABANDON | `RunRow(ab)` | server command | shown only for a live mission | NET | 170x64 | n/a | FB:612-616 |
| Mission cards state line | "Unlocks at Tavern Level n" / "Ready" / "No spot available" | none | none | text | NET | 24 px | n/a | FB:602-605 |
| Recent results panel | RECENT RESULTS | none | none | last five journal entries | NET | panel (260,800,1400,248) ends at y=1048 (exactly the safe bottom) | n/a | FB:620-631 |
| Highlighted card from map | gold card | `_pendingMissionKey` from NPC spot tap | same screen | set by World Map spot markers | DEMO | n/a | n/a | FB:552-558; FW:147, 215 |

If `snap == null` (offline/no state) `RenderMissionsScreen` returns false and the generic row list is used with banner text (FB:500-501; FP:1080-1087).

### 3b. World Map (UX74 pannable map, `RenderWorldMapScreen`, FW:43). Draws only for an online, enabled snapshot with nodes (FW:45-47).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| MapView (drag/wheel) | map | `MapPan` / `MapZoom` | n/a | online + nodes | DEMO | viewport (0,140,1488x940): left edge 0 < 48 and bottom 1080 > 1048 (viewport only) | Opener | FW:26, 55-63, 97-116 |
| Node markers (Node_<id>) | node name 22 px under marker | select node | NodeDetail panel | always | DEMO | hit `MinHitRegionPx`=56 (< 64) | Opener | FW:129; Cc10WorldMapLayout.cs:25 |
| NPC spot markers (Spot_<id>) | none | `_pendingMissionKey` + `SelectSection(Missions)` | Missions tab | always | DEMO | 56 px hit | Missions -> Opener | FW:146-147 |
| Toggle | Layer shown / Layer hidden | toggles `_mapTerritoryLayer` | re-render | always | DEMO | 300x48 (48 < 64) | n/a | FW:156-159 |
| Btn_OpenTerritory | TERRITORY | `OpenTerritoryFromWorldMap` | Territory (GuildTerritory) | always | DEMO | 300x52 (52 < 64). Panel abs y 848-1068 and button abs (26,1008)-(326,1060): left x 26 < 48 and bottom 1060 > 1048 (outside safe area) | World Map (HandleBack) | FW:154-163; FP:758-775 |
| Btn_ZoomIn / Btn_ZoomOut | + / - | `MapZoom(1.25 / 0.8)` | n/a | disabled at max/min zoom | DEMO | 64x64 | n/a | FW:166-168 |
| NodeDetail Btn_NodeAction | DISCOVER / EXPAND | `RunWorldMapNodeAction` | server command | enabled by phase unlock, adjacency/availability | DEMO | 72 high | n/a | FW:222-228 |
| NodeDetail NPC spot rows (Spot_<id>) | mission type | `SelectSection(Missions)` | Missions | up to 3 spots per node | DEMO | 52 high (< 64) | Missions -> Opener | FW:206-218 |

Fallback list path (map not drawn: offline, no nodes): generic rows + `RenderNpcMarkers` (FB:636-648, 5 buttons 220x56), `Btn_TerritoryLayer` 260x56 (FP:1222), `Btn_OpenMap` (FP:1226-1228, shown only when snapshot exists and not read-only), base panel (`Btn_RefreshBase` FP:1317, `BaseCell_*` chips FP:1359, `Btn_BaseAction` / `Btn_BaseConfirm` / `Btn_BaseCancel` FP:1375-1390, `WorldMapMarker_*` FP:1425). `Btn_OpenMap` -> `OpenWorldMapSpatialView` (FP:2268): a decorative backdrop band with `Btn_MapClose` "Close" 200x56 (FP:2311), no markers (comment FP:2299-2309). All DEMO.

### 3c. Territory (section GuildTerritory, generic rows; not a tab)

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Rows: district / territory | "Contest: <id>" / territory id | none | none | read-only text | DEMO (reachable only via World Map) | row 96 high | World Map | FP:1015-1054; FVM:337 |
| Row action | Enroll / Contribute | `RunRow` | server command | disabled when not eligible / already contributed / offline | DEMO | 240x56 (`MinTouch`) at row right | World Map | FVM:354, 693; FP:1194-1198 |
| Guild Hall row | "Guild Hall" n member(s) | none (no action) | none | shown if a guild id is known | DEMO | row | World Map | FP:1039-1051 |

### 3d. Cargo (section Cargo; hub CARGO tile). Header reads "Cargo" (FVM:37-52 default), no tab highlighted.

Board (`RenderCargoBoard`, FB:129) draws only when online, enabled, catalogue accepted and at least one cargo-backed mission; otherwise generic rows + fallback selection panel (`RenderCargoSelectionPanel`, FP:1746).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| CargoMission_<i> (max 10) | "<Mission> <n>" | select mission + cargoId | selection state | always | NET | 300x64 | Hub | FB:150-158 |
| Chip_AVATAR_<i> / Chip_FORMATION_<i> (max 5 each) | raw ids | `onSelect` | selection state | empty list says "None available right now." | NET | 300x64 | Hub | FB:211-227 |
| Btn_ConfirmCargoParticipants | CONFIRM / PROCESSING | `RunConfirmCargoParticipants` | server command | needs authority configured, all 4 chosen, verdict allowed | NET | 250x60 (60 < 64) at bar (389,722,1140x80) | Hub | FB:166-189; FP:1931 |
| Run card Btn_Action (max 3 cards) | Scout / Dispatch / Deliver / Claim (upper-cased) | `RunRow` | server command | per row | NET | 220x52 (< 64) at (150+540i, 830+126) | Hub | FB:191-207 |
| Fallback: CargoChip_*, Btn_ConfirmCargoParticipants, Btn_CargoRetry | ids / Confirm / Retry | chips, `RunConfirmCargoParticipants`, `RetryActiveSection` | same | same gates | NET | 200x56 / 240x56 | Hub | FP:1894, 1849, 1786 |

### 3e. Vein Relay (section Minigame; hub VEIN RELAY tile). Header reads "Vein Relay".

Session card: `RenderSectionBoard` -> `RenderTavernBoard` (FB:33, 404): one card with title "Vein Relay (optional)", detail, one action button from `AddMinigame` (FVM:522-587): Play / Start / Abandon / Claim / Play again.

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size / safe area | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Card Btn_Action | PLAY / START / ABANDON / CLAIM / PLAY AGAIN | `RunRow` | server command (create/start/abandon/claim) | per session status; read-only when offline/disabled | NET | width cw-48 x 64 at card y=520 | Hub | FB:423-429; FVM:527-585 |
| Btn_PlayMinigame | Open Play Surface | `OpenMinigamePlaySurface` | full-screen play surface | only when session Started/Active and not read-only | NET | 260x56 at content y = boardHeight+8 = 672; content height is 664 and the scroll viewport is 656 (RectMask2D): the button lies below the content bottom, so it is likely clipped / unreachable. NOT VERIFIABLE at runtime | n/a | FP:1207-1212, 670, 1200; FB:431 |
| Btn_Lane_<name> x3 | lane names | `OnLaneSelected` | submits when all rounds done (`SubmitMinigameResult`) | disabled when offline/disabled/expired | NET | 420x140 | Close | FP:2043-2044, 2105-2112, 2587 |
| Btn_AbandonMinigame | Abandon | `AbandonMinigameSession` (closes surface, sends abandon) | Vein Relay card | disabled offline | NET | 260x56 at (48,930) | Close | FP:2080, 2191-2197 |
| Btn_CloseMinigamePlaySurface | Close | `CloseMinigamePlaySurface` | Vein Relay card | always | NET | 220x56 at (1652,930) | n/a | FP:2084, 2569 |
| SeedInfo label | "Vein Relay - session ... seed ..." | none | none | text 22 | NET | label (48,1030,1500x36) ends y=1066 > 1048 | n/a | FP:1993 |

### 3f. Rankings (My Rankings tab; Guild Rankings from the Landing)

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Board chips Board_EVENT / CONTRIBUTION / COMBAT / BUILDER / SCHOLAR | same | sets `_rankBoard` | changes only the MEASURES caption and score column name; the list below is the same single server ranking | always when entries exist | NET | ~353x60 (60 < 64) | Opener | FP:801-819 (817), 876 |
| Podium / list rows | rank, name, points | none | none | read-only | NET | n/a | Opener | FP:821-915 |

### 3g. Academy Research ("My Research", from Empire Academy) and Guild Research (from Landing)

Academy panel `RenderAcademyResearchPanel` (FP:1502) is an inline panel under the research row hub (FP:1074-1075 `ApplyResearchHubDrill`).

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Domain hub row Action | View | sets `_researchDomainDrill` | domain rows | always | NET | 240x56 | Empire | FP:1186-1197; FVM (`ApplyResearchHubDrill` FP:509-560) |
| Row "Open" title area + "details" cue | link cue | sets `_researchNodeDrill` | node detail | research node rows | NET | 96 px high hit (1568 wide) | Empire | FP:1156-1175 |
| "< Back to Research" / "< Back to <domain>" rows | Back | local drill reset | hub / domain | when drilled | NET | 240x56 | Empire (shell Back leaves) | FP:538-557 |
| Btn_AcademyDomain_*, Btn_AcademyBack, Btn_AcademyStart_*, Btn_AcademyComplete, Btn_AcademyCancel, Btn_AcademyRetry | View / < Back to Academy / Start / Complete / Cancel / Retry | `RunAcademyAction`, drill resets, `RetryActiveSection` | server commands | Complete only when timer done; all disabled while processing | NET | 240x56 / 300x56 | Empire | FP:1609, 1617, 1627, 1555, 1564, 1532 |
| Guild Research board node bars + Btn_ResearchAction | node state; START / COMPLETE / CANCEL | `_boardSel`; `RunRow` | selection / server command | `GuildCallerRank()` returns 0 in any non-demo build (rank unknown), so the action is always disabled with "Rank unavailable"; demo treats caller as R5 | NET read-only; actions DEMO | action 64 high | Landing | FB:41-47, 231-352 (339-348) |

---------------------------------------------------------------------------------------------------

## 4. Guild Landing (GuildHallEntryPresenter, kit KIT_GUILD_LANDING_V1)

Entry: flag OFF -> `onBack()` (GL:22). Canvas sorting 40, opaque dimmer + kit backdrop (GL:38-62). `data.Demo` is true only under `MOD_DEMO_DATA` (GL:98-116). Header numbers/office are "-" / "No active office" outside demo (GL:100-104, 295).
Callers: Home rail GUILD (`HP:2116`, DEMO rail) and Empire Guild Hall building tap (EP:135, 1263).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | teardown + `_onBack` | caller (Home, or Empire which rebuilds its canvas if destroyed) | always | NET | (48,32) 160x96 | caller | GL:224-228; EP:1285-1300 |
| Tile_Management | MANAGEMENT / "Manage Guild" | `OpenGuildManagement(LastTab)` | GuildHallManagementPresenter | always | NET | hit 280 x (tile h+76) at tile centre | Landing | GL:275-276, 846-861 |
| Tile_Research | GUILD RESEARCH / "Unlock Upgrades" | `OpenFrontierSection(GuildResearch)` | Frontier shell, Guild Research | always | NET | same | Landing | GL:277-278, 821-840 |
| Tile_Donations | DONATIONS / "Contribute" | `OpenTilePanel("Donations")` -> `OpenDonationsPanel` | demo-only donation panel (charges n/12, DONATE with local state) | not built outside demo | DEMO | hit 280 wide | modal CLOSE | GL:279-281, 509-600 |
| Tile_GuildStore | GUILD STORE / "Browse Items" | `OpenGuildStore` | own full-screen store view | always | NET | same | Landing (`Btn_StoreBack`) | GL:282-283, 628-677 |
| Tile_EmbassyHelp | EMBASSY HELP / "Aid Allies" | `OpenTilePanel("EmbassyHelp")` | read-only demo rows, disabled "HELP" plates | not built outside demo | DEMO | `hitLeftClip` 548 | modal CLOSE | GL:284-286, 423-507 |
| Tile_Rankings | RANKINGS / "Track Progress" | `OpenFrontierSection(GuildRankings)` | Frontier shell, Guild Rankings | always | NET | `hitRightClip` 1368 | Landing | GL:287-288, 821-840 |
| Btn_OfficeInfo | baked "i" over office pill | `OpenTilePanel("Info")` | GUILD INFO modal | tap area not built outside demo; clean build covers the baked "i" with a patch | DEMO | 84x(pill+8) | modal CLOSE | GL:293-299 |
| Btn_GuildChat | chat icon | `LeaveThen(OpenGuildChatDrawerFromGuildHall)` | Social drawer on the Guild channel | only if a HomePagePresenter is on the host; drawer refuses when flag OFF; under-13 forced to Mail | NET | 87x93 at (48,232) (93 hit, x=48 on the safe edge) | Landing (opener pushed) | GL:301-307; HP:1564, 1338-1343 |
| Btn_EntryAction | GUILD EXPEDITION | `OpenGuildExpedition` | GuildExpeditionPresenter | always | NET | 270x72 at (48,790) | Landing | GL:311-317, 866-881 |
| Btn_Nav_Home | icon only (nav slot 1) | teardown + `_onBack` | caller | always | NET | slot 208x104 at y=944-1048 | caller | GL:401 |
| Btn_Nav_Quests / Events / Mail / More | icons only | `LeaveThen(...FromGuildHall)` | Quests / Events / Mail drawer / Settings | only with HomePagePresenter | NET | slots ~200x104, y 944-1048 (bottom exactly at the safe edge) | Landing (opener popped by their Back; Landing re-initialised with its real caller) | GL:404-407, 412-420; HP:1560-1570 |
| Nav slot 0 (Guild) | icon, selected page | no button by design | n/a | n/a | NET | n/a | n/a | GL:399-400 |
| Header medallions / development bar / office pill | contribution values | none | none | "-" outside demo | NET | static | n/a | GL:244-272 |

### 4a. Guild Store view (opened from Tile_GuildStore)

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_StoreBack | icon | `CloseGuildStore` | Landing | always | NET | (48,32) 160x96 | Landing | GL:663 |
| Search input | "Search items..." | filters list | n/a | always | NET | 560x56 at (0,224) in the 1824 root | n/a | GL:654 |
| Tab_0/1/2 | ALL (n) / IN STOCK (n) / OUT OF STOCK (n) | sets `_storeTab` | filter | only once the guild store is Ready | NET | 310x64 | n/a | GL:737-745 |
| Btn_Sort | SORT: A-Z / SORT: IN STOCK FIRST | toggles sort | n/a | same | NET | 340x56 (< 64) | n/a | GL:746 |
| StoreRow_<n> tiles (4 columns) | item name + "In stock / Out of stock" | select tile | detail panel | same | NET | 262x232 | n/a | GL:787-806 |
| (no BUY button) | n/a | n/a | no purchase endpoint | n/a | n/a | n/a | n/a | GL:809-818 |

### 4b. Landing modal (OpenTilePanel)

Scrim + framed box; only `Btn_TilePanelClose` (CLOSE 240x84, GL:502) (and `Btn_Donate` 240x84 in demo, GL:568). Back while a modal is open leaves the Landing (Back sits in the header, not behind the scrim; NOT VERIFIABLE which sibling order wins).

---------------------------------------------------------------------------------------------------

## 5. Guild Management (GuildHallManagementPresenter)

Current layout: two panels side by side, MEMBERS and OFFICES, no tabs (class header GM:9-16; the V3 four-tab audit is obsolete). `OfficesTab`/`LastTab` are kept but change nothing on screen (GM:34-37).
Entry: flag OFF -> `onBack()` (GM:66). Client = demo gateway under `MOD_DEMO_DATA` else the live gateway (GM:70-74); status plate when not Ready (GM:220-226).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | teardown + `_onBack` | Landing | always (created last) | NET | (48,32) 160x96 | Landing | GM:151-155 |
| Btn_RankAuthority | RANK AUTHORITY | `ShowRankAuthority` | modal table of R1-R5 | always | NET | 260x36 (36 < 64) | modal CLOSE | GM:354; 279-302 |
| Btn_CloseAuthority | CLOSE | destroy overlay | Management | n/a | NET | 320x64 | n/a | GM:301 |
| RankFilter_R5..R1 | R5 R4 R3 R2 R1 | sets `_rankFilter` | filters grid | button only if the server supplied ranks (`anyRank`); otherwise inert | NET | 156x92 | n/a | GM:364-379 |
| Member_<n> avatar rows | name, "Rn  Online/Offline" | select member | selected-member strip | always | NET | 341x66 | n/a | GM:411-417 |
| Btn_Promote / Btn_Demote / Btn_Remove | PROMOTE / DEMOTE / REMOVE | none (null handler) | none | permanently disabled (no endpoints); reason line "Only the guild leader can do this" or "Rank unavailable" | NET (dead) | 232x56 (< 64) | n/a | GM:451-458 |
| Seat_0..4 cards | MASTER BUILDER / ROYAL SCHOLAR / QUARTERMASTER / FIRST ENVOY / GUILD CHAMPION | select seat | holder strip | always; LOCKED "No eligible event" when no holder | NET | 172x440; name label best-fit min 16 px (below the 22 floor; Management has no skin attached) | n/a | GM:493-525 (513) |
| Btn_Appoint | APPOINT | none | none | permanently disabled | NET (dead) | 240x60 (< 64) | n/a | GM:538 |
| Btn_TransferLeadership / Btn_EditGuild / Btn_Disband | TRANSFER LEADERSHIP / EDIT GUILD / DISBAND | none | none | strip shown only when `CallerRank()==5`; that is never true outside demo (GM:189-196) and the buttons are disabled anyway | DEMO (strip), dead | 56 high | n/a | GM:560-572 |

---------------------------------------------------------------------------------------------------

## 6. Guild Expedition (GuildExpeditionPresenter)

Entry: flag OFF -> `onBack()` (GE:147). Gateway = in-memory demo (DEMO) else `UnityCloudCodeGuildExpeditionGateway`; actions gate `_actionsGateOpen` true in demo, else `gateway != null || GuildExpeditionOpenValues.AreActionsConfigured` which is false (GE:166-169; GEV:37-38). Status line shows "Guild Expedition objectives and milestones will become available later." (GE:393; GEV:24-25). Layout profile picked by screen scale (`CohesionProfile.Current`), profile 0 = 1920x1080 (GE:562-570).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size / safe area | Back target | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | `HandleBackAsync` (fade, teardown, `_onBack`) | hub (Home hub poll) or Landing | always | NET | (48,32) 160x96 | caller | GE:296-312, 377 |
| Btn_ObjectiveSelector | current objective name (starts "OBJECTIVE") | `CycleObjectiveSelection` (cycles 11 objectives) | updates detail text only | always | NET | profile 0: 576x56 (56 < 64) | n/a | GE:446-447, 670, 749-757 |
| Btn_ConsumeAttempt | USE ATTEMPT | `ConsumeAttemptAsync` | server call | `SetActive(false)` outside demo (GE:538-544); refuses when gate closed (GE:860) | DEMO | 56 high | n/a | GE:530, 678 |
| Btn_SubmitObjective | Submit Objective | `SubmitObjectiveAsync` | server call | hidden outside demo; refuses when gate closed (GE:922) | DEMO | 56 high | n/a | GE:532, 679 |
| Btn_ClaimMilestone | CLAIM MILESTONE | `ClaimMilestoneAsync` | server call | hidden outside demo at GE:538-544, BUT `UpdateRetryVisibility` (GE:547, 769-770) then sets it active again whenever there is no error, so it is likely visible in a non-demo build and taps only produce the "will become available later" status (refused at GE:977). Runtime NOT VERIFIABLE | DEMO (intended) / NET (actual, likely) | profile 0: 408x88 | n/a | GE:534-545, 547, 769-770 |
| Btn_Retry | RETRY | `RetryLastAction` | repeats last call | shown only after a reconnectable error | NET | profile 0: 408x72 | n/a | GE:546, 750-772 |
| Objective_0..10 tiles | labels (e.g. "Enemy Deck Revealed") | none (passive Images) | none | n/a | NET | 22 px labels | n/a | GE:462-475 |
| Milestone strip | thresholds | none | none | shown only in profile 0 | NET | n/a | n/a | GE:660-667 |

---------------------------------------------------------------------------------------------------

## 7. Other activity screens in scope

### 7a. Command Circuit (SoloCircuitPresenter), hub tile; popup canvas sorting 40

Local profile, no ReleaseFlags, no demo branch; `nowUtc` = device clock (HP:2108). From Empire it would pass `onBack: null` but no Empire route remains (see GAPS).

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | `Close` (fade, teardown, `_onBack`) | hub | always | REAL | (48,32) 160x96 | hub | SC:220, 631-655 |
| Trial 1 Btn_Play | PLAY / CLEARED / LOCKED | `AttemptTrial(Formation)`: does nothing except rebuild (cleared by winning a battle under the day's rule) | none | active only for the next uncleared trial; others are non-raycast states | REAL | 220x72 | n/a | SC:399-430, 535-560 (551-555) |
| Trial 2 Btn_Play | PLAY / CLEARED / LOCKED | `AttemptTrial(Collection)` -> `ReportCollectionChecked` + save | rebuild | same | REAL | 220x72 | n/a | SC:535-549 |
| Trial 3 Btn_Play | WAR ROOM / CLEARED / LOCKED | `OpenTodaysBrief` | TacticalPuzzlePresenter on same host | non-interactive when the puzzle library is empty | REAL | 220x72 | Circuit (onExit reports the solve, rebuilds) | SC:399, 563-580 |
| Reset line / cycle row | "Resets in Hh MMm" / "7-DAY CYCLE n / 7" | none | none | text | REAL | 24 px | n/a | SC:208-215, 447-480 |

### 7b. Memory Expedition (MemoryExpeditionPresenter), hub tile; sorting 12

| Element | Visible label | Handler | Destination | Enabled / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_Back | icon | teardown + `_onBack` | hub | always | REAL | (48,32) 160x96 | hub | ME:134-138 |
| Tile_<n> (3x4, 4x4 or 4x5 grid in 3 arched windows) | "?" then face | `TapTile` (local service) | match game | disabled once the run is over | REAL | cells within windows (416,340,222x430), (855,360,206x410), (1280,340,220x430) minus 12 px gap: >= 64 px for 4x5 | n/a | ME:253-258, 291-300, 361-383 |
| Btn_Claim | claim label | `ClaimRewards` | local claim | shown only when run over and unclaimed | REAL | bar (950,932,482x83) | n/a | ME:438-443, 502-506 |

### 7c. War Room (TacticalPuzzlePresenter), hub tile or Circuit trial 3; sorting 45

| Element | Visible label | Handler | Destination | Enabled / locked / hidden | Build | Size | Back | file:line |
|---|---|---|---|---|---|---|---|---|
| Btn_ExitPuzzles | icon | list view: `Exit`; puzzle view: `BackToEntry` | hub / Circuit; or records list | always | NET (hub tile gated); REAL via Circuit | (48,32) 160x96 | as left | TP:411-413 |
| Slot_<n> tile + StatusPlate (OPEN) | record label, "OPEN" / solved line | `OpenSlot(n)` | puzzle board | locked records are inert tiles with no Button | NET/REAL | tile ~0.31 of width x 0.67 of content | records list | TP:547-620 (574, 619) |
| Btn_Windstep / Btn_SeismicSwap / Btn_CancelOrder / Btn_Undo / Btn_Reset / Btn_Commit | ORDER: WINDSTEP / ORDER: SWAP / CANCEL ORDER / TAKE BACK / RESET POSITION / COMMIT | order handlers, `ShowResult` | board / result | dimmed while finished or no orders | NET/REAL | anchored 0.065 of height (~70 px) x 0.19 of width | records list | TP:674-711 |
| Lane buttons / enemy board units / hand cards | n/a | `TapLane`, `SelectBoardUnit`, `SelectHandCard` | board | player side only | NET/REAL | NOT VERIFIABLE (anchor-based) | n/a | TP:739, 794, 845 |
| Btn_Retry (result view) | RESET POSITION | `ResetPosition` | board | always | NET/REAL | anchored 0.10 of height (~108 px) | records list | TP:890 |

### 7d. Empire Expedition (EmpireExpeditionPresenter): ORPHAN

`HomePagePresenter.OpenEmpireExpeditionFromHome` (HP:1902) has no caller anywhere in `Assets/` (the hub tile was replaced by MISSIONS, FK:28). The screen would show stage nodes with `Btn_Clear` "CLEAR" -> "Not available yet." (EE:299-306, 326-333) and a Back (EE:110-113). Unreachable. `TabHubSubtitle` case "EMPIRE EXPEDITION" (HP:2035) and `BuildTabHubCards` (HP:2044, no remaining caller for the plate hub) are dead code too.

### 7e. Entry points owned by other scopes (listed only for completeness)
- Bazaar (`BazaarPresenter`, flag gate BazaarPresenter.cs:49) opens from Shop (HP:2164). Permit/Daily Login/Battle Pass from Quests/Events. Social drawer (Chat, Mail, Friends) is Home. Not audited here.

---------------------------------------------------------------------------------------------------

## 8. GAPS

### Unreachable in a real build / orphan
1. Flag OFF (shipped state, no `release_flags.json`): hub = COMMAND CIRCUIT + MEMORY EXPEDITION only; every Frontier/Guild screen, Missions, Cargo, Vein Relay, Guild Expedition, War Room hub tile, Academy Research unreachable (HP:1859-1867; FP:325; GL:22).
2. Flag ON in a non-demo build still shows only unavailable states: `ModuleDeployed=false` on both Cloud Code gateways (CG:33, 92).
3. World Map and Territory have no real-build route at all: tab hidden outside demo (FP:42-48), Home rail WORLD MAP demo-only (HP:890-899), Territory only from the World Map (FW:163).
4. `EmpireExpeditionPresenter` + `OpenEmpireExpeditionFromHome` (HP:1902) have no caller (orphan screen).
5. Empire's `OpenSoloCircuit`, `OpenWarRoomReconstructions`, `OpenMemoryExpeditionFromEmpire`, `OpenCc10Frontier` ActivityRoute cases (EP:1449-1459, 1613, 1590, 1567) are unreachable: `EmpireActivityMarkers` now holds only GuildHall (EP:1436-1439). Frontier is still reached via Academy, upgrade-short path and Guild Landing return only.
6. Frontier sections with no entry: Tavern, NPC Spots, Journal (not tabs, no `SelectSection` caller; callers list = FB:646, FP:624/761/770, FW:147/215, FSL:29, EP:745/756/1308/1540/1551, GL:839). `RenderJournalBoard` (FB:652) and `Cc10SystemId.GuildHallManagement` section code (FP:957-958, 1005-1013, 124) are dead; Tavern board only renders the Vein Relay card (FB:33).
7. `Btn_LoadSeason` / SeasonBar never shown (FP:654-663, 956).
8. Fallback-only UI: `Btn_OpenMap` + `Btn_MapClose` decorative view (FP:1226, 2268), `Btn_TerritoryLayer` (FP:1222), base placement panel (FP:1237-1405) are reached only when the new World Map screen is NOT drawn (offline / no nodes). Place/Relocate is not in the drawn UX74 map ("No player-placeable bases", FW:20-23).
9. Guild Hall tiles: DONATIONS, EMBASSY HELP and Btn_OfficeInfo exist only in the demo build (GL:279-299). Correctly hidden in live.

### Buttons that lead nowhere / do nothing
10. Guild Management PROMOTE, DEMOTE, REMOVE, APPOINT (null handlers, permanently disabled) (GM:455-457, 538); R5 strip buttons (GM:568-570) never shown outside demo.
11. Guild Research START/COMPLETE/CANCEL are always disabled outside demo ("Rank unavailable") because `GuildCallerRank()` is 0 (FB:41-47, 339-348).
12. Command Circuit trial 1 "PLAY" does nothing (rebuilds only; the trial is cleared by winning a battle elsewhere) (SC:551-555).
13. Rankings board chips EVENT/CONTRIBUTION/COMBAT/BUILDER/SCHOLAR change only a caption; the data is the same single ranking (FP:801-819, 876).
14. Guild Store has no BUY and no endpoint (view only) (GL:809-818).
15. Guild Expedition in a non-demo build: OBJECTIVE only cycles text; USE ATTEMPT/Submit hidden; CLAIM MILESTONE likely re-shown by `UpdateRetryVisibility` (GE:547, 769-770) and refuses with "available later" (GE:977). Dead button, contradicts the WH-39 C4 comment (GE:536-537).
16. Vein Relay `Btn_PlayMinigame` ("Open Play Surface") is placed at content y 672 beyond content height 664 / viewport 656, so likely clipped (FP:1209-1212, 1200; FB:431). If so the Vein Relay play surface cannot be opened (the only entry is that button). Needs a runtime check.
17. Cargo board shows at most 3 active-run cards (FB:192), 5 avatars and 5 formations (FB:218), 10 missions (FB:150): extra items have no control.

### Two buttons to the same place / overlapping entries
18. Landing `Btn_Nav_Home` = Landing Back (GL:401 vs 228).
19. Guild Expedition: hub tile (HP:1862) and Landing `Btn_EntryAction` (GL:313): same screen, different Back.
20. Guild Landing: Home rail GUILD (demo) and Empire Guild Hall building tap (EP:135); the Empire marker table gates Frontier/Guild markers by demo (EP:1940-1943) but the building tap is not demo-gated: inconsistent.
21. Research: Landing GUILD RESEARCH (guild scope) and Academy "My Research" (individual) share one shell; title is the only cue (FP:726).
22. Missions reachable from hub tile, Frontier tab, Empire upgrade path, World Map spots, Landing none (demo spots only).
23. Territory: map panel `Btn_OpenTerritory` (FW:163) and fallback `Btn_TerritoryLayer` (FP:1222): same target, never both visible.

### Back / dead-end issues
24. Hub Back stays live above the HOW IT WORKS modal, so Back exits the hub instead of closing the modal (HP:1994; FK:91).
25. Cargo / Vein Relay / Missions opened from the hub: tabs Missions/World Map/My Rankings remain tappable inside the shell; Back then returns to the hub, not the tab you were on (FSL:21-26, HP:1896).
26. Non-tab Frontier sections show no highlighted tab (FP:720-751): player cannot tell where they are besides the title.
27. Guild Landing Back from Frontier sub-sections works (re-initialises Landing with its real caller) (GL:821-840); nav-bar detours also pop back to the Landing (GL:412-420; HP:1560-1570). Empire canvas rebuild after Landing exits relies on EP:1285-1300: runtime NOT VERIFIABLE.
28. Territory Back is conditional (`_territoryFromWorldMap`): correct only when entered via the World Map; there is no other entry, so fine (FP:758-775).

### Size / safe-area issues (code values)
29. Taps below 64 px: Frontier tabs 236x50 (FP:614); every generic `AddButton` height 56 (`MinTouch`, FP:21); RingButton 52-60 high (FW:163 52; FB:189 60; FB:203 52; FB:518 60); Hub Info 56x56 (FK:215); Management RANK AUTHORITY 36 high, PROMOTE etc 56, APPOINT 60 (GM:354, 455, 538); Guild Store Sort 56 and Search 56 (GL:654, 746); Guild Expedition selector 56 (GE:670); Vein Relay Abandon/Close 56 (FP:2080, 2084); map node/spot hit 56 (Cc10WorldMapLayout.cs:25).
30. Text below 22 px in code: generic `AddButton` labels 12-20 (FP:2689-2695) until `CinzelScreenSkin` raises them after its scan (CSS:56-64); Management seat names best-fit min 16 (GM:513, no skin attached).
31. Outside safe area (48,32)-(1872,1048): World Map viewport x0 and bottom 1080 (FW:26); Territory layer panel + button bottom 1060-1068 and left 26 (FW:154-163); Vein Relay SeedInfo label bottom 1066 (FP:1993); Landing nav bar art y 934-1074 (hits stay inside 944-1048) (GL:387, 400); recent-results panel bottom exactly 1048 (FB:620).

---------------------------------------------------------------------------------------------------

## 9. Changed since V3 (docs/NAV_BLUEPRINT_V3 section 2.D)
- Hub: title VANGUARD; seven tiles = COMMAND CIRCUIT, MEMORY EXPEDITION, MISSIONS (was EMPIRE EXPEDITION), GUILD EXPEDITION, WAR ROOM, CARGO, VEIN RELAY; Missions/Guild Expedition/War Room/Cargo/Vein Relay hidden when the network flag is OFF; WAR ROOM also hidden when the puzzle library is empty (HP:1851-1868; FK:24-33).
- Frontier shell: three tabs (Missions, World Map [demo], My Rankings); Tavern/NPC Spots/Journal folded into Missions/World Map (FP:31-35); header now shows section name for non-tab sections (FP:726); new UX74 Missions and World Map screens (FB:498; FW:43); Territory is an overlay button on the World Map (FW:163).
- Management: two panels (MEMBERS, OFFICES), no tab row (GM:9-16); all management actions disabled.
- Landing: Donations/Embassy/info are demo-only (GL:279-299); Guild Store is a real view without a buy action (GL:628).
- Empire: Frontier/Expedition/WarRoom/Circuit/Memory markers removed; only the Guild Hall building remains (EP:1436-1439).
- Release gating: `ReleaseFlags` (CR-71 / MS-59) adds the flag gate everywhere.

## 10. NOT VERIFIABLE statically
- Runtime clipping of `Btn_PlayMinigame` (gap 16) and the re-shown `Btn_ClaimMilestone` (gap 15).
- Whether `ReturnToHubIfLeafClosed` flickers Home for one frame between a leaf's Back and the hub reopening (HP:169-180, 220).
- Real layout after `CinzelScreenSkin` raises 12-20 px labels to 22 inside 56 px buttons (CSS:56-64).
- Sibling order of the Landing Back vs a modal scrim (GL:224-228 vs GL:442-447).
- Whether the Empire canvas survives Landing -> Quests/Events detours (`CleanupStaleMetagameCanvases`), though EP:1285-1300 rebuilds it.
- Kit sprites under Resources/UI/FieldOperations, GuildLandingV1, GuildOfficesV1, GuildV1 exist at runtime; hit-rect overlaps on the Landing (tiles are 280 wide at centres 633/1283 etc.).
- Whether the 6 puzzles in tactical_puzzles.json pass the library validation (WAR ROOM tile visibility depends on it).
- Which store/Android build configs would ever ship `release_flags.json` (only the Windows demo build is defined; no pipeline in `Assets/Editor` writes the file).
- Tactical puzzle board control sizes (anchor-based inside `_viewRoot`, parent rect not resolved).

