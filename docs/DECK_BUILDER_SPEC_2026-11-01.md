# Deck builder (Lineup) spec v1, locked by CC13 2026-11-01

Sources: owner screenshots of RC6 (2026-11-01), UI mock `DeckBuilder_Lineup_1920x1080.png` (f206 worktree, TO_REVIEW/UIUX_REWORK/DeckBuilder_Lineup_Mock), BS reply on deck usefulness (vetted: LoR and Marvel Snap/Deck Royale figures checked against the opened pages; the claim that Hearthstone's Smart Deck Builder "explains the archetype chosen" is NOT in Blizzard's article and is dropped).

## Facts the screen must respect
- Deck = 10 cards, board = 3 lanes x 3 slots = 9, so 9 board-capable + 1 reserve. Lane bonuses: Front +1 ATK, Middle +1 HP, Back +2 Energy per clash.
- 85 cards: 3 elements (Andras 35, Pnevmas 25, Ktini 25) and 4 classes (warrior 31, strategist 28, knight 21, perfect 5). The mock's five elements are wrong.
- No per-stage enemy deck data exists in the repo (CR-481 finding), so a stage-aware element matchup cannot be real yet.

## Version 1 (beta) shows
1. Validity: "10 / 10", missing slots in red.
2. Cost curve of the 10 cards, with average cost.
3. A lane chip on every card tile (Front / Middle / Back / Flexible) from the existing recommended-formation logic (AutoDeployRecommendedFormation), so the chip and AUTO never disagree.
4. Element distribution (3 icons with counts) and class mix (4 counts) of the deck.
5. Synergy: active bonuses first (for example Divine Heal 5/5), then at most two near-completions ("1 more card for +1 ATK").
6. "Lane strength": ATK and HP totals per lane including the lane bonus, labelled "Lane strength", never "victory chance".
Buttons: AUTO (applies, with an UNDO toast), RECOMMENDED, SAVE.
Filters: All, In deck, Can evolve, New, Owned, element (3), class (4), rarity, cost, name search. Sort: Recommended, ATK, HP, cost, rarity, newest.

## Deferred (not in the closed test)
- Stage-aware element matchup preview and "Build for next stage" (needs enemy deck data per stage).
- Three saved decks (needs a PlayerProfile change; the file is frozen, needs a coordinated change).
- Lock-two-cards before AUTO, compare-and-apply screen.
- Deck power rating / win rate (no formula, no analytics sample). Removed from the mock.

## Tutorial (extends MS-74)
Five steps: 10/10 highlight; AUTO; lane bonuses; swap one card and see the lane strength change; save.
