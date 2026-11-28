# Figure rollout: standee -> T-pose -> Tencent mesh -> Mixamo rig -> Unity (CC13, 2026-11-14)

Owner direction: ALL art moves to 3D with in-game animation; UX works non-stop on T-poses for every avatar.
Pipeline per figure: (1) UX T-pose image from Assets/Resources/UI/Standees/Figures3D/<id>.png  ->  (2) AN Tencent 3D (1 credit, 5 credits per account)  ->  (3) AN Mixamo rig (mesh 15k triangles, No Fingers (25), symmetry on, FBX Binary T-pose With Skin)  ->  (4) CU import + BuildRiggedFiguresBatch  ->  (5) FR registers facing (figure_facing.json).
Rules that came out of real runs: T-pose image = same character, empty hands, NO capes/long cloth hanging from arms, short skirt or legs visible; 4k-triangle meshes can fail Mixamo, 15k worked; groin marker higher on robed figures.

## Done in game (10): archer_elf, cleric, cyclops, novice_knight, ogre, undead_pirate, warrior, undead_soldier, goblin_caster, tribal_warrior
## In progress (3): forest, fox, bunny  (T-poses done, AN-88)

## Batch 1 (UX-B1): barbarian, berserker, conquistador, headhunter, persian_assassin, persian_immortal, screaming_knight, pirate_captain
## Batch 2 (UX-B2): glowing_sword_warrior, dragon_helm_warrior, corrupted_warrior, cursed_soldier, cult_devotee, butcher, zombified_captain, protector
## Batch 3 (UX-B3): witch, dark_elf_witch, frost_enchantress, crimson_sorceress, necromancer, goblin_shaman, goblin_witch, shaman
## Batch 4 (UX-B4): elf_wanderer, elven_high_lord, druid, hooded_rogue, fire_mage, arcanemage, wood_wizard, owl_keeper
## Batch 5 (UX-B5): princess, persian_princess, castle_lady, ladyinlake, leah, pandora, succubus, medusa
## Batch 6 (UX-B6, non-humanoid or hard, decide per figure after batches 1-5): minotaur, werewolf, centaur, titan_axe, titan_chief, wolf_king, dragon_tamer, dragon_rider, haroth, reign, elfangel, archangel, drain, butterflyqueen
## Not rigged by design (dragons, worms, golems, beasts; keep 2D standee/art): abyssal_horror, ancient_dragon, archer_dragon, dragon, dragonling, dragonqueen, fire_golem, fire_worm, giant_worms, griffin, iron_dragon, mountain_harpy, phoenix, sea_serpent, snake_archer, guardian; plus every *_premium variant reuses its base figure.

Bottleneck: Tencent credits (5 per account). 1 figure = 1 credit. Owner signs in to the next account when AN asks. Ask AN to report when credits refresh.

## CORRECTION (owner, 2026-11-14): a stockpile already exists, use it first
- 85 Tencent source GLBs already exist (Assets/Baked3DSource/Figures/<id>.glb). C:\Users\zihan\.codex\MIXAMO_PACKAGES_2026-11-03\classification.csv rates 70 as HUMANOID: 19 with pose OK (packages ready), 51 with pose FIX (packages in _TRY_FIX). Tencent credits refresh daily, so Tencent is not the bottleneck.
- Mixamo is free. Immediate Mixamo queue (pose OK, packages ready, NO new T-pose needed): berserker, conquistador, corrupted_warrior, dragon_helm_warrior, goblin_shaman, goblin_witch, headhunter, screaming_knight, zombified_captain; try also minotaur, guardian, fire_golem (borderline humanoid). Fallback if Mixamo rejects the 4k mesh: rebuild at 15k from the source GLB.
- Pose-FIX figures (45) need a fresh T-pose image (UX) -> Tencent -> Mixamo; try_first: dark_elf_witch, frost_enchantress, princess, witch.
- UX batch 1 is therefore the pose-FIX list, not the OK list.

## STATUS 2026-11-14 evening (CC13)
Rigged and committed in game (18): archer_elf, cleric, cyclops, novice_knight, ogre, undead_pirate(pilot), warrior, undead_soldier, goblin_caster, tribal_warrior, forest, fox, bunny, persian_assassin, persian_immortal, pirate_captain, werewolf, titan_axe, titan_chief.
Rigged, staged for CU import (ROOM_BRIEFS/rigged_import_2026-11-14e): reign, haroth, dragon_tamer, dragon_rider.
T-pose images ready in AN_IN/AN89 (40) not yet rigged: butcher, cursed_soldier, cult_devotee, glowing_sword_warrior, protector, arcanemage, crimson_sorceress, necromancer, druid, elf_wanderer, elven_high_lord, fire_mage, hooded_rogue, witch, dark_elf_witch, frost_enchantress, princess, persian_princess, castle_lady, leah, pandora, shaman, wood_wizard, owl_keeper, ladyinlake, succubus, eastern_sorcerer, forest_fairy, elfangel, archangel (+ batch 6 monsters pending from UX: minotaur, wolf_king, guardian, fire_golem, butterflyqueen, drain, dragonqueen, medusa).
Stockpile (4k, non-T-pose) route abandoned: berserker and conquistador rejected by Mixamo.
Recipe that works: T-pose image -> Tencent 500k mesh -> 15k one-piece manifold package -> Mixamo No Fingers (25), symmetry on -> FBX Binary T-pose With Skin + 1024 texture.

## STATUS (CC13, late 2026-11-14): UX T-POSE LINE COMPLETE
All 58 biped T-poses are in C:\Users\zihan\.codex\AN_IN\AN89. Non-bipeds (dragons, worms, griffin, phoenix, harpy, serpent, abyssal horror, centaur, snake_archer) use creature motion (FR-435). AN works the remaining unrigged T-poses; monsters first (minotaur, wolf_king, guardian, fire_golem, medusa, dragonqueen, drain, butterflyqueen). UX must draw NOTHING else (no logos, no key art, no icons).
