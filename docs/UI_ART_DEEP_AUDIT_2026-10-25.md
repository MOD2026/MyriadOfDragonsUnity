# UI and art deep audit (CC13, 2026-10-25)

Source: I opened the CR-439/CR-445 sweep captures myself (`artifacts/ui_sweep_2026-10-24/`, review build 90f48268e, 1920x1080) and read NOTES.md. These are observations from the pictures, not from code. A still frame cannot show motion. The captures predate WH-249/WH-250/CR-445, so "status" says what those commits claim, unverified in a build.

## Verdict
The game has two visual standards side by side.
- STANDARD A (premium, painted frames, real art): Campaign map, Shop and Card Packs, Defeat result, Story background, Battle board frame, Deck tab.
- STANDARD B (flat dark rectangles, no frames, placeholder icons, empty slots): Settings, Daily Login/Quests, the Cards + Evolution panel, Guild hall, the Home 3D diorama, the battle hand tray and reinforcement rail.
The beta must look like STANDARD A everywhere a player goes in the first 10 minutes. Most B screens already have kit art in the repo (art gate: COVERED/PARTIAL, MISSING 0); the work is wiring, layout and removing placeholders.

## Findings, by player exposure (1 = first minutes, worst first)
1. BATTLE (core screen)
   - B1 Clash: board is EMPTY on both sides during the lane clash in the captures (no figures, no hit numbers, no effects) although the log says damage happened. Unverified whether a real bug or a capture artefact; this is the most important thing to check on a device.
   - B2 Placing: placed figures stand at the far left, off the slots, on top of the spell rail; HP bars float beside them.
   - B3 Hint banner covers the hand cards' cost badges; clash title overlaps the log line below it.
   - B4 Reinforcement rail: three empty dark frames; hand tray and rail look flat next to the board (WH-250 binds Rail_Reserve).
   - B5 Avatar portraits tiny; no visible attack, hit or death motion in the clash frames.
2. HOME (3D diorama): flat ground colour with a hard horizon, orange cut-out tree blobs with jagged alpha edges, black blob shadows, level tags floating without plates, "REVIEW BUILD" tag (review build only), chat text on bare ground (closed test hides it). Looks unfinished next to the Campaign map.
3. CARDS + EVOLUTION: left card preview empty frame; Evolution panel with two empty frames, empty name bars, four white squares instead of item icons; the third tab label blank; flat blue filter chips.
4. STORY: speaker cut-out has a hard cracked edge; name plate overlapped by the left diamond; AUTO/SKIP sit on the portrait; body font is plain, not the display face.
5. SETTINGS: flat dark panel with no frame, lower half empty, NOTIFICATIONS runs into its arrow.
6. DAILY LOGIN/QUESTS: one flat screen for two routes; "CLAIMED TODAY" with no heading; every quest uses the same "i" icon; a figure floats at the left edge.
7. SHOP: art strong; description text cut off at the right; header line overlaps the frame; a loose yellow block as the progress bar; empty back button label.
8. DECK: COST SPREAD title overlaps the frame; some card names look like placeholders (MARSH, MOON); thin text on busy backdrop.
9. CAMPAIGN MAP: art strong; stamina "100/100" wrapped (fixed by WH-249); node discs are plain flat circles.
10. GUILD, WORLD MAP: hidden in the closed test; not fixed on purpose.

## What was claimed fixed, not yet seen in a build
CR-445 items 1, 4, 5 (hint banner, story name, defeat colours), WH-249 (campaign stamina, deck title, shop description, guild icon), WH-250 (rail, map pin, portrait ring), MT-143 (hidden rows). Items NOT done: B1, B2 (decision), the whole Cards/Evolution panel, Settings frame and fill, Daily Login heading/icons, Home look.

## Rule from now on
A UI task is closed only when a capture from the build shows it, looked at by CC13. No "done in code".
