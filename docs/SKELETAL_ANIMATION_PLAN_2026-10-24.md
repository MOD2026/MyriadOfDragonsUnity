# CR-447: skeletal animation of the battle figures: Unity-side PLAN (nothing imported)

Status: plan only. AN-24's rigged pilot figure is NOT delivered yet: `GLB_TOOLS\out\rig_pilot` holds only the upload package for the rigging service (`undead_pirate.obj`, `.mtl`, `material_0.png`, `undead_pirate_upload.zip`), no rigged FBX or GLB and no clips. Nothing is imported or built until CC13 has seen the pilot frames. Every size and cost figure below is an estimate from the mesh budget in the CR-428 plan, not a measurement.

## 1. Import: Humanoid or Generic
- **Recommendation: Humanoid for the humanoid cards, and only if the four clips are SHARED.** The point of skeletal animation here is to author four clips (Idle, Attack, Hit, Death) once and play them on many figures; that needs retargeting, which only the Humanoid avatar gives. If every figure ships its own clips, use Generic (cheaper at runtime, no retarget) and accept that each figure carries its own animation data.
- **Not humanoid** (the worm, the dragons, the beasts, the harpy): no Humanoid avatar. They keep the CR-446 Phase 1 motion (flash, recoil, lunge, dissolve) on the static baked mesh. Which cards are humanoid is a count from the card list, not decided here.
- Import settings (set by CU / an editor script, never at runtime): Rig = Humanoid (auto-configured avatar; the bone mapping is checked per figure) or Generic with a root bone; Optimize Game Objects ON (strips the bone transforms from the hierarchy, keeps only the ones we expose); Animation Compression Optimal; Root motion OFF (the lunge is moved by code, see 4); Skin Weights 4 bones on High, 2 on Mid (Quality setting); read/write OFF.
- Pipeline fits the CR-428 decision: figures are BAKED at import to Unity assets (FBX to prefab with an Animator); no runtime glTFast on Android. If AN delivers a GLB with skin and animation instead of an FBX, CU converts it in the editor (glTFast importer, then save as prefab and AnimationClip assets).

## 2. Animator Controller (`BattleFigure.controller`, one shared asset)
| State | Clip | Loop | Notes |
|---|---|---|---|
| Idle | idle (breathing / weight shift) | yes | default state; the only state a non-featured unit is ever in |
| Attack | attack (anticipation 0.14 s, strike 0.09 s, recovery) | no | contact frame at 0.23 s carries an Animation Event `Contact` |
| Hit | hit reaction (about 0.25 s) | no | |
| Death | death (fall, about 0.5 s) | no | no exit transition; the figure then dissolves (Phase 1 shader) |

Parameters: triggers `Attack`, `Hit`, `Die`; float `Speed` (the battle speed multiplier, wired to the Animator speed); bool `Featured` (see 3). Transitions: Idle to Attack on `Attack`, Attack to Idle at exit time; Any State to Hit on `Hit` (a unit that is both attacker and target plays Attack, then Hit, because Hit may not interrupt Attack: condition on the Attack state's normalized time above 0.9 or queued); Hit to Idle at exit time; Any State to Death on `Die` (highest priority, cannot be interrupted). Root motion off; all transition durations 0.05 s so the strike stays on time.

## 3. How `BattleFigure3D` (CR-430) plays them from the combat events
Events that already exist in `GameBootstrap` (wind-up and strike loop of the lane clash, `HitRoutine`, the death branch): they get one extra call each when the figure is a skeletal figure:
- strike: `figure.PlayAttack()` at the start of the clash beat; the clip's `Contact` event (or the data-file strike time 0.23 s, whichever is simpler to test) is where the existing impact effect, flash and number start, so the visual contact, the effect and the damage number are one moment;
- damage: `figure.PlayHit(damage)` in `HitRoutine`; recoil and shake keep coming from `BattleMotion`;
- kill: `figure.PlayDie()`, then the dissolve (`MaskedFlash` dissolve, or the emission/dissolve property on the figure material).
The lunge TRANSLATION stays code-driven (`BattleMotion.LungePx` moves the figure holder), the clip animates the body in place: one source of truth for where the figure is, and the same curves as the 2D standee. **BS-92 rule: at most the attacker and the target animate at the same time.** Every other unit has `Animator.enabled = false` (or the Idle state only at speed 0), a static pose plus the light code idle from `BattleMotion.Idle`; this is also what keeps the cost flat. The mapping from combat events to trigger names is a pure function with an EditMode test (EditMode cannot run an Animator; a second test loads the controller asset and checks that the four states and the parameters exist and that Attack has the `Contact` event).

## 4. Mobile cost
- One `SkinnedMeshRenderer` and one material per figure: still ONE draw call per figure, like the static mesh. GPU skinning is on (Player settings, Graphics Jobs and compute skinning where the device supports it). Bones: about 25 after Optimize Game Objects (a raw Mixamo-class skeleton is 65); weights 4 per vertex on High, 2 on Mid.
- CPU: an `Animator` evaluates its clip every frame. With BS-92 only two animate at once, so the cost is two Animators, not eighteen. To confirm on a device: Animator update ms with 2 active against 18 active.
- GPU: 8k triangles skinned x 18 figures = 144k skinned triangles (High); the Mid cap is 6 figures. Skinning cost is proportional to vertices, small next to the fragment cost of the board.
- Memory: skinned meshes cannot be statically batched and keep their bind poses; the 18 instances share one controller and the clips. Culling: Animator Culling Mode = Cull Completely for off-screen figures.
- What I will measure on the pilot, on PC and (when a phone exists) on a phone: Animator CPU ms, draw calls, skinning cost, with 0, 2 and 18 animated figures.

## 5. Low tier and the 2D fallback
Low tier (and any figure beyond the live cap, and every non-humanoid card) keeps the 2D standee or the static baked mesh with the CR-446 Phase 1 motion, exactly as today; no Animator, no skinned mesh. The kill switch is the existing `battle_3d_figures` flag plus a new `battle_skeletal` flag (off until CC13 has seen the pilot): flag off = static mesh with Phase 1 motion.

## 6. Size per figure (estimate)
- Skinned data on the 8k-triangle mesh (about 4.3k vertices x 4 bone indices and weights): about 20 to 35 KB.
- Clips: four clips of 0.3 to 1.5 s at 30 fps over about 25 bones, compressed: about 30 to 60 KB each. With Humanoid and SHARED clips this is paid ONCE for all humanoid figures (about 0.2 MB in total); with per-figure clips it is about 0.15 to 0.25 MB per figure.
- Net per figure: +0.02 to 0.04 MB with shared clips, +0.2 to 0.3 MB with its own clips. Against the 0.2 to 0.5 MB static GLBs of AN-14/19 that is a small change if clips are shared and a 50 to 100 percent increase if not. The AAB has about 20 MB free (179.7 of 200 MB), so shared clips are the plan.

## 7. Questions for CC13 and AN-24 (the answers decide Humanoid or Generic)
1. What does the rigging service output: FBX or GLB, which skeleton (Mixamo-class humanoid, or its own), how many bones and weights per vertex?
2. Are the four clips authored once and shared by all humanoid figures, or does each figure get its own?
3. Clip lengths and the contact frame time of Attack (so the `Contact` event lines up with 0.23 s).
4. How many of the 85 cards are humanoid.

## 8. Work and order (after the pilot frames are approved)
Import and rig check of the pilot (CU or editor script, 0.5 d); the controller asset and `BattleFigureAnimator` (pure mapping plus the three Play calls, 1 d); hooks in the three combat events with the BS-92 featured-pair rule (1 d); tests (0.5 d); device-or-PC cost measurement (0.5 d); then the rest of the humanoid set is import work only. About 3.5 working days for the pilot slice on top of CR-430.

## 9. CR-449: Unity-side code written ahead of the Mixamo clips (compiled and run: NO; cr-440 has no Unity Library)
- Where the owner puts the files: `Assets/BattleFigureSource/` (create it): `undead_pirate.fbx` (Mixamo "With Skin") and four animation FBX files named like `Idle.fbx`, `Attack.fbx`, `Hit.fbx`, `Death.fbx` ("Without Skin"). Only FBX files in that folder are touched by the import postprocessor (`BattleFigureImportPostprocessor`: Humanoid, avatar from the model, Optimize Game Objects, compression Optimal, not readable, no root motion, each clip renamed to its role, only Idle loops, the Attack clip gets the `Contact` event as an importer event at 0.26 s / clip length).
- Controller: menu "Myriad of Dragons > Battle figure > Build controller from selected clips" (or `BattleFigureControllerBuilder.Build`) writes `Assets/Resources/BattleFigures/BattleFigure.controller`: states Idle (default), Attack, Hit, Death; triggers Attack / Hit / Die, float Speed (every state's speed), bool Featured; transitions as in section 2 (a Hit never cuts an Attack off before 90 percent; Any State to Death; Death has no exit).
- Figure side: `BattleFigure3D` binds the Animator of a skeletal prefab, switches it OFF (static pose), and `SetFeatured(true)` + `PlayAttack/PlayHit/PlayDie` (or the statics `BattleFigure3D.OnAttack/OnHit/OnDie(tile)`) run it for the featured pair only; a figure with no Animator makes all of it a no-op. All of it lives behind the existing `battle_3d_figures` flag (OFF). The three one-line call sites in `GameBootstrap` (strike start, HitRoutine start, death branch) are NOT applied: that file is held for the CR-445 work; they are listed in the `BattleFigure3D` comment.
- Tests: `BattleFigureAnimTests` (event to trigger mapping, featured and Reduced Motion gating, import rules, the Contact relay, no-op call sites, and a controller test that builds the controller from four temporary clips and checks the states, parameters, every transition and the Contact event). The editor code is in its own Editor assembly `MyriadOfDragons.BattleFigure.Editor` so the test assembly can call it; the test assembly's references were extended by that one name.

## 10. CR-450: the measured Mixamo timing (AN, docs/MIXAMO_PILOT_RESULT_2026-10-24.md: 33-bone rig, 30 fps, in place; attack 2.40 s with the contact at 0.93 s, hit 0.43 s, death 2.57 s, idle 9.93 s)
- The numbers are in `Config/battle_motion.json`, block `figure` (nothing hard-coded): `attackRangeStart` 0.55 s, `attackRangeEnd` 1.55 s, `attackContactSource` 0.93 s, `attackSpeed` 1.5, `deathSpeed` 2.5.
- Attack: the import postprocessor trims the Attack clip to frame 17 (0.55 s, rounded half up) to frame 47 (1.55 s), a 1.0 s clip. The `Contact` event is set at the normalized time of 0.93 s INSIDE the trimmed clip: (0.93 - 17/30) / 1.0 = 0.363. The Attack state plays it at 1.5x (the state's speed, on top of the battle speed parameter), so the contact comes (0.93 - 0.567) / 1.5 = 0.24 s after the start, next to the 0.26 s strike time of the code-driven lunge (the tests accept 0.20 to 0.32 s).
- Death: the state plays at 2.5x, 2.57 / 2.5 = 1.03 s, then the existing dissolve. Idle and Hit play at 1x. The controller builder reads these speeds from the same file.
- For an editable (non-FBX) Attack clip the builder puts the event at the real contact time times the state speed, so the relationship holds either way.

## 11. CR-453: skeleton pilot assembly, barbarian + undead_pirate (dev build only; nothing run: no Unity in cr-440)
Flag: `battle_3d_figures` stays `false` in the shipped `release_flags.json`. The pilot build turns it on with the DEV-ONLY override `ReleaseFlags.DevPilotRequested`: a development build AND either the launch argument `-battle3d` or `PlayerPrefs` int `dev_battle_3d_figures` = 1. A release build ignores both.

**Files to place (copy, never move; FR/CU do this, CR did not touch Assets):**
| From | To (in the Unity project) |
|---|---|
| `GLB_TOOLS\mixamo_2026-10-24\pirate_idle.fbx` (skin + idle) | `Assets/BattleFigureSource/pirate_idle.fbx` |
| `GLB_TOOLS\mixamo_2026-10-24\pirate_attack.fbx`, `pirate_hit.fbx`, `pirate_death.fbx` (animation only) | `Assets/BattleFigureSource/` same names |
| `GLB_TOOLS\mixamo_barbarian_2026-10-25\barbarian_body_idle.fbx` (rigged body + idle) | `Assets/BattleFigureSource/barbarian_body_idle.fbx` |
| `GLB_TOOLS\mixamo_upload_2026-10-25\barbarian\barbarian_weapon.glb` | `Assets/Resources/BattleFigures/Weapons/barbarian.glb` |
| `GLB_TOOLS\mixamo_upload_2026-10-25\undead_pirate\undead_pirate_weapon.glb` | `Assets/Resources/BattleFigures/Weapons/undead_pirate.glb` |
Do NOT place `barbarian_death.fbx`, `barbarian_attack_skin.fbx`, `barbarian_hit_skin.fbx`: the three pirate clips drive BOTH bodies through Humanoid retargeting. (The barbarian_* skin clips are unused; a second copy of Death would also collide on the clip name.)

**Steps:** 1. place the files, let Unity import (the postprocessor sets Humanoid and names/trims the clips; the Weapons GLBs import through glTFast like the Baked3D models). 2. Menu `Myriad of Dragons > Battle figure > Build pilot figures (barbarian, undead_pirate)` (`BattleFigurePilotBuilder.Build`): throws with the full list if an input is missing; writes `Resources/BattleFigures/BattleFigure.controller` and `Resources/BattleFigures/barbarian.prefab`, `undead_pirate.prefab` (body + Animator with the controller and its own avatar + `BattleFigureEvents`). The weapon is attached at run time by `BattleFigure3D.BindAnimator` (`BattleFigureWeapon`), offsets from `Config/battle_motion.json` `weapons` (all 0 until tuned). 3. Build a development player, launch with `-battle3d`. The card ids `barbarian` and `undead_pirate` match `card_data.json`, so `FigureModelId.Resolve` finds the prefabs.
Change from section 9: the pilot import sets Optimize Game Objects OFF so the hand bones exist for the weapon socket (the builder fails loudly if `GetBoneTransform` has no hands). Turn it back on later with exposed hand paths.

**Pilot build check list (judge from frames, not from the code):**
1. Hand and weapon: the axe / cutlass sits in the grip, no stretched fingers, no floating or sunk blade in idle, attack and hit; side correct (barbarian and pirate right hand). Tune `weapons` offsets in the json.
2. No mesh stretching or collapsed limbs on the barbarian (retargeted pirate clips on a different proportion).
3. Attack contact: the `Contact` event fires once per attack at about 0.24 s after the start (log `BattleFigureEvents.ContactCount`); the effect, flash and number start on that moment.
4. Idle loops with no pop at the loop point; unit not featured stays still (static pose + code idle).
5. Death plays about 1.0 s, then the dissolve; the figure does not snap back to idle.
6. Only the featured attacker and target animate (every other figure `Animator.enabled == false`); with Reduced Motion on, none animate.
7. Flag off (no `-battle3d`) = no 3D figure anywhere; release build ignores the override.
8. Perf: Animator CPU ms with 2 animated against the whole board (section 4), draw calls unchanged.
