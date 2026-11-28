# UI quality targets (CC13, 2026-11-11)

Source: BS benchmark reply (2026-11-11). BS states that no public source publishes comparable HUD geometry or animation timings, so every number is a PROPOSED target, not a measurement. Only the rules below are adopted as acceptance gates; the rest is reference.

## Adopted gates (apply to every screen, checked by the tour)
- Safe area: ScreenFrame values (64 px left/right, 40 top, 48 bottom). Stricter than BS (48/32). Unchanged.
- Touch targets: minimum 56x56 px for any interactive element. NEW: add a [TOUCH] audit to ModTourAlign.
- Text: labels 20 px target, 18 px absolute floor. Values 24 px+. Max 5 words per line in labels.
- One primary call to action per screen.
- Decorative art is non-raycast.
- Characters/cards sit on their plate or ring, with a contact shadow beneath; no floating figures.

## Targets for FR/CR, not pass/fail
- Hit flash 100-140 ms, damage number rise 350-500 ms, shake 70-100 ms, victory sequence 1.2-1.8 s before buttons activate.

## Reference only (unmeasured guesses, do not gate on them)
- Element sizes as % of screen height (portrait ring 10-12%, quest row 9-11%, card tile 18-22%, formation tile 13-16%, wallet pill 4.5-5.5%).

## Comparable games used by BS
Raid: Shadow Legends (press kit), AFK Journey (team builder), Clash of Clans (UI revamp blog), Marvel Snap, Legends of Runeterra (round FAQ).

## Battle presentation targets (BS-benchmark 2, 2026-11-14, ALL PROPOSED: no public numbers exist)
- Figure height 22-26% of screen height; decorative silhouette overlap only, never over a ring centre, HP state or damage text.
- Attack clip 0.50 s, contact 0.28-0.33 s, lunge 20-30 px, back by clip end. Normalise every Mixamo clip to this timing.
- Hit: flash 90 ms, hit-stop 40 ms, impact scale 105% for 80 ms; shake only on crit/finish, 70 ms, max 6 px.
- Damage numbers: base 36 px, crit 44 px, rise 36 px over 400 ms; damage warm white, crit gold, heal green/teal, buff blue.
- Death: fall/dissolve 450-600 ms, ring clear by 650 ms. Idle loop 2.0-2.8 s, phase-offset across figures, drift <=5 px, rotation <=2 deg.
- Combat HUD: max 4 persistent clusters (player, enemy, clash/phase, spell/resource rail); hide formation controls and Battle button once clashes start.
- Round: 12 clashes in 18-24 s at 1x (1.5-2.0 s per clash); 2x only after 3 clashes seen; skip only after the first completed battle. Reduced Motion removes shake, idle bob and number travel only.

## First-session targets (BS-benchmark 3, 2026-11-14, ALL PROPOSED; no public per-title numbers exist)
- Guided first session 8-10 min, 25-35 required taps; first battle within 90 s of launch; Stage 1-1 battle 45-75 s.
- Five tutorial steps; cinematic Skip; mechanical guidance dismissible; hints repeat only when Formation, Spells or Deck are reopened. A skip keeps the same starting deck, Formation destination and completion state.
- Introduce: Story/Battle minute 1; Cards/Formation after 1-1; Spells after 1-2; Quests after 1-3; Shop and Battle Pass visible but unprompted after 1-3; Guild not taught in FTUE.
- Rewards come from existing Stage 1-1/1-2/1-3 victory rewards (no extra chest). Teach formation before spells; first result callout: "Both formations resolve at once".
- Funnel events to log: launch -> cinematic exit -> Empire visible -> stage selected -> first card placed -> Battle tapped -> first result -> second stage entered.
- Retention diagnostic targets (not industry facts): D1 >= 30%, D7 >= 8%; investigate below D1 22% / D7 4%. Reference: GameAnalytics Q1 2024 global medians D1 ~22.9%, D7 ~4.2%.

## Listed exception to the 18 px text floor (owner decision 2026-11-15, CR-669 / P669)
- Card names on collection and deck tiles (name text on tiles up to 134 px wide): 14 px floor. Reason: a 134 x 188 tile's name band is about 100 px wide and one line tall; names such as "Dragon Queen" do not fit at 18 px, and truncating them was the CR-609 defect.
- Numbers on card art (cost, attack, health): unchanged (22 px and up).
- Every other text keeps the 18 px floor. The tour's `[TEXTFIT]` `below18` skips exactly the texts named `Name` under a `CardTile` (matched by name path, not by size), so it reports only real violations.

## Adopted since 2026-11-11 (owner decisions and CR work, status at 2026-11-15)
- Touch targets: the gate is 88 px (56 px stays the hard floor). Every shared button helper expands its hit area to 88 px (`TouchTarget.Expand`, the `UiHitArea` keeper); the tour lists what is still under it as `[TOUCH88]`. Dense lists (cards, leaderboard) are resized in layout instead.
- Text: 18 px floor; the only listed exception is card names on collection / deck tiles (14 px). Long languages fit down to 18 through `LocaleFit` / `LocaleFitScan`.
- Reduced Motion: every pulse, hop, figure and route effect has a static form; information carried by sound or animation also has a text cue (HIT / MISS, lane names, toasts).
- Colour: rarity is never colour-only (C / U / R / E letter on tiers 1 to 4); lane colours carry the lane name or tag.
- First session: one objective; badges and the chat ticker are hidden until Stage 1-3 is won; Story is the dominant entry; locked entries are visible and say when they unlock.
- Result screen: one primary action (Next stage after a win, Retry after a loss, the map at a chapter end); a small FEEDBACK link, and the feedback form is also at the top of Settings.
- Realm map: see `docs/EMPIRE_WORLDMAP_INDUSTRY_PASS_2026-11-15.md` for the per-item status and the next-tour checklist.
