# Empire reference-video findings (CC12, 2026-10-14)
Method: watched real first-play / guide videos in Chrome, frames sampled across each (not general web articles). Only what was seen is stated; per-game engine claims are UNVERIFIED.

| Video | What the city/base view shows |
|---|---|
| State of Survival, "Playing ... for the 1st Time" (0d2o2ElEfUc) | Real-time tilted 3D base on bare earth ground; buildings are separate objects with true depth; fog-of-war darkness over unbuilt areas; only a handful of tiny survivors (about 10-14 px high at 1080p) walking, plus small fires, crops, flicker; building cards slide in from the bottom; battle is 3D figures with real lighting and shadow. Gritty, desaturated, mature palette. |
| Whiteout Survival Day 1 guide (QtbVaf0SjQ0) | Portrait phone city: chunky 3D buildings, snow falling, one glowing/burning landmark tower, construction timer bubbles over buildings, very few moving figures. Life = weather + per-building glow + timers, not crowds. |
| Rise of Kingdoms 50 days (hD2CIOIiYUE) | City is stylised, decoration-driven (lanterns, lily pads, trees); menus cover most of the footage; movement is minor. |

## Findings
1. None of them is busy. Life = a FEW tiny NPCs + per-building effects (fire, glow, smoke, weather) + tap-able building bubbles/timers + a slow camera.
2. They are real-time objects (buildings separate, depth automatic), not a painted still.
3. NPC scale is small: about 1/80 of screen height. Ours (55 px at 1.5x) is already larger than theirs.
4. Mature tone comes from palette (desaturated, warm fire against cold shadow), fog, grit, not from NPC count.
## Consequence for Empire
Do NOT chase crowd density. Priorities: (a) per-building effects bound to building positions (smoke, forge glow, torch flicker, wheel rotation, flags); (b) weather/fog layer over the whole scene; (c) construction/upgrade timer bubbles over buildings; (d) 10-14 tiny purposeful NPCs; (e) darker colour grade of the scene. Layer cut-outs (occluders) stay for NPC passing behind.

## Addendum: Age of Empires Mobile, world map, shop (watched 2026-10-14)
Videos: AoE Mobile first-time (6XQEWQ87MUw), Whiteout "What packs to buy" (J1hLTqTKroo), Whiteout exploration tips (BM78dvnNuAc), RoK 50 days (hD2CIOIiYUE).

### City (AoE Mobile, best benchmark seen)
Real-time tilted view, grass/cypress/flower clutter, stone roads, tiny NPCs walking the roads, landmark with name chip ("Town Center") and an UPGRADE bubble, left chapter-task panel, top resource bar, small icon rail right and bottom. Buildings and trees are separate objects with true depth. Dense nature, few people.

### World map pattern (RoK day 5 frame, AoEM field/border exploration)
- Flat or tilted terrain; UNEXPLORED area is darkened (fog); explored area revealed; small markers (camps/resources) with level tags.
- Left collapsible legend/filter panel (Alliance / Explore / Resources / Markers); minimap top right; coordinates top left; march/hero queue column on the right edge (5 slots); home button bottom right; troops move as small squads with a ring and a line to the target.
- Whiteout's "Exploration" is NOT a map: a linear scrolling road with numbered stage markers along the bottom (364..369), a cart/hero walking, loot icons above, a CLAIM chest at right.
For us: Campaign Map already = six big nodes by design. Cheap borrowed pieces: fog/darkening over locked chapters with reveal on unlock, marker level tags, a squad token walking the road to the next node on clear, a chapter-objectives panel at left, minimap optional.

### Shop / package pattern
- Whiteout Top-up Center: tab strip (cards / packs / growth fund / market), a VERTICAL SCROLLING LIST of wide horizontal cards: pack name top-left, hero or chest art right, gem amount, a row of reward icons, price button bottom-right, diagonal percent ribbon in the corner, small "Purchase limit" text, countdown clock on limited packs, NEW tag. "Dawn Market": one themed character with a timer, pick one pack per category via a Select Items dialog.
- RoK Gem Store: tab strip across the top; 2x3 grid of tiles; the pile of gems in each tile GROWS with the tier; "First purchase: double" ribbon; big chest-of-gems backdrop.
- AoEM VIP store: shield tier badge with level, locked items showing the VIP level needed, countdown.
For us (no real-money SKUs, odds disclosed, Permits never sold): borrow the SHAPE only: tier art that grows (150/800/1650/4000 Gems), one vertical list of larger cards, limit text and timers only where the data exists, locked state showing the requirement. No invented percent ribbons or prices.

## Addendum 2: THE ACTUAL GAP = MICRO-MOTION (owner, 2026-10-14; supersedes any "regenerate the map" direction)
The difference between us and the reference games is NOT the map image. It is the many small movements and feedback effects: rain, dust, drifting particles, NPCs, pop-up victory signs, found-item effects, light sweeps on packages, characters that come alive and interact when chosen. Note: stills of a video cannot show motion; this list rests on the owner's repeated statement plus the effects visible in frames (fire flicker, falling snow, lanterns, glow, timer bubbles, upgrade bubbles).

### Rule: NO STILL IMAGE ANYWHERE (D303, D304)
Every screen must have all four tiers, each with a Reduced Motion fallback:
1. AMBIENT (always on, slow): weather (rain/snow/dust motes/mist), light flicker, drifting particles, flags/banners, water, NPC walkers, character idle breathing.
2. SHINE (every package/card/button/reward chip): diagonal glare sweep every 3-5 s, staggered; max 3 at once per screen.
3. FEEDBACK (every tap/hover/select): press squash, glow, ripple, number count-up, selected character reacts.
4. SPECTACLE (events): victory banner pop-up, found-item burst/fly-to-wallet, level-up, pack reveal rarity FX, boss/dragon fly-by.
Acceptance: a screen recording of each screen shows at least one tier-1 loop and tier-2 shine within 5 s of opening, and every tap shows tier 3. A screen with none fails.

### Required per surface (minimum)
| Surface | Ambient | Shine/feedback | Spectacle |
|---|---|---|---|
| Home/Empire | weather + dust + walkers + torch/smoke + mist | building tap glow, timer bubble pulse | dragon/titan fly-by, upgrade-complete burst |
| Shop | candle/dust motes behind cabinet | glare sweep on each pack, selected pack lifts | purchase burst, pack reveal FX |
| Quests/Daily | green flame flicker, dust | Claim button pulse | claim coin/item fly to wallet, day-claimed stamp |
| Cards/Deck | slow card-back shimmer | rarity glare on tiles, hover lift | evolve flash, new-card reveal |
| Guild | blue flame, banner sway | node hover glow | donation/level burst |
| Battle | arena dust/embers | button pulse | hit flash, victory/defeat banner pop-up, loot burst |
| Campaign map | fog drift, token walks road | node pulse | stage-clear stamp + reward burst |
| Character shown anywhere | idle breathing | select = reaction clip (AN) | signature move on spell/skill |

### Where each tier comes from
Code only (cheap, no new art): ambient particles, shine sweep, press feedback, count-ups, banners, fly-to-wallet. Existing sprite sheets: RewardFx (18 strips, MS-86), Home dragon strips, bird/waterfall. AN video clips (Seedance): characters that come alive, NPC walk loops, special spectacle. Never use video for UI chrome.
