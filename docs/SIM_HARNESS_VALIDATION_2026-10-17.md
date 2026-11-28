# Sim harness validation (CR-198 step 1), 2026-10-17

Harness: `tools/sim` (net10.0). Compiles the REAL game source (Battle, Cards, Empire, AI, Save, Data, Economy, Season, Story, Metagame) with a thin `UnityShim.cs`. Run: `dotnet run --nologo validate | facts | sheet`. Tests NOT RUN (owner order 2026-10-06).

## Result: harness is valid
- BS-53 progression: 342 of 342 lines of `docs/PROGRESSION_SIMULATION_BS53_2026-10-15.md` (cohort sections, up to "Side by side") are reproduced identically. 0 different.
- Signed constants: 21 of 21 PASS (`dotnet run -- facts`): Turn-1 fraction 0.6; overflow x4/x6/x8 (ticks 1-6 / 7-9 / 10-12; code wins over the stale MOS v1.2 "x6/x9/x12"); siege 6% from tick 7; tick cap 12; Back-lane Energy 2; level 1 cap 20 / Turn-1 12 / HP 200; level 5 HP 120; Avatar 25 + Castle 15 HP 260; Avatar 30 + Castle 30 HP 340 and cap 80; onboarding 100/75/50/25/0; Energy 18 per clash, cap 100.
- Combat baselines (real `BattleController`, 400 random-deck Balanced-AI matches each): Avatar 1 / Castle 1: 87.0% KO, 6.6 avg ticks (code comment: 87.0% KO, 5.1 ticks; test floors >70% KO, >4.0 ticks: PASS). Avatar 25 / Castle 15: 66.7%, 8.5 ticks. Avatar 30 / Castle 30: 63.0%, 9.0 ticks. All above the 45% floors.
- Chapter 1 audit (approximation: starter 10-card deck, stage enemy deck, SoloAI-scaled economy; bootstrap deck building not re-run): 1-1, 1-2, 1-3 each 30/30 wins, 3.0 / 3.0 / 3.1 avg ticks.

## Could not reproduce
- "81/81 Golden Baseline": a count of EditMode tests from August, not a number a simulation produces.
- "~50% knockouts": the old 400-HP measurement quoted in a code comment; its sweep is not defined. The comparable 200-HP figure (87.0%) does match its comment.
