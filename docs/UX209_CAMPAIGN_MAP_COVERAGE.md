# UX-209 Campaign Map Coverage

Audit scope: beta chapters 1–10. Chapter 11 and later are excluded by `ST-BETA-AUTHORITY-CLOSE-173`.

## Coverage table

| Chapter | Stages | Map art today | Gap |
|---|---:|---|---|
| 1 | 12 (`1-1`–`1-12`) | `CampaignMapPresenter` uses the shared `UI/CampaignKit/Campaign_Map_Clean_Background_1920x1080`; if unavailable it falls back to `UI/CampaignMapV1/campaign_map_path_backdrop_v1`. Six approved Level2 map plates exist for CH1_01–CH1_06, but the presenter does not select them per stage. `StoryMapV2` is not loaded by this presenter. | Partial approved reference coverage only; the six plates do not map one-to-one to twelve runtime stages and are not wired into the current map loader. |
| 2 | 21 (`2-1`–`2-21`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. No chapter-specific runtime map selector. | No dedicated approved chapter map/backdrop. |
| 3 | 30 (`3-1`–`3-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 4 | 30 (`4-1`–`4-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 5 | 30 (`5-1`–`5-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 6 | 30 (`6-1`–`6-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 7 | 30 (`7-1`–`7-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 8 | 30 (`8-1`–`8-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 9 | 30 (`9-1`–`9-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |
| 10 | 30 (`10-1`–`10-30`) | Shared `CampaignKit` clean background, then `CampaignMapV1` fallback. | No dedicated approved chapter map/backdrop. |

## Evidence and loading behavior

- `CampaignMapPresenter` constructs every chapter from `CampaignStageData`; chapter 1 is 12 stages, chapter 2 is 21 stages, and chapters 3–10 are 30 stages each.
- `CampaignMapUiLibrary.ApplyPathBackdrop` loads `UI/CampaignKit/Campaign_Map_Clean_Background_1920x1080` first, then `UI/CampaignMapV1/campaign_map_path_backdrop_v1` as fallback.
- The presenter loads `CampaignMapV1` node, connector, and modal pieces, but does not load `StoryMapV2` artwork or choose a chapter/stage-specific map image.
- The approved `APPROVED_ART/Camaign/Level2_Maps` inventory contains six CH1 plates: `CH1_01` through `CH1_06`. They are approved art references, not current per-stage runtime loads.

## What each chapter needs to match UX75

Each chapter needs a dedicated atmospheric map/backdrop with a readable path and landmark composition, stage nodes placed on the path, and enough clear space for the floating stage-card treatment. The UX75 treatment is a torn parchment/metal stage card suspended from a banner pole with a speech-bubble tail, blank stage number and subtitle fields, three round star sockets, and an ENTER arrow button; chapter navigation also needs banner-style node markers on small stone pedestals with a glowing base plus a right-edge “next stage” arrow plate. The path itself belongs in the chapter backdrop; connectors should not be baked into the cards.

## Result

Chapters with a dedicated-map gap in the beta scope: **9 (chapters 2–10)**. Chapter 1 has partial approved reference coverage, but it is not wired into the current presenter and still needs runtime mapping if those plates are intended to ship.
