# CR-524 step 1: figure classes for the skeletal pilot (2026-11-03)

Written by reading `card_data.json` (85 cards), `Assets/Baked3DSource/Figures/*.glb` (82 files, triangle counts read from the GLB index accessors) and the baked prefabs. Nothing was seen on screen: the class is a judgement from the card name and the figure's bounding box, so AN must confirm each REVIEW row, and may move a HUMANOID row, before the Mixamo upload.

Rule: HUMANOID = an upright biped with two arms and two legs that Mixamo auto-rig can fit (wings, capes, staffs and weapons are extra and do not change the class). NOT = a dragon, worm, serpent, griffin or quadruped: it has no Mixamo humanoid skeleton and keeps the Phase-1 code motion. REVIEW = anatomy the name does not settle (snake body, bird legs, wolf head, rider on a mount, tentacles).

**Counts: 64 HUMANOID (of which 3 have no figure yet: screaming_knight, witch, zombified_captain), 12 REVIEW, 9 NOT; 85 cards.**

Every baked figure is a static mesh capped at 4,000 triangles (min 2,292, mean about 3,920); none has a skin. The prefab path is `Assets/Resources/Baked3D/Figures/<id>.prefab`.

| class | card id | name | prefab | triangles |
|---|---|---|---|---|
| HUMANOID | arcanemage | Arcane mage | Assets/Resources/Baked3D/Figures/arcanemage.prefab | 4000 |
| HUMANOID | archangel | Archangel | Assets/Resources/Baked3D/Figures/archangel.prefab | 3998 |
| HUMANOID | archer_elf | Elf archer | Assets/Resources/Baked3D/Figures/archer_elf.prefab | 4000 |
| HUMANOID | barbarian | Barbarian | Assets/Resources/Baked3D/Figures/barbarian.prefab | 4000 |
| HUMANOID | berserker | Berserker | Assets/Resources/Baked3D/Figures/berserker.prefab | 3998 |
| HUMANOID | bunny | Moon bunny keeper | Assets/Resources/Baked3D/Figures/bunny.prefab | 3998 |
| HUMANOID | butcher | Butcher | Assets/Resources/Baked3D/Figures/butcher.prefab | 3584 |
| HUMANOID | butterflyqueen | Butterfly queen | Assets/Resources/Baked3D/Figures/butterflyqueen.prefab | 4000 |
| HUMANOID | castle_lady | Castle Lady | Assets/Resources/Baked3D/Figures/castle_lady.prefab | 3998 |
| HUMANOID | cleric | Cleric | Assets/Resources/Baked3D/Figures/cleric.prefab | 4000 |
| HUMANOID | conquistador | Conquistador | Assets/Resources/Baked3D/Figures/conquistador.prefab | 3542 |
| HUMANOID | corrupted_warrior | Corrupted Warrior | Assets/Resources/Baked3D/Figures/corrupted_warrior.prefab | 3998 |
| HUMANOID | crimson_sorceress | Crimson Sorceress | Assets/Resources/Baked3D/Figures/crimson_sorceress.prefab | 4000 |
| HUMANOID | cult_devotee | Cult Devotee | Assets/Resources/Baked3D/Figures/cult_devotee.prefab | 3998 |
| HUMANOID | cursed_soldier | Cursed Soldier | Assets/Resources/Baked3D/Figures/cursed_soldier.prefab | 3900 |
| HUMANOID | cyclops | Marsh cyclops | Assets/Resources/Baked3D/Figures/cyclops.prefab | 4000 |
| HUMANOID | dark_elf_witch | Dark Elf Witch | Assets/Resources/Baked3D/Figures/dark_elf_witch.prefab | 4000 |
| HUMANOID | dragon_helm_warrior | Dragon-Helm Warrior | Assets/Resources/Baked3D/Figures/dragon_helm_warrior.prefab | 4000 |
| HUMANOID | dragon_tamer | Dragon tamer | Assets/Resources/Baked3D/Figures/dragon_tamer.prefab | 3998 |
| HUMANOID | druid | Druid | Assets/Resources/Baked3D/Figures/druid.prefab | 4000 |
| HUMANOID | eastern_sorcerer | Eastern Sorcerer | Assets/Resources/Baked3D/Figures/eastern_sorcerer.prefab | 3086 |
| HUMANOID | elf_wanderer | Elf Wanderer | Assets/Resources/Baked3D/Figures/elf_wanderer.prefab | 3998 |
| HUMANOID | elfangel | Elf angel | Assets/Resources/Baked3D/Figures/elfangel.prefab | 3998 |
| HUMANOID | elven_high_lord | Elven High Lord | Assets/Resources/Baked3D/Figures/elven_high_lord.prefab | 4000 |
| HUMANOID | fire_golem | Fire Golem | Assets/Resources/Baked3D/Figures/fire_golem.prefab | 3998 |
| HUMANOID | fire_mage | Fire Mage | Assets/Resources/Baked3D/Figures/fire_mage.prefab | 4000 |
| HUMANOID | forest | Forest keeper | Assets/Resources/Baked3D/Figures/forest.prefab | 4000 |
| HUMANOID | forest_fairy | Forest Fairy | Assets/Resources/Baked3D/Figures/forest_fairy.prefab | 3998 |
| HUMANOID | fox | Fox charmer | Assets/Resources/Baked3D/Figures/fox.prefab | 4000 |
| HUMANOID | frost_enchantress | Frost enchantress | Assets/Resources/Baked3D/Figures/frost_enchantress.prefab | 3998 |
| HUMANOID | glowing_sword_warrior | Warrior of the Glowing Sword | Assets/Resources/Baked3D/Figures/glowing_sword_warrior.prefab | 4000 |
| HUMANOID | goblin_caster | Goblin Caster | Assets/Resources/Baked3D/Figures/goblin_caster.prefab | 3998 |
| HUMANOID | goblin_shaman | Goblin shaman | Assets/Resources/Baked3D/Figures/goblin_shaman.prefab | 3996 |
| HUMANOID | goblin_witch | Goblin Witch | Assets/Resources/Baked3D/Figures/goblin_witch.prefab | 4000 |
| HUMANOID | guardian | Guardian | Assets/Resources/Baked3D/Figures/guardian.prefab | 4000 |
| HUMANOID | haroth | Haroth | Assets/Resources/Baked3D/Figures/haroth.prefab | 3999 |
| HUMANOID | headhunter | Headhunter | Assets/Resources/Baked3D/Figures/headhunter.prefab | 3999 |
| HUMANOID | hooded_rogue | Hooded Rogue | Assets/Resources/Baked3D/Figures/hooded_rogue.prefab | 2292 |
| HUMANOID | ladyinlake | Lady in the lake | Assets/Resources/Baked3D/Figures/ladyinlake.prefab | 4000 |
| HUMANOID | leah | Leah the dragon slayer | Assets/Resources/Baked3D/Figures/leah.prefab | 3998 |
| HUMANOID | minotaur | Minotaur | Assets/Resources/Baked3D/Figures/minotaur.prefab | 3996 |
| HUMANOID | necromancer | Necromancer | Assets/Resources/Baked3D/Figures/necromancer.prefab | 4000 |
| HUMANOID | novice_knight | Novice Knight | Assets/Resources/Baked3D/Figures/novice_knight.prefab | 2556 |
| HUMANOID | ogre | Ogre | Assets/Resources/Baked3D/Figures/ogre.prefab | 3998 |
| HUMANOID | owl_keeper | Owl Keeper | Assets/Resources/Baked3D/Figures/owl_keeper.prefab | 4000 |
| HUMANOID | pandora | Pandora | Assets/Resources/Baked3D/Figures/pandora.prefab | 4000 |
| HUMANOID | persian_assassin | Persian assassin | Assets/Resources/Baked3D/Figures/persian_assassin.prefab | 3998 |
| HUMANOID | persian_immortal | Persian immortal | Assets/Resources/Baked3D/Figures/persian_immortal.prefab | 4000 |
| HUMANOID | persian_princess | Persian Princess | Assets/Resources/Baked3D/Figures/persian_princess.prefab | 3364 |
| HUMANOID | pirate_captain | Pirate Captain | Assets/Resources/Baked3D/Figures/pirate_captain.prefab | 4000 |
| HUMANOID | princess | Princess | Assets/Resources/Baked3D/Figures/princess.prefab | 3998 |
| HUMANOID | reign | Twin blade reign | Assets/Resources/Baked3D/Figures/reign.prefab | 4000 |
| HUMANOID | screaming_knight | Screaming Knight | (none: 2D standee only) | - |
| HUMANOID | shaman | Shaman | Assets/Resources/Baked3D/Figures/shaman.prefab | 4000 |
| HUMANOID | succubus | Succubus | Assets/Resources/Baked3D/Figures/succubus.prefab | 3974 |
| HUMANOID | titan_axe | Titan | Assets/Resources/Baked3D/Figures/titan_axe.prefab | 4000 |
| HUMANOID | titan_chief | Titan Chief | Assets/Resources/Baked3D/Figures/titan_chief.prefab | 4000 |
| HUMANOID | tribal_warrior | Tribal Warrior | Assets/Resources/Baked3D/Figures/tribal_warrior.prefab | 4000 |
| HUMANOID | undead_pirate | Undead Pirate | Assets/Resources/Baked3D/Figures/undead_pirate.prefab | 4000 |
| HUMANOID | undead_soldier | Undead Soldier | Assets/Resources/Baked3D/Figures/undead_soldier.prefab | 4000 |
| HUMANOID | warrior | Spartan warrior | Assets/Resources/Baked3D/Figures/warrior.prefab | 3998 |
| HUMANOID | witch | Witch | (none: 2D standee only) | - |
| HUMANOID | wood_wizard | Wood Wizard | Assets/Resources/Baked3D/Figures/wood_wizard.prefab | 3944 |
| HUMANOID | zombified_captain | Zombified Captain | (none: 2D standee only) | - |
| NOT | ancient_dragon | Ancient Dragon | Assets/Resources/Baked3D/Figures/ancient_dragon.prefab | 4000 |
| NOT | centaur | Centaur | Assets/Resources/Baked3D/Figures/centaur.prefab | 4000 |
| NOT | dragon | Dragon | Assets/Resources/Baked3D/Figures/dragon.prefab | 4000 |
| NOT | dragonling | Dragonling | Assets/Resources/Baked3D/Figures/dragonling.prefab | 4000 |
| NOT | fire_worm | Fire Worm | Assets/Resources/Baked3D/Figures/fire_worm.prefab | 3900 |
| NOT | giant_worms | Giant Worms | Assets/Resources/Baked3D/Figures/giant_worms.prefab | 4000 |
| NOT | griffin | Griffin | Assets/Resources/Baked3D/Figures/griffin.prefab | 3998 |
| NOT | iron_dragon | Iron Dragon | Assets/Resources/Baked3D/Figures/iron_dragon.prefab | 3997 |
| NOT | sea_serpent | Sea serpent | Assets/Resources/Baked3D/Figures/sea_serpent.prefab | 3999 |
| REVIEW | abyssal_horror | Abyssal Horror | Assets/Resources/Baked3D/Figures/abyssal_horror.prefab | 3790 |
| REVIEW | archer_dragon | Dragon watch archer | Assets/Resources/Baked3D/Figures/archer_dragon.prefab | 3998 |
| REVIEW | dragon_rider | Dragon rider | Assets/Resources/Baked3D/Figures/dragon_rider.prefab | 4000 |
| REVIEW | dragonqueen | Dragon queen | Assets/Resources/Baked3D/Figures/dragonqueen.prefab | 4000 |
| REVIEW | drain | Life drainer | Assets/Resources/Baked3D/Figures/drain.prefab | 4000 |
| REVIEW | medusa | Medusa | Assets/Resources/Baked3D/Figures/medusa.prefab | 3998 |
| REVIEW | mountain_harpy | Mountain Harpy | Assets/Resources/Baked3D/Figures/mountain_harpy.prefab | 3898 |
| REVIEW | phoenix | Phoenix binder | Assets/Resources/Baked3D/Figures/phoenix.prefab | 3998 |
| REVIEW | protector | Protector | Assets/Resources/Baked3D/Figures/protector.prefab | 4000 |
| REVIEW | snake_archer | Snake Archer | Assets/Resources/Baked3D/Figures/snake_archer.prefab | 3708 |
| REVIEW | werewolf | Werewolf | Assets/Resources/Baked3D/Figures/werewolf.prefab | 3914 |
| REVIEW | wolf_king | Wolf King | Assets/Resources/Baked3D/Figures/wolf_king.prefab | 3996 |
