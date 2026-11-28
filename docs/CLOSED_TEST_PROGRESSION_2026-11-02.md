# Closed-test progression: 14-day scope

## Method and limits

This is a code-and-document audit; no Unity simulation was run for this report. The authoritative model is `ProgressionSimulation.Run`: two sessions per day, real Castle/Barracks/Gate construction, real Gate interlocks, campaign-first stamina spending, then Expedition, daily login and three daily quests. Its documented 180-day table is the source for the day-14 building checkpoint. A six-session tester is mapped to the existing `heavy` cohort (20 campaign wins/day), while the two-session tester is mapped to `regular` (8 wins/day). This is a conservative content forecast, not a claim that extra sessions create extra stamina.

## Day 14 forecast

| Tester | Simulation cohort | Castle / Barracks / Gate at day 14 | Gate-open campaign scope | Campaign wins are limited by | Packs / evolutions / owned cards |
|---|---|---:|---|---|---|
| 2 sessions/day | regular, perfect attendance | 13 / 10 / 6 | The chapters permitted by Gate 6; the campaign list currently exposes Chapters 1–13 data, but the Gate table must be checked before enabling later chapters | Gate and then stamina; the published 180-day run records both causes | Not produced by the progression simulation: it grants no packs and performs no evolution/card-acquisition loop. Do not infer these counts from campaign wins. |
| 6 sessions/day | heavy, perfect attendance | 13 / 10 / 6 | Same Gate 6 ceiling; extra sessions do not create stamina or unlock a higher Gate | Stamina is reached sooner during the day; Gate still prevents later-chapter entry | Same: 0 simulated packs/evolutions and no simulated card ownership change. Pack/card counts require a separate shop/receipt model. |

The day-14 Castle/Barracks/Gate values come directly from the existing `ProgressionSimulationBs53` current-rules table (`13 / 10 / 6` for regular and heavy). The six-session mapping is intentionally not treated as six times the economy: the current simulation has no session-based stamina regeneration or passive income.

## Content actually present

| Scope | Campaign/stage data | Story text | Story art | Dedicated audio | Closed-test recommendation |
|---|---|---|---|---|---|
| Chapter 1 | Playable and covered by the Chapter 1 full-depth/playability tests; stages 1-1 onward in the campaign data are the verified closed-test starting path | Authored sequences exist | Chapter 1 backdrop assets exist; the current Story presenter resolves chapter backdrops | No chapter-specific audio coverage was found; the shared combat/audio system is not proof of authored chapter audio | Safe baseline |
| Chapters 2–3 | Campaign data and playability tests exist for Chapter 2; Chapter 3 content is present in the full-depth test surface | Story database entries are present where the stage data has sequences | Story backdrop coverage is not equivalent to a complete approved runtime map; verify each chapter capture before enabling | No chapter-specific audio proof found | Cap at the highest chapter with verified runtime capture; do not unlock on Gate alone |
| Chapters 4–13 | Full-depth tests and campaign data exist in the repository, including chapter-final coverage, but that is not proof that every chapter has complete player-facing art/audio | Text/data coverage exists in the Story database/test assets | `docs/UX209_CAMPAIGN_MAP_COVERAGE.md` records dedicated-map gaps for Chapters 2–10; later chapter art/runtime mapping is not established by the tests alone | No chapter-specific audio proof found | Do not expose these chapters in the closed test without per-chapter runtime/content sign-off |
| Chapters 14–18 | Present in some campaign/AI/content tables, but not established as closed-test playable scope by the reviewed simulation | Not established as complete closed-test story content | Not established as complete | Not established | Keep locked |

## Recommended cap

Use Chapter 1 as the closed-test cap unless the owner has current runtime captures proving the Chapter 2/3 backdrop, story, and audio path. The existing chapter hub unlocks by Gate level, so Gate 6 can make later chapter cards reachable even when their authored presentation is incomplete. That is a scope bug: Gate unlock is not sufficient evidence of content readiness. If the hub remains Gate-driven, its release scope must explicitly clamp the visible/unlocked chapter list to the approved cap.

## Walls and overflow

- Day 1–3 stamina wall: possible for a six-session tester because the current model spends stamina on campaign first and has no passive regeneration. It is not a “no pack” or “no spell” wall: the starter collection and spell-loadout data are separate from the campaign stamina loop.
- The two-session tester is less likely to exhaust stamina in one day, but repeated campaign attempts still reach the same finite stamina pool; the simulation records stamina-blocked wins rather than inventing a refill rate.
- Gate is the stronger progression wall by day 14: both cohorts are at Gate 6 in the existing current-rules table, so additional sessions do not open the next Gate tier.
- Gold and Materials are construction resources and can accumulate between upgrade starts; the simulation’s idle accounting identifies materials/timer/interlock/gate-floor waits. No pack or evolution overflow can be reported because those systems are not exercised by `ProgressionSimulation`.
- No exact 14-day pack count, evolution count, or owned-card count is present in the authoritative simulation. Reporting numerical values for those would invent a shop/receipt/card-acquisition model that the requested method does not contain.

## Conclusion

For a 14-day closed test, plan around Chapter 1, Gate 6, and stamina as the activity limiter. Treat Chapters 2–13 as code/test content rather than approved player-facing scope until their runtime art, story and audio are verified. Do not use the chapter hub’s Gate unlock alone as the release decision.
