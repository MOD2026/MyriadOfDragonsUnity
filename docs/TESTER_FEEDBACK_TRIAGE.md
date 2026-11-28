# Tester feedback triage sheet (MT-125)

One page. A report from a closed tester becomes a task in a few minutes if every row below is filled. Reports come from Settings > Send feedback in the game, the optional questionnaire in `docs/TESTER_FEEDBACK_FORM.md`, and Play Console (Android vitals, tester feedback). Guild is off in the first closed-test build (CR-424): a Guild report means the tester is on the wrong build; ask for the build number.

No reward or compensation is promised to testers; do not reply with one.

## 1. Fill one row per report

| Field | What to write |
|---|---|
| ID | `T-001`, `T-002`, ... in the order received |
| Date / tester | date; the tester's code or first name only (no Gmail in the task) |
| Severity | S1 / S2 / S3 / S4 (table below) |
| Screen | Home, Story, Battle, Campaign, Cards/Deck, Empire, Shop, Quests, Avatar, Settings, Account/Login, Consent/Age, other (Guild: wrong build) |
| Device | phone model, Android version |
| Build | app version and Play version code |
| Language | game language the tester used |
| Reproduction | numbered steps, starting from a screen name; "always / sometimes / once" |
| Expected / actual | one line each |
| Evidence | screenshot, recording, or the Play crash cluster link |
| Owner room | from the routing table below |
| Task / status | task link or id; NEW / ACCEPTED / FIXED IN <version code> / WON'T FIX (reason) / NEEDS INFO |

## 2. Severity

| Level | Meaning | Examples | Target |
|---|---|---|---|
| S1 | Release blocker | crash or ANR on a main route; cannot install, launch, pass age/consent, reach Home or finish the first Battle; save lost; duplicated purchase grant; privacy or safety issue; account deletion fails | Same day. Stop the test if several testers hit it. Hotfix per `docs/CLOSED_TEST_RUNBOOK_2026-10-22.md` |
| S2 | Major defect | a route is broken but there is a way round; wrong price or odds shown; progress not saved on one screen; unsafe chat behaviour | Next build |
| S3 | Minor | text clipped or overlapping, wrong language string, missing art on one card, confusing wording | Batch into the next build |
| S4 | Polish / idea | balance opinion, taste, feature request | Collect; review after the test |

Cosmetic, translation and balance reports are not blockers unless they hide a control, misstate a price or odds, or stop progress (runbook rule).

## 3. Route to a room (rooms as in `docs/PROMPT_INDEX_2026-10-24.md`)

| Room | Takes |
|---|---|
| CR | client, Battle (rules, cards, spells, AI, combat), Castle/Empire code |
| MS | metagame: Shop, gems, purchases and wallet in the client, daily login, quests, Campaign map, account/login/consent/age gate screens, save and restore; and localisation (wrong-language strings, table errors) |
| BE | server: Cloud Code calls, receipts, mail claim, safety reports, account deletion on the server, wallet grants |
| FR | build and release documents: release gate, runbook, store/Play documents |
| CU | the Unity runner and builds: install or launch failures, device-specific crashes, build errors, performance and build size |
| WH | UI: layout, overlap, clipped or unreadable text, wrong navigation, controls not reachable |
| ST | text and translation: store copy, tutorial and story wording, translation quality |
| UX | art: missing or wrong art, card figures, icons, backdrops |

If the area is unclear, write NEEDS INFO and ask the tester once (see the routine below).

## 4. Fast triage routine (10 minutes a day, per the runbook)

1. Open Play Console > Android vitals > Crashes and ANRs; note any new cluster (affected users, devices, version code). A new cluster is S1 until proven otherwise.
2. Read new tester reports; give each an ID, severity, screen, device and owner room.
3. Merge duplicates (same screen + same steps) under the oldest ID; count the testers.
4. Ask the tester once for anything missing: build number, steps, screenshot. No second chase.
5. Create tasks for S1 and S2 the same day; S3 and S4 are listed in one weekly batch.
6. Log tester count, continuous opt-in count and the build version in the closed-test checklist.

## 5. Copy-paste task template

```
[T-000] <screen>: <one-line summary>   (S1/S2/S3/S4)
Device: <model>, Android <ver>   Build: <version> (<code>)   Language: <lang>
Steps: 1) ... 2) ... 3) ...   Frequency: always / sometimes / once
Expected: ...   Actual: ...
Evidence: <link>   Reports: <count of testers>
Owner room: <room>
```
