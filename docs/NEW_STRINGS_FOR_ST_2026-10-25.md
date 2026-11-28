# New and hard-coded English UI strings since 2026-10-24 (MT-153, 2026-10-25)

Scope: integration `git diff bcd42a05f..HEAD` on `Assets/Scripts` (132 commits since 2026-10-24 00:00: WH-241 to WH-256, CR-445/454/455, MT-143/149/151, MS-62 and others), the 240 keys that `en.json` gained in the same range, and a read of the 16 non-English tables (`ms id th vi zh-Hans ja ko de fr es-419 it pt-BR ru tr pl nl`). Nothing translated, no code edited. Method: every `StringTable.T/F("key", ...)` call on an added line was looked up in `en.json` and in each table (missing = key absent; holds English = identical to the English text); every added string literal near a text-drawing call (`Label`, `.text =`, `Txt`, `Field`, `CreateText`) was read by hand.

Ready batch for ST: `docs/ST_BATCH_NEW_2026-10-25.txt` (keys, English, context, placeholders).

## A. New keys used in code that are NOT in en.json at all (so all 16 tables lack them)

| Key | English | Where shown | Languages missing |
|---|---|---|---|
| `settings.version` | `Version {0}` ({0} = the app version) | Settings > Audio section, the line under the toggles (`SettingsPresenter.cs:460`, `VersionLine`; WH-251) | all 16 |
| `dailyloginquestspresenter_kit.daily_login` | `DAILY LOGIN` | Header of the Daily Login kit screen (`DailyLoginQuestsPresenter.Kit.cs`, WH-251). Same words as the existing `dailyloginquestspresenter.daily_login`: WH can point the call at the existing key instead of a new one. | all 16 |
| `dailyloginquestspresenter_kit.daily_quests` | `DAILY QUESTS` | Header of the Daily Quests kit panel (same file). Same words as the existing `dailyloginquestspresenter.daily_quests` (translated in all 16): WH can reuse that key. | all 16 |

At runtime a missing key reads in English (`StringTable.T` falls back to the English default), so these three show English in every language today.

## B. Still hard-coded English (no key at all, never translatable)

| Proposed key | English | Where shown | Languages missing |
|---|---|---|---|
| `battlepasspresenter_kit3d.tier_n` | `TIER {0}` (1 to n) | Battle Pass tier column headers (`BattlePassPresenter.Kit3D.cs:90`, `TierIndex`) | all 16 |
| `dailyloginquestspresenter_kit.quest_n` | `Quest {0}` | Row title when no quest copy exists (`DailyLoginQuestsPresenter.Kit.cs:352`, `QuestCopy`) | all 16 |
| `dailyloginquestspresenter_kit.quest_reward_line` | `{0} Gold · {1} Materials · {2} Stamina` | Quest row subtitle in the kit (`DailyLoginQuestsPresenter.Kit.cs:375`, `QuestSubtitle`) | all 16 |
| `dailyloginquestspresenter.reward_gold` | `{0} Gold` | Login day chip reward text (`DailyLoginQuestsPresenter.Popup.cs:128`, `LoginDayShort`, the live Daily Login screen) | all 16 |
| `dailyloginquestspresenter.reward_materials` | `{0} Materials` | same (`:129`) | all 16 |
| `dailyloginquestspresenter.reward_stamina` | `{0} Stamina` | same (`:130`) | all 16 |
| `dailyloginquestspresenter.reward_xp` | `{0} XP` | same (`:131`, the day-5 style chip) | all 16 |
| `dailyloginquestspresenter.quest_xp` | `XP {0}` | Quest row reward chip (`DailyLoginQuestsPresenter.Popup.cs:115`, `RewardXp_n`) | all 16 |

The last five are older than 2026-10-24 (the popup layout predates it) but sit on the live Daily Login screen, so they are included. `Gold`, `Materials`, `Stamina` already exist as separate keys elsewhere (currency names); the new keys need the amount in a sentence order ST can choose.

Not hard-coded English (checked): `Chest: 300 Gold - 200 Materials - 10 Stamina`, `DAILY LOGIN REWARDS`, `Log in each day to claim rewards`, `COST SPREAD`, `GUILD DEVELOPMENT`, `MAX`, `Chat language`, `DELETE ACCOUNT`, `In-Game Notifications`, `Equip a spell.`, `SPELL LIBRARY`, `BATTLE DECK {0}`, `DECK BONUSES`, `SPELL LOADOUT`, `Single Sigil does not advance High-Draw pity.`: all keys exist in `en.json` and all 16 tables, none holds English (MT-151 added the pity note).

## C. Keys that hold the English text in some languages (ST to confirm they are intended)

| Key | English | Holds English in | Likely reason |
|---|---|---|---|
| `battlepasspresenter_kit3d.battle_pass` | `BATTLE PASS` | ms, nl | loanword in both languages; ST to confirm |
| `homepagepresenter.guild` | `GUILD` | ms, id | loanword in both languages; ST to confirm |

## D. Game-content keys new in `en.json` since the base (240 keys, 239 without translations)

`card.` 85, `spell.` 72, `building.` 22, `story.` 22, `puzzle.` 12, `tutorial.` 10, `expedition.` 6, `skilltag.` 6, `class.` 4, plus the pity note (done in MT-151). They are game content (names, descriptions, story lines) routed through the content catalog; the language tables may lack them by design and the text then reads in English. They are the content-string translation job handed to the MS room (MT-121 export), so they are NOT in the ST batch below. No existing `en.json` value changed in the range.

## E. Checked and not found

"Select a card", the evolution rows and the tag text named in the request were looked for: they are older than 2026-10-24 (the "Select a card" literal comes from MS-44) and no string was added to `CollectionPresenter*.cs` in the range. If the rooms say a specific string is new, name the key and I will check it.

## Totals

- New or hard-coded UI strings needing ST: 3 keys (section A) + 8 strings (section B) = 11 lines, all 16 languages.
- English-held keys for ST to confirm: 2 (section C).
- Content keys (separate job): 239.
