# Polish (pl) translation report

Status: machine translated, native review pending.

## Scope
- Source: `Assets/Resources/Localization/en.json` (2847 entries). Output: `Assets/Resources/Localization/pl.json` (2847 keys, same order, UTF-8 without BOM, CRLF and indentation as de.json).
- Check (`python -I`): keys and order equal to en.json, placeholder sequence per entry equal ({...}, %s/%d, <tags>, newlines), no empty values, valid JSON. Identical to English (values over 12 chars): 18 of 2253 = 0.80 percent (all names, fonts, numbers or the five internal AvatarPresenter kit3d description strings, kept English on purpose).
- Length: about 247 entries exceed 130 percent of the English length (mostly campaign stage names and enemy names, which are long compounds in Polish). UI buttons were kept short where possible; the longest remaining ones should be checked for overflow in a layout pass.

## Address form
- Informal singular "ty" (twoje, wybierz, dotknij). Buttons: imperative or short noun in capitals (GRAJ, KUP, ODBIERZ, ANULUJ). Gender-neutral wording where the player is addressed (no "zalogowany/zalogowana").

## Glossary choices (one word everywhere)
| English | Polish |
|---|---|
| Cache | Skrzynia (Legion/Scout/Warband Cache = Skrzynia Legionu/Zwiadowców/Zastępu) |
| Pity | Gwarancja (pity counter = licznik gwarancji) |
| Warband | Zastęp |
| Legion | Legion |
| Muster | Zaciąg |
| Sigil | Pieczęć |
| Clash | Clash (loanword, indeclinable in labels; "Clashe" only in one objective list) |
| Realm | Kraina |
| Gold / Stamina / Materials | Złoto / Wytrzymałość / Materiały |
| Permit, Evolution Permit | Przepustka, Przepustka Ewolucji |
| Guild / Embassy / Contribution | Gildia / Ambasada / Wkład |
| Frontier | Pogranicze |
| Vein Relay / War Room / Command Circuit | Przekaźnik Żyły / Sala Wojenna / Obwód Dowodzenia |
| Vanguard / Cargo / Missions | Awangarda / Ładunek / Misje |
| Market Credits, Forge Credit, Sacrifice Credit | Kredyty Rynkowe, Kredyt Kuźni, Kredyt Ofiarny |
| Star rank ("5 star") | "5 gw." in labels, "5-gwiazdkowa" in sentences |

## Loanwords / English kept
Gems (currency, as in the store listing), Gem (short label), Clash, EXP, XP, HP, ATK, VIP, OK, AUTO, UTC; proper names: Gorn, Kaelen, Zeus, Apollo, Athena, Ares, Thessos, Aldric, Olympus (Olimp), Boiotia (not declined), Knights of Avalor, Myriad of Dragons, font names; internal AvatarPresenter kit3d description strings (keys avatarpresenter_kit3d.*) left as-is because they are developer text.

## Structural notes
- The 130 generated stage descriptions of the form "X holds Y. tagline" were rebuilt as "Y — tu stoi X. tagline" so that no Polish case inflection of names is needed (names stay in nominative).
- Number-dependent plurals avoided with colons ("Karty {0}/{1}", "Wiadomości: {0}", "Dni na anulowanie...: {0}"). Cases that remain: "{0} Złota", "+{0} Wytrzymałości" (genitive, reads fine for every number).

## Open points for native review
- `deckformationlogic.needs_f2`: "Wymaga Kredytów Ofiarnych: {0}{1}; masz: {2}." The {1} slot is the English plural suffix ("s") in code; it will print an "s" after the number in Polish. Code should pass an empty string for pl.
- Campaign stage names are compound inventions; a native pass should check tone.
