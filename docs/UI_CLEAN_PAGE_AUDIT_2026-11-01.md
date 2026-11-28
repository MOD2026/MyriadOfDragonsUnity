# UI clean-page audit, 2026-11-01 (MT-170)

Owner rule 2026-11-01: **each page shows only the information needed on that page, nothing else.**
Read-only audit from the stills in `artifacts/ui_sweep_2026-10-25/capture_ba1951fd/` (capture build ba1951fd). The game was not run.

**Classes.** NEEDED = the player needs it on this page. REMOVE = delete it (duplicate, debug, placeholder, long sentence, same value twice, control without function in the closed test). FIX = needed but drawn wrong (overlap, cut, wrong place, empty).
**Reasons** are six words or fewer.

**Motion column** (tiers from `docs/EMPIRE_REFERENCE_VIDEO_FINDINGS_2026-10-14.md`): A = ambient, S = shine, T = tap feedback, B = reward burst. A letter means that tier is **absent or not evidenced**. Basis: a still cannot show motion, so this column is a still-image read plus a grep of the presenter source for shine/ambient/press/burst hooks (counts in the last section). Treat it as a pointer for CC13, not a measurement; a screen recording is the proof.

**Items on every page (global).**

| Item | Class | Reason |
|---|---|---|
| "Development Build" watermark, bottom right | REMOVE | Debug text; strip in release build |
| Back arrow (top left, empty label) | FIX | Needed; label empty on Shop, plain arrow elsewhere |

Global note: the Shop back button label is empty, the other pages use an arrow with no text. One back control style is needed.

Findings WH reports fixed in `wh-240` (Supplies banner overlap, Cards Burn plates and names, Notifications rail label, Replay Tutorial clamp, Featured text and guarantee) are listed below as FIX and marked **(claimed fixed in wh-240, not seen in a capture)**.

---

## 1. Home (`home_a.png`)

| Element | Class | Reason |
|---|---|---|
| Commander name, Lv31, avatar portrait (top left) | NEEDED | Identity and level at a glance |
| Gold 11K, Gems 58, Stamina 100/100, Materials 1,063 | NEEDED | Wallet; four currencies one row |
| Menu "=" glyph top right | FIX | Tiny, no label, unclear target |
| Rail QUESTS / EVENTS / SHOP (left) | NEEDED | Main routes; icons overlap quarry |
| Building names with level: CASTLE LV 2, ACADEMY LV 1, STORAGE LV 1, QUARRY LV 1, TRAINING GROUNDS LV 1 | FIX | Needed; clipped QUARRY, text over scene |
| "BARRACKS LV 1 (LOCKED)", "GATE LV 1 (LOCKED)" | FIX | Needed; "(LOCKED)" text beside level redundant |
| Bottom nav STORY / CARDS / VANGUARD / SPELLS | NEEDED | Main routes |
| BUILD button (bottom right) | NEEDED | Enters build mode |
| Quest strip "WIN STAGE 2-1 - 0/21" with GO | FIX | Needed; progress tag reads unclear |
| Round target icon at right edge | REMOVE | No label, no function seen |
| Torch/fire flame icons scattered (about 14) | REMOVE | Decoration drawn as UI-sized clutter |
| Red blotch on Barracks roof | FIX | Painted artefact, reads as damage |
| Floating white flag rectangles on Gate towers | FIX | Placeholder-looking white blocks |
| "Development Build" | REMOVE | Debug text |

Motion missing: S, B (no shine on rails or BUILD; no reward burst on quest). A present in code (ambient hooks), T partial.

## 2. Campaign map (`campaign_map.png`)

| Element | Class | Reason |
|---|---|---|
| Title "CHAPTER 1: THE ORC INVASION" | NEEDED | Chapter identity |
| Sub-line "CHAPTER 1 - 12 STAGES - ALL AVAILABLE STAGES CLEARED." | REMOVE | Repeats chapter; count is noise |
| Gold 11K and Stamina 100/100 (top right) | FIX | Needed; Stamina wraps "100/1 / 00" |
| Stage nodes 1-1 to 1-12 | FIX | Needed; plain discs, no state difference |
| Three grey stars under each node | FIX | Needed; all grey though cleared |
| Route lines between nodes | NEEDED | Shows order |
| Dragon on peak and castle art | NEEDED | Backdrop only; no text |
| Back arrow | NEEDED | Exit |
| "Development Build" | REMOVE | Debug text |

Motion missing: A (no fog or token walking), S (no node pulse), B (no stage-clear stamp).

## 3. Stage popup (`stage_popup.png`, `stage_popup_1_1.png`, `stage_popup_1_12.png`)

| Element | Class | Reason |
|---|---|---|
| Title "1-3 STRONGHOLD CITADEL" | FIX | Needed; sits on crest, unreadable |
| "ENEMY: HIGH WARLORD GORN" | FIX | Needed; on rim, hard to read |
| Description sentence (two lines) | REMOVE | Long story text in a battle gate |
| REWARDS heading plus chips 500 / 650 / 440 | FIX | Needed; heading touches frame |
| BEST 0 / 3 | FIX | Needed; overlaps node 1-3 |
| PLAY button | NEEDED | The action |
| X close, outside the frame | FIX | Needed; loose disc, off the frame |
| Dimmed map behind with grey stars | NEEDED | Context only |
| Empty marble middle of the frame | REMOVE | Dead space; shrink the modal |
| "Development Build" | REMOVE | Debug text |

Not captured: a locked stage and a cleared stage with earned stars (save has no stars).
Motion missing: A, S (PLAY has no shine), T unknown, B (no reward preview burst).

## 4. Deck (`deck.png`)

| Element | Class | Reason |
|---|---|---|
| Tabs CARDS / LINEUP / DECK | NEEDED | Section switch |
| Wallet strip Gold, Gems, Stamina, Materials | REMOVE | Not needed while editing a deck |
| "DECK 10 / 10 . NEXT SLOT AT BARRACKS LV 5" | FIX | Needed count; sentence over frame |
| OWNED CARDS grid with name plates and ATK/HP | NEEDED | Source cards |
| Card names like ZOMBIFIE, CORRUPT, FOX | FIX | Truncated or placeholder-like names |
| ACTIVE DECK heading, DECK 1 / DECK 2 / lock tabs | NEEDED | Deck slots |
| Deck slot cards with cost badge | NEEDED | The deck |
| "COST SPREAD" title over card bottoms | FIX | Overlaps deck cards |
| Cost-spread bars 1 to 7 | NEEDED | Curve at a glance |
| CARDS 10/10, AVG COST 2.2, ATK 34 HP 28 | FIX | Needed; "10/10" repeats top count |
| AUTO-FILL BY STATS | NEEDED | Helper |
| CONFIRM / SAVE DECK | NEEDED | The action |
| Round x medallion above the chart | REMOVE | No label, no function |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B (no card-added burst); T partial.

## 5. Cards, default (`cards_default.png`; Cleric `cards_cleric.png`)

| Element | Class | Reason |
|---|---|---|
| Tabs (first label blank), LINEUP, DECK; "DECK" badge | FIX | First tab label missing; DECK shown twice |
| Selected card preview with name, class, cost, stars | FIX | Needed; name runs into frame |
| ATK 4 / HP 3 plates (left) | NEEDED | Stats |
| Same ATK/HP again in the evolution row | REMOVE | Same value shown twice |
| ADD TO DECK | FIX | Needed; plain text on brown plate |
| FILTER / SEARCH / SORT | NEEDED | Browse tools |
| State tabs All / In deck / Can evolve / New | NEEDED | Quick filters |
| "Needs a spare copy: you have 1 of 2" | FIX | Needed; over tabs (claimed fixed wh-240 for Burn only) |
| Card grid with gold diamond badges | FIX | Needed; diamond meaning unexplained |
| EVOLUTION panel: before and after cards | NEEDED | Preview |
| STEP 0 / 3 track | NEEDED | Progress |
| COPIES 1/2, GOLD 11K/3,000, CREDIT 0/1 rows | NEEDED | Evolution cost |
| EVOLVE button (grey) | NEEDED | The action |
| Empty dark panels under the grid (two) | REMOVE | Dead frames, no content |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B (no evolve burst).

## 6. Cards, Goblin (`cards_goblin.png`)

| Element | Class | Reason |
|---|---|---|
| Everything listed for Cards default | see §5 | Same screen |
| Check box plus "Burn -> Forge" and "Burn -> Dust" plates | FIX | Needed only on 2 copies; overlap filters **(claimed fixed wh-240, not seen)** |
| "Sacrifice credits needed: 1. You have 0." | FIX | Needed; over tabs; shorten |
| ADD TO DECK hidden under Burn plates | FIX | Primary action lost |

Motion missing: same as §5.

## 7. Cards, Lineup (`cards_lineup.png`)

| Element | Class | Reason |
|---|---|---|
| Tabs CARDS / LINEUP / DECK | NEEDED | Section switch |
| Wallet strip | REMOVE | Not needed in formation |
| "Avatar Lv 31 . 9 board slots . Front / Middle / Back . 3 cards per lane max" | REMOVE | Long rule sentence over board |
| Left icon rail (three empty plates) | REMOVE | Empty plates, no function |
| 3x3 formation board | FIX | Needed; shows empty with 10 cards |
| Preview card (ELF ARCHER, ATK 5 HP 4, skill line) | FIX | Text overlaps itself |
| "TAP A CELL, OR DRAG THIS" | REMOVE | Instruction; use highlight instead |
| Right empty frame with three blank rows | REMOVE | Empty placeholder frame |
| Blank wide plates under preview | REMOVE | Placeholder plates, no text |
| AUTO / RECOMMENDED buttons | FIX | Needed; labels clipped |
| Hand tray of 13 slots (3 empty) | FIX | Needed; empty slots add noise |
| Bottom-right button cut to "K" | FIX | Label cut off, unreadable |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B; T partial.

## 8. Shop, Featured (`shop_featured_en.png`)

| Element | Class | Reason |
|---|---|---|
| Title "SHOP & SUPPLIES" | NEEDED | Page identity |
| Wallet pills Gold 11K, Gems 58, Stamina 100/100 | FIX | Stamina not needed in shop; Gems needed |
| Tabs FEATURED / CARD PACKS / SUPPLIES | NEEDED | Section switch |
| Pack banners SIGIL 150, SCOUT 800, WARBAND 1650, LEGION 4000 | FIX | Needed; Sigil lost its pack art |
| Detail panel "Scout Cache" | NEEDED | Selected product |
| "A pack of seven possible rewards." | REMOVE | Generic; repeats odds table |
| "This cache contains randomized virtual items. Tap Odds & Contents to" | FIX | Disclosure needed; text cut **(claimed fixed wh-240, not seen)** |
| ODDS & CONTENTS rows: Draws, Floor, 5 star+, 7 star, Pity 5+, Pity 7 | NEEDED | Odds disclosure |
| BUY 800 | NEEDED | The action |
| "Guaranteed featured item in" bar with dragon medallion | FIX | Truncated, no value **(claimed fixed wh-240, not seen)** |
| Treasure chest icon at the bar end | REMOVE | Decoration |
| "Select a product, then press BUY." | REMOVE | Instruction; selection is obvious |
| Featured tab shows same four packs as Card Packs | REMOVE | Duplicate tab content |
| "Development Build" | REMOVE | Debug text |

Motion missing: S (no glare on packs), B (no purchase burst), T partial; A candle motes not evidenced.

## 9. Shop, Supplies (`shop_supplies_en.png`)

| Element | Class | Reason |
|---|---|---|
| Pack banners SIGIL/SCOUT/WARBAND/LEGION drawn on this tab | FIX | Overlap supply rows **(claimed fixed wh-240, not seen)** |
| "STAMINA REFILLS" heading and "MAX 4 / 24H" | NEEDED | Limit disclosure; faint |
| Three +50 STAMINA rows (30, 60, 240 GEMS) | FIX | Needed; prices hidden by banner labels |
| Fourth row +50 STAMINA | REMOVE | Four identical rows, different prices |
| "STAMINA REFILL OPENS ONCE YOU ARE CONNECTED." bar | REMOVE | Network flag off; control disabled |
| Round empty circle and arrow on that bar | REMOVE | No function in closed test |
| EVOLUTION PERMIT "Owned: 8 / 8" with eight diamonds | FIX | Needed; diamonds repeat the count |
| CLAIM WEEKLY button | REMOVE | Needs network; no function in closed test |
| "Weekly claim status loads when you reconnect" | REMOVE | Explains a disabled control |
| "Select a product, then press BUY." | REMOVE | Instruction |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B.

## 10. Daily Login (`daily_login.png`)

| Element | Class | Reason |
|---|---|---|
| "DAILY LOGIN", "RESETS AT 00:00 UTC", BACK | NEEDED | Page identity and reset |
| Seven day tiles (CLAIMED x5, 200 MATERIALS, SUPPLY CHEST) | FIX | Needed; plain text tiles |
| "CLAIMED TODAY" | REMOVE | Repeats tile state |
| "DAILY QUESTS" heading | NEEDED | Section label |
| Quest names plus second description line | REMOVE | Name and description say the same |
| Info "i" icon on every quest | REMOVE | Same icon, no info shown |
| Progress bars with 0 / 2, 0 / 1 | NEEDED | Progress |
| Reward chips 25 gold, 100 materials, 3 stamina, XP 10 on each row | FIX | Needed; four values per row, same on every row |
| GO buttons (grey) | FIX | Needed; look disabled |
| Standing character at bottom left (cut off) | REMOVE | Cut-off figure, no function |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B (no claim burst); T present in code.

## 11. Settings, Display (`settings_display_en.png`)

| Element | Class | Reason |
|---|---|---|
| "SETTINGS & OPTIONS", BACK | NEEDED | Page identity |
| Rail AUDIO / DISPLAY / NOTIFICATIONS / LANGUAGE / ACCOUNT / HELP | FIX | Needed; "NOTIFICATIO / NS" breaks **(claimed fixed wh-240, not seen)** |
| Reduced Motion title, sub-line, OFF toggle | FIX | Needed; on rim and crest |
| Sub-line "Minimize motion effects and screen shake." | REMOVE | Title is self-explanatory |
| Empty lower two thirds of panel | REMOVE | Dead space; shrink frame |
| Dark bar below the frame (centre bottom) | REMOVE | Stray placeholder box |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B; T on toggles not evidenced.

## 12. Settings, Notifications (`settings_notifications_en.png`)

| Element | Class | Reason |
|---|---|---|
| In-Game Notifications with ON toggle | FIX | Needed; title on rim and crest |
| "Receive alerts for rewards, events and messages." | REMOVE | Long; messages feature hidden |
| Haptics with ON toggle | NEEDED | Real setting |
| "Vibration for key events." | REMOVE | Title is clear |
| Rail, empty panel, stray dark bar, watermark | see §11 | Same chrome |

Motion missing: A, S, B.

## 13. Settings, Help (`settings_help_en.png`)

| Element | Class | Reason |
|---|---|---|
| HELP CENTER, TERMS OF SERVICE, PRIVACY POLICY | NEEDED | Store-required links |
| CONTACT SUPPORT | NEEDED | Support route |
| SEND FEEDBACK (no icon) | FIX | Needed if wired; no icon |
| COPY DIAGNOSTICS | REMOVE | Debug tool; tester-only |
| "MYRIAD OF DRAGONS . VERSION 0.1.0" | NEEDED | Version for bug reports |
| REPLAY TUTORIAL | FIX | Needed; hangs below panel **(claimed fixed wh-240, not seen)** |
| First row on top rim | FIX | Row overlaps crest |
| Rail, stray dark bar, watermark | see §11 | Same chrome |

Motion missing: A, S, B.

## 14. Spells (`spells.png`)

| Element | Class | Reason |
|---|---|---|
| Title SPELL LIBRARY and "DISCOVER . MASTER . EQUIP . SHAPE YOUR MAGIC" | FIX | Title needed; tagline REMOVE |
| LOADOUT list with 6 slots, "4 / 6" | NEEDED | Equipped spells |
| Per-slot school and "ENERGY 30" line | FIX | Needed; repeats the detail panel |
| EMPTY SLOT "EQUIP A SPELL." | REMOVE | Placeholder text on empty slots |
| CONFIRM LOADOUT | NEEDED | The action |
| Filter chips ALL / DAMAGE / HEAL / BUFF / CONTROL / UTILITY | FIX | Needed; CONTROL wraps, UTILITY cut |
| SEARCH SPELLS, SORT BY DEFAULT, OWNED, "AL L" | FIX | "AL L" wraps; OWNED and ALL duplicate |
| Spell grid with energy numbers over icons and names | FIX | Needed; names wrap two lines |
| Page arrows "1 / 1" | REMOVE | One page; no function |
| Status line "SLOT 5 SELECTED. CHOOSE 6 SPELLS, ONE PER EFFECT TYPE (4/6)." | REMOVE | Long rule sentence; repeats 4 / 6 |
| Detail panel: FIRESTORM, DAMAGE, ENERGY COST 30, description | NEEDED | Selected spell |
| MAGNITUDE 4, COOLDOWN 3, UNLOCKED | FIX | Needed; "UNLOCKED" is redundant |
| EQUIP / REPLACE / REMOVE all shown at once | FIX | Show only the valid action |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S, B (no equip burst); T not evidenced.

## 15. Vanguard hub (`vanguard.png`, seen in the earlier capture pass)

Not re-viewed for this audit; rows recorded on the QA board (two tiles, chrome hidden). Not classified element by element here. Motion not assessed.

## 16. Avatar (`avatar.png`)

| Element | Class | Reason |
|---|---|---|
| Shield crest, "COMMANDER" | NEEDED | Identity |
| "AVATAR LEVEL 31" banner and level bar 31 to MAX | FIX | Level shown twice; bar to MAX odd |
| DECK BONUSES list: DIVINE HEAL x5, TACTICAL COMMAND x2 with +2 ATK +1 HP, +1 ATK | NEEDED | Explains bonuses |
| Empty lower part of the bonus panel | REMOVE | Dead space |
| SPELL LOADOUT six rings (two empty) | NEEDED | Spells equipped |
| BATTLE DECK 10 with ten cards | FIX | Needed; repeats the Deck page |
| LEVEL INFO (tiny) | FIX | Needed; too small |
| SPELL LOADOUT button | NEEDED | Route to Spells |
| Lock cluster bottom right (sword, lock, shield, 7) | FIX | Meaning unclear; overlaps frame |
| Standing avatar with plinth | NEEDED | Character art |
| Back arrow, watermark | see global | |

Motion missing: A (idle breathing not evidenced), S, B; T present in code.

## 17. Events (`events.png`, shows the Battle Pass overview)

| Element | Class | Reason |
|---|---|---|
| Title BATTLE PASS and back arrow | NEEDED | Page identity |
| "NEXT EVENT: CHAPTER ONBOARDING IN 1D 8H" | FIX | Needed timer; over crest, hard to read |
| Left card heading BATTLE PASS and "TIERS, QUESTS AND REWARDS" | REMOVE | Repeats title; tagline |
| SEASON XP, bar, 300 / 1,400 XP | NEEDED | Progress |
| FREE TIERS CLAIMED: 0 / 8 and NEXT FREE REWARD: TIER 1, 500 GOLD | FIX | Needed; same info as the full page |
| OPEN BATTLE PASS | NEEDED | Route |
| Right card SEASON, "28-DAY SEASON" | FIX | Needed once; repeated on the pass page |
| "TIERS CAN BE CLAIMED FOR 7 DAYS AFTER THE SEASON ENDS." | REMOVE | Long rule sentence |
| "RESETS AT THE NEXT UTC DAY" | REMOVE | Wrong for a 28-day season; repeated |
| Two empty dark plates and one large empty plate in the left card | REMOVE | Empty placeholder frames |
| Empty lower half of right card | REMOVE | Dead space |
| "Development Build" | REMOVE | Debug text |

Whole page: this overview repeats the Battle Pass page; consider removing the page and opening the pass directly.
Motion missing: A, S, B.

## 18. Battle Pass (`battle_pass.png`)

| Element | Class | Reason |
|---|---|---|
| Title BATTLE PASS, back arrow | NEEDED | Page identity |
| "28-DAY SEASON / RESETS AT THE NEXT UTC DAY" (top left) | FIX | Needed once; wrong reset text |
| Banner art top right | REMOVE | Decoration, no information |
| Level badge 1, dragon XP bar, "300 / 1,400 XP" | NEEDED | Progress |
| Tier labels TIER 1 to TIER 8 | NEEDED | Order |
| FREE TRACK label and eight free reward shields | NEEDED | Rewards |
| Premium banner with PREMIUM caption | FIX | Caption clipped on banner |
| Eight premium reward shields with locks | FIX | Needed; premium may be hidden in closed test |
| Reward amounts 500 to 3,000 GOLD and 1,000 to 6,000 GOLD | FIX | Needed; same word GOLD x16 |
| Lock icon on each premium and free tiers 2 to 8 | NEEDED | State |
| Empty lower fifth of the page | REMOVE | Dead space |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S (no glare on shields), B (no claim burst).

## 19. Command Circuit (`command_circuit.png`)

| Element | Class | Reason |
|---|---|---|
| Title COMMAND CIRCUIT | FIX | Needed; cut by top rim |
| "DAILY TRIALS", "Resets in 8h 19m" | FIX | Needed; timer on right rim |
| "Three trials. A stronger tomorrow." | REMOVE | Tagline, no information |
| Three trial cards with title, one-line goal, START | NEEDED | The content |
| Trial goal sentences (two lines each) | FIX | Needed; plain text runs into laurels |
| Third card locked with padlock and image | NEEDED | State |
| Three blue empty plates behind icons | REMOVE | Empty plates, no text |
| Progress row of three medallions | FIX | Needed; repeats the cards |
| "7-DAY CYCLE 0 / 7 . A MISSED DAY RESETS IT." | FIX | Needed count; rule sentence REMOVE |
| "Development Build" | REMOVE | Debug text |

Motion missing: A, S (START plates), B.

## 20. Battle, placing (`rt471_placing.png`, language Korean in this shot)

| Element | Class | Reason |
|---|---|---|
| Player avatar plate with blue HP bar | NEEDED | Own health |
| Enemy avatar plate with red HP bar | NEEDED | Enemy health |
| Twelve clash orbs along the top | NEEDED | Round timeline |
| Round counter "0/12" (Korean) | FIX | Needed; shown by orbs too |
| "DRAG A CARD ONTO A ROW" | FIX | Needed once; two hints shown |
| "Tap a card, then a lane." (small, over hand) | REMOVE | Second hint says same |
| "TAP CURSED SOLDIER, THEN PLACE IT IN FRONT." | REMOVE | Third hint; over the hand tray |
| 3x3 own board and 3x3 enemy board | NEEDED | The field |
| Lion crest divider | NEEDED | Art only |
| Left spell rail with five icons | FIX | Needed; blue dots unexplained |
| Right reserve rail with three slots and "1" markers | FIX | Needed; purpose unclear |
| Hand tray: eight cards with cost badges | NEEDED | Cards to play |
| AUTO FORMATION | NEEDED | Helper |
| Green button bottom right (no label) | FIX | Primary action unlabeled |
| Card back with count "1" | FIX | Needed; no label |
| Home icon top left | NEEDED | Exit |
| Gold bar at the far right edge | REMOVE | Stray bar, no function |
| "Development Build" | REMOVE | Debug text |

Motion missing: A (no arena dust), S, B; T partial.

## 21. Battle, clash frame (not available)

`rt471_runs` has no clash frame: the `battle_clash_strong` and `battle_victory` routes failed (`route_battle_*_FAILED.txt`). The only battle-after frame is the result screen below. Clash screen: NOT AUDITED.

## 22. Battle result, victory (`rt471_after_clash.png`, language Korean in this shot)

| Element | Class | Reason |
|---|---|---|
| VICTORY banner (text faded) | FIX | Needed; text low contrast |
| Level-up medallion "32" with "level up" caption | NEEDED | Reward moment |
| Left caption "New level" and right "Avatar level 32" | REMOVE | Same value shown twice |
| Three empty reward wells | FIX | Needed; empty, no rewards shown |
| Faded repeat line "Avatar level 32" below the panel | REMOVE | Third copy of the level |
| Bar with "32" and "MAX" under the panel | REMOVE | Fourth copy, sits behind buttons |
| CONTINUE button (Korean) | NEEDED | Primary action |
| REPLAY and HOME buttons (dim) | FIX | Needed; look disabled |
| "Development Build" | REMOVE | Debug text |

Motion missing: B (no reward burst evidenced; banner pop not evidenced), A, S.

---

## Source-code motion hooks (grep, rough)

Count of hook words in each presenter file(s). Zero means no hook found, not proof of no motion (shared helpers exist).

| Presenter | shine | ambient | press | burst |
|---|---:|---:|---:|---:|
| HomePagePresenter | 0 | 3 | 2 | 0 |
| CampaignMapPresenter | 2 | 8 | 11 | 0 |
| ShopPresenter | 3 | 3 | 2 | 5 |
| CollectionPresenter | 1 | 1 | 3 | 0 |
| DeckBuilderPresenter | 0 | 1 | 2 | 0 |
| DailyLoginQuestsPresenter | 1 | 2 | 11 | 0 |
| SettingsPresenter | 0 | 1 | 2 | 0 |
| AvatarPresenter | 1 | 1 | 5 | 0 |
| EventsPresenter | 0 | 1 | 0 | 0 |
| BattlePassPresenter | 0 | 0 | 1 | 0 |
| Spell library, Command Circuit, Vanguard | no file matched this name pattern | | | |

Burst is almost absent outside the Shop. Shine is absent on Home, Deck, Settings, Events, Battle Pass.

## Top 10 by player exposure

Ordered by how many players see it, how often, and how bad it looks.

1. **"Development Build" watermark** on every page (REMOVE in release; all 20+ screens).
2. **Home:** door to everything. Fix clipped building names and "(LOCKED)" repeats, remove the round target icon, the ~14 flame icons, the red roof blotch and the white flag blocks.
3. **Battle placing:** three hint lines at once (REMOVE two), unlabeled green action button (FIX), stray gold bar (REMOVE).
4. **Stage popup:** every battle starts here. Dead marble middle, story sentence, title and enemy on the crest; shrink the modal and show stars.
5. **Victory result:** the level appears four times; three empty reward wells; REPLAY/HOME look disabled.
6. **Cards and Deck:** the core loop. Duplicate ATK/HP, blank first tab, text over text, empty panels, Burn plates over the filters.
7. **Campaign map:** stamina wrap, all-grey stars, flat nodes, repeated sub-line.
8. **Daily Login:** seen daily. Four reward values per row, same "i" icon, redundant "CLAIMED TODAY", cut-off figure.
9. **Shop (Featured, Packs, Supplies):** money screens. Duplicate Featured tab, banners over Supplies rows, disabled-by-network controls (CLAIM WEEKLY, refill bar) still shown, cut disclosure text.
10. **Settings (all pages):** one empty frame style for six pages. Empty panels, stray dark bar, sub-lines that repeat titles, COPY DIAGNOSTICS in release.

Below the top 10: Events page (repeats Battle Pass), Spells (EQUIP/REPLACE/REMOVE all visible, long status sentence), Avatar (level twice, deck repeated), Command Circuit (taglines, empty plates).

## Not covered

- Vanguard: not re-viewed (see §15).
- Battle clash frame: no capture exists (§21).
- Locked stage popup and stars-earned popup: not capturable with this save.
- Motion: stills only; confirm with a recording.
- wh-240 claims: not verified in a capture.
