# Myriad of Dragons — current closed-beta test script

Use a fresh guest profile where possible. Record device, OS, build, language, network state and the exact screen/label where a problem appears. The current build covers the screens below; some content is demo/local data.

## First run and battle

### Landing, consent, welcome and age gate
1. Launch from a fresh install.
2. Accept privacy choices, complete month/year if shown, and continue as guest.
3. Return once with Back and reopen the flow.

Expected: one readable panel at a time, controls inside the frame, no duplicate home, and no account/network requirement in the closed test. Report: blocked progression, clipped copy, wrong Back destination, or any raw key.

### Home
1. Let the world finish loading.
2. Tap a building upgrade bubble, then return Home.
3. Open Quests, Chat and Shop from the left rail; tap Story, Cards, Vanguard and Spells from the bottom row.

Expected: the 3D world remains alive, labels and upgrade actions are readable, the shared wallet is consistent, and each route opens once. Report: static/missing world motion, covered hit areas, duplicate canvases, or a route that opens the wrong screen.

### Battle and result
1. Enter Campaign stage 1-1 and place the supplied cards in the three lanes.
2. Start the battle; follow the tutorial prompts, cast a spell from the spell rail on the right when Energy is ready, and watch the player's avatar plate pulse and the timeline advance through the clashes.
3. Let the rigged battle resolve; observe attacks, hits, defeats and the result sequence.
4. Tap the result action that returns to Campaign/Home.

Expected: 13 or more 3D figures can attack, hit and die; lane placement and tutorial highlights remain tappable; the player's spell and avatar-plate feedback are visible; Victory, stars, rewards and return controls appear in order. Report: a figure that never animates, a hit/death that is missing, a frozen prompt, skipped result step, or wrong reward/return route.

## Metagame screens

### Quests / Daily Login
1. Open Quests from Home.
2. Review all seven login days and three daily quest rows.
3. Tap a valid GO/CLAIM action and revisit the screen.

Expected: day state is clear, reward icons are real currency/reward art, titles and progress fit their rows, and claim state persists. Report: blue placeholder art, overlapping text, incorrect reward, or an action that claims twice.

### Cards
1. Open Cards and wait for the first owned card to be selected.
2. Switch filters, search/sort, and select another card.
3. Open Evolution and inspect requirements, copies and the action.

Expected: preview, name, class/cost, skill and evolution requirements are populated; grid cells keep card aspect; filter chips are labelled and tappable. Report: empty preview, white/default icons, clipped names, or a filter that changes the wrong list.

### Deck
1. Open the Deck tab.
2. Inspect the ten-card deck, cost curve, element/class counts and synergy panel.
3. Select a card, add/remove it if valid, then return to the deck.

Expected: deck info uses real values, card detail opens without covering the grid, and the deck remains valid. Report: formation/deck state disappearing, wrong totals, dead Save/Auto controls, or any art/text overlap.

### Formation
1. Open Formation from the Cards shell.
2. Inspect Front/Middle/Back lanes and the Avatar/energy information.
3. Move a card to another valid slot, save, reopen Formation and enter a battle.

Expected: cards are centred on their slot circles, lane labels and skills are readable, wallet and Back controls are unobstructed, and the saved formation is used by battle. Report: cards drifting off slots, covered controls, or a formation lost after restart.

### Shop
1. Open Shop and inspect Featured/Card Packs without buying.
2. Switch to Supplies and confirm only stamina/permit content remains.
3. Open a pack detail and close it without spending.

Expected: wallet pills are one-line and consistent with Home; tab content does not leak between tabs; descriptions, odds, guarantees and BUY controls fit. Report: wrong-tab banners, missing value, clipped text, or any purchase side effect from inspection.

### Tavern
1. Open Tavern from the Vanguard/Frontier route.
2. Inspect Missions, World Map and My Rankings tabs.
3. Start/abandon/claim a demo mission when an action is available.

Expected: the room is readable rather than globally dimmed, tabs use plates, mission rows have icons, and actions give feedback. Report: dark overlay, overlapping buttons, empty history rows, or a mission state that does not change.

### Battle Pass / Events
1. Open Events and the Battle Pass page.
2. Inspect Free/Premium tracks, season XP and reward states.
3. Claim an available reward or open the locked explanation, then return.

Expected: one Battle Pass page, readable tier labels, aligned XP, and distinct claim/locked states. Report: taps falling through to Empire/Home, clipped FREE/TRACK or PREMIUM copy, overlapping bottom controls, or an incorrect claim.

### Vanguard and Command Circuit
1. Open Vanguard and confirm the enabled destination tiles.
2. Open Command Circuit and inspect the three daily trials and reset timer.
3. Start an available trial, then return to the circuit.

Expected: tiles keep aspect and captions stay inside plates; Command Circuit is separate from War Room; trial Start/Claim/reset states are clear. Report: stretched art, a tile opening the wrong engine, missing trial, or a dead action.

### World Map
1. Open World Map and switch Missions, World Map and Rankings.
2. Select a region/node and inspect Requirement, Rewards and Expand.
3. Use zoom and inspect the legend, minimap and chat ticker.

Expected: local sandbox nodes show locked/cleared/event states, selected-node data is truthful, tabs and toolbar are distinct, and legend/chat do not overlap. Report: no nodes, wrong state, clipped legend, unreachable node, or off-screen toolbar.

### Settings
1. Open Settings and visit Display, Language, Account, Notifications and Help.
2. Switch among English, Malay and Simplified Chinese, then return to English.
3. Open Help/About and use Copy Diagnostics; inspect Account without confirming deletion.

Expected: first row clears the frame, toggles/sliders share a baseline, language shows the three closed-test languages, Help shows version/notices/support, and diagnostics contains no personal identifiers. Report: raw localization key, clipped label, dead Back, missing icon, or private data.

## Tester checklist

| Screen | PASS / FAIL | Exact observation, label, and screenshot/video |
|---|---|---|
| Landing / consent / welcome / age gate | | |
| Home | | |
| Battle / result | | |
| Quests / Daily Login | | |
| Cards | | |
| Deck | | |
| Formation | | |
| Shop | | |
| Tavern | | |
| Events / Battle Pass | | |
| Vanguard / Command Circuit | | |
| World Map | | |
| Settings | | |

## Report template

- Screen and exact label:
- Steps to reproduce:
- Expected / actual:
- Device and Android version:
- Build and language:
- Online / offline:
- Fresh or returning profile:
- Screenshot/video and log:
- Personal data visible? yes / no
