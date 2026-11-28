# CR-431: fake-parallax audit (standing order "NO FAKE PARALLAX", commit 20a8217a6)

Rule: no screen slides, drifts, sways or scales flat 2D layers, or a full-screen 2D picture, to imitate depth or camera motion.
Method: source grep over `Assets/Scripts` (parallax, drift, sway, Sin/Time driven `anchoredPosition` / `localScale`, `Update` / coroutine movers, mouse / gyro reads) and reading every hit. This is a code audit, NOT a runtime audit: a mover built some other way (a shader scroll, an animator, a video) would not show up in the grep. Frames were not captured (see "Not done").

| Screen | What moves | File:line | Fix | Status |
|---|---|---|---|---|
| Story (dialogue overlay) | Full-screen backdrop picture slowly zooms over 24 s (`StoryMotion.BackdropScale` applied to `localScale`) | `Assets/Scripts/Story/StoryOverlayPresenter.cs` `TickBackdropDrift` (~139) | Static: scale stays 1 | FIXED. The per-stage fixed crop (zoom 1.00-1.12 + pan, `:525-531`, `BattleArenaV3View.StageView`) is a one-time static framing, not motion: kept |
| Opening / Victory cinematic | Sky layer drifts +-14 px, nearest layer +-22 px the other way, over time | `Assets/Scripts/UI/GameBootstrap.cs` `DriftCinematicLayers` (~2156), called from `RunCinematic` | Static: layers pinned to their authored position | FIXED |
| World Map | Cloud-shadow picture slides 38 px/s; two edge-fog pictures slide and bob | `Assets/Scripts/WorldMap/WorldMapRealmView.cs` `ApplyMotion` (~161) | Static at their t = 0 place. Banners keep a small sprite sway (a flag waving is object animation, not depth) | FIXED |
| Empire (living scene) | Mist and cloud blobs slide right across the scene (`EmpireDriftField`) | `Assets/Scripts/UI/EmpireAmbientLayer.cs` `Tick` (~85) | Static: `Update` of the drift fields no longer called | FIXED. The Empire's drag pan / wheel zoom moves the whole picture as one map (`EmpireLivingSceneView`): that is a scrolling map, not layers at different speeds: kept |
| Home, 3D Home (Mid / High) | Whole-camera sway over a painted backdrop (`SwayMetres`), 3D buildings against a flat picture | `Assets/Scripts/UI/EmpireWorldPilot.cs:~202-212` | CR-426 replaces the backdrop with a real 3D diorama (ground, sky dome, mountains at depth) | CR-426 (code written, not yet shown to the owner) |
| Home, sprite Home (Low tier, and any tier before CR-426 ships) | Cloud and dragon sprites slide across the sky band (`HomeAmbientLayer.Update`) | `Assets/Scripts/UI/HomeAmbientLayer.cs:53-63` | Excluded by the order (Home). **Open question for CC13: Low tier keeps the sprite Home, so this drift stays there unless it is made static too** | NOT CHANGED |
| Battle (arena backdrop, floor plate, sky) | Nothing found. Backdrop is set once per stage (`ApplyStageBackdrop`, fixed zoom / pan); plinths follow a fixed perspective trapezoid; the only `Update` is the HP bar drain | `Assets/Scripts/UI/BattleArenaV3View.cs` | none needed | no change |
| Campaign map | Nothing found. `MapBackdrop` is a static Image (`CampaignMapPresenter.cs:2354`); the path map scrolls as one piece | `CampaignMapPresenter.cs` | none needed | no change |
| Guild hall | Nothing found | `GuildHallEntryPresenter.cs` | none needed (and Guild is off in the closed test) | no change |
| Shop | Nothing found. Pulses and shine sweeps are highlights on controls, not background motion | `ShopPresenter.Kit.cs`, `ShineSweepDriver.cs` | none needed | no change |
| Loading and login | Nothing found: `LoadingSigilOverlay` cycles frames in place; `LoginModalKit` has an `Update` that I did not find moving a layer | `LoadingSigilOverlay.cs`, `LoginModalKit.cs` | none needed | no change |
| Every screen with `MotionKitDepth.Attach` (Collection, Deck builder, Daily login, Settings, Frontier) | Static vignette / haze / contact shadow overlays; `PanelTransition` slides a panel 8 px in over 0.25 s on open (a transition, not depth) | `MotionKitDepth.cs` | none | no change |

Left alone on purpose (not backgrounds): damage-number rises, figure breathing / cape sway (`FigureMotionRig`, `StandeeMotion`), banner sprites on the World Map, rain / dust / ember particles, tutorial pointer bobs.

## Tests (EditMode, `Assets/Tests/Editor/FakeParallaxTests.cs`)
One per screen that used to move: Story, World Map, Empire, Cinematic. Each steps time forward and asserts the background layer's position (and scale for Story) is unchanged. The Cinematic test is skipped (Assert.Ignore) if EditMode cannot start a cinematic with layers.
No test was written for Battle, Campaign map, Guild hall, Shop, loading and login: there is no motion code to prove static, and a source-scan test would be brittle. Say so if CC13 wants one anyway.

## Not done
- No frames. The order asks for two frames per screen taken during a move; after this change there is no background move to capture on the fixed screens, and a still frame proves nothing about motion. I did not fabricate before / after frames.
- Home is untouched apart from CR-426 (see the two Home rows).
