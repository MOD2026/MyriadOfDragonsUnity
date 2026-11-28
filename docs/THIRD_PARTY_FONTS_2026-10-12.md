# Third-party fonts — licence record (GUI room, 2026-10-12, updated GUI-50)

Scope: UX71 pairing C — Cinzel Bold titles, Source Sans 3 body, Noto fallbacks. Licence evidence was read from each
font file's own `name` table (IDs 0 copyright, 13 licence, 14 licence URL) and from the OFL text shipped beside it.
The owner granted permission on 2026-10-12 to download only these fonts from their official sources.

All files live in `Assets/Resources/Fonts/`.

| File | Source (official) | Version (name ID 5) | SHA-256 | Embedded copyright / licence | Size (bytes) |
|---|---|---|---|---|---|
| `Cinzel-Bold.ttf`, `Cinzel-Regular.ttf` | already in repo | 2.000 | (unchanged) | © 2020 The Cinzel Project Authors; SIL OFL 1.1; text in `OFL_Cinzel.txt` | — |
| `SourceSans3-Regular.ttf` | github.com/adobe-fonts/source-sans, branch `release`, `TTF/` | 3.052 | `4644c81b86ec9caaa76b634889968ed3c4f4f52f054855933acc7c2b21e53b0f` | © 2023 Adobe, Reserved Font Name "Source"; SIL OFL 1.1; text in `OFL_SourceSans3.md` | 431,196 |
| `SourceSans3-Semibold.ttf` | same | 3.052 | `a3f4f8dcf343a8f24dc61951de93f3ba1558b15cd250ba24af8a40e957081b7d` | same | 425,904 |
| `SourceSans3-Bold.ttf` | same | 3.052 | `9214b9d95e4231c609802815c2646c98174e2102d0d37f88978a7f8e71006e6a` | same | 428,176 |
| `NotoSansSC-Regular.otf` | github.com/notofonts/noto-cjk, `Sans/SubsetOTF/SC/` | 2.004 | `faa6c9df652116dde789d351359f3d7e5d2285a2b2a1f04a2d7244df706d5ea9` | © 2014-2021 Adobe; SIL OFL 1.1; text in `OFL_NotoSansCJK.txt` | 8,331,336 |
| `NotoSansJP-Regular.otf` | same, `.../JP/` | 2.004 | `dff723ba59d57d136764a04b9b2d03205544f7cd785a711442d6d2d085ac5073` | same | 4,533,028 |
| `NotoSansKR-Regular.otf` | same, `.../KR/` | 2.004 | `69975a0ac8472717870aefeab0a4d52739308d90856b9955313b2ad5e0148d68` | same | 4,644,748 |
| `NotoSansThai-Regular.ttf` | github.com/notofonts/thai release `NotoSansThai-v2.002`, `hinted/ttf/` | 2.002 | `61cf814eec46b294d6ea4401ac295d0cecd5207bd2331dcc5a15e7301d30ee44` | © 2022 The Noto Project Authors; SIL OFL 1.1; text in `OFL_NotoSansThai.txt` (from the release zip) | 37,780 |

OFL texts: `OFL_SourceSans3.md` (4,486 B, from the adobe-fonts repo `LICENSE.md`), `OFL_NotoSansCJK.txt` (4,301 B, noto-cjk `Sans/LICENSE`),
`OFL_NotoSansThai.txt` (4,380 B). Verdict: all of the above are VERIFIED OFL 1.1. OFL permits embedding and redistribution with the
game provided the licence text ships with the fonts and the fonts are not sold on their own; Reserved Font Name "Source" means any
modified copy must be renamed (these are unmodified).

## Build size added

Fonts 18,832,168 B (17.96 MiB: Source Sans 3 1.23 MiB, Thai 0.04 MiB, CJK 16.70 MiB of which SC 7.95, KR 4.43, JP 4.32) plus licence
texts 13,167 B, total 18,845,335 B raw. `Resources/` ships uncompressed in the project; the player package compresses further, so the
shipped delta will be smaller than the raw figure. CJK is the bulk (about 93%).

## Scope kept

- Weights: Source Sans 3 Regular, SemiBold, Bold only; the Noto faces are Regular only (no bold fallback; bold CJK is synthesised).
- Scripts: the game's languages are en, es, fr, de, ja, zh-CN, ko, pt-BR (`PlayerSettingsCatalog.SupportedLanguages`), so the
  CJK faces kept are SC, JP, KR. Source Sans 3 covers Latin, Latin Extended, Cyrillic, Greek and Vietnamese. **Thai is not one of
  the game's eight languages**; it was imported because the owner asked for it in the chain. Removing the file and its chain
  entry would save 37,780 B.
- The CJK files are the official SubsetOTF per-region builds (smaller than the full pan-CJK files).

## Fallback chain (wired, body text only)

Source Sans 3 (Regular / SemiBold / Bold) -> Noto Sans SC -> Noto Sans JP -> Noto Sans KR -> Noto Sans Thai.

- The chain is in the importer settings (`fallbackFontReferences` in each `SourceSans3-*.ttf.meta`; SC -> JP -> KR -> Thai are chained
  in the same way), so Unity legacy `Text` draws a character from the first face in the chain that has it.
- `Assets/Scripts/UI/BodyFont.cs` (`BodyFont.Regular() / SemiBold() / Bold()`) loads the Source Sans 3 faces. Titles stay on
  `HomeArtBoundLayout.CinzelBold()`. No presenter was switched to `BodyFont` in this change; screens adopt it as they are touched.
- Han unification: the chain puts SC first, so Han characters get Simplified-Chinese forms. Japanese and Korean strings still
  get kana and Hangul from their own faces, but shared Han characters in a Japanese string will show SC glyph shapes.
  A per-language head font would fix that and is not built.
- The `.meta` files were written by hand (new GUIDs) because Unity must not be opened (owner order). Unity will accept them
  on the next import; if it rewrites them, the fallback references should be re-checked in the Inspector.
- NOT VERIFIED IN ENGINE: no import or render was run. The fallback behaviour is by Unity's documented importer fields, not tested.

## ENDOR*.ttf — still unverified, still live in code

| File | Embedded copyright / licence | Verdict |
|---|---|---|
| `ENDOR___.ttf`, `ENDORALT.ttf` | "© 2001, Graham Meade & Apostrophe. All rights reserved." name IDs 13/14 empty | NOT VERIFIED — do not ship |

`GameBootstrap.GetDisplayFont()` loads `Fonts/ENDORALT` (lines 4356, 5463, 5520, 10567). CR-59 owns the switch; the GUI room did not
touch GameBootstrap.
