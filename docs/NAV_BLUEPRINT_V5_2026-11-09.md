# NAV BLUEPRINT V5, 2026-11-09 (CR-564), replaces NAV_BLUEPRINT_V4_2026-10-14

Documentation only. Built from reading code and docs at integration HEAD `fdca4c8e5`; nothing was built or run. Sources: `docs/NAV_BLUEPRINT_V4_2026-10-14.md` (kept as the archive), `~\.codex\ROOM_BRIEFS\SCREEN_FUNCTION_SPECS_2026-11-09.md` (CR-560, per-screen detail, called "SPEC" below), `~\.codex\ROOM_BRIEFS\GUILD_FUNCTION_SPEC_2026-11-09.md` ("GUILD SPEC"), the guild mocks in `~\.codex\UX_OUT_2026-11-09\GUILD_MOCKS`, `docs/HOME_HUD_MAP_2026-10-17.md`, `docs/SCREEN_MASTER_PLAN_2026-10-15.md`, `Assets/Resources/Config/release_flags.json`, and the CR/FR/WH commits since 2026-11-05.

## How to read this document
- **Numbering.** The V4 skeleton is kept: Part A (Home + metagame shell), Part B (Campaign, Story, Battle, mini-games), Part C (Cards, Deck, Avatar), Part D (Empire), Part E (Frontier, Guild). Section numbers inside each part follow V4. A section marked **UNCHANGED** was not re-audited; its content is V4's and V4 is the reference for it.
- **Status tags.** **CHANGED** = re-stated here from current code and docs. **NEW** = did not exist in V4. **REMOVED** = V4 described it, it no longer ships.
- **Stated / derived.** In the wallet table, a cell is **stated** only if NAV V4, SCREEN_MASTER_PLAN or HOME_HUD_MAP says it. Everything else is **derived** (inferred by CR from code and the economy rules) and is for BS to confirm. No derived cell is a locked rule.
- **Closed beta = the build now.** `closed_test_sandbox` and `social_network` on, `wallet`/`store_iap`/`account`/`telemetry` off, `MOD_DEMO_DATA` not defined (every demo-only branch is hidden), max chapter 3.

## 1. Headline facts (what a closed-beta player sees now)
1. **Home is the Empire 3D scene with the HUD layer on top.** The old four-tile Home hub is retired: it stays alive only as the invisible route host (`EmpireHomeRoutes`), and a throttled redirect rebuilds the Empire whenever no screen is open (CR-554). Home has no Back button.
2. **HUD (UX107):** identity ring top-left (opens the Avatar), resource pills Gold, Gems, Stamina, Materials top-right, MENU (Settings) button, a left rail (QUESTS, EVENTS, SHOP, CHAT, WORLD MAP, GUILD HALL; the last three only when their module and route exist), a bottom bar of four round buttons STORY, CARDS, VANGUARD, SPELLS, the chat ticker and the chapter-progress panel. The BUILD orb is hidden for the beta (`EmpireHomeChrome.BuildOrbVisible = false`; 3D Home has no build mode); the chapter panel's GO for build steps is hidden with it.
3. **Campaign = chapter hub, then a flat stage map, then one stage popup.** The two-level "Level 1 / Level 2 / ENTER" map of V4 no longer ships (`FlatStageMap = true`). Closed beta: chapters 1 to 3 only.
4. **Vanguard hub has five tiles:** COMMAND CIRCUIT, GUILD EXPEDITION, WAR ROOM, CARGO, VEIN RELAY. There is no Memory Expedition tile and no MISSIONS tile; the CARGO tile opens the Missions (Tavern) screen.
5. **Command Circuit = three daily battle trials** (Broken Causeway, Silent Gardens, Forgotten Sanctum). START launches an ordinary AI battle; a win clears the trial.
6. **Battle starts from the saved Deck formation** (GET READY beat, then the fight) when a lineup is saved; 3D figures and skeletal clips are on by default.
7. **Guild is on in the sandbox** and is a set of screens with their own layout archetypes (section E, GUILD SPEC section 11). Guild Expedition was rebuilt to the mock (objective rows, selected-objective card, stats strip, milestone ladder, three buttons).
8. **Nothing network-backed is real.** Every network screen runs on an in-memory sandbox gateway; no server module is deployed (`CLOSED_TEST_SERVER_TRUTH_2026-10-24.md`).

## 2. GAPS (consolidated; detail in the part named)
### 2.1 Likely severe flow bugs (static reading)
- Back from every HUD sub-screen depended on a redirect that had no production caller (fixed in CR-554 `fb9ae5fe7`; needs a Play check, A2).
- After a battle, a Gate redirect or a deck redirect the player lands on the chapter hub, not the stage played; the hub's "{n}-1" choice overrides `ReturnStageId` (B4).
- Stamina refills and the 500-Gem tester gift very likely refuse in the closed test: both require `social_network` off (A10).
### 2.2 Buttons that lead nowhere / do nothing / look dead
- Command Circuit cycle-bonus Claim has no handler (B11.1). Avatar STORY pill is always dimmed (`onOpenStory` never passed, C3). Events CLAIM credits nothing (A6). Battle Pass premium bar and status line are hidden, so taps give no feedback (A7).
### 2.3 Dead ends / no Back / no explanation
- Locked stage nodes open the popup but PLAY is disabled with no reason beyond a line of text (B5). The Stamina cost (1) is never shown before PLAY (B5, B8).
### 2.4 Two buttons to the same place / mislabelled
- Hub tile CARGO opens Missions (A4, E3). Result button "Campaign Map" opens the chapter hub (B8). Deck Builder SAVE on the Formation tab saves the deck (C1).
### 2.5 Unreachable in a real build
- Memory Expedition (hidden), the Missions popup with squad strip (`MissionsAsPopup=false`), the Cargo board (no route), Embassy Help and Donations (demo only), Guild Info modal (demo only), Empire Expedition (orphan).
### 2.6 Motion and size defects
- Not re-measured. The V4 list is the last audit; the Victory column and the building sheet were re-laid in CR-549/551/557, unseen in a build.
### 2.7 Invented or wrong data (NEW)
- Events: level 28, 420/1000 XP, fake leaderboard. Missions: Power 1000+, 1 to 3 heroes, a "5" Stamina reward, "1,000"/"50" upgrade costs. War Room objective panel hard-coded. Circuit card text is a War Room brief. Copy: Supplies "Claim up to 8 per week" (weekly claim is 4, hoard cap 8).

## 3. Not verified (whole document)
Runtime behaviour of everything (no Play check); z-order of the stage popup versus Back; whether Broken Causeway and Silent Gardens can be started in any order; the World Map tab content; which doc defines Cargo gameplay; wallet cells marked derived; the guild screens against their mocks in a built game.

## 4. Wallet pills and the 3 to 6 essential items per screen (NEW)
Rule used: only Home and the Campaign map are **stated** (HOME_HUD_MAP, NAV V4 line 460). Every other row is **derived** for BS to confirm. "None" means no persistent strip; a reward shown inside the screen (a tile, a chip) is data, not a pill.

| Screen | Pills allowed | Status | Forbidden | Essential items (nothing else) |
|---|---|---|---|---|
| Home (Empire HUD) | Gold, Gems, Stamina, Materials | **stated** | Event Medals, Market Credits, Permits | identity ring (level), four pills, rail, bottom bar, chapter panel |
| Campaign chapter hub | none | derived | all | chapter name, stages cleared n/total, stars, Gate requirement when locked |
| Campaign map | Gold, Stamina (compact) | **stated** (NAV:460) | Gems, Materials | chapter title, stage path with state, stars, Stamina, Gold |
| Stage popup | Gold, Stamina (behind the dim) | derived | Gems, Materials | stage id and title, enemy, rewards, best stars, PLAY with its Stamina cost |
| Battle result | none | derived | all | banner, stars, reward tiles, wins to next bonus, exit buttons |
| Shop (all tabs) | Gold, Gems, Stamina, Materials as context; Gems required on Card Packs and Gems | derived | Event Medals, Market Credits, Guild Contribution | pack name, price, owned, Stamina n/max with the four tiers, Gem packs with price |
| Daily Login + Quests | none (rewards shown per day or quest) | derived | Event Medals, Market Credits | day strip, today's reward, quest rows with progress, claim state |
| Friends | none | derived | all | friend rows, requests, your code, GIFT |
| Chat | none | derived | all | channels with unread, messages, composer |
| Mail | none | derived | all | letter list, body, attachment, CLAIM, DELETE |
| Events | none | derived | Gems, Market Credits, Stamina | event name, time left, next-event line, reward row, Battle Pass entry |
| Battle Pass | Gold only if any | derived | Gems (no premium yet), Market Credits | season time left, XP bar with level, free-track tiers, claim state |
| Missions (Tavern) | Gold, Materials, Stamina | derived | Gems, Event Medals, Market Credits | Tavern level and slots, per mission name, duration, cost, reward, state |
| Cargo | folded into Missions | derived | Gems | convoy state, route, timer, reward |
| War Room | none | derived | all | brief, orders left, lanes, hand, verdict |
| Vein Relay | Stamina | derived | Gems, Event Medals | goal, cost 1 Stamina, claims left, cooldown, result |
| Command Circuit | none (reward chips per trial) | derived | Gems, Event Medals, Avatar XP | three trials with state, reset timer, reward chips |
| Avatar (Info, Spells, Deck, Bonuses) | none | derived | all | level, Energy cap and Turn-1 Energy, equipped spells, deck n/slots, active synergy |
| Commander summary | none | derived | all | name and tier, level, wins to next bonus, spells, deck and bonuses |
| Deck Builder | Gold, Gems, Stamina, Materials (strip); Permits count | derived (from Collection, NAV:749) | Event Medals, Market Credits | owned cards, deck n/limit, validity, cost curve, synergy |
| Collection / Cards | Gold, Gems, Stamina, Materials, Permits n/cap | derived (NAV:749-750) | Event Medals, Market Credits | cards, filters, selected card, evolution state |
| Guild Landing | Guild Contribution only (available, lifetime) in the header | derived (GUILD SPEC 9) | Gold, Gems, Stamina, Materials strip | guild name and crest, your rank, contribution, development, six destinations |
| Guild Members + Offices | none | derived | any | rank tabs, roster, selected member, five offices |
| Guild Store | Guild Contribution (available) only | derived | Gems, Gold, Market Credits, Event Medals | items, price, stock or limit, selected detail, balance |
| Guild Research | none (costs inside the requirement list) | derived | Gems | node tree with state, selected node, requirements, progress |
| Guild Rankings | none | derived | all | season and timer, your guild rank, top 10, league, rewards |
| Guild Expedition | none (rewards shown as Guild Contribution on milestones) | derived | Gems, Gold | objectives with state, total points, attempts left this week, five milestones, week timer |
| Embassy Help + Donations | Gold (cost of a charge), Guild Contribution gained | derived | Gems | help requests, helps given, charges n/12, Gold per charge |
| Spell Loadout | none | derived | all | loadout slots, spell objects, selected spell, cost and cooldown |
| Settings, VIP | UNCHANGED from V4; no wallet rule stated | derived | n/a | n/a |

---
# Part A: Home + metagame shell screens

## 0. Build-mode legend (CHANGED)
V4's REAL/DEMO/REVIEW legend still applies. In the closed beta: **REAL** = `closed_test_sandbox` on, on an in-memory gateway; **DEMO-only** and **REVIEW-only** branches are **hidden** (`MOD_DEMO_DATA` is not defined, `ReviewBuild.IsOn` false). A screen is "live" only when its flag is on and its route exists.

## 1. Startup (StartupSoftLandingPresenter): UNCHANGED (V4 A1)

## 2. Home (CHANGED: the Empire with the UX107 HUD)
2.0 **What it is.** `EmpirePresenter` opens `EmpireWorldPilot` (3D terrain, buildings with level tags, weather); the painted 2D terrain only if the 3D world cannot open. The HUD is `EmpireHomeChrome` over it. Home has no Back. Tapping a building opens the building detail (D3); tapping the Guild Hall opens the Guild Landing.
2.1 **Identity / pills.** Ring top-left (level) opens the Avatar (Commander summary). Gold and Gems pills open the Shop on Card Packs, the Stamina pill on Supplies, Materials is display only (HOME_HUD_MAP).
2.2 **Left rail (up to six).** QUESTS (red count), EVENTS, SHOP, CHAT (only if the Chat module is on and `AgeGate.SocialAllowed`), WORLD MAP and GUILD HALL (only when their routes exist). No Mail or Friends button: both are tabs of the Social drawer. MENU (top-right) opens Settings.
2.3 **Bottom bar.** Four round buttons: STORY (chapter hub), CARDS (Collection, Deck Builder, Lineup), VANGUARD (Activities hub), SPELLS (Spell Loadout). Replaces V4's four 400x370 tiles (REMOVED).
2.4 **Chat ticker** (bottom-left, three lines; opens the Social drawer on Chat) replaces V4's compact chat bar (REMOVED).
2.5 **Opener stack and return.** Unchanged plumbing (`PushOpener`, `LeaveToOpenerOrHome`). Every sub-screen's Back returns to Home; the Home hub redirect (every 0.2 s while no screen is open) rebuilds the Empire and its weather. `GuildHallManagementCanvas` and `StoryCanvas` now count as open screens (CR-554).
2.6 **Chapter panel** (left): chapter progress with GO; GO to the Campaign map stays, GO that would only enter build mode is hidden.
2.7 **Hidden in the beta:** BUILD orb.

## 3. Social drawer and its three screens (CHANGED in detail, same shape)
Entry: Chat rail, chat ticker or Guild Hall nav MAIL. Hosts Chat, Friends, Mail as tabs (three-tab header CHAT / MAIL / FRIENDS). Sandbox gateways (Chat, Friends, Mail in memory). SPEC section "Part A" has the full per-screen data, buttons and mismatches. Changes since V4: Mail CLAIM exists and works in the sandbox (V4 said no claim); Mail DELETE exists only in the review build; the sandbox seed has 8 letters against 6 fixed rows; Friends has FRIENDS, REQUESTS and YOU views; long Chat and Mail bodies scroll (MT-211).

## 4. Vanguard / Field Operations hub (CHANGED)
Five tiles in the closed beta (V4: two): COMMAND CIRCUIT (always), GUILD EXPEDITION (Guild module on), WAR ROOM (library not empty), CARGO (sandbox on; opens Missions), VEIN RELAY (flag on). No Memory Expedition tile, no MISSIONS tile. Back from every child returns to the hub; the hub's Back goes Home.

## 5. Quests = Daily Login + Daily Quests (CHANGED)
Opened by rail QUESTS, Guild Hall nav and Campaign GO. Claim works in the sandbox. Reward text omits Gems (and the quest line omits Materials, Stamina and XP). Details: SPEC Part A item 2.

## 6. Events (CHANGED)
Opened by rail EVENTS. Shows invented values (level 28, 420/1000 XP, fake leaderboard; claim credits nothing). Today's calendar event is "Memory Expedition Week" although Memory is hidden. Battle Pass opens from here and returns here. Details: SPEC Part B item 1.

## 7. Battle Pass (CHANGED)
Premium bar and status line hidden in the closed test; free-tier claims have no XP gate (8 tiers pay 15,000 Gold at 0 XP); XP per tier disagrees with Events (1400). Premium price is `null` in code, "800-Gem" in a note, "Season 2" in the UI. SPEC Part B item 2.

## 8. Settings: UNCHANGED (V4 A8). Language picker offers en, ms, zh-Hans (`offered_languages`).
## 9. VIP: UNCHANGED (V4 A9).

## 10. Shop (CHANGED)
Four tabs: Featured, Card Packs, Supplies, Gems. The GEMS tab is hidden in the closed beta (`wallet`, `store_iap` off). Supplies: the Stamina tiers (30/60/120/240 Gems, max 4 per rolling 24 h) and the weekly Permit claim (4, hoard 8); the refill and the 500-Gem tester gift very likely refuse because they require `social_network` off. Gem catalogue: `SHOP_PRODUCT_COMMERCE_DECISIONS` (60 to 8,500) conflicts with `IAP_PLAN` and the code (150 to 7,500, Monthly Ledger, First Muster Bundle); hard-coded USD price fallbacks are forbidden by the decisions doc. SPEC Part A item 1.

## 11. ScreenMotion / MotionPolicy: UNCHANGED (V4 A11).
## 12. GAPS (Part A): see sections 2 and 4 above and SPEC "Top cross-screen mismatches".
## 13. NOT VERIFIABLE statically: as section 3.

---
# Part B: Campaign, Story, Battle, mini-games

## 0. What changed since V4
Chapter hub added; flat stage map replaces the two-level map; Gate redirect and deck redirect land on the hub; Battle auto-starts from a saved formation; Result kit re-laid; Spell icons come only from `SpellObjects3DV1`.

## 1. Entry points into Campaign / Story / Battle (CHANGED)
STORY (bottom bar) opens the chapter hub (skipped, straight to the map, only during campaign onboarding). Quests GO, Gate-blocked and deck-blocked redirects and the post-battle return also reach the hub. Home To Battle and Command Circuit START use the normal battle entry.

## 2. Opening Story + tutorial battle path: UNCHANGED (V4 B2).
## 3. Story overlay: UNCHANGED (V4 B3). `StoryCanvas` is now counted as an open screen.

## 4. Chapter hub and flat stage map (REPLACES V4 B4 "Campaign Level 1")
4a **Chapter hub (NEW).** Title CHAPTERS, one card per chapter up to `max_chapter` (3). Card: art, "CHAPTER n", name, "cleared/total stages cleared", stars. Locked by the Empire Gate level (Chapter 2 needs Gate 3, Chapter 3 needs Gate 6); a locked card is disabled with no toast. Back: the opener if given (Quests), else Home. Tap opens the map at "{n}-1".
4b **Flat stage map.** Zig-zag path of every stage in the chapter; node states cleared (stars), current, locked; prev/next chapter arrows; compact Gold + Stamina strip; Back goes to the hub (V4 said Home). **Every node is tappable**, locked ones included.

## 5. Stage popup (REPLACES V4 B5 "Campaign Level 2 / stage sheet")
Modal: "{id} {title}", three star sockets, enemy name, description, reward chips (Gold, Materials, Gems when greater than 0), "Best: n / 3" when cleared, or a locked line. PLAY enabled only for an open stage. Close X or a tap on the dim closes it. Reward chips still show on cleared stages although a replay pays nothing; the 1 Stamina entry cost is not shown; the finale Permit is not shown.

## 6. PLAY / launch path (CHANGED)
PLAY sets `ReturnStageId`, checks the Gate (toast and Empire if blocked), then the deck (Deck Builder redirect if no confirmed deck), then the `{stageId}_pre` Story if any, then Battle. Costs 1 Stamina.

## 7. Battle (CHANGED)
- **Start.** If a lineup is saved in the Deck builder (FORMATION tab, `formation_session.json`) and it places at least one unit, the Placing phase is skipped: a GET READY beat of 1.5 s, then the fight starts. Otherwise the player places cards and presses START BATTLE. A guided tutorial match always uses Placing.
- **Figures.** Live 3D figures (and skeletal clips where a rig exists) on Mid and High tiers; 2D standees on Low tier or for cards without a model.
- **Casting.** A 3.6 s cast sequence for a spell; Reduced Motion settles it at once.
- **Spells.** The spell rail icons come from `UI/SpellObjects3DV1` only; the AI casts under the same Energy and cooldown rules (Option B, owner 2026-08-22).
- **Reinforcement.** The strip shows the Resource cost the engine pays.
- Unchanged: Combat loop, LEAVE confirm, forfeit paths (V4 B7 for the rest).

## 8. Battle Result (CHANGED)
Victory: banner, star arc, chest, "YOU GAINED", three reward tiles (Gold, Materials, Gems or the first-clear Permit), level strip, buttons. One vertical column with no overlap at 1920x1080. Defeat and Draw use the Victory layout with the line "No rewards this time." The last stage of a chapter says "Chapter complete" and makes CAMPAIGN MAP the primary button. Exit labels: Home (normal match), Campaign Map (stage match; opens the chapter hub, not the stage). Replay and Retry cost 1 Stamina and are not shown up front.

## 9. Back-out / forfeit map: UNCHANGED (V4 B9).

## 10. Spell loadout (CHANGED)
One icon source everywhere (Commander, Spell Loadout, Spell Library, battle rail): `UI/SpellObjects3DV1/<spellId>`. Loadout slots 4, 5 or 6 by Avatar level (the Avatar SPELLS tab always draws 6 sockets).

## 11. Mini-games: entry matrix and gates (CHANGED)
11.1 **Command Circuit.** Hub tile, popup canvas order 40. Title COMMAND CIRCUIT, "Three trials. A stronger tomorrow.", "Resets in Xh Ym" (UTC). Cards: Broken Causeway, Silent Gardens, Forgotten Sanctum (locked until both others are cleared today). START (`Btn_Play`) launches an ordinary AI battle through the normal To Battle entry; a win calls `SoloCollectionCircuit.RecordClear` (once per trial per day, capped). Needs a confirmed deck. An abandoned trial no longer credits a later win (CR-552). The cycle-bonus Claim is inert. Card text is a War Room brief, not the battle's objective. Code pays 800 Materials per clear; the class doc says 50; the player is shown no reward. SPEC Part B item 7.
11.2 **War Room.** Hub tile (when the puzzle library is not empty). Views Entry, Board, Result. The objective panel is hard-coded. SPEC Part B item 5.
11.3 **Memory Expedition.** HIDDEN in the beta (no tile, no route; owner decision). The flag note says OFF, the value is `true`.
11.4 **Vein Relay.** Hub tile when the flag is on; 12 rounds in 30 s; costs 1 Stamina; reward 100 Gold + 30 Materials; claims 3 per day. SPEC Part B item 6.

## 12. GAPS (Part B): sections 2 and 4 above. ## 13. NOT VERIFIABLE: as section 3.

---
# Part C: Cards / Deck / Avatar / Pack Open / Permit / Age / Bazaar

## 0. Entry map (CHANGED)
Cards: bottom bar CARDS, Shop pack open, Commander "EDIT DECK" (returns to Home, not the Avatar). Avatar: identity ring, Spell Loadout back-link. Bazaar, Pack Open overlay, Purchase Success, Permit, Age: UNCHANGED from V4 C4.

## 1. Deck Builder (CHANGED)
Shell tabs CARDS, FORMATION (V4: LINEUP), DECK. The strip shows Gold, Gems, Stamina, Materials (derived). SAVE on the Formation tab saves the deck, not the formation; the lineup persists to `formation_session.json` (V4: session-only), and a saved lineup now starts the next battle (Part B7). DECK 1 and DECK 2, the compare panel and DECK INFO exist and V4 did not describe them. Search and the class, rarity and cost filters of `DECK_BUILDER_SPEC` are missing. SPEC Part C item 4.

## 2. Collection / CARDS (UNCHANGED in structure; the Cards detail was re-laid: art and 3D figure clipped to the frame, name and description under the frame, one shared sharp animated figure viewer, GUI-4.2 and CR-551).

## 3. Avatar and Spell Loadout (CHANGED)
3a **Commander summary** (first view): hero in the 3D viewer (sharp, idle animation), name and tier crest, level strip with wins to next bonus, deck bonuses, spell loadout orbs, battle deck row, SPELL LOADOUT button, achievements cabinet, LEVEL INFO. The STORY pill is dead.
3b **Tabbed view** (LEVEL INFO): INFO (data lines and the reward panel; tab titled "NEXT LEVEL REWARD" but shows current values), SPELLS (6 sockets always, MANAGE), DECK, BONUSES. SPEC Part C items 1 and 2.
3c **Spell Loadout picker:** see Part B section 10.

## 4. Pack Open, Purchase Success, Permit, Age, Bazaar: UNCHANGED (V4 C4).
## GAPS (Part C): sections 2 and 4 above.

---
# Part D: Empire

## 0. How the Empire is entered / left (CHANGED)
The Empire IS the Home (Part A section 2). It is never left by a Back; sub-screens open over it and Back rebuilds it. The Home hub redirect restores it.
## 1. EmpirePresenter HUD (CHANGED): the UX107 HUD of Part A section 2. The Empire's own header is hidden.
## 2. The scene (CHANGED)
2.1 **3D world first** (`EmpireWorldPilot` with weather, wind, level tags); the 2D living scene and the painted terrain only as fallbacks. 2.2 **BUILD and move mode:** implemented only on the 2D living scene; hidden on the 3D Home for the beta. The 3D build mode is a post-beta feature. 2.3 **Activity markers on the world:** not on the 3D Home (the HUD carries the navigation).
## 3. Building detail (CHANGED, UX75)
One screen: one backdrop (the city painting with one shade), the building art (tier render, 1000 px, in a clipped stage ending at x 1262), the side sheet on the right (title plate, LEVEL, Upgrade Cost, Effect, NEXT, status line, UPGRADE or COLLECT, close). Upgrade starts a project and returns to the Empire; the countdown shows on reopening and the sheet flips to COLLECT when the timer ends while open (CR-553). Tapping the Guild Hall opens the Guild Landing instead.
## 4. GuildHallEntryPresenter as reached from Empire: Part E section 4.
## 5-7. Fallback path, routes out, unreachable code: UNCHANGED in kind; routes out are the HUD routes.
## 8. GAPS (Part D): BUILD hidden; Empire Expedition orphan.

---
# Part E: Frontier shell, Guild, other activity screens

## 0. GATES (CHANGED)
Closed-test flags as in "How to read". `ReleaseFlags.Gate(Module.X)` is true for Realm, Mail, Guild, Chat, Friends, Safety, Daily Login and World Map whenever `closed_test_sandbox` is on. Missions/Cargo tile: sandbox or social on. The flag notes contradict their values (`_memory_expedition`, `_world_map`).
## 1. How a real player reaches each destination: Part A section 4 (hub) and section 2 (rail).
## 2. Field Operations hub: Part A section 4.
## 3. Frontier shell (CHANGED)
3a **Missions (Tavern, UX74, clean plate).** Reached only via the hub tile CARGO. Data: Tavern level, mission slots, three mission cards (Patrol, Relic Rescue, Vein Convoy), upgrade cost, recent results. Rewards Gold and Materials (register row 116); the code also shows an invented Stamina chip and invented Power/Heroes defaults. Squad strip only in the dead popup layout.
3b **World Map (UX74).** Tab shown (`world_map` true); content not re-read.
3c Territory: UNCHANGED. 3d **Cargo:** no route; the board exists in code. 3e **Vein Relay:** Part B 11.4. 3f Rankings, 3g Research: guild versions below.
## 4. Guild Landing (CHANGED, GUILD SPEC section 1)
Hub: crest and guild name, two Guild Contribution counters (AVAILABLE, LIFETIME), development bar, office pill, four destination tiles in the beta (Members, Research, Store, Rankings; mock shows six), side buttons CHAT, OFFICES, GUILD EXPEDITION, LEAVE (sandbox). No-guild state: CREATE and JOIN cards. Header wallet: Guild Contribution only. No Gold/Gems strip. Donations, Embassy Help and Info are demo-only (hidden).
4a **Guild Store.** Shelf grid plus one detail panel and one balance; price in Guild Contribution; must not sell Gems, Event Tokens or Market Credits (MOS v1.2 11.6).
## 5. Guild Members + Offices (CHANGED, rebuilt to the mock in WH-GUILD-1)
Rank tabs with counts, roster, selected member strip with the rank-gated commands (R1 to R5), five offices with holder and days left. No currency.
## 6. Guild Expedition (CHANGED, CR-GUILD-1)
Drawn only from the `GuildResearchExpedition3DV1` kit. Left: 11 objectives (two columns of native Expedition_Row pieces: icon, name, points, Open or Done). Right: the selected-objective card on the Expedition_Frame banner (788x225), the objective's points and state, a stats strip (total points, attempts left this week, reset timer to Monday 00:00 UTC), the milestone ladder 100 / 250 / 400 / 700 / 1000 with the Guild Contribution each pays and Locked / Ready / Claimed, and exactly three buttons USE ATTEMPT, SUBMIT OBJECTIVE, CLAIM MILESTONE (grey when nothing is ready; RETRY appears only after a confirmed error). Points shown are the points the call awards (sandbox 80 to 200; deployed module 40 to 200); milestone rewards sandbox threshold/10, deployed 25/35/40/45/55. No wallet, no Gems, no left rail. Copy says "per week"; the server consumes attempts per UTC day.
## 7. Other activity screens (CHANGED)
7a Command Circuit: Part B 11.1. 7b Memory Expedition: hidden. 7c War Room: Part B 11.2 (also opened by a Circuit trial in V4; no longer). 7d Empire Expedition: orphan. 7e Entry points owned by other scopes: Part A.
## 5b. Guild Research and Guild Rankings (hosted in the Frontier shell, opened from the Landing)
Research: node tree with depth columns and prerequisite links, detail drawer with requirements and START; demo nodes are bound (FR-352); must not show Research Points or Guild Materials (they do not exist). Rankings: top 3 podium, list 4 to 10, a "YOUR GUILD" strip, season and time left; league and rewards only once real. Layout archetypes for all guild screens: GUILD SPEC section 11.
## 8. GAPS (Part E)
Mock-versus-build gaps for the guild screens are listed in GUILD SPEC sections 10 and 12; the mocks' Daily/Monthly tabs, wallet, left tab column, full-height NPC plates and invented item or node names have no code or doc support and must not be built.
## 9. Changed since V4: this document. ## 10. NOT VERIFIABLE statically: section 3.
