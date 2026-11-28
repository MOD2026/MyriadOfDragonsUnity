# Effects wiring audit, 2026-10-16 (CR, CR-177 step 6)
Method: every effect asset name was searched in Assets/Scripts (code triggers) and Assets/Resources/Data/SpellVfx/SpellVfxManifest.json. NOT verified at runtime: the EditMode capture harness cannot play effects (the strip player needs Application.isPlaying), so "triggered" means "the call exists on the event path", not "seen on screen". No test was run (owner order 2026-10-06).

## Battle (UI/VFX strips, Sheets/<name>_sheet_8.png + <name>_Static)
| Event | Sheet | Trigger in code | Reduced Motion |
|---|---|---|---|
| Hit (blow) | Critical_Slash, Blood_Splash | GameBootstrap clash replay (PlayEffectOrStrip ~10894-10900), CombatPresentationTimeline | PlayStripEffect returns false when ReduceMotion: the Static sprite is held (a still), so Battle effects are a held still, not nothing |
| Kill | Kill_Burst | GameBootstrap ~10393, 10410, 10543, 5734/5744 | same |
| Spell cast per spell type | SpellVfxManifest: 10 families (Heal, AvatarStrike, LaneDamage, AttackBuff, Shield, DrawMovement, MarkSilence, AreaDamage, CleanseDispel, FirestormImpact) -> Fire_Explosion, Generic_Magic_Impact, Area_Damage, Heal_Ring, Shield_Bubble, Magic_Circle, Lightning_Strike, Mark_Silence, Cleanse_Dispel, Firestorm_Impact, Draw_Movement; three-tier fallback to Generic_Magic_Impact | SpellVfxCatalog + GameBootstrap ~10595 (ImpactStrip), PlayCastWithFlight | manifest carries a reducedMotionAsset (the _Static) per spell |
| Clash | avatarstrike_bespoke_sheet, particle_heavy/medium | CombatResolutionStage / CombatPresentation(.Bindings) | gated through MotionPolicy in the stage |
| Reinforcement window | Reinforcement_Banner_Sweep | GameBootstrap 5798 / 5806 | static hold |
| Lane boost | Lane_Boost_Glow | GameBootstrap 5779 | PlayStripEffect gated (nothing) |
| Element play-in | per element strip | GameBootstrap 9868 / 9890 | static |
## Result
| Victory confetti | UI/Effects/An17 victory_confetti | GameBootstrap.ApplyResultKit (CR-177.1b/c): off in Reduced Motion, 1 s one-shot at 0.45 otherwise | none (changed this pass) |
| Reward bursts (coin / gem / material) | RewardFx FX_Burst_* | RewardEffectDriver ~55 | RewardEffectDriver reads MotionPolicy |
## Pack reveal
| Rarity 3-4 / 5 / 6-7 | An7b reveal_rare / An17 reveal_epic / reveal_legendary | RewardEffectDriver.ForReveal (An7bEffects.ForReveal) | none now |
| Rarity 1-2 | FX_Rarity stills | RewardFx layers (still ring) | still |
| RuneRing / Shaft | FX_RuneRing_Gold, FX_Shaft_Purple, Gold, Blue | RewardEffectDriver 38 | gated |
## Empire (An7b / An12)
water_shimmer, ground_fog, falling_leaves, snow, rain (overlay table, ScreenMotion switches); tap_ripple, upgrade_dust, found_item, levelup_pillar (EmpireLivingSceneView, EmpireHomeChrome); bld_scaffold_glow / bld_completion_flash (An12, building states). Changed this pass: An7bPlayer no longer shows a frozen mid-frame in Reduced Motion; it draws nothing.

## Sheets with NO trigger (not wired, and why)
- UI/VFX Ice_Explosion, Poison_Cloud, Resurrection_Glow: no spell family or game event uses ice, poison or resurrection (the manifest has 10 families, none of them). Wiring would invent an event: NOT wired. Needs a design decision or a spell that uses them.
- RewardFx FX_Confetti_160x480, FX_Sparkle_Fall_160x480, FX_Shaft_Red: no event owns them (Victory already has the AN-17 confetti; a second confetti would double up): NOT wired.
- Shadow_Explosion / Holy_Beam: referenced by name in code, family use not verified.
## Gaps
- Reduced Motion in Battle is a held still (Static sprite), not "nothing or a faint one": that still IS a frozen frame by CC13's rule. Decision needed: keep, or hide. I did not change it (Battle presentation, large surface).
- No Battle frame capture showing an effect: not possible in the EditMode harness; needs a Play-mode run (owner order forbids test runs).
