# P2605 - Empire Defense in-engine simulation (100 seeds per difficulty)

Core: Assets/Scripts/EmpireDefense (EmpireDefenseConfig + EmpireDefenseCore); real card stats (Attack, battle Health, Resource cost); seeds 1000-1099; player = the greedy test bot (every 0.25 s: highest-Attack affordable hand card on the lane with the fewest towers, ties most enemies then Back>Middle>Front, pad 1 before pad 0), nothing else. Enemy cards: mountain_harpy 2/3, butcher 3/5, cursed_soldier 3/5, ogre 4/10, minotaur 6/13, cyclops 6/15 (Attack/Health).


Starter deck: warrior 4/8 cost 3, novice_knight 2/5 cost 2, goblin_caster 2/5 cost 2, cleric 3/8 cost 3, archer_elf 5/10 cost 3, fox 5/10 cost 3, bunny 2/5 cost 2, forest 4/10 cost 3, tribal_warrior 3/5 cost 1, undead_soldier 1/3 cost 1

Strong deck (the ten non-retired cards of rarity <= 4 with the highest Attack, then Health): persian_assassin 7/15 cost 4, screaming_knight 7/15 cost 4, castle_lady 6/15 cost 4, crimson_sorceress 6/15 cost 4, cyclops 6/15 cost 4, dark_elf_witch 6/15 cost 4, forest_fairy 6/15 cost 4, barbarian 6/13 cost 4, centaur 6/13 cost 4, griffin 6/13 cost 4


### Reading A (spec section 1): won only when every enemy is dead or leaked; the timer ending first is a loss

| difficulty | deck | clear rate | Integrity left (mean / median / min, all runs) | Integrity left among clears (mean) | runs at or above the design target | leaks per run (normal / heavy / boss) | towers lost per run | enemies killed per run | enemies still alive at the end (mean) | timer losses | verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| D1 | starter | 0% | 20.0 / 20 / 20 | - | 0% (target >= 14) | 0.0 / 0.0 / 0.0 | 5.1 | 19.6 | 1.4 | 100 | FAIL (D1 starter >= 90%) |
| D2 | starter | 0% | 20.0 / 20 / 20 | - | 0% (target >= 10) | 0.0 / 0.0 / 0.0 | 7.2 | 22.5 | 1.6 | 100 | - |
| D3 | starter | 0% | 20.0 / 20 / 20 | - | 0% (target >= 6) | 0.0 / 0.0 / 0.0 | 9.4 | 24.2 | 2.8 | 100 | - |
| D1 | strong | 71% | 20.0 / 20 / 20 | 20.0 | 71% (target >= 14) | 0.0 / 0.0 / 0.0 | 2.0 | 20.7 | 0.3 | 29 | - |
| D2 | strong | 21% | 20.0 / 20 / 20 | 20.0 | 21% (target >= 10) | 0.0 / 0.0 / 0.0 | 3.0 | 23.2 | 0.8 | 79 | - |
| D3 | strong | 0% | 20.0 / 20 / 20 | - | 0% (target >= 6) | 0.0 / 0.0 / 0.0 | 4.6 | 24.8 | 2.2 | 100 | - |

### Reading B: reaching the 90 s timer with Integrity > 0 also wins

| difficulty | deck | clear rate | Integrity left (mean / median / min, all runs) | Integrity left among clears (mean) | runs at or above the design target | leaks per run (normal / heavy / boss) | towers lost per run | enemies killed per run | enemies still alive at the end (mean) | timer losses | verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|
| D1 | starter | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 14) | 0.0 / 0.0 / 0.0 | 5.1 | 19.6 | 1.4 | 0 | PASS (D1 starter >= 90%) |
| D2 | starter | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 10) | 0.0 / 0.0 / 0.0 | 7.2 | 22.5 | 1.6 | 0 | - |
| D3 | starter | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 6) | 0.0 / 0.0 / 0.0 | 9.4 | 24.2 | 2.8 | 0 | - |
| D1 | strong | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 14) | 0.0 / 0.0 / 0.0 | 2.0 | 20.7 | 0.3 | 0 | - |
| D2 | strong | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 10) | 0.0 / 0.0 / 0.0 | 3.0 | 23.2 | 0.8 | 0 | - |
| D3 | strong | 100% | 20.0 / 20 / 20 | 20.0 | 100% (target >= 6) | 0.0 / 0.0 / 0.0 | 4.6 | 24.8 | 2.2 | 0 | - |
