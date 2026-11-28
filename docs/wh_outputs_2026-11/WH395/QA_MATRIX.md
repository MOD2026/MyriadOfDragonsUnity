# Closed-beta QA matrix

| # | Screen | What to tap/do | Expected result | How to report |
|---:|---|---|---|---|
| 1 | Landing / title | Launch from a fresh install and continue | One title/start surface appears without a blank screen | Build, device, screenshot and exact first visible error |
| 2 | Welcome / login | Continue as guest | Guest flow proceeds without account linkage | Tap sequence and whether progression stops |
| 3 | Create account / DOB | Enter valid month/year if shown | Continue enables only after valid input | Field values pattern, not personal DOB, plus screenshot |
| 4 | Privacy choices | Accept, then reopen if possible | Consent closes and the first-run route continues | Button tapped, resulting screen and log |
| 5 | Age gate | Complete the age gate and continue | A valid age reaches the next screen | Exact validation message and screenshot |
| 6 | Home | Wait, tap a building upgrade, open/close a rail item | World, HUD and routes remain usable | Building/rail name, location and before/after |
| 7 | Campaign map | Open Chapter 1 and select 1-1 | Stage detail opens and its action starts the stage | Node name, action label and result |
| 8 | Battle placing | Put cards in Front/Middle/Back and start | Cards remain on slots and battle begins | Lane, card, tap position and screenshot |
| 9 | Battle / 12 clashes | Observe attacks, hits, deaths and spell rail | Both sides resolve; figures and spell feedback appear | Clash number, actor, expected/actual effect |
| 10 | Victory result | Let result finish and tap Continue | Stars/rewards appear, then return works | Reward text, button and destination |
| 11 | Cards | Select a card, search and change a filter | Preview, name, stats and grid update | Card id/name, filter and visible mismatch |
| 12 | Evolution | Open requirements and press Evolve if valid | Requirements and action reflect real data | Requirement row, current count and result |
| 13 | Deck | Open Deck and inspect deck info | Counts, cost curve and synergies match deck | Deck count, displayed totals and screenshot |
| 14 | Formation | Move a card, save, reopen | Card centres on its slot and saved layout persists | Lane/slot, before/after and restart result |
| 15 | Shop Featured | Open Featured and select a pack | Art, description, odds and price fit | Pack name, clipped line or wrong value |
| 16 | Shop Supplies | Switch to Supplies | Pack banners disappear; stamina/permit rows remain | Tab, visible wrong object and screenshot |
| 17 | Quests / Daily Login | Inspect seven days and claim a valid row | Real icons, values and claimed state display | Day/quest, reward and state transition |
| 18 | Events | Open Frontier Festival and inspect rewards | Current event, timer and reward states are clear | Event label, timer and reward state |
| 19 | Battle Pass | Open free/premium tracks and claim if enabled | Tier, XP, lock and claim controls are distinct | Tier, control tapped and result |
| 20 | Tavern | Open tabs and start/abandon/claim a demo mission | Rows, icons, tabs and feedback work | Tab, mission state and exact feedback |
| 21 | Vanguard hub | Open each enabled tile | Each tile opens its own destination | Tile label, destination and screenshot |
| 22 | Command Circuit | Open a trial and inspect reset timer | Trial action and timer are readable | Trial name, action and actual route |
| 23 | World Map | Switch tabs, select node, zoom and inspect legend | Node panel, legend, minimap and toolbar do not collide | Node/tab, coordinates and screenshot |
| 24 | Avatar / Lady | Wait for the Lady, tap her, inspect tabs | Cast feedback appears; Avatar controls remain usable | Wait time, tab, cast feedback and device |
| 25 | Settings / Help | Visit sections, switch en/ms/zh-Hans, copy diagnostics | Rows fit, language changes, diagnostics contains no personal data | Section, language, copied text summary and screenshot |

For every row also record build, device/OS, language, online/offline state, fresh/returning profile, reproduction count, and whether personal data was visible.
