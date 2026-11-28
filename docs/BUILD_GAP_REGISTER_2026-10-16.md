# Build gap register (CC13, 2026-10-16): owner screenshots + history vs the latest captures
Method: (1) the owner's 63 screenshots (14-15 Oct, build 41748a24 .. af37b1c9 era) re-opened on 4 contact sheets; (2) handover/OWNER_UI_COMMENTS_TRACKER_2026-10-14.md, UI_FIX_BOARD_2026-10-14.md, CC12_SCREENSHOT_DIAGNOSIS_2026-10-12.md (about 70 owner defects); (3) the NEWEST harness capture of each screen opened by CC13 (not code references). A capture is not the owner's acceptance: the owner's play-through of the review build stays the gate. VERDICT: SEEN-OK / SEEN-DEFECTS / UNSEEN (code committed, no capture) / NOT-BOUND / NO-EVIDENCE.

| # | Screen | Owner screenshot defect (old build) | Newest evidence (CC13 opened) | Verdict | Room / next |
|---|---|---|---|---|---|
| 1 | Landing | ghost text layer, terms line | CR-171.1 capture: one Continue (Review Build), note clear of crest | SEEN-OK | done |
| 2 | Home / Empire | tags over buildings, flat chat/event boxes, empty rail | home_work capture: scene good, review tag; left rail near empty; chat/event boxes not captured | SEEN-DEFECTS (minor) | CR (Home owner) |
| 3 | Building detail | text off plates, dark box around the render | CR-171.2: render feathered, cost/balance ok; effect text wraps to 3 lines | SEEN-DEFECTS (minor) | CR |
| 4 | Avatar | overlaps, raw tags | avatar_work: clean | SEEN-OK | done |
| 5 | Spell Library | clipped panels, flat blue/red buttons | spells_work: 2D buttons on a 3D scene | SEEN-DEFECTS | CR (SpellLoadoutPicker) |
| 6 | Quests / Daily Login | wrong title, empty boxes, two CLAIMs | quests_862c61b6: day cards ok, GO/CLAIM ok, backdrop and panel not UX73 | SEEN-DEFECTS | CR-172.1 |
| 7 | Guild (hub, members, rankings, donations, embassy) | flat boxes, overlaps, DEMO badge over headers | wh73c/d captures: landing, members, rankings opened: good; Store, Research captured but NOT opened | SEEN-OK (4 of 6) / UNSEEN (Store, Research) | WH: open them |
| 8 | Frontier Tavern / Missions | label gap, dev strings | no capture; Tavern3DV1 has 0 code references | NOT-BOUND | CR-172.2 |
| 9 | World Map | text/empty rows, see-through panel | CR-171.3 capture good; selected-node state never captured | SEEN-OK (state unseen) | CR: capture selected node |
| 10 | Vanguard hub | subtitles | vanguard_work: finished | SEEN-OK | done |
| 11 | Command Circuit | CLEARED text hidden, buttons below card | WH-77.1 (2739ad07) capture opened: kit plates bound, but flat navy screen (no backdrop), three EMPTY plates above the cards, first card has an empty button plate (no PLAY label), title touches the top plate edge | SEEN-DEFECTS | WH-77.1b |
| 12 | Vein Relay / Cargo | empty panel, titles over frame | circuit/cargo old; VeinRelay3DV1 0 references | NOT-BOUND | WH-77.2 |
| 13 | Memory Expedition | status off-centre, CLAIM always on | memory_work: painted arches bare | NOT-BOUND | CR-168.3 |
| 14 | War Room | transparent record cards | no capture | NOT-BOUND | CR-168.2 |
| 15 | Shop | text off plates, empty detail panel | shop packs capture: shelf good, detail half empty | SEEN-DEFECTS | WH (Shop owner) |
| 16 | Cards / Evolution | raw requirement text, flat chips | cards_work: old layout | NOT-BOUND | CR-170.1 |
| 17 | Deck | rule line off edge, brown/navy mix | deck_work: old | NOT-BOUND | CR-170.2 |
| 18 | Lineup | caption clipped, no board | 24eda7e9/c6ca831f: stone board bound; plates touch ornaments | SEEN-DEFECTS (minor) | CR |
| 19 | Settings | flat rows, overlapping labels | settings_work: overlaps remain | SEEN-DEFECTS | CR (Settings owner) |
| 20 | Friends / Chat / Mail | empty rows, flat | Chat+Mail opened: good (demo data); Friends3DV1 landed, NOT captured | SEEN-OK (Chat, Mail) / UNSEEN (Friends) | WH |
| 21 | Battle Pass / Events hub | dev wording, flat boxes | BattlePass3DV1 landed (WH-63), NOT captured; Events hub not bound | UNSEEN / NOT-BOUND | WH |
| 22 | Campaign L1/L2 | boxes, node spots | campaign_5a4ef092: parchment card, stars, ENTER: good; Next-stage arrow pieces unbound | SEEN-OK | done |
| 23 | Story | empty name plate, large empty box | story_768db6ae: portrait card, plate, AUTO/SKIP: good, narrower box | SEEN-OK | done |
| 24 | BATTLE (placing, combat, victory, defeat) | rectangular window over the stage, leaked slot frames, buttons over slots, hand 9 missing, empty spell rail, victory dev text (B1-B9) | NO CAPTURE METHOD EXISTS in MockProofCapture (no Battle test); CR-129/130/131 'landed, unseen' | NO-EVIDENCE: the CORE LOOP | CR-174 FIRST |
| 25 | Tutorial | cue overlays | none | NO-EVIDENCE | after Battle |
Also unseen: Bazaar (gated in release, demo?), Academy research, Activities hub, Frontier hub, Result screen (Result3DV1 0 references), pack reveal.

## Ranking by player impact for the beta
1. Battle (24) and the Result (victory/defeat/rewards): the core loop has no visual proof. 2. Cards -> Deck -> Lineup flow (16, 17, 18): the first screens a new player must use. 3. Home/Empire (2, 3) and Quests (6): daily loop. 4. Shop (15), Spell Library (5), Settings (19). 5. Frontier/Tavern/Circuit/Vein/Memory/War Room (8, 11-14). 6. Guild extras, Friends, Events (7, 20, 21). 7. Parked: Guild Expedition, Bazaar, tutorial cues, Empire ground.

## VISUAL RE-JUDGEMENT 2026-10-16 (owner order: judge mock vs capture side by side, never code). 19 screens compared at 1920x1080 on contact sheets (mock left, capture right). OVERRIDES the verdict column above wherever they differ.
GOOD (matches the mock's structure): Vanguard hub, Avatar (layout differs from UX44 but is a finished 3D screen), Campaign (card on banner, nodes), Story (portrait + plate + AUTO/SKIP; mock has no portrait).
CLOSE, small fixes: Building detail (mock has a palace backdrop; build is a castle on dark), Shop packs (shelf matches; right detail panel is empty: no rewards list/odds/BUY like the mock), Lineup (board ok; mock is a torch-lit arena, build is a bright daylight hall; plates touch ornaments), World Map (mock has node icons, name labels, a rich right panel with REWARDS and EXPAND; build has no node icons, empty right column, no compass), Landing (mock is a WELCOME screen with provider buttons: deliberately not built in the review build).
FAR FROM THE MOCK: Quests (mock = parchment study with 7 reward medallions and four parchment rows with progress bars and GO; build = green arena, tiny day cards, empty rows), Settings (mock = left rail with icons, panels with sliders, a profile card with portrait, language, account, help; build = floating text over a sunset, overlaps), Spell Library (mock = left loadout list, grid of spell icons, right detail panel; build = 3D spell pedestals in a hall with 2D buttons: a different design), Cards/Evolution (mock = dense unified screen with big card detail, grid, evolution panel; build = old tile layout), Deck (mock = red-curtain study with a large card grid and cost curve; build = dark panels), Command Circuit (mock = three painted trial cards with START/CLEARED/LOCKED and a hall; build = flat navy with empty plates), Chat (mock = dark drawer with avatars, timestamps and a report popover; build = blue stone frame with 2 text rows), Mail (mock = parchment letters with attachments, CLAIM and DELETE; build = blue stone frames), Guild Members (mock = bright member portraits grid and office thrones; build = dark hall with small rings: a different layout).
NO BATTLE CAPTURE EXISTS: the harness has no Battle test. The Battle screens in the owner's 63 screenshots are the reference (arena + grid + hand + HUD); no fix has been seen.
ROOT CAUSE (CC13): rooms were accepted on 'kit bound + capture exists', never on 'does it look like the mock'. From now on a screen is accepted only when CC13 has the compare image (mock | capture) open and the structure matches: same regions, same hierarchy, same art family. A kit that cannot produce the mock (parchment vs blue stone) is a KIT problem and goes to UX, not to a binder.
