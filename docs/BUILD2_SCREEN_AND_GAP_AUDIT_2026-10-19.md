# Build 2 screen audit and beta gap status (CC13, 2026-10-19)

Method: full MockProofCapture run at HEAD (tag aud, 112 tests, 111 passed, 1 failed: CaptureWhStoryDialogue layer findings), each capture paired with its approved mock (UIUX_ART_LIBRARY_CLEAN/APPROVED_ART/SCREENS_PAINTED) in artifacts/aud_cmp, every pair opened by CC13. Words: CLOSE = same layout and kit, minor fixes; PARTIAL = layout right, missing art or clear defects; FAR = not at the mock; NO CAPTURE = nothing to judge.

## Screens (40 pairs opened)
| Screen | Verdict | Defect to fix |
|---|---|---|
| Avatar | CLOSE | tier emblem strip overlaps the XP bar at top right |
| Battle placing / combat | CLOSE (design moved to lanes, accepted) | none new |
| Building detail | CLOSE | none |
| Daily login / Quests | CLOSE | contents caption collides with frame ornament (CR-289); quest rows lack subtitle and reward amounts vs mock |
| Guild rankings / store / research / members | CLOSE | research detail panel bare; members cluttered |
| Events hub | CLOSE | none |
| Missions / Rankings (Frontier) | CLOSE | none |
| Shop packs | CLOSE | selection sparkle covers tab labels on the shop_featured capture |
| Mail inbox | CLOSE | flat dark backdrop (mock has library scene) |
| How it works | CLOSE | none |
| Age / Link / Report modals | CLOSE | modal floats on black in capture (fine in game) |
| Delete account | PARTIAL | text lines overlap in the ornate frame; mock is a 4-step card flow |
| Landing | CLOSE | review build one Continue (held) |
| Cards + Evolution | PARTIAL | flat dark background, no scene |
| Deck | PARTIAL | flat dark background, cost curve differs |
| Lineup | PARTIAL | capture shows an empty grid and empty bench; FRONT/MIDDLE labels cut at the left edge |
| Chat | PARTIAL | flat backdrop, no empty-state panel |
| Friends | PARTIAL | flat backdrop |
| Command Circuit | PARTIAL | title bar overlapped, cards shorter than mock |
| Spell Library | PARTIAL | art fidelity below mock |
| Settings | PARTIAL (reserved, nobody edits) | BACK, DELETE ACCOUNT and email clipped or wrapped, heavy blue plates |
| Shop supplies | PARTIAL | dark blue plates vs mock warm cream |
| Tavern hub | PARTIAL | hub state empty (missions screen is close) |
| Vanguard hub | PARTIAL | text over art crowds the cards |
| War Room picker | PARTIAL | tiles tiny, map table missing |
| Campaign stage card | PARTIAL | card is parchment with stars, mock is stone cards; terrain now canon lava |
| Embassy help (UX62) | NO CAPTURE | only the donations modal is captured |
| World Map | design changed (shared realm) | tile terrain is pixel style, differs from painted UI |
| Story dialogue | FAR | plain black frame, not on the Story3DV1 kit; capture test fails its layer check |
| War Room puzzle | FAR | flat lane strips, not the tilted board |
| Vein Relay | FAR | title banner garbled, bars cover labels (cut from Build 2) |
| Guild Expedition | FAR | text mess (hidden in Build 2) |

Not re-audited here (no mock mapping or no capture): Home, Empire map, Memory, Empire Expedition, Cargo (no mock), Frontier hub tabs (no capture), Activities hub (no capture), Quests hub (no capture), Level-up, Result, Pack reveal, Tutorial.

Totals: 40 pairs opened: 15 CLOSE, 16 PARTIAL, 4 FAR, 1 NO CAPTURE, 4 design changed or hidden.

## Beta gaps (BETA_GAP_REGISTER 15 holes), status at HEAD
1 IAP: provider, ledger, wallet client done; package integration on scratch (FR-98), BE IAP authority not started, Play Console products = owner. OPEN.
2 No server deployed: realm service tests 54/54, no host, UGS Cloud Code/Cloud Save not enabled = owner. OPEN.
3 AAB 350.7 MiB vs 200 MB: font removed (-7 MB), Icons moved (about -5 MB), 8x8 experiment not yet valid, new story art +12 MB. OPEN (biggest).
4 Deletion/export/privacy: client modals exist, BE deletion step pending, URLs and lawyer = owner. PARTIAL.
5 Shared realm: server endpoints state/offer/scout/overview/tile/march/recall/arrive with slot, raid and tier rules; client gateway exists; region expansion and Cloud Code adapters pending. PARTIAL.
6 Login vetting: plans and screens exist; Google/Facebook/Apple console setup = owner. PARTIAL.
7 Keystore and package id = owner. OPEN.
8 Daily Login on the device clock: server authority exists (DailyLoginAuthority), client still device clock until deployed. PARTIAL.
9 Empire building levels with no effect but promised copy: not re-checked this window. UNVERIFIED.
10 Guild: server authority and endpoints done, client screens on kit, not wired to the server. PARTIAL.
11 Mail: server module and endpoints done, client reads the demo. PARTIAL.
12 Cinematics chapter 1 only = owner decision. OPEN.
13 Device-to-device save: Cloud Save client and package done, UGS enablement = owner, not tested live. PARTIAL.
14 Report/block: server SafetyAuthority done, client wiring unverified. PARTIAL.
15 Screens: this audit. 15 of 40 close, the rest need work (above).
