# LANG REPORT: French (fr)

Status: **machine translated, native review pending.**

- File: `Assets/Resources/Localization/fr.json` (UTF-8, no BOM, CRLF, same shape as `en.json`).
- Source: `en.json` as of this run, **2851 entries** (the brief said 2845; the working copy has 2851). Keys: 2851 out, same order, none missing or added.
- Address form: **vous** (formal, one form throughout; imperatives are "touchez / choisissez / réessayez").
- Self-check (python -I): keys in order, `{n}` placeholder multiset equal per entry, `\n` count equal per entry, no empty values, all-caps English stays all-caps, valid JSON: **0 problems**.
- Identical to English: **66 / 2851 = 2.31 %** (all fonts, character/place names, stat abbreviations, and cognates: `Noto Sans`, `Segoe UI`, `Knights of Avalor`, `Ember Hollow`, `CHAT`, `CLOUD`, `AUDIO`, `NOTIFICATIONS`, `MISSIONS`, `OFFICES`, `CONTRIBUTION`, `STOCK`, `GLOBAL`, `OK`, `GO`, `AUTO`, `PREMIUM`, `DECK`, `BUFF`, `CTRL`, `UTIL`, `LOADOUT`, `VIP`, `EXP`, `Premium x`, `Standard x`, `Clash {0}/{1}`, `COMBO x{0}`, `MM`, bare `{0}` strings).
- Back-translation: 40 random strings (30 UI, 10 story/stage text) checked against English; no drift found. Two gendered forms ("déconnecté") were rewritten neutral.

## Glossary choices (one word per term)

| English | fr | | English | fr |
|---|---|---|---|---|
| Cache | Cache | | Pity | Garantie |
| Warband | Bande de guerre | | Legion | Légion |
| Muster | Rassemblement | | Sigil | Sceau |
| Clash | Clash (loanword) | | Realm | Royaume |
| Gems | Gemmes | | Gold | Or |
| Energy | Énergie | | Stamina | Endurance |
| Stage | Étape | | Step (evolution) | Palier |
| Lane | Voie | | Deck | Deck |
| Cohort / Wardens / Guard / Command | Cohorte / Gardiens / Garde / Commandement | | Squad | Escouade |
| Permit | Permis | | Evolution | Évolution |
| Market Credits | Crédits de marché | | Guild | Guilde |
| Gate | Porte | | Battle Pass | Passe de combat |
| Burn | Brûler | | Floor (guaranteed minimum) | Minimum garanti |

Character names (Gorn, Kaelen, Zeus, Ares, Apollo→Apollon, Athena→Athéna kept as proper names or their French form), fonts and `Knights of Avalor` stay as in English; descriptive place/unit names in the stage text are translated.

## Decisions to know about

- Numbers and prices are kept exactly as in English (`$9.99`, `1,500 GEMMES`) because the brief says to keep numbers exactly.
- Plural agreement with runtime numbers was avoided (`Non lus : {0}`, `Cartes ajoutées : {0}`, `Touches : {0}`); two spots keep a literal `(s)`: `{0} étoile(s)` (2440) and `clash(s)` (2762).
- `Needs {0} Sacrifice Credit{1}` (1931) keeps the `{1}` suffix slot after `crédit`, so the code's `"s"`/`""` still agrees.
- Length: 130 % was met for the short all-caps buttons (shortened where French ran long: `GRIMOIRE`, `CONFIDENTIALITÉ`, `TOUT RÉCLAMER`...). About 580 longer sentences and stage/unit names exceed 130 % (French runs long); they are labels in lists or body text and were left unabridged.

## 10 least-sure strings (key index in en.json order)

1. 2429 `Minimum garanti : si aucune de vos cartes n'atteint {0} étoiles...` (en: "Floor: ...") — "floor" has no short French gaming term.
2. 2453 `MINIMUM RELEVÉ` (en: FLOOR LIFT).
3. 2462 `GARANTIE ACTIVÉE` (en: PITY SAVE).
4. 1762 `Brûlez cette carte en surplus contre un reçu de collection : Crédit de forge...` — "burn" and "collection receipt" are unusual game terms.
5. 2719 / 2732 `Ampleur {0}{1}` (en: Magnitude) — spell power term.
6. 2711 `Recharge {0}` (en: Cooldown) — could also be "Délai".
7. 2556 `,000 GEMMES` — a fragment string that is joined with a number by the code; the leading comma is kept.
8. 1671 `Verrouillé : terminez d'abord l'étape précédente` — the English fragment ("clear the stage before it first") is cut off.
9. 2808 `Réussissez {0} touche(s) pour passer...` — mini-game wording guessed from context.
10. Story unit/place names such as `Veille du Prix-Tempête`, `Haut Commandement du Compte` (stage text 256–975) — invented compound names; check against the lore/story bible.
