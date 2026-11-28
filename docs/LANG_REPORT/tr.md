# Turkish (tr) localization report

Status: **machine translated, native review pending.** Written fresh in standard Turkish. BE's earlier tr (mixed English, prefix padding) and the CU chunks are discarded (kept in `artifacts/lang_discarded/tr_cu`); the old `tr.json` was deleted before assembling.

- File: `Assets/Resources/Localization/tr.json` in `C:\Users\zihan\.codex\LANG_WORK` (built with `tools/lang_chunks.py assemble tr`; 12/12 chunks valid, 0 errors). Not yet copied into the game repo.
- Key count: **2851**; keys and order match `en.json`; placeholders (`{n}`), `\n` and empties all checked by the tool.
- Identical to English: **26 / 2851 = 0.9 %** (fonts, `Knights of Avalor`, `MYRIAD OF DRAGONS`, `Clash {0}/{1}`, `HP`, `XP`/`EXP`, `VIP`, `AVATAR`, `CO-OP`, `YYYY`, `A-Z`, bare `{0}`, `Premium x`, `Bonus +`).
- Address form: **sen** (informal second person, one form throughout; imperatives in the "sen" form: "dokun", "seç").
- Dotted/dotless I: ALL-CAPS strings were written by hand with Turkish casing (i→İ, ı→I). A scan of every uppercase word containing a plain `I` found only genuine dotless-ı words (KAPIYI, SATIN, SINIR, TAKIM, KAYIT, HAZIR, ODASI ...).
- Glossary (once, reused; follows the ru/pl/de choices where Turkish has an equivalent): Gems = Mücevher; Gold = Altın; Cache = Sandık; Pity = Şans güvencesi; Warband = Savaş Çetesi; Legion = Lejyon; Muster = Toplanma; Sigil = Mühür; Clash = Çatışma (the label `Clash {0}/{1}` kept as is, like the other languages); Realm = Diyar; Territory = Bölge; Empire = İmparatorluk; Stage = Aşama; Chapter = Bölüm; Step = Adım; Lane = Hat; Deck = Deste; Squad = Takım; Cohort = Bölük; Wardens = Muhafızlar; Guard = Muhafız; Watch = Gözcüler; Command = Komuta; High Command = Yüksek Komuta; Guild = Lonca; Gate = Kapı; Permit = İzin; Evolution = Evrim; Battle Pass = Savaş Bileti; Market Credits = Pazar Kredisi; Burn = Yak; Dust = Toz; Stamina = Dayanıklılık; Energy = Enerji; Spell = Büyü; Loadout = Büyü Seti; Missions = Misyonlar; Quests = Görevler; Avatar = Avatar; Convoy = Konvoy; Cargo = Kargo; Dispatch = Sevk; Barracks = Kışla; Tavern = Han.
- Names: person names kept (Gorn, Kaelen, Zeus, Ares, Apollo, Athena, Thessos, Aldric), plus Olympus, Boiotia, Blackrock and `Knights of Avalor`. Stage, enemy and place names are translated (Turkish suffixes added by hand, e.g. `Gökateşi Hazinesi'ni`).
- Numbers: Turkish number format for prices and thousands (`9,99 $`, `1.500`); date fields `AA` (ay) and `YYYY`; time units `g` (gün), `sa` (saat), `dk` (dakika).

## Decisions to know about

- `1931` `{0} Kurban Credit{1} gerekli` and `1785` `Kurban Credit` keep the `Credit` loanword and the `{1}` slot because the code appends `"s"` to make the English plural; Turkish has no plural after a number, so this is the only form that survives. Prefer changing the code to pass a full word.
- Spell tags are shortened for the narrow chips: `DMG` → `HSR` (hasar), `CTRL` → `KNT` (kontrol), `UTIL` → `YRD` (yardımcı), `BUFF` → `GÜÇ`, `HEAL` → `ŞİFA`.
- `ATK` is rendered `SLD` (saldırı); `HP` stays `HP`.
- Prices keep `$` after the number as is usual in Turkish (`9,99 $`).

## 10 least-sure strings (en.json index)

1. 2429 `Taban: kartlarından hiçbiri {0} yıldıza ulaşmazsa…` (en "Floor") and 2453 `TABAN YÜKSELTMESİ` (FLOOR LIFT); also next to Pity = `Şans güvencesi` (2434).
2. 2443 / 2454 `YÜKSEK ÇEKİŞ` / `Yüksek çekiliş` (HIGH PULL; the source term is unclear).
3. 2462 `ŞANS GÜVENCESİ KULLANILDI` (PITY SAVE).
4. 1762 `Bu fazla kartı yakıp bir koleksiyon makbuzu al…` ("burn", "collection receipt").
5. 2719 / 2732 `Şiddet {0}{1}` (Magnitude) and 2711 `Bekleme {0}` (Cooldown).
6. 2807 `{0} isabet` and 2808 `Geçmek için {0} isabet gerekli…` (relay mini-game, wording guessed).
7. 2556 `,000 MÜCEVHER` (fragment joined to a number by the code).
8. 2025 / 2062 `DAMAR RÖLESİ` (Vein Relay).
9. 2712 `KNT` and 2713 `HSR` (short spell category tags; may need a native pass for the chips).
10. Story unit/place names built from long compounds (e.g. `Fırtınakalbi Öşür Muhafızı`, `Kül Yağmuru` for Ashfall); check against the lore. The long "X holds Y" lines (idx 166-1666) follow one pattern: `{X}, {Y}'ni tutuyor. …`; vowel-harmony suffixes were added by hand and deserve a native spot-check.
