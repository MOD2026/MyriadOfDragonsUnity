# Simplified Chinese (zh-Hans) localization report

Status: **machine translated, native review pending.** Written fresh in Simplified Chinese (Mainland / Singapore / Malaysia usage), not derived from `ja.json`.

- File: `Assets/Resources/Localization/zh-Hans.json` in `C:\Users\zihan\.codex\LANG_WORK` (built with `tools/lang_chunks.py assemble zh-Hans`; 12/12 chunks valid, 0 errors). Not yet copied into the game repo.
- Key count: **2851**; keys and order match `en.json`; placeholders (`{n}`), `\n` and empties all checked by the tool.
- Identical to English: **17 / 2851 = 0.6 %** (fonts, `Knights of Avalor`, `HP`, `XP`, `VIP`, `A-Z`, `[WH-HANG-PROFILE]`, bare `{0}`). The 18th Latin-only string is the game name `Myriad of Dragons` (2741, set in mixed case, not all caps).
- Identical to `ja.json`: **1 / 2851 (0.0 %)** (limit was 50 %).
- Style: standard 2-4 character game-UI wording; full-width punctuation (`，。：！？（）……`) with half-width placeholders and numbers; no spaces inserted except between Latin/digits and Chinese where it reads better. Exceptions kept half-width: `UTC 00:00`, `{0}:{1}` (a countdown), `,000` (number fragment).
- Address form: **你** (informal, one form throughout; no 您 anywhere).
- Glossary (once, reused): Gems = 宝石; Gold = 金币; Cache = 宝箱; Supply chest = 补给箱; Pity = 保底; Warband = 战团; Legion = 军团; Muster = 集结; Sigil = 徽印; Clash = 交锋; Realm = 王国; Territory = 领地; Empire = 帝国; Stage = 关卡; Chapter = 章; Step = 阶; Lane = 战线; Deck = 卡组; Squad = 小队; Cohort = 大队; Wardens = 守卫者; Guard = 守卫; Watch = 守望哨; Command = 司令部; High Command = 最高统帅部; Guild = 公会; Gate = 城门; Permit = 许可; Evolution = 进化; Battle Pass = 战令; Market Credits = 市场点数; Burn = 焚烧; Dust = 尘; Stamina = 体力; Energy = 能量; Spell = 法术; Loadout = 配置 (法术配置); Quests = 委托, Missions = 任务; Avatar = 化身; Convoy = 车队; Cargo = 货物; Dispatch = 派遣; Ashfall = 灰落.
- Names: character names transliterated (戈恩 Gorn, 凯伦 Kaelen, 宙斯 Zeus, 阿瑞斯 Ares, 阿波罗 Apollo, 雅典娜 Athena, 奥林匹斯 Olympus, 玻俄提亚 Boiotia, 忒索斯 Thessos, 奥尔德里克 Aldric); stage, enemy and place names translated; only `Knights of Avalor`, fonts and the game name stay Latin.
- Numbers and `$` prices kept as in English (`$9.99`, `1,500`). Dates are `2025 年 4 月 1 日`.
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked; no drift.

## Decisions to know about

- `1931` `需要 {0} Credit{1} 献祭：你有 {2}。` keeps the `{1}` slot after the Latin word `Credit` because the code appends `"s"`; Chinese has no plural suffix, so this is the only form that survives. Prefer changing the code to pass a full word.
- `ATK` is rendered `攻击`; `HP` stays `HP` as allowed.
- Time units use `天/小时/分` (`{0}天{1}小时`), no plural issues.

## 10 least-sure strings (en.json index)

1. 2429 `保底：如果你的卡牌都未达到 {0} 星……` (en "Floor") and 2453 `保底提升` (FLOOR LIFT); `保底` is also the word for Pity (2434).
2. 2443 / 2454 `高额抽取` (HIGH PULL; the source term is unclear).
3. 2462 `保底触发` (PITY SAVE).
4. 1762 `焚烧这张多余的卡牌可换取收藏凭证……` ("burn", "collection receipt").
5. 2719 / 2732 `强度 {0}{1}` (Magnitude) and 2711 `冷却 {0}` (Cooldown).
6. 2807 `命中 {0}` and 2808 `命中 {0} 次即可通过……` (relay mini-game, wording guessed).
7. 2556 `,000 宝石` (fragment joined to a number by the code).
8. 2025 / 2062 `矿脉接力` (Vein Relay).
9. 2712 `控制` and 2722 `辅助` (spell category tags CTRL and UTIL).
10. Story unit/place names built from compounds (e.g. `冠赋守卫者`, `贡赋厅司令部`, `灰落` for Ashfall); check against the lore.
