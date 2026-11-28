# Dec 1 lane plan (CC13, 2026-11-11)

Goal: Kickstarter deadline 2026-12-01. Windows/Android beta build with every screenshot-feedback item fixed (see OWNER_FEEDBACK_TRACE) and store pack ready.

## Lanes (file ownership is disjoint so rooms run in parallel)
| Lane | Room | Owns | Work |
|---|---|---|---|
| 1 | CR | Battle*, DeckBuilderPresenter, CollectionPresenter* | Battle alignment (CR-608), spells UI, tutorial |
| 2 | FR | EmpireWorldHome, BattleFigures*, Avatar | 3D grounding (FR-389), Home world, Avatar 3D decision |
| 3 | WH | Settings, Chat, Story, Events, Shop | WH-361 remaining polish |
| 4 | WH2 | Frontier (not Tavern), Guild, Building sheets, WorldMap, Avatar presenter | WH-362 |
| 5 | ST | StringTable, docs/ST_* | new keys, 17 locales, tutorial text |
| 6 | CU | integration worktree | apply, build, Android measure (only CU commits) |
| 7 | CC13 | tours, evidence, docs | tour after each build; [ALIGN]/[TEXTFIT] counts |

## Dates
- Nov 15: all screens [TEXTFIT] flagged=0; Battle enemies visible, units on rings.
- Nov 20: 3D grounding done; Quests/Tavern rows done.
- Nov 25: feature freeze (bug fixes only).
- Nov 28: release build + store pack final.
- Dec 1: submit.

## Owner-only (risk to Dec 1)
- Host legal pages (privacy, terms, delete-account returned 404 on 2026-10-25; pages in docs/WEBSITE/).
- Release keystore (none exists; no signed AAB possible).
- Play Console steps (content rating, data safety form, testers).

## Rules
One batch per build; CU compares files ignoring line endings; no Unity build while a tour runs.
