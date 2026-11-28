# Video and animation inventory — 2026-11-17

| Asset group | Location | Size / count | Consumer |
|---|---|---:|---|
| Chapter 1 opening videos | `Assets/CinematicsOptional/Chapter1/Opening/` | 4 MP4, 119.14 MB | `GameBootstrap.cs` and `StoryOverlayPresenter.cs` via the Chapter 1 cinematic resource paths; optional opening, bridge, gameplay and titan-vein clips |
| Spell clips | `Assets/Resources/Video/Spells/` | 20 MP4, 8.49 MB | `GameBootstrap.cs` loads `VideoClip` entries from `Config/spell_clips.json`; `SpellClipConfig.cs` parses the table |
| Legendary clips | `Assets/Resources/Video/Spells/` | 7 of the 20 above, 5.45 MB | `GameBootstrap.cs` loads `Config/legendary_skills.json`; `LegendarySkillConfig.cs` parses explicit hero-to-clip mappings |
| Victory PNG sequence | `Assets/Resources/Cinematics/Chapter1/Victory/` | 5 PNG, 8.85 MB | Chapter 1 victory presentation assets |
| Standee animation PNGs | `Assets/_ArchiveNotInBuild/StandeeAnim/` | 8 PNG, 26.27 MB | Archived/out-of-build animation evidence; no runtime consumer found in the inventory pass |
| UI frame sprite set | `Assets/Resources/UI/Frames/` | 12 PNG, 10.73 MB | UI sprite/frame assets, not a timed video sequence |

| Tutorial animation/clip requirement | Source document | Status |
|---|---|---|
| Starter-card reveal animation | `docs/TUTORIAL_ANIMATION_FLOW_BRAINSTORM.md` | Required presentation beat; reuse the approved starter-card grant, skippable and Reduced-Motion safe |
| Formation teaching highlight / arrow motion | `docs/TUTORIAL_ANIMATION_FLOW_BRAINSTORM.md` | Required presentation beat; use existing guided Formation controls |
| Start Battle handoff animation | `docs/TUTORIAL_ANIMATION_FLOW_BRAINSTORM.md` | Required short, skippable handoff into the controlled tutorial battle |
| Result / Return-to-Empire beat | `docs/TUTORIAL_ANIMATION_FLOW_BRAINSTORM.md` | Required presentation beat; reuse authoritative result and return callbacks |
| Tutorial overlay fade/slide, text reveal, portrait transition, arrow motion | `docs/UI_Animation_Readiness.md` | Listed as planned tutorial-overlay animation coverage |
| First-session tutorial opening / cold-open | `docs/TUTORIAL_OPENING_FLASHBACK_V1.md` | Pending approved implementation seam; video or layered stills remain an explicit choice |

No additional MP4, WebM, or MOV assets were found under `Assets`. No Batch 5/6 spell clips were added.
