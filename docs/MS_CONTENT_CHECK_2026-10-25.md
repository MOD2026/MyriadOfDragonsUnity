# ms content check and per-language state (MT-162, 2026-10-25)

Read-only. `ms.json` was not changed and `--update` was not used. Source: `docs/ST_BATCH_CONTENT_01..03.txt` (ms-69 worktree, 239 keys in total, equal to the 239 content keys in `en.json`; their English equals `en.json` for every key). Tool used for the checks: `tools/merge_st_content.py` helpers.

## 1. The 14 content keys missing from ms.json

`zh-Hans` lacks exactly the same 14. All 14 are in batch 02. Batch file for ST: `docs/ST_BATCH_CONTENT_MS_MISSING.txt`.

| Key | English |
|---|---|
| `building.castle.effect` | Progression and capacity milestones |
| `building.barracks.effect` | Recruits soldiers and supports deck and resource capacity |
| `building.storage.effect` | Stores Gold and Materials; production pauses at capacity |
| `building.traininggrounds.effect` | Supports soldier and card upgrades through Collection and Evolution |
| `building.quarry.effect` | Produces Materials passively |
| `building.gate.effect` | Supports world-map defence and protected loot |
| `building.academy.effect` | Supports research, codex, and recipes |
| `building.embassy.effect` | Supports construction help for projects |
| `building.treeofknowledge.effect` | Supports card Evolution and progression |
| `building.prison.effect` | Supports captive and sacrifice records |
| `building.guildhall.effect` | Guild entry point |
| `expedition.exp-1.desc` | Repeatable Empire Expedition — rewards are shown in expedition details. |
| `expedition.exp-2.desc` | Repeatable Empire Expedition — rewards are shown in expedition details. |
| `expedition.exp-3.desc` | Repeatable Empire Expedition — rewards are shown in expedition details. |

## 2. The existing 225 ms values against the English

Checks: left in English, `{0}`-style placeholders, numbers, the CC13 glossary (Gold=Emas, Stamina=Stamina, Materials=Bahan, XP=XP, Gems=Permata, Battle Pass=BATTLE PASS, Guild=GUILD) wherever the English holds a glossary word, empty values, text that is more than 150 percent of the English length, and mostly-English sentences. **Result: no placeholder, number, glossary-term or empty-value problem; no sentence left in English.** 19 values were flagged, all of one of two harmless kinds:

| Key | English | Current ms | Problem | Assessment |
|---|---|---|---|---|
| `card.medusa.name` | Medusa | Medusa | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.minotaur.name` | Minotaur | Minotaur | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.pandora.name` | Pandora | Pandora | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.archangel.name` | Archangel | Malaikat Agung | much longer than English (14 vs 9 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `card.haroth.name` | Haroth | Haroth | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.berserker.name` | Berserker | Berserker | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.griffin.name` | Griffin | Griffin | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.druid.name` | Druid | Druid | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.centaur.name` | Centaur | Centaur | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.ogre.name` | Ogre | Ogre | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.barbarian.name` | Barbarian | Barbarian | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.titan_axe.name` | Titan | Titan | left in English (value equals the English) | proper name kept as in English (Medusa, Minotaur, Pandora and similar are the same in Malay): ASK ST to confirm |
| `card.owl_keeper.name` | Owl Keeper | Penjaga Burung Hantu | much longer than English (20 vs 10 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `card.butcher.name` | Butcher | Penyembelih | much longer than English (11 vs 7 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `card.werewolf.name` | Werewolf | Manusia Serigala | much longer than English (16 vs 8 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `spell.war_cry.name` | War Cry | Laungan Perang | much longer than English (14 vs 7 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `spell.renewal.name` | Renewal | Pembaharuan | much longer than English (11 vs 7 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `spell.sun_lance.name` | Sun Lance | Lembing Matahari | much longer than English (16 vs 9 chars) | length flag only: a short name whose Malay word is longer; not a defect |
| `spell.windstep.name` | Windstep | Langkah Angin | much longer than English (13 vs 8 chars) | length flag only: a short name whose Malay word is longer; not a defect |

So: 11 card names are identical to English (`Medusa`, `Minotaur`, `Pandora`, `Haroth`, `Berserker`, `Griffin`, `Druid`, `Centaur`, `Ogre`, `Barbarian`, `Titan`); ST should confirm they are meant to stay (`Barbarian` and `Griffin` may have a Malay form). The other 8 flags are the length check on one- or two-word names (`Malaikat Agung`, `Laungan Perang` and so on) and need no change.

## 3. Which languages already hold any of the 239 content keys

| Language | Of 239 content keys already in its table | Missing | Same text as English |
|---|---:|---:|---:|
| ms | 225 | 14 | 11 |
| id | 0 | 239 | 0 |
| th | 0 | 239 | 0 |
| vi | 0 | 239 | 0 |
| zh-Hans | 225 | 14 | 0 |
| ja | 0 | 239 | 0 |
| ko | 0 | 239 | 0 |
| de | 0 | 239 | 0 |
| fr | 0 | 239 | 0 |
| es-419 | 0 | 239 | 0 |
| it | 0 | 239 | 0 |
| pt-BR | 0 | 239 | 0 |
| ru | 0 | 239 | 0 |
| tr | 0 | 239 | 0 |
| pl | 0 | 239 | 0 |
| nl | 0 | 239 | 0 |

**Real work per language:** `ms` and `zh-Hans` need 14 keys each (the building effects and expedition descriptions above). The other 14 languages (`id th vi ja ko de fr es-419 it pt-BR ru tr pl nl`) hold none of the 239 and need all 239 (98 + 98 + 43 across batches 01, 02, 03, with the 14 above in batch 02). `zh-Hans` was not part of this check beyond the counts: its 225 values were not read.
