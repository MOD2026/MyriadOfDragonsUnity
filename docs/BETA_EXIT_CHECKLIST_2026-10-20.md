# Beta exit checklist (CC13, 2026-10-20)

Rule: every row has ONE owner room and a verifiable exit (a hash, a capture compare, a test count or an owner approval). Art rows follow the ART GATE (tools/art_exists.py output in the prompt). Status words: DONE (verified by CC13), IN PROGRESS, BLOCKED (reason), OWNER (only the owner can clear).

## A. Build 2 (review build) exit
| # | Item | Room | Exit | Status |
|---|---|---|---|---|
| A1 | Battle V4 matches UX254/255 | CR | final blend within the owner's approval | IN PROGRESS (closer than ever, floor framing + figure overlap left) |
| A2 | Story dialogue on the slim black-gold kit, busts, backdrops ch3-18 | CR | compare vs UX79 | IN PROGRESS (CR-305) |
| A3 | Screens at mock: War Room, Vanguard, Supplies, Campaign card, Embassy, Tavern | WH | compare per screen | IN PROGRESS (WH-174/176) |
| A4 | Settings fit defects | owner reserves a room | compare vs UX73 | OWNER (reserve Settings to WH) |
| A5 | Empire tiers bound (T1/T2/T3) | CR | capture at level 5/15/25 | QUEUED (CR-315) |
| A6 | Spell Library pieces cut and bound | GUI then WH | compare vs UX86 | GUI cut pending (GUI-12) |
| A7 | Duplicate/dead code removed | CR | CR-317 batches green | IN PROGRESS |
| A8 | Measure AAB at HEAD, wide ASTC decision | FR | bytes + compare | IN PROGRESS (FR-104) |
| A9 | Owner approvals: ch11-18 backdrops + busts, Battle V4 pair, closer floor, audio | owner | "approved" | OWNER |
| A10 | "FR go" for Build 2 | owner | go | OWNER |

## B. Public beta (store) exit
| # | Item | Room | Exit | Status |
|---|---|---|---|---|
| B1 | Android target API 36 explicit, 16 KB page size check, minSdk 26, ARM64 | FR | release_check line + AAB inspection | QUEUED (FR-105) |
| B2 | AAB under 200 MB base or PAD plan accepted | FR | bytes, plan doc | BLOCKED (351 MiB; art cuts + PAD) |
| B3 | IAP: package compiles, billing permission, server authority | FR + BE | patch + 3 clean run3 | FR scratch pending; BE authority in log |
| B4 | Server deployed (Cloud Run + Postgres), UGS Cloud Save/Cloud Code enabled | owner + BE | health check green | OWNER (hosting decision) |
| B5 | Six-language strings | ST + MT | 4 UI batches + 4 campaign batches back, loaded, no missing keys | IN PROGRESS (batches ready) |
| B6 | Privacy policy, terms, delete URL, Data safety, rating forms | owner + lawyer | URLs live | OWNER |
| B7 | Google Play Console, merchant account, 7 IAP products, signing key | owner | AAB uploaded to internal track | OWNER |
| B8 | Login providers (Google/Facebook/Apple) console setup | owner + MT | sign-in works on device | OWNER |
| B9 | Real-phone test pass | owner | checklist signed | OWNER |
| B10 | Funnel telemetry events + consent | MT | MT-32 | QUEUED |

## C. Owner actions from BS-82 (CC13 2026-10-20)
1. Google Cloud: create the organisation/billing account, a project in asia-southeast1, a service account, Secret Manager entries, Cloud SQL with backups + PITR; name a recovery owner.
2. Confirm Bridged's trailing-12-month revenue and funding are under USD 200,000 (Unity Personal eligibility).
3. Choose the Google Play account type: organisation (D-U-N-S, no 12-tester rule per third-party sources, verify on Google's help page) or personal (12 testers for 14 days); start the closed test as soon as an AAB exists.
4. Freeze the SDK list and privacy policy before the closed test; audit each SDK for the Data Safety form.
5. Soft launch market: Malaysia (working choice); get CPI quotes; local privacy review; no ad spend until the owner says.
