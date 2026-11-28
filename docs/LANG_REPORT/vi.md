# Vietnamese (vi) localization report

Status: **machine translated, native review pending.** Written fresh with full diacritics. The earlier CU chunks (with junk `N|` prefixes) are discarded (kept in `artifacts/lang_discarded/vi_cu`).

- File: `Assets/Resources/Localization/vi.json` in `C:\Users\zihan\.codex\LANG_WORK` (built with `tools/lang_chunks.py assemble vi`; 12/12 chunks valid, 0 errors). Not yet copied into the game repo.
- Key count: **2851**; keys and order match `en.json`; placeholders (`{n}`), `\n` and empties all checked by the tool.
- Identical to English: **28 / 2851 = 1.0 %** (fonts, `Knights of Avalor`, `MYRIAD OF DRAGONS`, `Clash {0}/{1}`, `HP`, `XP`, `EXP`, `VIP`, `GEM`, `PREMIUM`, `BUFF`, `OK`, `CO-OP`, `COMBO x{0}`, `A-Z`, bare `{0}`).
- ALL-CAPS English stays ALL CAPS with correct diacritics (checked: no all-caps source became mixed case except where noted below).
- Address form: **bạn** (neutral second person, one form throughout; the narrator says "tôi" only in consent checkboxes, as in English "I").
- Glossary (once, reused): Gems = Gem; Gold = Vàng; Cache = Rương; Pity = Bảo đảm; Warband = Chiến đoàn; Legion = Quân đoàn; Muster = Tập kết; Sigil = Ấn; Clash = Clash; Realm = Vương quốc; Territory = Lãnh thổ; Empire = Đế chế; Stage = Màn; Chapter = Chương; Step = Bậc; Lane = Làn; Deck = Bộ bài; Squad = Tiểu đội; Cohort = Đại đội; Wardens = Người canh giữ; Guard = Vệ binh; Watch = Trạm gác; Command = Bộ chỉ huy; High Command = Tổng chỉ huy bộ; Guild = Bang hội; Gate = Cổng; Permit = Giấy phép; Evolution = Tiến hóa; Battle Pass = Thẻ Chiến; Market Credits = Tín dụng chợ; Burn = Đốt; Dust = Bụi; Stamina = Thể lực; Energy = Năng lượng; Spell = Phép; Loadout = Bộ phép; Quests = Nhiệm vụ, Missions = Sứ mệnh; Avatar = Hóa thân; Convoy = Đoàn hộ tống; Cargo = Hàng hóa; Dispatch = Điều phái; Ashfall = Tro Rơi.
- Names: person names kept (Gorn, Kaelen, Zeus, Ares, Apollo, Athena, Thessos, Aldric), plus Olympus, Boiotia and `Knights of Avalor`; stage, enemy and place names are translated.
- Numbers and `$` prices kept as in English (`$9.99`, `1,500`). Date fields `TT` (tháng) and `NNNN` (năm); time units `ng` (ngày), `g` (giờ), `p` (phút).
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked; no drift.

## Decisions to know about

- `1931` `Cần {0} Credit{1} Hiến tế` keeps the `{1}` slot after the loanword `Credit` because the code appends `"s"`; Vietnamese has no plural suffix, so this is the only form that survives. Prefer changing the code to pass a full word.
- Spell tags are shortened for the narrow chips: `DMG` → `ST` (sát thương), `CTRL` → `KHỐNG` (khống chế), `UTIL` → `TIỆN ÍCH`.
- `ATK` is rendered `CÔNG`; `HP` stays `HP` as allowed.
- Story and unit names are literal compounds in Vietnamese order (noun first): `Vệ binh Cung đình Thần Điện`.

## 10 least-sure strings (en.json index)

1. 2429 `Mức sàn: nếu không thẻ nào của bạn đạt {0} sao…` (en "Floor") and 2453 `NÂNG MỨC SÀN` (FLOOR LIFT); also check next to Pity = `Bảo đảm` (2434).
2. 2443 / 2454 `RÚT CAO` / `Rút cao` (HIGH PULL; the source term is unclear).
3. 2462 `BẢO ĐẢM ĐÃ KÍCH HOẠT` (PITY SAVE).
4. 1762 `Đốt thẻ dư này để lấy biên nhận sưu tập…` ("burn", "collection receipt").
5. 2719 / 2732 `Cường độ {0}{1}` (Magnitude) and 2711 `Hồi chiêu {0}` (Cooldown).
6. 2807 `Trúng {0}` and 2808 `Cần trúng {0} để qua…` (relay mini-game, wording guessed).
7. 2556 `,000 GEM` (fragment joined to a number by the code).
8. 2025 / 2062 `Tiếp sức Mạch` (Vein Relay).
9. 2712 `KHỐNG` and 2713 `ST` (short spell category tags).
10. Story unit/place names built from compounds (e.g. `Người canh giữ Cống Nạp Ấn Sét`, `Tro Rơi` for Ashfall); check against the lore.
