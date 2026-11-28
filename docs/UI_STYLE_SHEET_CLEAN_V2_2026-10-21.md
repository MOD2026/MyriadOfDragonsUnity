# UI style sheet "Clean v2" (CC13, 2026-10-21)
Source: CC13 watched a Rise of Kingdoms walkthrough in Chrome (frames at 30 / 50 / 60 / 80 percent: city HUD, Masonry popup, VIP popup, Economic Technology tree) + the owner's 18 review points. Landscape 1920x1080.

## What the reference does (observed)
1. HOME: the city fills the screen. HUD is a thin top strip of icon + number, NO frame around each number (just a dark gradient behind). Left/right edges carry a few small round or hexagon icon buttons with a red count badge; nothing else is boxed. Contextual actions (info / upgrade / hall) appear as 3 bright hexagon icons floating over the tapped building, only when tapped. Buildings are large, lit, with soft contact shadows; many small walkers and flags; no grid.
2. POPUPS: every secondary screen (Masonry, VIP, technology, rewards) is ONE flat blue panel over the dimmed live city: a plain cream header strip with the title and a close X, one illustration, a small plain table of rows (label left, value right), generous margins. No gold filigree, no nested boxes, max 2-3 text sizes.
3. TREE / LIST screens: pale rounded cards with an icon, a name and a thin progress bar; connectors are plain lines; the panel is the screen (no extra frame).
4. TEXT: left-aligned on a baseline grid, white or dark on flat colour; numbers are bold; minimal decoration.
5. COLOUR: one blue family for panels, yellow for the primary button, green for positive, red badges for counts.

## Rules for Myriad of Dragons (apply to every screen)
R1 No ornate frame around plain information. A frame only where it is a control (button) or the single main panel of a popup.
R2 Secondary content is a POPUP over the live scene (Quests, Events detail, Shop detail, Card detail with Evolve and stat gain, Settings sections). Full pages only for: Home, Battle, Campaign map, World Map, Deck/Lineup editor.
R3 At most TWO panels visible at once.
R4 Icons and buttons at least 1.5x today's size; touch target >= 64 px; icon-only buttons with a small label under them.
R5 HUD numbers: icon + number, text shadow, no plate; resources only where they matter (Shop: Gold/Gems; Cards: none; Battle: none).
R6 Rarity = name colour + small gem + soft glow behind the portrait; NO heavy card border. Evolution step = 1-3 small stars under the portrait.
R7 Text: left-aligned in a 12 px grid; headings Cinzel Decorative, buttons/numbers Lilita One, body Inter; sizes 20/24/32/44 only; never text on busy art without shadow or a dark gradient behind it.
R8 Motion: figures breathe/sway (mesh), banners/torches/smoke/water move, ambient particles; popups ease 0.2 s; level-up and stage-clear have a celebration (light burst, confetti, number count-up, bar fill). No still image sliding across the screen as animation.
R9 Every button works in the real player (smoke route) and Back returns to the previous screen with the scene alive.
R10 Backdrops are quiet: darken 35-50 percent behind any panel; one focal point per screen.
