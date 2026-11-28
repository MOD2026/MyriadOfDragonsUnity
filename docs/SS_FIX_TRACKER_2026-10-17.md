# Screenshot fix tracker (CC13, 2026-10-17). One row per screen from the owner's screenshots (14-16 Oct). Updated by CC13 after each compare image is OPENED. DONE = compare matches the mock's regions. Status words: DONE / PARTIAL / QUEUED (in a room prompt, not started) / FROZEN / SKIP.
| # | Screen | Mock | Kit | Room | Item | Status |
|---|---|---|---|---|---|---|
| 1 | Landing | UX91 (review build: one Continue) | LoginOnboarding3DV1 | CR | CR-189.1 label fit | PARTIAL |
| 2 | Home (Empire map) | Empire map | Home3DV1 | CR | CR-188 #5 | QUEUED |
| 3 | Empire map building plates | Empire_BuildingPlateStates | Empire3DV1 | CR | CR-188 #6 | QUEUED |
| 4 | Building detail | UX75 side sheet | EmpireBuildingSheet3DV1 | CR | CR-188 #7 | QUEUED |
| 5 | Avatar | UX44 | Avatar3DV1 | CR | CR-188 #10 | QUEUED |
| 6 | Spell Loadout / Library | UX73, UX86 | SpellLibrary3DV1 | CR | CR-188 #9 | QUEUED |
| 7 | Cards + Evolution | UX89 | Cards3DV1 | CR | CR-188 #4 | PARTIAL (tiles done) |
| 8 | Deck | UX60 Deck | Cards3DV1 | CR | CR-188 add-on | PARTIAL |
| 9 | Lineup | UX60 Formation | Lineup3DV1 | CR | CR-190 | PARTIAL |
| 10 | Battle placing + combat | BattleArena_V3 | Battle3DV1 | CR | done CR-184b/187 | DONE |
| 11 | Victory / Defeat | UX17 | Result3DV1 | CR | CR-189.1 | PARTIAL |
| 12 | Pack reveal | SHOP 09_CardReveal | Cards3DV1 | CR | CR-188 #11 | QUEUED |
| 13 | Quests / Daily login | UX73 Quests | DailyLogin3DV1 | CR | CR-183.1b | DONE |
| 14 | Settings | UX73 Settings | Settings3DV1 | CR | CR-188 #8 | QUEUED |
| 15 | Age / Link / Delete / Report | UX83, UX85 | LoginOnboarding3DV1 + Progress3DV1 | CR | CR-188 #12 | QUEUED |
| 16 | Tutorial | UX200 WaveA | Tutorial3DV1 | CR | CR-188 #13 | QUEUED |
| 17 | Level-up / XP | Progress3DV1 | Progress3DV1 | CR | CR-189.3 | QUEUED |
| 18 | Shop packs + detail | UX63, UX77 | Shop3DV1 tall | WH | WH-92 #4 | QUEUED |
| 19 | Supplies | UX72 | Shop3DV1 | WH | WH-92 #4 | QUEUED |
| 20 | Purchase confirm | Progress3DV1 | Progress3DV1 | WH | WH-93.4 | QUEUED |
| 21 | Guild hub | GUILD ref | GuildLanding3DV1 | WH | n/a | DONE (earlier) |
| 22 | Guild Members + Offices | UX65 | GuildMembers3DV1 | WH | WH-92 #5 | PARTIAL |
| 23 | Guild Research / Store / Rankings / Embassy / Donations | UX62, UX59, UX87 | Guild*3DV1 | WH | WH-92 #5 | QUEUED |
| 24 | Frontier tabs | UX41 FrontierHub | Chrome3DV1 TabTrio | WH | done fd5fd0bd | DONE |
| 25 | World Map | UX74 | WorldMap3DV1 | WH | frozen (BE) | FROZEN |
| 26 | Vanguard hub | UX55 | FieldOperations | WH | done | DONE |
| 27 | Command Circuit | UX76 | CommandCircuit3DV1 | WH | WH-92 #11 leftovers | PARTIAL |
| 28 | Vein Relay | UX76 | VeinRelay3DV1 | WH | WH-92 #12 leftovers | PARTIAL |
| 29 | War Room picker + puzzle | UX41, UX78 | WarRoom3DV1 | WH | WH-92 #6 | QUEUED |
| 30 | Memory Expedition | Tree of Knowledge | ExpeditionScreens3DV1 | WH | 07ebb0d2 | DONE (review) |
| 31 | Empire Expedition | UX205 | ExpeditionScreens3DV1 | WH | WH-92 #2 | QUEUED |
| 32 | Cargo | UX205 | ExpeditionScreens3DV1 | WH | WH-92 #3 | QUEUED |
| 33 | Tavern / Missions | UX64, UX74 | Tavern3DV1 | WH | WH-92 #7 | QUEUED |
| 34 | Campaign map + stage card | UX75 | Campaign3DV1 | WH | WH-92 #8 | QUEUED |
| 35 | Story dialogue | UX79 | Story3DV1 | WH | WH-92 #8 | QUEUED |
| 36 | Chat / Mail / Friends | UX81, UX62 | MailChat3DV1, Friends3DV1 | WH | WH-92 #9 | QUEUED |
| 37 | Events hub + Battle Pass | UX63, UX17 | ActivitiesHub3DV1 | WH | WH-92 #10 | QUEUED |
| 38 | Opening cinematic in Windows build | n/a | n/a | WH | WH-93.1 | QUEUED |
| 39 | Audio (menus, Home, UI sounds) | n/a | n/a | CR | CR-216 | DONE 2026-10-18 (AN-31 files bound: UiAudio.cs AudioService, click hook, home/battle theme fade; commit cd959756). Not heard on device: NOT VERIFIED |
| 40 | Shared chrome (back, wallet, rail, tabs) | n/a | Chrome3DV1 | CR | CR-188 #5 with Home | QUEUED |
SKIP for review: Academy, VIP, Bazaar, Permit screen, account restricted, guild create/join, Journal, Guild Expedition (hidden).
Capacity: CR 13+ items, WH 12+ items, both rooms one screen at a time.

## ADDENDUM (CC13, 2026-10-17): the approved mock folders hold 58 screen mocks; the capture harness (MockProofCapture) can photograph only ~20 of them. A screen without a capture cannot be judged, so "no capture" is itself a defect. Rows below were missing from the first tracker. CAP = capture method exists (Y/N).
| # | Screen | Mock | Room | CAP | Status |
|---|---|---|---|---|---|
| 41 | Activities hub (5 tiles) | UX41_ActivitiesHub_Revised, Activities_Hub_5tiles_SAMPLE | WH | N | QUEUED |
| 42 | Quests hub | UX41_QuestsHub_Revised | CR | N | QUEUED |
| 43 | Featured caches (Shop) | UX77_Featured_Caches | WH | N | QUEUED |
| 44 | Missions | UX74_Missions, UX64_Missions | WH | N | QUEUED |
| 45 | My Rankings (Frontier) | UX74_Rankings | WH | N | QUEUED |
| 46 | Journal | UX64_Journal | - | N | SKIP (beta scope open) |
| 47 | How-it-works info panels | UX90_HowItWorks_Info_RewardLimit | CR | N | QUEUED (D113-7) |
| 48 | Story micro icons | UX79_StoryMicroIcons | WH | N | QUEUED (Story) |
| 49 | Story choices | UX85_StoryChoices | WH | N | HELD (D125 choices not in beta) |
| 50 | Login / Welcome / Create / Verify | UX91_LoginOnboarding | CR | N | HELD (review build: one Continue) |
| 51 | Account restricted | UX92_AccountRestricted_Neutral | - | N | SKIP |
| 52 | Bazaar browse/sell/listings/wallet | UX82, UX84 x3, UX63_Bazaar | - | N | SKIP (gated) |
| 53 | Tavern | UX64_Tavern | WH | N | QUEUED |
| 54 | Chat drawer / Friends / Mail | UX81, UX62_MailInbox | WH | N | QUEUED |
| 55 | War Room x2 | UX41, UX78 | WH | N | QUEUED |
| 56 | Guild Research / Store / Rankings / Embassy-Donations | UX62, UX59, UX87 | WH | N | QUEUED |
| 57 | Guild Expedition | UX76_GuildExpedition | WH | Y | HIDDEN in review build |
| 58 | Campaign L2 stage card, Story dialogue | UX75, UX79 | WH | N | QUEUED |
Screens with NO capture method today: 30+ (every row marked N, plus Home route variants). Rule from now: a room adds a MockProofCapture method for each screen it rebuilds BEFORE reporting it.

## STATUS 2026-10-17 evening (CC13, from opened compare images and git, not from room reports)
ACCEPTED (14): Battle placing+combat, Victory/Defeat+reward tiles, level-up popup + result progress strip, confirm modal, Quests, Lineup, Guild hub, Frontier tabs, Vanguard hub, Memory (review quality), Empire Expedition (review quality), Vein Relay (review quality), Command Circuit (review quality, 3 leftovers), Deck tiles.
PARTIAL (7): Deck (grid/curve/tabs), Cards (tiles only), Landing (label fit), Guild Members (WH on hold for UX frames, now cut), Shop detail (tall panel cut, WH not rebuilt), World Map (frozen, demo version pending), Campaign (structure exists; NO capture yet).
NOT STARTED (about 30 of 58 mocked screens): Home, Empire plates, Building detail, Avatar rebuild, Settings, Spell Library, Pack reveal, Age/Link/Delete/Report, Tutorial, Cargo, War Room picker (poor) + puzzle, Missions, Tavern, Story, Chat/Mail/Friends, Events, Battle Pass, Guild Research/Store/Rankings/Embassy/Donations, Activities hub, Featured caches, My Rankings; audio; Windows opening clip (code landed, unverified).
ART: every mock exists; every proven-missing piece is drawn and cut. UX/GUI/AN have nothing owed. The remaining work is CR (about 13 screens) and WH (about 20 screens).
NUMBERS: harness + number sheet done (CR-198); BS/AD reviewed; CR-200 (variants + checks) pending; decisions pending: HP formula, stamina budget, materials curve, deck 7-15, MOS line x4/x6/x8.
