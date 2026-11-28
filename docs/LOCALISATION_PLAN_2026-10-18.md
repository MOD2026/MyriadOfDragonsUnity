# Localisation plan (CR, 2026-10-18, CR-250)

## How strings are stored today
Every player-facing string is a literal in C# (procedural uGUI, no prefabs, no string tables). Roughly (quoted English literals of 4+ characters, comments excluded, a rough upper bound):

| Area | Literals |
|---|---|
| Assets/Scripts/UI | ~4,980 (Settings alone ~160) |
| Assets/Scripts/Frontier (Cc10 screens, copy tables) | ~990 |
| Assets/Scripts/Story (+ story_chapters.json, tutorial_steps.json) | ~410 |
| Assets/Scripts/Empire | ~190 |
| Battle + Cards | ~90 |
| Economy + Season | ~15 |
| card_data.json (card names, 16 KB) and spell names | in data files |

Copy that is already centralised and cheapest to move first: `HowItWorksCopy`, `TacticalPuzzleCopy`, `EmpireBuildingDetailCopy`, `CollectionPlayerCopy`, `Cc10Copy`, `HomeCopy`.

## The system (built: `Assets/Scripts/UI/StringTable.cs`)
- `StringTable.T(id, englishFallback)`: lookup in the current language, then the English table, then the call site's own English text, then the id. An untranslated string is never blank.
- One JSON file per language: `Resources/Localization/<code>.json` (`{"entries":[{"k":"id","v":"text"}]}`). `en.json` exists with the Settings proof strings. Codes follow `PlayerSettingsCatalog.SupportedLanguages` (en, es, fr, de, ja, zh-CN, ko, pt-BR).
- Choice: `StringTable.Pick(saved, device)` = saved preference if a table exists, else device language (`Application.systemLanguage`) if a table exists, else English. The preference is `PlayerProfile.preferredLanguageCode` (already exists and is saved); first run uses the device language.
- Settings: the six language chips are buttons; a chip selects its language only when its table ships (inert today, English only).
- Tests: `StringTableTests` (fallback chain, language pick). Plain code, no MonoBehaviour.

## Still to design before translation
1. Ids: `area.screen.element` (e.g. `settings.section.audio`). Strings with numbers use format tokens (`{0}`), never concatenation; plurals need a rule per language.
2. Data files: card names/descriptions, spell names, story and tutorial text move to per-language data files keyed by card id / chapter id.
3. Fonts: the game uses Cinzel (Latin only). Japanese, Korean and Chinese need a fallback font per language (the legacy `Text` component takes one font: add a per-language font table in `StringTable` and swap `Text.font` through the shared label helpers `Guild3D.Label`, `UISharedFoundation.CreateText`). Needs the owner to approve font licences.
4. Numbers and dates: use `CultureInfo` of the chosen language through one helper (`WalletFormat.Number` already centralises numbers; dates and timers like "2h 30m" need unit strings per language).
5. Text expansion: every window must tolerate +40 % (German, French). Most labels already use best-fit with a 14-18 px minimum; add a layout test that renders each screen with every string padded +40 % and fails on overlap (the capture LayerCheck already reports overlaps and out-of-plate text).
6. RTL: not planned; the language list has none.
7. Untranslatable art: baked text in painted panels (backdrops with words) must be listed per screen; those need per-language art.

## Order of work
1. Settings (proof, done: section titles + "More languages soon").
2. The six central copy classes above, then Home, Shop, Collection, Battle HUD.
3. Frontier screens, Story, Tutorial.
4. Data files (cards, spells, story).
5. Fonts and pseudo-localisation test (+40 %).
Size: build the system S (done), externalise all strings L, fonts M, data files M, layout test M.

## Language list
Waiting for BS-76 (not received). Do not translate anything yet.
