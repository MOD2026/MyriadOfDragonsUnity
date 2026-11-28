# CR-446: battle motion spec (timings), phase 1, no generated art

Owner complaint: the avatar is a still 2D image, an attack only slides it, damage is a flashing red box. This is the timing spec the code in `cr-440` implements. Every number lives in `Assets/Resources/Config/battle_motion.json` (not in code); the curves are plain methods in `BattleMotion.cs` with EditMode tests. All times are seconds at battle speed x1 (the speed button scales them); Reduced Motion keeps the outcome and drops the motion (flash becomes a still tint, no shake, no lunge).

## 1. Hit flash (replaces the HitFlash rectangle)
- A sprite shader (`MyriadOfDragons/SpriteFlash`) blends the sprite's own colour toward the flash colour by `_FlashAmount`, multiplied by the sprite's alpha: the SILHOUETTE flashes, never a box. The old rectangle (`HitFlash` child, `GameBootstrap.HitRoutine`, the non-standee branch) is not created when the flag is on.
- 0.00 s start at amount 0.85, colour white; 0.00 to 0.14 s amount falls with ease-out (1 - t)^2 and the colour moves white to red (hot to cooling); at 0.14 s amount 0.
- 3D figure slice (CR-430): the same curve drives the emission colour of the figure's materials (`_EmissionColor`), so there is no 2D overlay.

## 2. Impact effect (existing art only)
Spawned at the hit point, 8-frame strips from `Resources/UI/VFX/Sheets` through the existing `PlayStripEffect`: light hit (damage under 3) `Blood_Splash`, heavy hit (3 and over) `Critical_Slash`, a unit that dies `Kill_Burst` (as today). 0.33 s at 24 fps, size 120 px (heavy 170 px). Art checked with `tools/art_exists.py` for vfx, hit, slash, impact, spark: files used are `Blood_Splash_sheet_8.png`, `Critical_Slash_sheet_8.png`, `Kill_Burst_sheet_8.png`; `Generic_Magic_Impact` and `Firestorm_Impact` exist but are for spells and are not used here; audio `Battle4_Hit_Light.wav` / `Battle4_Hit_Heavy.wav` already exist for the same two tiers.

## 3. Recoil and screen shake
- Recoil: the hit unit is pushed away from the attacker by clamp(8 + 2 x damage, 8, 28) px: out in 0.06 s (ease-out), back in 0.09 s (ease-in-out). Total 0.15 s (BS-92).
- Screen shake (scenery layers only, never controls): amplitude clamp(1.5 + 0.8 x damage, 0, 10) px, 0.18 s, linear decay, 38 Hz; none for damage 0; none under Reduced Motion.

## 4. Floating damage numbers
Pop: scale 0.5 to 1.35 (0.12 s, ease-out) then 1.0 (0.10 s); rise 48 px over 0.70 s with ease-out; opaque for the first 60 percent, fade over the last 40 percent. Existing `CombatFx.NumberPop` is reused with these values from the file.

## 5. Attack: anticipation, strike, recovery
- Anticipation 0.14 s: pull back away from the target by 14 px, ease-in-out (a slight squash: scale 1.00 to 0.97).
- Strike 0.12 s (BS-92): fast lunge toward the target, ease-in cubic; the figure REACHES the target point (lunge fraction exactly 1.0) at t = 0.26 s (0.14 + 0.12), which is also the moment the hit effect, flash and number start.
- Hit-stop at the contact frame: 80 ms (data `contactHitStop`, always clamped to 60 to 100 ms): the stage freezes, then the recoil starts.
- Overshoot 0.05 s: 1.0 to 1.10 of the lunge distance (ease-out), then
- Recovery 0.20 s (BS-92): ease back to 0 (ease-out). Total 0.51 s. Lunge distance: 85 percent of the way to the target slot centre, capped at 150 px.

## 6. Death
0.10 s hit-stop at the full flash, then the 0.25 s dissolve (BS-92): tilt to 70 degrees and fall 24 px (ease-in) while the sprite dissolves (a noise cut-off in the same shader, no new art): the dissolve value 0 to 1 over the 0.25 s with a 0.04 edge glow; the slot empties after the fade. Total 0.35 s (was 0.30 s of plain fade).

## 7. Idle
The existing breathing stays. Added: a slow weight shift, a lateral sway of +/- 1.5 px and a rotation of +/- 1.2 degrees on a 5.3 s period, with a per-figure phase so a row does not move in step. Nothing under Reduced Motion.

## 7b. Animation budget (BS-92, locked: BATTLE ANIMATION TIERS)
At most the ATTACKER and the TARGET animate at the same time. Every other unit holds a static pose with only its light idle (the breathing or the slow weight shift of section 7; no persistent particles). Per clash beat `BattleAnimBudget.PickFeatured` picks the featured pair: the target is the unit that lost the most (if nobody lost anything, nobody animates), the attacker is a unit of the opposite side, preferably in the same lane. Only those two get the lunge, flash, recoil and impact; the other units keep their HP bar drain and floating numbers (information, not animation); a non-featured unit that is defeated plays only the 250 ms dissolve.

## 8. Switch and safety
Kill switch: release flag `battle_motion_v2` (off in the shipped config until CC13 turns it on; on in review builds). Flag off = the existing behaviour unchanged, byte for byte (the new methods are not called).

## 9. Not done in this phase
No generated art; no new sound; no per-card attack variants; the avatar portrait gets the same flash / recoil / lunge as a unit but not a custom animation.
