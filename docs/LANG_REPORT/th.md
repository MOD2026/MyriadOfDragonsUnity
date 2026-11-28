# Thai (th) localization report

Status: **machine translated, native review pending.** The earlier fake `th` (English + "[ภาษาไทย]" tags, mixed language) was discarded (moved to `artifacts/lang_discarded/`).

- File: `Assets/Resources/Localization/th.json` in `C:\Users\zihan\.codex\LANG_WORK` (built with `tools/lang_chunks.py assemble th`; 12/12 chunks valid, 0 errors). Not yet copied into the game repo.
- Key count: **2851**; keys and order match `en.json`; placeholders (`{n}`), `\n` and empties all checked by the tool.
- Identical to English: **17 / 2851 = 0.6 %** (fonts, `Knights of Avalor`, `HP`, `XP`, `VIP`, `EXP`, `[WH-HANG-PROFILE]`, bare `{0}`).
- Style: compact Thai, **no ALL CAPS** (only the abbreviations `HP`, `XP`, `EXP`, `VIP`, `UTC`, `NPC`, `XXL`/`XL`/`M`/`S`/`L` stay Latin). The all-caps `MYRIAD OF DRAGONS` was set as `Myriad of Dragons`.
- Address and particles: neutral, no sentence-final `ครับ/ค่ะ` anywhere; `คุณ` only where the English addresses the player; requests use `โปรด`; commands use bare verbs.
- Terms: Gems = อัญมณี; Gold = ทอง; Cache = หีบ; Pity = การันตี; Warband = กองรบ; Legion = กองพล; Muster = ระดมพล; Sigil = ตราผนึก; Clash = คลาช; Realm = อาณาจักร; Territory = ดินแดน; Empire = จักรวรรดิ; Stage = ด่าน; Chapter = บท; Step = ขั้น; Lane = เลน; Deck = เด็ค; Squad = หน่วย; Cohort = กองร้อย; Wardens = ผู้พิทักษ์; Guard = ทหารยาม; Command = กองบัญชาการ; Guild = กิลด์; Gate = ประตู; Permit = ใบอนุญาต; Evolution = วิวัฒนาการ; Battle Pass = บัตรศึก; Market Credits = เครดิตตลาด; Burn = เผา; Stamina = พลังกาย; Energy = พลังงาน; Spell = คาถา; Loadout = ชุดคาถา; Quests = เควสต์, Missions = ภารกิจ; Ashfall = ฝนเถ้า.
- Names: story, stage, enemy and place names are translated or transliterated into Thai script (Gorn = กอร์น, Kaelen = เคเลน, Zeus = ซุส, Ares = แอรีส, Apollo = อพอลโล, Athena = เอเธนา, Olympus = โอลิมปัส, Boiotia = บอยโอเทีย, Aldric = อัลดริก); only `Knights of Avalor`, fonts and the game name stay Latin.
- Numbers and `$` prices kept as in English (`$9.99`, `1,500`). Dates are `01 เม.ย. 2025`.
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked; no drift.

## Decisions to know about

- `1931` `ต้องการสังเวย {0} Credit{1}` keeps the `{1}` slot after the Latin word `Credit` because the code appends `"s"`; Thai has no plural suffix, so this is the only form that survives. Prefer changing the code to pass a full word.
- `ATK` is rendered `โจมตี` (attack), `HP` stays `HP`.
- Thai has no word spacing; phrases are separated by spaces only where a pause is natural (clauses, labels).

## 10 least-sure strings (en.json index)

1. 2429 `ขั้นต่ำการันตี: ...` (en "Floor") and 2453 `ยกระดับขั้นต่ำ` (FLOOR LIFT).
2. 2443 / 2454 `สุ่มได้ของแรร์` (HIGH PULL; the source term is unclear).
3. 2462 `ใช้การันตีแล้ว` (PITY SAVE).
4. 1762 `เผาการ์ดส่วนเกินใบนี้เพื่อรับใบเสร็จสะสม...` ("burn", "collection receipt").
5. 2719 / 2732 `พลัง {0}{1}` (Magnitude) and 2711 `คูลดาวน์ {0}` (Cooldown).
6. 2807 `โดน {0}` and 2808 `ต้องโดน {0} เพื่อผ่าน...` (relay mini-game, wording guessed).
7. 2556 `,000 อัญมณี` (fragment joined to a number by the code).
8. 2025 / 2062 `ผลัดสายแร่` (Vein Relay).
9. 2712 `คุม` (CTRL abbreviation) and 2722 `ใช้งาน` (UTIL).
10. Story unit/place names built from compounds (e.g. `ทหารยามทศางค์หัวใจพายุ`, `ฝนเถ้า` for Ashfall); check against the lore.

## Line breaking (MT-111)

Thai has no spaces, so Unity's legacy Text breaks an over-long run wherever the line runs out, even in the middle of a word. The one sentence whose unspaced run is wider than the 760 px text box at 22 px (`loginwelcomepresenter.by_continuing_you_agree_to_our_terms`, about 792 px) now has ordinary spaces at its phrase boundaries (the way Thai text is normally phrased), so each line break lands between phrases. Tried first: U+200B zero-width spaces at every word boundary. Noto Sans Thai draws them invisibly (no box) but Unity's legacy Text does not treat U+200B as a break opportunity, so a line still broke inside a word; that approach was dropped. Only this string is changed; `LanguageEngineTests` checks that every wrapped line starts after a space.
