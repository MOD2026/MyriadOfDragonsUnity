# Empire rebuild brief (CC12, 2026-10-14)

Source: the owner's reference video "Playing State of Survival for the 1st Time" (https://www.youtube.com/watch?v=0d2o2ElEfUc, 14:09), watched by CC12 at 40 s, 120 s, 240 s, 360 s, 520 s, 650 s and 780 s in the browser pane. The owner's instruction (D203): scrap the current Empire look, rebuild it like the reference; "we need more than still pictures".

## What the reference does (observed, not assumed)
- **The base IS the screen.** A full-bleed, pannable isometric city. Buildings are the scene; nothing is a rectangle laid over a painting.
- **It moves.** Units walk the roads, vehicles and smoke animate, the camera drifts and pans, buildings have ambient motion. (Seen at 120 s, 240 s, 520 s.)
- **Buildings carry only tiny status badges** (hammer + timer for building, arrow for upgrade ready, lock). No resource bars, no gold/material chips repeated over buildings.
- **HUD is thin and at the edges.** Profile top-left, resources top-right, one bottom icon bar (Missions, Heroes, Alliance, Store, Backpack, Mail, Menu), a quest tracker bottom-left ("Chapter 1 Part 1/5"), one floating Build button at the right.
- **Guidance is a chain.** A "Getting Stronger" quest panel: three tasks, a GO button per task, a reward strip and a CLAIM button (40 s). New players are always told the next thing.
- **Rewards are shown as small icon cards** with a count (Growth Kit at 360 s); collections are shelves of items (780 s).
- **Battle is animated** (650 s): units run and shoot, damage numbers and health bars float.

## Our current Empire (owner screenshots 2026-10-13)
Dark translucent resource bars with repeated Gold/Materials chips over every building, names overlapping icons, unreadable micro labels, a left panel of unlabelled buttons, a mini picture frame, zoom boxes. SCRAPPED as a visual (D203).

## Rebuild requirements (proposed, for BS/UX/AD per protocol)
1. One full-bleed Empire scene, pannable (drag) and zoomable (pinch); no overlay rectangles.
2. Eleven buildings from the approved art (EMPIRE\BUILDINGS_V3, UX88 Gate is approved) placed in the scene; only a small badge per building: upgrade-ready arrow, hammer + remaining time while building, lock, or nothing. Name appears only on tap, in one painted plate.
3. Ambient motion from the APPROVED animated strips already available (EMPIRE\AMBIENT: torch, banner, birds, west walker, sparring, quarry) plus a slow parallax drift; Reduced Motion setting turns motion off.
4. HUD at the edges only: profile, Gold and Materials top-right, back button, one Build/Upgrade entry, one next-step tracker.
5. Honest content rules (D163, CR-83): only Castle, Barracks and Gate have real effects; the other seven show "Upgrades for this building arrive in a later update." with no charge; Academy, War Room and Memory follow BS-26/D165.
6. NEXT-STEP tracker modelled on the reference quest chain, fed only by real systems (no invented rewards or numbers).

## Method
Design first: UX-107 paints ONE Empire scene comp (landscape 1920x1080) and the owner approves it, then GUI cuts the kit, then CR/MS binds. BS-29 benchmarks motion levels across shipped mobile games and lists the motion upgrades for the whole game (menus, taps, transitions), because the owner says still images are the game's weakness.

Caveat: the video shows State of Survival, a different game and art style; we copy its STRUCTURE (living scene, tiny badges, thin HUD, guided chain), not its art, names or numbers.
