# CR backlog (defects seen by reading screens as a first-time player; kept from P1144 / P1164)

Source screens: ROOM_BRIEFS\tour_2026-11-11\tour59_7e2f (the tour60 folder held no screenshots). Each line: file, what is seen, area.

| # | Screen (file) | What a player sees | Where |
|---|---|---|---|
| 1 | 04_Shop.png | Drop Odds lists seven percent rows (55, 25, 12, 5, 2, 0.8, 0.2): too many numbers | ShopPresenter (Metagame seat) |
| 2 | 04_Shop.png | BACK is a plain label on a dark plate, not the kit Back | ShopPresenter (Metagame seat) |
| 3 | 01_Home.png | Chat ticker cut mid-word ("MARO: SELAMAT PETANG SE...") | EmpireHomeChrome / chat ticker |
| 4 | 01_Home.png | The gold "Commander" name and "Lv 32" are small | EmpireHomeChrome |
| 5 | 03_Events.png | The Battle Pass description wraps and leaves "EXCLUSIVES" alone on a line | EventsPresenter.cs PassSub |
| 6 | 19_Tavern.png | Body lines use a plain sans face next to Cinzel headings | Cc10FrontierBoards.cs |
| 7 | 20_BattlePass.png | The Premium row looks disabled with no reason beside it except a small bottom label | BattlePassPresenter |
| 8 | 98c_Battle_3s.png | A second stray "I" glyph beside the reinforcement slot (a cost / level glyph outside the card) | GameBootstrap.cs reinforcement slot |
| 9 | any | Mixed strings with a number ("TIER 1", "LEVEL 28", "STEP 0 / 3") keep Cinzel, so the 1 can still read as I: legacy Text has one face per Text | NumberFont.cs (split label and number into two Texts to fix) |
| 10 | 01_Home.png | Territory border and UPGRADE plates come from FR's EmpireWorldHome; their font is the built-in one (LegacyRuntime) | EmpireWorldHome.cs (FR) |
