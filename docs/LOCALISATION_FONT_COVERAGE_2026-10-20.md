# Font coverage for the six languages (MT-39 step 3)

Method: every distinct character of each language table (`Assets/Resources/Localization/<lang>.json`) checked against the font cmaps in `Assets/Resources/Fonts`.

| Language | Face that draws it | Distinct characters | Missing |
|---|---|---|---|
| ja | NotoSansJP-Regular (kana, Han, Latin) | 1190 | none |
| ko | NotoSansKR-Regular (Hangul, Han, Latin) | 753 | none |
| pt-BR | Cinzel / Source Sans 3 | 115 | `→` (U+2192) in Cinzel only; Source Sans 3 has it |
| es-419 | Cinzel / Source Sans 3 | 107 | `→` in Cinzel only |
| de | Cinzel / Source Sans 3 | 100 | `→` in Cinzel only |

* Latin accents (á é í ó ú ñ ã õ ç ü ö ä ß and their capitals, ¿ ¡) are in both Cinzel and Source Sans 3: no missing glyph.
* `→` is used by 5 keys (`collectionpresenter.burn_*`, one in `homepagepresenter`). `CinzelScreenSkin` already leaves a string it cannot draw on its original face, so these draw in Source Sans 3. No action.
* A real gap found and fixed: texts set to Source Sans (`BodyFont`, dialogue, campaign, hub copy) were skipped by `CinzelScreenSkin`, so Japanese or Korean text on them would have had no glyphs. `CinzelScreenSkin.Apply` now gives any text that contains kana, Han or Hangul the NotoSans JP/KR face, including body-font text. It only works on canvases that carry the skin; a canvas without `CinzelScreenSkin.Attach` and with a Source Sans label would still show empty boxes for ja/ko. WH/CR: check the Campaign map, Story overlay and Battle result in ja and ko.
