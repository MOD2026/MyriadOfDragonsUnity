# Indonesian (id) localization report

Status: **machine translated, native review pending.** Real Bahasa Indonesia (not Malay). The earlier fake `id` (English + "[Indonesia]" tags) was discarded (moved to `artifacts/lang_discarded/`).

- File: `Assets/Resources/Localization/id.json` in `C:\Users\zihan\.codex\LANG_WORK` (built with `tools/lang_chunks.py assemble id`; 12/12 chunks valid, 0 errors). Not yet copied into the game repo.
- Key count: **2851**; keys and order match `en.json`; placeholders (`{n}`), `\n` and empties all checked by the tool.
- Identical to English: **47 / 2851 = 1.6 %** (fonts, `Knights of Avalor`, `MYRIAD OF DRAGONS`, `OK`, `HP`, `XP`, `EXP`, `VIP`, `GUILD`, `CLOUD`, `AUDIO`, `GLOBAL`, `AVATAR`, `PREMIUM`, `BUFF`, `DMG`, `UTIL`, `Build {0}`, `+100 Stamina`-style strings, bare `{0}`).
- Identical to `ms.json`: **7 / 2851 = 0.2 %** (limit was 60 %).
- Address form: **kamu / -mu** (informal, one form throughout). Terms: Gems = Permata; Gold = Emas; Cache = Cache; Pity = Jaminan; Warband = Laskar Perang; Legion = Legiun; Muster = Pengerahan; Sigil = Segel; Clash = Clash; Realm = Kerajaan; Territory = Wilayah; Empire = Kekaisaran; Stage = Tahap; Chapter = Bab; Step = Langkah; Lane = Jalur; Deck = Dek; Squad = Regu; Cohort = Kohort; Wardens = Penjaga; Guard = Pengawal; Command = Komando; Guild = Guild; Gate = Gerbang; Permit = Izin; Evolution = Evolusi; Battle Pass = Pas Tempur; Market Credits = Kredit Pasar; Burn = Bakar; Stamina = Stamina; Energy = Energi; Spell = Sihir; Loadout = Susunan; Missions = Misi, Quests = Tugas; Ashfall = Hujan Abu.
- Loanwords kept on purpose (common in Indonesian game UI): Guild, Clash, Cache, Stamina, Avatar, Premium, Buff, VIP, game, build, cloud.
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked; no drift.
- Story, stage, enemy and place names are translated; only person names (Gorn, Kaelen, Zeus, Ares, Apollo, Thessos, Aldric), Boiotia and `Knights of Avalor` stay.
- Numbers and `$` prices are kept as in English (`$9.99`, `1,500`). Date/time units use `h` (hari), `j` (jam), `m` (menit).

## Decisions to know about

- `1931` `Butuh {0} Credit{1} Pengorbanan` keeps the `{1}` suffix slot after the loanword `Credit` (code appends `"s"`); Indonesian has no plural suffix, so this is the only form that survives. Prefer changing the code to pass a full word.
- Plural of nouns is not marked (Indonesian), so no runtime plural agreement is needed elsewhere.
- Length: short all-caps buttons kept near English length; long story/unit names are mostly 1.2-1.6x English.

## 10 least-sure strings (en.json index)

1. 2429 `Batas bawah: ...` (en "Floor") and 2453 `BATAS BAWAH NAIK` (FLOOR LIFT).
2. 2462 `JAMINAN TERPAKAI` (PITY SAVE).
3. 1762 `Bakar kartu surplus ini untuk resi koleksi...` ("burn", "collection receipt").
4. 2719 / 2732 `Kekuatan {0}{1}` (Magnitude).
5. 2711 `Jeda {0}` (Cooldown; could be "Pendinginan").
6. 2808 `Capai {0} untuk lolos...` and 2807 `{0} tepat` (relay mini-game, wording guessed).
7. 2556 `,000 PERMATA` (fragment joined to a number by the code).
8. 1671 `Terkunci: selesaikan dulu tahap sebelumnya` (English fragment cut off).
9. 2025 `ESTAFET URAT` (Vein Relay).
10. Story names built from compounds, e.g. `Penjaga Tumpahan Terak` (Slagpour Sentinels), `Hujan Abu` for Ashfall; check against the lore.
