# Motion coverage audit

**Source of truth:** `docs/EMPIRE_REFERENCE_VIDEO_FINDINGS_2026-10-14.md`, Addendum 2.  
**Checkout:** `C:\Users\zihan\.codex\worktrees\fr-integration\MyriadOfDragonsUnity`  
**Method:** static source audit only; no Unity run, no visual inference. A tier is marked PRESENT only where code contains a named implementation or an explicit hook. `MISSING` means no corresponding implementation was found in the inspected presenter/view.

## Ranked coverage

| Rank | Screen / presenter or view | Ambient | Shine | Feedback | Spectacle | Existing supply / evidence |
|---:|---|---|---|---|---|---|
| 1 | Settings, `SettingsPresenter` | MISSING | MISSING | MISSING as screen-specific motion | MISSING | Uses static controls; shared `MotionPolicy` exists at `Assets/Scripts/UI/UITransitions.cs:55-64`, but no Settings tier implementation found |
| 2 | Collection, `CollectionPresenter` | MISSING | MISSING | PARTIAL: selected/controller state, no screen spectacle | MISSING | Card rarity/glow assets are assembled by `CardFaceKitV2.cs:185-196`; `InteractionStateController` is separate from tier coverage |
| 3 | Deck Builder, `DeckBuilderPresenter` | MISSING | MISSING | PARTIAL: button/selection handlers, no named sweep | MISSING | Existing card glow/rarity construction in `CardFaceKitV2.cs:185-196`; no RewardFx or dragon-strip call found |
| 4 | Shop, `ShopPresenter` / `.Kit` | MISSING | MISSING | PARTIAL: Button transitions/custom actions | MISSING | No `ShineSweep`, RewardFx or purchase spectacle call found in Shop presenter; `MotionPolicy` only supplies generic transition policy where called |
| 5 | Guild Hall / offices, `GuildHallEntryPresenter`, `GuildHallManagementPresenter` | MISSING | MISSING | PARTIAL: tappable controls | MISSING | Kit construction is static; no named ambient, shine or spectacle method found |
| 6 | Daily Login / Quests, `DailyLoginQuestsPresenter` | MISSING | MISSING | PARTIAL: claim controls | MISSING | No claim-to-wallet or RewardFx call found in presenter |
| 7 | Events / Battle Pass, `EventsPresenter`, `BattlePassPresenter` | MISSING | MISSING | PARTIAL: Button action | MISSING | No sweep, reward strip or event burst method found |
| 8 | Avatar, `AvatarPresenter` | MISSING | MISSING | PRESENT in selected/avatar state paths; `AvatarStoryCopy.Resolve` receives reduced-motion at `AvatarPresenter.cs:706` | MISSING | `StandeeMotion`/`StandeeVisual` provide character motion elsewhere (`StandeeMotion.cs:51-61`, `StandeeVisual.cs:60-70`); no Avatar spectacle call found |
| 9 | Spell Loadout, `SpellLoadoutPickerPresenter` | MISSING | MISSING | PARTIAL: orb selection/selected ring at `SpellLoadoutPickerPresenter.cs:719` | MISSING | `SL_Orb_Filled_GlowRing` is a static selected visual; no sweep/spectacle method |
| 10 | Campaign map, `CampaignMapPresenter` / `.TwoLevel` | PARTIAL: `SpotPulse` and fog/transition hooks; `CampaignMapPresenter.TwoLevel.cs:465,785` | MISSING | PRESENT: launch/status feedback and pulse; `CampaignMapPresenter.cs:2403-2452`, `2825+`, `TwoLevel.cs:465` | MISSING | `SpotPulse` exists, reduced-motion static fallback at `TwoLevel.cs:465`; no RewardFx/stage-clear burst found |
| 11 | Story, `StoryOverlayPresenter` | MISSING | MISSING | PARTIAL: choice `SpriteSwap`/selection | MISSING | Story choice buttons use SpriteSwap (`StoryOverlayPresenter.cs:202-220`); no ambient/shine/spectacle tier found |
| 12 | Home, `HomePagePresenter` / `HomeArtBoundLayout` | PARTIAL: existing home motion hooks and reduced-motion policy | PARTIAL: no named `ShineSweep` call found in presenter | PRESENT: navigation/button feedback | MISSING | Existing Home dragon strips are the appropriate supply named by Addendum 2; no direct spectacle binding found in inspected presenter |
| 13 | Empire, `EmpirePresenter`, `EmpireBuildingDetailPresenter`, `EmpireExpeditionPresenter` | MISSING | MISSING | PARTIAL: markers/building actions; no tiered effect contract | MISSING | Existing Empire art/state kits and `CombatFx.Glow` (`CombatFx.cs:19,96-98`) can supply local glow; no weather/walker/upgrade burst binding found |
| 14 | Frontier / Guild activities, `Cc10FrontierPresenter`, `Cc10FrontierBoards` | MISSING | MISSING | PARTIAL: rings/tints and action buttons | MISSING | `Cc10FrontierBoards.cs:49-86` uses `Transition.None` and custom ring tint; no tiered motion source found |
| 15 | Battle arena, `BattleArenaV3View` and Battle motion views | PARTIAL: orb/rail glow and animated lumens (`BattleArenaV3View.cs:95,218-219,348-350`) | MISSING as a package sweep | PRESENT: Battle motion plan and arena feedback (`BattleMotionPlan.cs:10,71,90-91`; `BattleArenaV3View.cs:348-350`) | PARTIAL: combat/VFX result paths, but no single victory/spectacle tier contract found | `BattleMotionPlan` and `CombatFx` are reusable; `MotionPolicy.ReduceMotion` is applied at `BattleArenaV3View.cs:387` |
| 16 | Tutorial callouts / onboarding | MISSING | MISSING | PRESENT: focus/pulse/invalid-target/result beats in `TutorialPresentationMotionAdapter.cs:181-263,408-458` | PARTIAL: result beat exists; no general found-item/level-up contract | Existing code-only supply is substantial; every path gates decorative motion with `MotionPolicy.ShouldPlayDecorativeMotion` (`TutorialPresentationMotionAdapter.cs:102-126,196-246`) |

## Tier interpretation and reduced motion

The required rule says every screen needs all four tiers plus a Reduced Motion fallback (`docs/EMPIRE_REFERENCE_VIDEO_FINDINGS_2026-10-14.md`, Addendum 2). The code does have reusable policy and effect primitives: `MotionPolicy.ReduceMotion` is read by transitions (`UITransitions.cs:55-64`), Campaign pulses (`CampaignMapPresenter.TwoLevel.cs:465`), Battle arena interpolation (`BattleArenaV3View.cs:387`), and tutorial beats (`TutorialPresentationMotionAdapter.cs:102-126`). These hooks do not, by themselves, establish the missing tier on a presenter.

## Existing reusable supplies named by the owner

| Supply | Code evidence | Audit result |
|---|---|---|
| RewardFx strips | `VfxEventGate.cs:6` defines reward-strip event keys; `SpriteStrip.cs:8-21` defines animated sheet playback | Reusable supply identified, but no broad screen binding was found in this pass |
| Home dragon strips | Home art/motion code is present, but no direct strip binding was found in the inspected screen table | Candidate supply; not claimed as currently bound to every Home/Empire tier |
| ShineSweep from MS-91 | No `ShineSweep` symbol/call was found under the inspected `Assets/Scripts` presenters/views | Missing as an implemented shared supply at this HEAD |
| `MotionPolicy.ReduceMotion` | `UITransitions.cs:55-64`; `UIInteractionStates.cs:114-199,420`; Battle/Campaign/Tutorial citations above | Existing fallback/policy hook, not a substitute for a tier implementation |

## Worst gaps

The first seven rows are fully static or lack a named tier implementation in the presenter. The most consequential missing work is ambient/shine/spectacle on Settings, Collection, Deck Builder, Shop, Guild, Quests, Events/Battle Pass, Avatar, Spell Loadout, and Story. This report does not propose fixes or promote assets; it only records existing code evidence and the reusable sources named in Addendum 2.
