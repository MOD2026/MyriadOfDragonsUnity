# Battle combat presentation standard (CC12, 2026-10-13)

Status: acceptance standard for CR-69. Presentation only; AdvanceCombatTick and all battle logic stay untouched.
Trigger: owner screen recording `Screen Recording 2026-10-13 005211.mp4` (11.6 s, Stage 1-1) and the instruction "this in game effect is not up to industry standard, go websearch".

## What the recording shows (CC12 reviewed 29 frames)
- Combat lasts about 8 s. The player's nine card tiles never move: no wind-up, no lunge, no recoil.
- The OPPONENT is a face-down card stack at the top right plus the text "ATK 6 / OVF 0" per lane. No enemy unit is ever drawn, so the player cannot see what they fight.
- Impact = a small red slash on the player's tiles and a few orange specks at the right edge. No flash on the target, no hit pause, no health change on screen, no floating numbers, no death.
- The REINFORCEMENTS banner and the VICTORY screen are the only large moments.
- Developer text is on screen ("LIVE GUIDANCE: COMBAT IS AUTOMATIC...").

## Researched principles (web, 2026-10-13; sources are community and general game-feel guides, NOT studio post-mortems; per-game claims about Hearthstone, Runeterra and Marvel Snap are UNVERIFIED)
| Principle | Evidence and numbers |
|---|---|
| Hit-stop | 50-100 ms freeze of the attack animation on a heavy hit (too short is invisible, too long reads as lag); freeze animation, not the whole world. [uhiyama-lab](https://uhiyama-lab.com/en/notes/unity/unity-game-feel-hit-feedback/), [eastondev](https://eastondev.com/blog/en/posts/dev/20260521-game-feedback-feel/) |
| Screen shake | 0.1-0.3 s, strongest at the start with fast decay, scaled to the hit and CAPPED, smooth (not random jitter), always optional. [wayline](https://www.wayline.io/learn/game-feel/1) |
| Flash + sound | White flash of the target plus an impact sound is the cheapest strong hit confirmation and also helps clarity. [community discussion](https://lr.ggtyler.dev/r/gamedesign/comments/1f41173/damage_feedback_what_makes_you_feel_good_after) |
| Lunge | In a card battler each unit moved forward when attacking and back when hit; the character art was separate from the card frame so it could animate on its own. [Sacred Gambit devlog](https://cadex.itch.io/sacred-gambit/devlog/896874/devlog-3) |
| Wind-up / follow-through | A short wind-up telegraphs damage; animations that are too short lose weight. [wayline melee](https://www.wayline.io/blog/impactful-melee-combat-indie-games) |
| Impact placement | Effects must burst at the contact point, not at the attacker's feet or the world origin. [eastondev](https://eastondev.com/blog/en/posts/dev/20260521-game-feedback-feel/) |
| Numbers and bars | Health bars animate smoothly; floating numbers colour-coded (red damage, green heal) and toggleable because large fights clutter. [itch devlogs](https://itch.io/blog/953259/warsides) |
| Restraint | Layer feedback (animation + sound + shake + particles) but save the big effects for important moments; remove defeated units after their death animation. [wayline](https://www.wayline.io/learn/game-feel/1) |

## Acceptance criteria for CR-69 (each must be visible in a new screen recording)
1. BOTH boards visible: the enemy's units are drawn on the opposite side of each lane (mirror of the player's tiles), with the same card art treatment. The face-down OPPONENT stack only represents their reinforcement hand.
2. Per clash, per lane: 120-180 ms wind-up (step back 8-12 px), 90-140 ms strike (lunge 24-40 px toward the target), 160-220 ms return. Units in the same lane act simultaneously (the combat is simultaneous).
3. Impact: the matching sheet strip (Blood_Splash for a hit, Critical_Slash for a critical or a lane break, spell strips for spells) plays AT the contact point between the two units, not at the board edge.
4. Hit feedback on the struck unit: white flash 80-100 ms, 6-10 px knock-back and settle, damage number (red) rising 40 px and fading in 600-800 ms, heal numbers green.
5. Hit-stop 60-80 ms only on kills, critical hits and lane breaks (never every hit); screen shake 0.15 s, 4-6 px, smoothly decaying, only on a kill or a lane break, with an Accessibility/Reduced Motion switch that turns shake and hit-stop off.
6. Health: each unit shows a thin HP bar under it that drains smoothly (0.25 s ease); a unit at 0 HP plays a 0.3 s death (fade + collapse + Kill_Burst) and leaves the lane.
7. Lane result: after each clash a one-line ticker ("Front lane: 5 damage to Orc Scout") fades in under the timeline; no developer wording.
8. Spell casts: the spell icon flies from the left spell column to the target lane (0.25 s), the cast burst plays on arrival, then the effect resolves.
9. Pacing: a 12-clash fight takes 20-30 s at speed x1 (today about 8 s); speed x2 halves every duration; Reduced Motion collapses to a single 120 ms flash per clash and static numbers.
10. Remove from screen: "LIVE GUIDANCE: ...", "Combat is automatic..." and every other developer sentence (replace by one short hint that disappears after the first clash).
Reference to name: the owner will name 2-3 games whose battle look they want; CR-69 builds against the owner's list when given.
