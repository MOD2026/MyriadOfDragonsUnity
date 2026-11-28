# Skeleton budget — 2026-10-25

## Barbarian pilot measurement

Inputs were copied from `C:\Users\zihan\Downloads` into:
`C:\Users\zihan\.codex\GLB_TOOLS\mixamo_barbarian_2026-10-25\`.

| File | Measured size | Parser result |
|---|---:|---|
| `barbarian_body_idle.fbx` | 2.915 MB | 19,950 vertices; 13,331 triangles; one mesh geometry and 28 skin clusters |
| `barbarian_hit_skin.fbx` | 2.612 MB | 19,950 vertices; 13,331 triangles; one mesh geometry and 28 skin clusters |
| `barbarian_attack_skin.fbx` | 2.576 MB | 19,950 vertices; 13,331 triangles; one mesh geometry and 28 skin clusters |
| `barbarian_death.fbx` | 0.297 MB | animation-only; no geometry/deformer nodes; 33 named bones |

The idle file is a single mesh object (`unamed`) with no second mesh/prop object detected, so it is body-only by object count; no weapon mesh is present in the parsed idle geometry. The parser reports one effective skin influence per vertex in the idle file (`max_bones_per_vertex = 1`) and zero vertices with both an arm-group and leg-group influence. This parser-level result does not reproduce or clear the reported axe-hand stretch; visual Unity deformation and FBX bind-matrix inspection remain required.

The barbarian files contain the same 33 named Mixamo bones as the pirate files (`mixamorig:Hips` through `RightToe_End`). However, the measured local rest properties are not identical: the parser found non-zero translation and pre-rotation differences across the hierarchy, including substantial hand/finger and shoulder pre-rotation deltas. Therefore the pirate idle/attack/hit/death clips are **not safe drop-in reuse** for the barbarian without retargeting and visual validation. The pirate `pirate_hit.fbx` is present at `C:\Users\zihan\.codex\GLB_TOOLS\mixamo_2026-10-24\pirate_hit.fbx`; the earlier lookup used an incorrect folder once, but the file is present in the canonical folder.

## Shipping cost

The measured four-file barbarian package is **8.401 MB per figure** (decimal MB). This is not a clean “one body + three animation-only clips” package: hit and attack still contain the full skinned geometry, so treating them as animation-only would understate cost.

| Figures | Added at 8.401 MB each | Total with current 184.6 MB base | 200 MB limit |
|---:|---:|---:|---:|
| 1 | 8.401 MB | 193.001 MB | 6.999 MB remaining |
| 5 | 42.003 MB | 226.603 MB | 26.603 MB over |
| 10 | 84.006 MB | 268.606 MB | 68.606 MB over |
| 20 | 168.012 MB | 352.612 MB | 152.612 MB over |

The current base has only **15.4 MB** of headroom. The existing Unity-side plan estimates a properly shared compressed four-clip set at about 0.2 MB total plus 0.02–0.04 MB per skinned body, while per-figure compressed clips are estimated at 0.15–0.25 MB per figure. Those are estimates, not measurements of this FBX pilot. The present pilot must not be counted as that optimized package until the files are converted to animation-only clips and remeasured.

## Existing 85-model inventory: rigging classification

This is a planning classification from the existing 85-name inventory in `GLB_TOOLS\out\card_sheets.log`, not an art-reviewed Humanoid-avatar approval. Composite mounts, non-human proportions, and opaque IDs require a per-model Unity avatar check.

### Humanoid candidates

`archangel`, `arcanemage`, `arcanemage_premium`, `archer_elf`, `archer_elf_premium`, `barbarian`, `barbarian_premium`, `berserker`, `berserker_premium`, `butcher`, `butcher_premium`, `castle_lady`, `cleric`, `cleric_premium`, `conquistador`, `conquistador_premium`, `corrupted_warrior`, `crimson_sorceress`, `cursed_soldier`, `cursed_soldier_premium`, `dark_elf_witch`, `dragon_helm_warrior`, `dragon_tamer`, `druid`, `eastern_sorcerer`, `eastern_sorcerer_premium`, `elf_wanderer`, `elfangel`, `elven_high_lord`, `fire_mage`, `frost_enchantress`, `goblin_caster`, `goblin_shaman`, `goblin_witch`, `hooded_rogue`, `hooded_rogue_premium`, `medusa`, `novice_knight`, `novice_knight_premium`, `persian_princess`, `persian_princess_premium`, `snake_archer`, `succubus`, `undead_pirate`, `wood_wizard`.

### Non-humanoid or not suitable for the shared humanoid rig without review

`abyssal_horror`, `archer_dragon`, `bunny`, `butterflyqueen`, `centaur`, `cyclops`, `dragon`, `dragonling`, `fire_golem`, `fire_worm`, `forest`, `forest_fairy`, `fox`, `giant_worms`, `giant_worms_premium`, `iron_dragon`, `iron_dragon_premium`, `minotaur`, `mountain_harpy`, `mountain_harpy_premium`, `ogre`, `werewolf`.

### Opaque or composite names requiring the source art before classification

`00e40e8b`, `0d5462e8`, `1e539e3a`, `372a6160_premium`, `4886ed7a`, `5e10c8aa`, `6124fc94`, `743cebb7`, `81333a1e_premium`, `a478a997`, `d1d7b958`, `drain`, `dragon_rider`, `forest`-adjacent composite variants, and any model whose mesh combines a rider/creature or weapon as one authored asset. These must not be assumed Humanoid from the name alone.

## Review boundary

No Unity `Assets` files were changed. No browser, generation, download, install, or animation generation was used. The four copied FBX files remain in `GLB_TOOLS` for CC13/Unity visual validation.
