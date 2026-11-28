# LANG REPORT: Italian (it)

Status: **machine translated, native review pending.**

- File: `Assets/Resources/Localization/it.json` (UTF-8, no BOM, CRLF, same shape as `en.json`).
- Source: `en.json` as of this run, **2851 entries** (the brief said 2845; the working copy has 2851). Keys: 2851 out, same order, none missing or added.
- Address form: **tu** (informal, one form throughout; imperatives "tocca / scegli / riprova"). Gendered greetings were avoided where possible (`Primo accesso?`, `Disconnessione ... effettuata.`); `BENTORNATO` / `BENVENUTO` use the standard masculine default.
- Self-check (python -I): keys in order, `{n}` placeholder multiset equal per entry, `\n` count equal per entry, no empty values, all-caps English stays all-caps, valid JSON: **0 problems**.
- Identical to English: **56 / 2851 = 1.96 %** (fonts, character/place names, stat abbreviations, loanwords: `Noto Sans`, `Segoe UI`, `Knights of Avalor`, `Ember Hollow`, `CHAT`, `CLOUD`, `ACCOUNT`, `HOME`, `OK`, `MAX`, `AUTO`, `PREMIUM`, `BUFF`, `CTRL`, `UTIL`, `LOADOUT`, `VIP`, `EXP`, `Premium x`, `Standard x`, `Clash {0}/{1}`, `COMBO x{0}`, `MM`, `+100 Stamina` style strings, `Build {0}`, `Round {0} / {1}`, bare `{0}` strings).
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked against English; no drift found.

## Glossary choices (one word per term)

| English | it | | English | it |
|---|---|---|---|---|
| Cache | Cache | | Pity | Garanzia |
| Warband | Compagnia di guerra | | Legion | Legione |
| Muster | Adunata | | Sigil | Sigillo |
| Clash | Clash (loanword) | | Realm | Reame |
| Gems | Gemme | | Gold | Oro |
| Energy | Energia | | Stamina | Stamina (loanword) |
| Stage | Tappa | | Step (evolution) | Grado |
| Lane | Corsia | | Deck | Mazzo |
| Cohort / Wardens / Guard / Command | Coorte / Custodi / Guardia / Comando | | Squad | Squadra |
| Permit | Permesso | | Evolution | Evoluzione |
| Market Credits | Crediti di mercato | | Guild | Gilda |
| Gate | Porta | | Battle Pass | Pass Battaglia |
| Burn | Brucia | | Floor (guaranteed minimum) | Minimo garantito |

Character names (Gorn, Kaelen, Zeus, Ares, Apollo, Atena), fonts and `Knights of Avalor` stay as proper names; descriptive place/unit names in the stage text are translated.

## Decisions to know about

- Numbers and prices are kept exactly as in English (`$9.99`, `1,500 GEMME`) because the brief says to keep numbers exactly.
- Plural agreement with runtime numbers was avoided (`Non letti: {0}`, `Carte aggiunte: {0}`, `Colpi: {0}`). `{0} stelle` (2440) and `Servono {0} Credit{1} di sacrificio` (1931) are the exceptions: in 1931 the code appends `"s"` for plural, which only works on the loanword `Credit` -> `Credits`, so Italian uses that loanword there (while the plain label at 1785 is `Credito di sacrificio`). Native review should decide whether to change the code to pass a full word instead.
- Length: 130 % was met for the short all-caps buttons (`GRIMORIO`, `PRIVACY`, `RISCATTA TUTTO`...). About 650 longer sentences and stage/unit names exceed 130 %; they are labels in lists or body text and were left unabridged.

## 10 least-sure strings (key index in en.json order)

1. 2429 `Minimo garantito: se nessuna delle tue carte raggiunge {0} stelle...` (en: "Floor: ...").
2. 2453 `MINIMO ALZATO` (en: FLOOR LIFT).
3. 2462 `GARANZIA ATTIVATA` (en: PITY SAVE).
4. 1762 `Brucia questa carta in eccesso per una ricevuta di collezione...` — "burn" and "collection receipt" are unusual game terms.
5. 2719 / 2732 `Intensità {0}{1}` (en: Magnitude).
6. 1931 `Servono {0} Credit{1} di sacrificio` — loanword used to survive the `{1}` suffix.
7. 2556 `,000 GEMME` — fragment string joined to a number by the code.
8. 1671 `Bloccato: completa prima la tappa precedente` — the English fragment is cut off.
9. 2808 `Colpi necessari: {0}. Miglior combo x{1}` — mini-game wording guessed from context.
10. Story unit/place names such as `Veglia del Prezzo-Tempesta`, `Oste` for "host" (346–975, "the mortal host") — `oste` is archaic/ambiguous (also means "innkeeper"); alternatives `schiera` or `armata` worth a native check.
