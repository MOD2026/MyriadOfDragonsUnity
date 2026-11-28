# FigureMotion and BuildingAmbience (MT-60, CR-351)

Shaders: `Assets/Resources/Shaders/FigureMotion.shader`, `BuildingAmbience.shader` (built-in pipeline UI shaders, shader model 3.0, no grab pass). Code: `Assets/Scripts/UI/FigureMotionRig.cs` (maths reuse `MotionKit`, ca921cb4). Data: `Assets/Resources/Config/building_ambience.json`. Tests: `FigureMotionTests`.
The CR-351 text itself is not in the repository; the effects are built from the dispatch wording (the quality bar row 4 and 10 only name them).

## FigureMotion (one shared material, `MotionShaderMaterials.Figure`)
Breathing vertex warp weighted to the head (height squared, 3 px bob + 1.2 percent rise, 3.2 s); cape sway on the top 30 percent (4 px); emissive pulse on the bright-pixel mask (1.8 s); warm rim light from the upper left at 18 percent; soft grounded shadow (35 percent, an ellipse under the feet inside the quad).
Reduced Motion (`MotionPolicy.ReduceMotion`, published as the shader global `_MOD_ReduceMotion`) keeps the rim light and the shadow only.
Use: `FigureMotionRig.Attach(image, cardId)` on a standee or figure `Image`. It writes uv1 / uv2 into the mesh and turns the canvas channels TexCoord1 / TexCoord2 on. The Image must have height (the warp uses its rect); a figure sprite with transparent padding at the feet keeps the shadow visible.

## BuildingAmbience (one shared material, `MotionShaderMaterials.Building`)
Per-building json gives anchors (fractions of the building image, origin bottom-left). `BuildingAmbienceRig.Attach(buildingImage, buildingId)` adds one quad per anchor: torch flicker, window glow, smoke puff (rises 8 s, fades), banner sway (the building's own pixels from the pole). Reduced Motion: steady glow, smoke and banner stand still.
No real building is listed in the json yet: each entry must be measured from the approved building art (id = the Empire building kind name). The shipped file has only an `Example` entry.

## Where each presenter must attach (not done here: screen presenters are not edited)
| Owner / presenter | Where | Call |
|---|---|---|
| Metagame: `FriendsPresenter` | friend rows and request rows, `Portrait` Image (lines near 436 / 454) | `FigureMotionRig.Attach(pi, f.counterpartAliasId)` |
| Metagame: `ChatSocialPresenter` | the avatar `pi` in the message list (line ~316) | `FigureMotionRig.Attach(pi, id)` (small images: optional) |
| Metagame: `GuildHallManagementPresenter` | member rows and the guild portrait (lines ~299, 392, 480) | `FigureMotionRig.Attach(img, figureId)` |
| Metagame: `GuildSocialActionsPresenter` | member rows (line ~265) | same |
| Metagame: `FrontierRankingsBoardKit` | the top-three figures (line ~129) | same |
| CR/UI: `AvatarPresenter` / `AvatarAppearance` | the hero figure on the Avatar screen | `FigureMotionRig.Attach(figureImage, cardId)` |
| CR/UI: Collection card detail (`CardFaceArt`) | the large art well | `FigureMotionRig.Attach(artImage, cardId)` |
| Battle: `StandeeVisual` / `StandeeAnimation` | deployed unit standees | not recommended while the sprite-sheet animation runs |
| Empire: `EmpirePresenter` / `EmpireBasePlates` / `EmpireLivingSceneView` | each building plate Image | `BuildingAmbienceRig.Attach(buildingImage, kind.ToString())` once the json has its entry |
| Home: `HomePagePresenter` hero | the home hero standee, if one is drawn | `FigureMotionRig.Attach` |

## For the FR filmstrip
Capture a canvas with several `FigureMotionRig` Images at t = 0, 0.8, 1.6, 2.4 s (the rig reads `_Time`, so a capture that advances real time, or a play-mode capture, is needed: an EditMode render at one instant shows one frame). Then capture with `MotionPolicy.ReduceMotion = true`: the figure must be still, with the rim light and shadow.

## MT-64 update: how the motion is driven now, and who attaches where
* The movement is a **CPU mesh warp**: `FigureMotionRig` replaces a Simple Image's quad by an 8 x 8 grid and moves every vertex (`FigureMotionMath.WarpOffsetPx`: the head rises 3 px + 1.2 percent of the figure height at the peak of a 3.2 s breath, about 12 px on a 780 px figure; the top 30 percent sways up to 4 px). A vertex shader can only shear a four-vertex quad, and a shader that depends on uv1 / uv2 channels or globals can silently read zeros, so the shader no longer moves anything: it keeps the emissive pulse, the rim light and the grounded shadow.
* `BuildingAmbienceRig` is driven by `Tick(time)` on the CPU (torch and window alpha, smoke rise and fade, banner mesh sway); the shader draws only the shape of each kind from the vertex colour. Reduced Motion is read from `MotionPolicy` directly: steady glow, still smoke, still banner.
* `FigureMotionRig.RimOnly` (set by `StandeeVisual` in CR-359 while a unit fights): no mesh motion, the shader keeps only the rim light.
* Attached in this change: **Shop** pack objects (the chest / cache images of the pack list) and the detail picture (`ShopPresenter.Kit.cs`).
* **Battle (CR-359)** must attach it to the unit figures: `StandeeVisual.Build` (the `Standee` Image per deployed unit; set `Rig.RimOnly = CombatActive` as `StandeeVisual.Update` already does), and the enemy figures drawn by `BattleArenaV3View`. Do not attach it to the sprite-sheet animated standees (`StandeeAnimPlayer`) unless the sheet is a single frame: the sheet swaps sprites every frame and the warp would fight it.
