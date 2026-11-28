# Home first-impression pass (CR-574 / P574 item 1), from source

Read: `EmpireHomeChrome` (the visible Home chrome over the Empire), `QuestChainPanel`, `Ftue`. Compared with `docs/UI_QUALITY_TARGETS_2026-11-11.md` ("one primary call to action per screen") and BS-8 ("one objective, no Shop / Pass / Guild prompts in the first 10 minutes"). Nothing was run.

## What a first-launch Home draws (window = until Stage 1-3 is won)
Identity + level (top left), three wallet pills + stamina (top), menu (top right), left rail of six round entries (Quests locked, Events, Shop, Chat, World Map, Guild Hall), bottom nav of four (Story, Cards locked, Vanguard, Spells locked), the chat ticker, the GETTING STRONGER chip (lower left), building UPGRADE plates on the Empire (FR's file), plus the FTUE overlay on STORY.

## Changed in this commit
- `Ftue.InWindow` (new): true until Stage 1-3 is won, the same point Quests open and the reopen hints stop.
- The Quests count badge is hidden while it is true (it was showing a claimable count on a locked entry).
- The chat / guild ticker is not built while it is true (it rotated guild and world lines: a social prompt).
- Shop, Events (Battle Pass) and Guild Hall carry no badge or nudge today (Quests is the only rail entry with a count), so there was nothing further to hide there.

## Gaps left (listed, not changed)
1. About 17 tappable things on Home against "one primary CTA". The route's one objective (STORY) is only emphasised by the FTUE overlay; with the overlay off or after a Skip, Story has the same weight as the other three nav buttons.
2. Hierarchy: the GETTING STRONGER chip is the written objective but sits lowest and smallest (lower left, 18 to 24 px). It does not point at STORY.
3. Shop, Events (Battle Pass), World Map, Chat and Guild Hall are visible entries from minute 0. BS-8 says "visible but unprompted after 1-3"; that can be read as hidden before 1-3. Hiding or locking them (dimmed, "Unlocks after Stage 1-3") would be the same pattern as Cards / Spells / Quests. Needs an owner call.
4. Building UPGRADE plates (`EmpireWorldHome*`, FR) are prompts of their own; not touched.
5. Order of the rail (Quests, Events, Shop, Chat, World Map, Guild) puts the two entries the FTUE does not teach first after Quests.
