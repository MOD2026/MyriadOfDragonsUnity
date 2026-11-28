# What the clash draws, tick by tick (CR-463, read from `GameBootstrap.CombatLoop` / `PlayTickStage` after the CR-454 fixes; nothing was run)

Scope: the staged path (`UseStagedCombat`), which is the live one. `motion2` below means `BattleMotion.Enabled && !MotionPolicy.ReduceMotion` (flag `battle_motion_v2`: ON in a review build, OFF in the shipped closed-test config). Hit, Lunge and Shake routines are as CR-454 left them.

## Sequence of one tick
1. `CombatLoop`: tick 0 first waits 1.8 s (the freshly deployed enemy board is on screen), then for every tick: `CancelPresentationEffects`, snapshot of the HP of every ALIVE unit (`before`), `AdvanceCombatTick()`, then `PlayTickStage(result, before)`.
2. `PlayTickStage` builds one entry per lane from `before` (alive units of each side, by lane). **A lane with no alive unit on either side is skipped.**
3. motion2 only: `BattleAnimBudget.PickFeatured` picks ONE featured attacker and ONE featured target over all lanes (BS-92).
4. Wind-up and strike: `LungeRoutine` for every unit of every drawn lane (motion2: the featured attacker only); archers launch an arrow streak. Waits to the contact time.
5. Contact, per drawn lane: the lane impact strip (`Plan.ImpactStrip`, kind Kill / LaneBreak / Critical / Hit from the result) at the midpoint of the first player tile and the first enemy tile (one side empty: 70 px beside the one unit). Then per unit: HP bar drain; if the unit lost HP: `HitRoutine` (flash, knock-back, and the death sequence when it died) and a floating red / gold `-n`.
6. Avatar overflow cues and siege bleed (`PlayAvatarOverflowHit`, `PlayAvatarSiege`), Avatar bars drain, the ticker line, hit-stop (60 to 100 ms in motion2), hit sound, and `ShakeRoutine` when a lane broke or (motion2) any loss happened.
7. Wait for return plus death, `RefreshAll()` (dead units disappear), damage summary, reinforcement beat, match end handling.

## Tick 0, 1, 2 for the CR-445 capture board (3 player units against `elven_high_lord 6/4`, `goblin_shaman 4/4`, `ogre 5/4`)
- **Tick 0:** all three lanes have units on both sides: three lane strips, lunges (all six units, or the one featured attacker in motion2), a floating number and a `HitRoutine` for every unit that lost HP. In motion2 only the featured target flashes and recoils and gets its own impact strip (`HitRoutine` for the other survivors returns at once because `quiet && !die`); a non-featured unit that DIES still plays its death (Kill_Burst plus fall / dissolve).
- **Tick 1:** the log shows `ogre 5/1` as the only enemy unit left; the other two enemy units died on tick 0 or 1. Lanes without a surviving unit on either side draw nothing.
- **Tick 2 and later (that capture):** `before` is empty for every lane, so **no lunge, no strip, no number, no flash is drawn** (the board is genuinely empty), and only Avatar overflow / siege cues play if there is overflow or siege damage. This is what the five CR-445 captures show.
- **When a unit dies:** `HitRoutine` runs the flash loop, then (standee) `Dying`, a Kill_Burst strip at the unit, the tilt / fall / dissolve (motion2) or fade (classic), then the tile is deactivated; the `RefreshAll` at the end of the stage removes it for good. Before CR-454 an exception in the flash killed this routine on the first frame (texture not readable), so none of it played: that is fixed, and any later exception now runs `FinishHitFault` (resets offsets, hides a dying unit) instead of leaving it.

## Cases where nothing (or the wrong thing) is drawn
1. **A board with no alive unit on either side** (everything died earlier): no unit effect at all, by design. Only overflow / siege cues.
2. **A drawn lane where nobody lost HP:** the lane strip plays, no number, no flash, no lunge in motion2 if no unit was picked as featured attacker (`featuredAttacker` stays null when no unit lost HP).
3. **motion2, non-featured survivors:** number and HP drain only, no flash, no recoil, no own impact strip (BS-92, intended). The lane strip still marks the lane.
4. **Stale ticker line (found, fixed in this commit):** the ticker text was only set when a unit lost HP and never cleared, so the last "... defeated" line stayed on screen through every later tick, which is the repeated "DEFEATED" line in all five captures. A tick with no loss now clears it.
5. **Floating number position (found, NOT fixed):** `PlayFloatingText` forces `safeOffset.y = Mathf.Max(safeOffset.y, 70f)` whenever the parent is the presentation root and no world position is given. The unit numbers are placed at `LocalOnRoot(tile) + (0, 70)`, root-centred; a unit in the lower half of the board has a negative y, so its number is lifted to y = +70 (the middle of the screen), away from the unit. I did not change it because the function is shared (avatar numbers, spells). Suggested fix: pass `worldPosition` for unit numbers, or apply the clamp only for offsets above the HUD band. This needs CC13's OK since it touches shared presentation code.
6. **Reduced Motion on:** `motion2` is false, the classic path draws (white flash, strips, numbers), no figure motion in the new curves.
7. **Not checked (no Unity):** that the strips and numbers are visible at 1920x1080 in a player; the capture after the next build should shoot at ticks 0, 1 and 2, not at tick 3 and later.
