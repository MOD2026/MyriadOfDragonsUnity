# Owner-view capture audit (CR, 2026-11-26)

Harness: `Assets/Tests/Editor/MockProofCaptureOwner.cs` (class `MockProofCapture`, tests `Owner_*`, 22 screens x 2 sizes = 44 PNGs, run `Owner_` filter, 44/44 built, 0 BUILD ERROR).
- Flags: `Assets/Resources/Config/release_flags.json` is parsed and applied as ONE snapshot (closed_test_sandbox true, battle_v2 true, avatar_3d_hero false, beta_unlock_all true, battle_pass false). The Editor ignores the file's `battle_v2` and `beta_unlock_all`, so those two are forced to the file's values. `ReviewBuild` is off (the player has no review trims). No per-screen flag overrides.
- Window: every screen is rendered into a 1257x707 target and into 1920x1080. The Battle applies `ForScreen(w,h)`: 1257x707 selects Compact1280.
- Output: `artifacts/owner_<screen>_<1257|1920>.png` plus a `.txt` per PNG (every enabled Text with its rendered px size; `SMALL` = under 14 px). The px in the 1257 txt are SCREEN px (what the owner sees at his window, 0.655 of the 1920 reference); the 1920 txt is the design-space size. So a screen with `SMALL` rows at 1257 but none at 1920 is fine at design size and too small only in his window; a screen with `SMALL` rows at both is under 14 px by design.
- Profile: a plain beta profile (12k Gold, 300 Gems) for Shop/Events/social; the 85-card demo profile for Home, Avatar, Cards, Deck, Formation, Pack reveal. Mock gateways supply the social/guild data (no network).
- Harness fixes made on the way: the screens' own render-texture cameras are rendered before the capture (the building window was an empty disc); under Battle V2 the first enemy spell with a clip opens an opaque full-screen `SpellClipPanel` (VideoPlayer, never prepared in EditMode) which made the whole battle capture black: the harness hides that panel.
- Read: all 22 PNGs at 1257 and the 1920 PNGs of Home, Avatar tabs, Events, Guild Expedition and Battle; the other 1920 PNGs are the same layout at design size (the canvas scales; the txt font stats are produced for all of them).

Defects are what is visible in the PNG. "Small" counts are from the txt (1257 / 1920).

## Home (`owner_home_*`)
The new map plan is rendered: one diagonal road, Castle top-left, Barracks+Gate cluster right, trees, a white mist blob at the centre-bottom.
- Only 3 buildings are visible (Castle, Barracks, Gate); the other 8 kinds are not in the frame.
- The Barracks and Gate stack on one spot; their labels collide ("BARRAC.." under "GATE LV 24"), and the +/- zoom and target buttons sit on top of the building.
- The ground is a flat very dark olive with no pads or paths between buildings; the road is a single blurred diagonal strip that ends in mid-field; large empty dark areas (left centre, top right).
- The white mist blob has a hard edge and sits on the road.
- Right-hand hero portraits (3) overlap the right edge of the Gate.
- Text: 1 SMALL at 1257 (the rail captions), 0 at 1920.

## Avatar, INFO tab (`owner_avatar_tabs_*`)
- The panel header prints "YOUR AVATAR" and "LEVEL BONUSES" on top of each other (two texts in one box).
- Stat rings: the captions (RESOURCE CAP, STARTING HEALTH, LEVEL) are 10-11 px at 1257 and sit under the ring ornament, touching it; a third ghost caption is visible behind the middle ring ("..RN.." at the top).
- Two empty slim bars (top and bottom of the panel frame) with nothing in them.
- "ACTIVE AVATAR" caption is cut by the hero's head/staff; the hero (2D painted, correct) overlaps the left strip edge.
- Bottom note "Cosmetic only..." 13 px at 1257 and runs under the avatar strip.
- Small: 92 at 1257 (most are hidden-section texts counted as enabled), 0 at 1920.

## Avatar, DECK tab (`owner_avatar_deck_*`)
- The dark cover is wider than the baked panel frame: gold frame fragments stick out at the left (x~455) and right (x~1100) edges around the cover.
- The ten deck cards float in the middle with large empty areas above and below; EDIT DECK is the only action.

## Events (`owner_events_*`)
- The top header box is empty: a pill "2D 18H" floats alone in it; the title and the "DRAGON FESTIVAL" text sit behind the lower panels as a dark ghost (large dark title at the panel boundary, "NEXT EVENT: SEASON BOUNDARY IN 4D 7H" overlapped by the Battle Pass panel).
- "4" floats on the seam between the Battle Pass and Season panels.
- No events list at all (only the Battle Pass entry and the season text); the Battle Pass panel has big empty areas; "CLOSED TEST DATA" tag clipped at the top right.
- Note: with battle_pass false (shipped) the Events screen only builds because beta_unlock_all is on.

## Tavern (`owner_tavern_*`)
The capture shows the FLAT LIST (Tavern Lv 3 row + three mission rows) over a tavern photo, not the poster scene with three mission cards that the owner's build shows. Row plates are cut at the right edge (button plates clipped), the header pills (MISSIONS / MY RANKINGS) sit over the chandelier art; mission rows are legible; 0 SMALL. Which presenter the owner's build uses is unresolved here.

## Embassy (`owner_embassy_*`)
- The list is clipped at the bottom of the parchment frame (last row cut mid-text, no scroll affordance) and the DONATIONS button below is a separate plate; the "HELP ALL (4)" plate overlaps the frame's top curtain.
- 20 texts under 14 px at 1257 (AVAILABLE / LIFETIME / GUILD DEVELOPMENT captions at 11 px), 0 at 1920.
- Red dot on the title plate is unexplained.

## Guild Members / Offices (`owner_guild_members_*`)
- Member rows: the name plates overlap the rank badges (R5/R4 labels cut by the plate); the row buttons (circle at right) are clipped by the panel edge.
- The Authority tab button overlaps the MEMBERS title ribbon; the five rank filter pills are cut at the right edge ("21 (4)" clipped).
- Offices: role labels are two-line caps at the edge of the column (GUILD CHAMPION cut at the right); the selected-office bar (MASTER BUILDER, two empty pills) overlaps the frame; the lower action row (TRANSFER LEADERSHIP / EDIT GUILD / DISBAND) is small and crowded.
- 49 SMALL at 1257, 0 at 1920.

## Guild Expedition (`owner_guild_expedition_*`)
- Left panel heading "EXPEDITION OBJECTIVES (11)" is half hidden behind the shield ornament (9 px at 1257, unreadable); group titles SCOUT / SUPPLY / PROGRESS are 7 px at 1257 and about 11 px at 1920 (81 of 85 texts under 14 px at BOTH sizes).
- Objective rows are black plates laid over the parchment, hanging past the panel's right edge; the rank numbers are hidden by the plate.
- Right panel heading "MILESTONE CONTRIBUTION" is hidden behind the shield (only "CONTRIBUTION" visible); milestone rows are dark plates over grey tags with 9 px text.
- Centre: CLAIM MILESTONE overlaps SUBMIT OBJECTIVE; "ATTEMPTS BANKED: -/6" shows a placeholder dash; TOTAL / ATTEMPTS / RESETS pills have text touching the dividers.
- "READY." text floats top right.

## Friends (`owner_friends_*`)
- "Since Nov 2023" wraps to two lines under each name and runs into the GIFT chip and the green online dot.
- The action buttons (VISIT, ADD, REMOVE, MESSAGE) have their plus icon overlapping the label (REMOVE, MESSAGE).
- Status line "Friends: 9 relationship(s)." floats at the top; "Pick a friend in the list to see their card." sits under the actions while a friend IS selected (contradiction); the list shows 5 of 6.
- 14 SMALL at 1257, 0 at 1920.

## Chat (`owner_chat_*`)
- The message list is broken: rows show only an avatar circle and a name/time, no message text; rows poke out above the panel frame (top row cut by the wing ornament) and a "Guild" label ghost sits behind them.
- Large empty panel body, a thin empty bar under the panel (an unused input?), SEND button over the frame corner.
- Channel tiles are fine (7 channels; captions "Read-only" small).
- 3 SMALL at 1257.

## Inbox (`owner_inbox_*`)
- Readable. Mail rows: sender (9 px at 1257) and date (11 px) are small, the right-end circle in each row is empty.
- "MAIL" title at 1257 touches the back button area; the attachment box is an empty beige panel.
- 18 SMALL at 1257, 12 at 1920 (sender/date lines under 14 px by design).

## Pack reveal (`owner_pack_reveal_*`)
- A ghost rectangle (a faded list/scrim) shows behind the title and the counter plate; the left/right dragon corner pieces are cropped rectangles with hard edges; a "SKIP" plate is clipped.
- The NEW tag overlaps the rarity number on each revealed card (the numeral is hidden by the word).
- Card rarity ribbons show different heights; the two unrevealed backs are fine.
- 0 SMALL.

## Formation (`owner_formation_*`)
- Lane labels FRONT / MIDDLE / BACK are painted on the lane plates but overlapped by the lane emblem (the first letter is cut).
- The left stats panel: "CLASH WINDOW VS" and the bars have empty value slots; RECOMMENDED / SAVE captions are cut at the frame bottom; the three right-hand buttons are fine.
- The bottom deck strip: the 10 cards are in, three empty slots to the right; selection ring on the first card.
- 28 SMALL at 1257, 0 at 1920 (bonus text 10-11 px at his window).

## Cards (`owner_cards_*`)
- Detail column: the skill description rows are 11 px at 1257 and sit on small dark plates that hug the text; the EVOLVE label button and the "LOCKED - Needs a spare copy" line are tight to each other.
- The card name plate (SPARTAN WARRIOR) is wrapped in two lines; in the grid the rarity caption plates (SPARTAN, DRAGON, MARSH...) are cut at the bottom of each card and "OWNED: 85" overlaps the last row.
- The "IN DECK" label overlaps the rarity number; a large empty area below the evolution rows.
- 30 SMALL at 1257, 0 at 1920.

## Deck (`owner_deck_*`)
- The left list card captions are cut at the bottom of each card (name plates half hidden by the next row) and the grid runs under the panel frame.
- Right-hand statistics block is dense, 34 texts under 14 px at 1257; the DECK 2 hint text overlaps the table; "Fills your strongest cards. Saved on confirm." wraps over SAVE DECK.
- 0 at 1920.

## Shop, Featured (`owner_shop_featured_*`)
- The back button plate is cut at the left edge (a second plate behind it); tab labels (FEATURED, CARD PACKS, SUPPLIES, GEMS) sit on plates with uneven sizes; the detail panel text lines are truncated ("Per purchase: 23.86% to get at least one 5 star or", cut) and the pity line is cut at the panel edge.
- Chest plates are fine; 8 SMALL at 1257, 1 at 1920.

## Shop, Card Packs (`owner_shop_packs_*`)
- A beige/brown rectangle at the top right (behind the wallet pills, empty) is a stray plate.
- The detail panel has a large empty middle (between the picture and DROP ODDS); pack draw lines are 11 px at 1257 and 11 px at 1920 (23 SMALL at both sizes); the red price numbers on gold plates have low contrast.

## Shop, Supplies (`owner_shop_supplies_*`)
- Double back-button frame at the top left; stamina rows' sub-lines (+50 STAMINA, NEXT TIER ONLY...) are small and low contrast on the tan plates; the tab strip overlaps the panel frame.
- The right info panel text fits; 5 SMALL at 1257, 0 at 1920.

## Shop, Gems (`owner_shop_gems_*`)
- This is the closed-beta view ("Unavailable in closed beta" on all three; no purchase buttons): correct for the shipped flags. The back control is a different style (plain BACK) from the other shop tabs.
- The panel is a flat dark box drawn over the shop art with the Shop's right info frame still visible behind it at the right edge; a stray beige plate top right (same as Packs); big empty area below the three tiles.
- Gem tier names are low contrast grey. 0 SMALL.

## Building Detail, Training Grounds / Academy (`owner_building_tg_*`, `owner_building_academy_*`)
- The window renders the building now (own rig). Both kinds show the SAME purple-gold building model (the Training Grounds uses the Academy-style model and a very low wide crop): the prefab for TrainingGrounds is not distinct.
- The brown disc behind the building is a hard-edged glow cut at the stage edge (left edge x~45 at 1257).
- Text is inside the marble. CURRENT is 2 lines, NEXT is 11 px at 1257 (SMALL) and low contrast; the lower part of the marble is empty. Pills: Level 1, 1.1K (cost, gear-like icon instead of Gold), 38M. TrainingGrounds has no RESEARCH button, Academy has.
- 5-6 SMALL at 1257, 0 at 1920.

## Battle combat (`owner_battle_combat_*`)
- 1257 (Compact1280): the arena, both HUDs, the spell rail (4 icons with dots) and RESOURCE plate are drawn; the reinforcement strip is NOT drawn (only three stray "1" digits at the right edge x~1210); the first player figure stands above the top-left ring row, not on a ring; the enemy figures sit on the far rings' back edge, with HP bars stacked over the REINFORCE captions; "COMBAT 00:09 PLAYER HOLDS +00:00" (13 px) overlaps the clash track; the CLASH 2/40 title overlaps the timeline.
- 1920 (Full): the reinforcement strip is drawn but half off its panel (cards over the board edge, "C C C CLASH 36" truncated chips); figures are in the top ring row above the rings at an offset (about +140 px right and -40 px up), HP bars and REINFORCE captions overlap them; floating "1" digits at the right edge x~1850.
- RESOURCE plate is 40/40 (13 px at 1257).
- Under V2 a spell clip panel hides the whole board (harness hides it).

## Cross-screen summary
- Text under 14 px at BOTH sizes: Guild Expedition (81/85), Shop Packs (23), Inbox (12).
- Ghost / hidden headings behind ornaments: Events, Guild Expedition (two panel headings), Avatar INFO (two headers in one box), Pack reveal.
- Plates clipped at a panel edge: Tavern rows, Guild Members (rank filters, row buttons), Embassy list, Shop Featured detail.
- Stray empty plates: Shop Packs / Gems top right, Chat bottom bar, Avatar INFO empty bars.
- Not rendered: 8 of 11 Home buildings in the frame; Battle reinforcement strip in Compact1280.

## P2540: effective text size (the .txt now reports "design N" = the best-fit result at 1920)
Screens where the effective rendered size is really under 14 px at 1920 (run of 74 Owner_ captures, 1920 files): Guild Expedition 81 of 84 (headings 9 px, group titles 7 px), Inbox 18 of 25 (sender 9 px, date 11 px), Deck 7 of 433, Shop Featured 2, Shop Packs 2, Shop Supplies 2, Home 1. Every other screen has none. (The earlier "81 of 85" figure for Guild Expedition was right: the picture only looks larger because the plates are large.)

## P2540: card skills in a Battle V2 clash (CardSkillsFireProofTests, artifacts/skills_proof.txt)
All six fire in the real resolver with card_skills on and BattleRules.V2: Hex (3/3 activations), Mend (3/3), Shield (2/2), Ash (4/4), Strategist (+3 Resource at the clash 4 window), Perfect (+2 Resource from the Back lane only).

## Small text (effective design size under 14 px at 1920; for the owning rooms)
Source: artifacts/owner_<screen>_1920.txt of the Owner_ run at the commit that adds this section. Each line: the Text object path, its effective design size, its content.

### Inbox (18 texts)
- MessageList/MailRow_0/Sender: 9 px | "System"
- MessageList/MailRow_0/Date: 8 px | "2023-11-14"
- MessageList/MailRow_0/Subject: 8 px | "Welcome to Myriad of Dragons"
- MessageList/MailRow_1/Sender: 9 px | "Guild"
- MessageList/MailRow_1/Date: 8 px | "2023-11-15"
- MessageList/MailRow_1/Subject: 8 px | "Guild notice: new officers"
- MessageList/MailRow_2/Sender: 9 px | "Event"
- MessageList/MailRow_2/Date: 8 px | "2023-11-15"
- MessageList/MailRow_2/Subject: 8 px | "Event reminder: Dragon Festival"
- MessageList/MailRow_3/Sender: 9 px | "System"
- MessageList/MailRow_3/Date: 8 px | "2023-11-15"
- MessageList/MailRow_3/Subject: 8 px | "Patch notes 0.1.1"
- MessageList/MailRow_4/Sender: 9 px | "Friend"
- MessageList/MailRow_4/Date: 8 px | "2023-11-15"
- MessageList/MailRow_4/Subject: 8 px | "A note from Brienne"
- MessageList/MailRow_5/Sender: 9 px | "System"
- MessageList/MailRow_5/Date: 8 px | "2023-11-15"
- MessageList/MailRow_5/Subject: 8 px | "Your daily reward is ready"

### Deck (2 texts)
- ActionRail/Btn_Recommended/Text: 10 px | "AUTO-FILL"
- ActionRail/Btn_Confirm/Text: 10 px | "SAVE DECK"

### Shop Featured (2 texts)
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "12K"
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "300"

### Shop Packs (2 texts)
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "12K"
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "300"

### Shop Supplies (2 texts)
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "12K"
- WalletStrip/ResourcePill/ResourceTextPlate/ResourceValue: 9 px | "300"

### Home (1 texts)
- ChapterPanel/GettingStrongerPanel/Title: 10 px | "GETTING STRONGER  ·  2/3"

---

## P2545 — screens nobody had seen (CR, 2026-11-26)

Captures: `artifacts/owner_<name>_1257/1920.png/.txt` from `MockProofCapture.Owner_*` (48/48 pass). Nothing fixed. I read the 1920 PNGs and the .txt files.
Names: settings_s0..s5, campaign_hub, campaign_level1, campaign_popup, campaign_stars, spells, quests, login_claim, warroom_list, warroom_puzzle, cargo, title_landing, loading, login_welcome, account_age, account_delete, account_link, memory, veinrelay.

### Settings (SettingsPresenter, Metagame seat)
- Sidebar tab list: Display/Notifications/Account rows have uneven spacing and the labels sit off-centre in their plates; the last two plates (below Help) are EMPTY.
- Content area mostly empty black below the rows (Display).
- Clean: no px below 14.

### Campaign map (CampaignMapPresenter, Metagame seat)
- level1: right-edge node 1-9 clipped at screen edge and its connector runs off; wallet "100K" / "100/100" are 8-9 px (SMALL, stars capture).
- Wallet strip labels ("Gold", "Stamina") are smeared/low-res bold. Stage popup and hub: no overlap seen.

### Spells (SpellLoadoutPickerPresenter), Quests (DailyLoginQuestsPresenter)
- No SMALL text. Login claim moment: "REWARD / TAP TO CONTINUE" overlaps its frame and the reward content is empty (owner: DailyLoginClaimMoment).

### War Room (TacticalPuzzlePresenter)
- LIST: card titles 9 px; titles of cards III and IV overlap each other ("WINDSTEP THE KEEPER" over "WINDSTEP THE CYCLOPS"), card III/IV frames overlap; "0 / 4 RECORDS RECOVERED" 14 px sits outside the art frame at the left; large empty band below cards; lower half of the screen is dead.
- PUZZLE: objective title 8 px; "BACK LANE", "STATUS: READY" text overprinted on button frames; RESET/HINT text collides with plate edges; row labels FRONT/MIDDLE/BACK float off the board plates; empty plates (no art) top-right.

### Cargo (Cc10 Frontier)
- UNREACHABLE: `OpenCargoFromHome` opens Missions (Tavern); only `FrontierSectionLauncher.OpenCargo` opens the board and nothing in production calls it.
- Board itself: flat brown/navy fallback panels (no art), big empty lower area, "New Cargo Run" row has no button, only a hint.

### Terms / title / loading
- Title (Terms & Privacy): clean, no defects. Loading: spinner only, ~230 px of orange dots on near-black; no logo/text (acceptable but empty).

### Account modals
- login_welcome: Google/Facebook icon discs are empty white/blue circles (no brand glyph); "Play as guest" has no button plate.
- account_age: MM/YYYY placeholder text hugs the field's left corner ornament; Continue disabled (expected).
- account_delete: body copy 10 px (SMALL), CONTINUE/CANCEL buttons hang below the card, not inside.
- account_link: subtitle crossed by the ornament divider line; "CONTINUE AS GUEST" wraps to two lines; big empty middle of the panel.

### Memory Expedition (Frontier)
- Left route-list: rows have no labels (decorative only), teal dots run behind the rows; "1/3" and "0/3" counters float outside any plate; empty top banner and round avatar slot at bottom-left; "Cleared 0/3" is plain white UI font vs the fantasy font.

### Vein Relay (Frontier)
- Title subtitle "CHANNEL THE FLOW THROUGH ALL THREE LANES" runs into the Round plate; timer plate has a stray capsule at its left; background is visibly pixelated/upscaled. No SMALL text.

### Top 5
1. War Room list: overlapping card titles III/IV and 9 px titles.
2. Cargo board unreachable (and unstyled).
3. Account delete: 10 px body copy, buttons outside card.
4. Memory Expedition: unlabeled route rows, floating counters.
5. Login claim moment: text overlapping frame, empty reward.
Owners: Settings/Campaign/Account = Metagame seat; War Room = Empire (CC); Cargo/Memory/Vein = FR.

---

## P2545 v2 — remaining UNSEEN rows (CR, 2026-11-26)

v2 supersedes v1; v1 sections above (settings, campaign, spells, quests, war room list/puzzle, cargo, title/loading, account age/link/delete, memory, vein relay) stay. New captures (26/26 + 4/4 reruns passed), `artifacts/owner_<name>_1257/1920.png/.txt`: avatar_spells, avatar_bonuses, academy_research, guild_landing, guild_hall, guild_research, guild_store, guild_rankings, warroom_intro, tutorial_pointer, cards_sacrifice, account_report, story_overlay. Nothing fixed.

### Academy RESEARCH (EmpireResearchPresenter, Empire seat / CC)
- WORST SCREEN SEEN. Every node card's text is overprinted on its neighbour: three-line titles ("CAPACITYSUPPORT CS-01", "CONSTRUCTIONPLANNING CP-01") run together and run into the next card; the left column is clipped off the screen edge ("PACITYSUPPORT"). Effect/Cost/Prerequisite/Available lines overlap each other. Blue round plates are used as card art, text sits over them with no contrast.
- START buttons are flat brown rectangles with no frame; "CLOSED TEST DATA" in gold at top-right.
- Plain sans font for body copy vs the fantasy font in titles.

### Guild research (GuildResearchPresenter, Empire/WH sandbox)
- Header "Guild research (c…" and "Available Guild Contribution: 0 …" run off the RIGHT screen edge; subtitle clipped.
- Card text overprinted on the dial art (title, "GUILD - Affects every eligible guild member" collides with the icon, rank, effect, prerequisite all overlap). CONTRIBUTE labels are brown boxes, big (not framed). Only 3 nodes; most of the dial empty.

### Guild landing (GuildHallEntryPresenter)
- Top banner: "GUILD FEATURES OPEN LATER." (title is a status string, no guild name); "GUILD DEVELOPMENT" label floats below the banner; AVAILABLE / LIFETIME values are "-".
- "GUILD EXPEDITION" label at left bottom overlaps the chain/pillar art and wraps; "NO ACTIVE OFFICE" pill sits on top of the Embassy/Rankings subtitle plates; bottom nav "MORE" icon is a dark circle with a hamburger (off style).
- Subtitle plates ("UNLOCK GUILD UPGRADES") touch the frame edges. No SMALL text.

### Guild hall / Positions (modal over landing)
- "POSITIONS / CHECK BACK LATER." — a placeholder; text sits on a stretched banner, CLOSE button not centred under it; rest of hall dimmed. (Owner Metagame/WH.)

### Guild store (GuildHallEntryPresenter store view)
- Whole shelf EMPTY with "LOADING..." in the middle; detail panel on the right has no content (empty plates); "OFFICERS RESTOCK THE SHELF." at bottom. Under review flags the store never leaves "Loading" in this build (no client). Search box and title overlap the X button area.

### Guild rankings (Cc10 Frontier, GuildRankings)
- Full-screen fallback: dark panel, "Season / Loading...", "Opens later" label overlaps the close button's art and is clipped at left. No rows, empty 600 px panel on a landscape photo.

### Avatar SPELLS and BONUSES tabs (AvatarPresenter, CC)
- SPELLS: 6 spell icons in the top third of a flat dark-green rectangle (no frame art, panel is a hard-edged box with no relation to the painted frame); spell names and costs are missing; lower 60 percent of the panel empty.
- BONUSES: "TOTAL: DIVINE HEAL, AEGIS GUARD, TACTICAL COMMAND: +5 ATK /" is cut off at the right (clipped, no wrap); line heights uneven (small caps 18 px lines vs 22 px lines); panel has the same flat-box look; left half empty.
- The avatar portrait is cut by a hard bottom edge at y≈800 (square crop line visible).

### Cards: sacrifice modal (CollectionPresenter)
- "SELECT SACRIFICE / COPIES OWNED / REQUIRED: 1 / 2" — modal is a flat navy box with three EMPTY dark-red bars (no labels: the target/duplicate rows and the confirm button have no text). Cropped over the card detail so "SPARTAN WARRIOR" is half hidden. The cards behind aren't dimmed (right card list stays bright). Shows "1 / 2" although the profile has 3 copies.

### Tutorial pointer overlay (TutorialPointerOverlay)
- Pure black screen except the ring/arrow/bubble: no screen behind the scrim (no highlight cut-out; the "target" is a black circle). Bubble text is 16 px sans (OK) but frame is stretched; arrow overlaps bubble corner.

### War Room explanation overlay (TacticalPuzzlePresenter)
- Readable, but three huge text blocks (~22 px) in a flat navy rectangle with no frame art; big vertical gaps; "GOT IT" is the only framed element. Behind the scrim the puzzle (PLAY/RESET/HINT) is still visible.

### Account: report (ReportBlockModal)
- OK overall. "12:04" time label is plain sans 18 px between message and "REPORT REASON", crowding it; checkboxes are tiny; "Block this account" switch off-centre vs the label.

### Story overlay (StoryOverlayPresenter, Story seat)
- Looks good. Portrait art bleeds off the left edge (cropped chin/shoulder), dialogue box text is plain sans, only 1 line of 3-line box used.

### Top 10 worst across v1 + v2
1. Academy RESEARCH: overlapping/clipped text on every card.
2. Guild research: header runs off screen, overprinted card text.
3. War Room list: titles III/IV overlap, 9 px titles.
4. Guild store: empty shelf, "Loading" forever.
5. Guild rankings: empty "Loading" panel, "Opens later" clipped.
6. Cargo: UNREACHABLE (OpenCargo has no production caller) and unstyled.
7. Cards sacrifice modal: unlabeled red bars, wrong "1 / 2".
8. Avatar BONUSES: clipped TOTAL line; SPELLS: flat empty panel.
9. Tutorial pointer overlay: black screen, no spotlight.
10. Account delete (10 px body, buttons outside card) / Memory Expedition (unlabeled rows).
Owners: Academy/Avatar/Cards/Tutorial/War Room = CC (Empire/Battle seat files); Guild landing/store/hall = Metagame/WH; Guild research = Empire/WH; Rankings/Cargo/Memory/Vein = FR; Story = Story seat.
