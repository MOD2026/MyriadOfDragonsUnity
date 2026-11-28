# First-session stuck audit (CR-522 / P522 item 4), by code reading only

Route read: `Ftue.BuildRoute` (ftue_step1, ftue_step2, ftue_step3, ftue_callout, ftue_auto), `FirstSessionTutorialDriver.Tick`, `FirstRunDeckGuide`, the nav lock logic in `EmpireHomeChrome`. Nothing was run. Path checked: P497 / BS-8 (0:00 privacy + cinematic, 1-1 formation, AUTO on 1-2, spell unlock, 1-3).

| # | Where | Finding | Risk |
|---|---|---|---|
| 1 | Map -> stage node -> PLAY, when `FirstRunDeckGuide.ShouldRun` is false (a confirmed deck AND a saved formation already exist but 1-1 is not won, e.g. a restored save) | The FTUE route has no step on the stage node or PLAY. ftue_step1 ends when the map is up, ftue_step2's anchor (the battle hand) does not exist yet, so the overlay is hidden and nothing is highlighted until a battle is on screen. The only guide for stage pick and PLAY is the deck guide, which is off in this case. | Medium: a player can sit on the map with no highlighted next action. Fix: fallback highlight of the Stage 1-1 node, then PLAY (`CampaignLaunch` anchor), when the deck guide is absent. |
| 2 | After Stage 1-2 is won, the Spells unlock | The only cue is the 3 s "Spells unlocked" toast. Nothing points at the Spells entry afterwards, and the reopen hint only fires when Spells is already opened. | Medium: a player may reach 1-3 with no spell equipped and no idea how to cast. Fix: pulse the Spells nav entry until it is opened once. |
| 3 | `ftue_auto` ("AUTO fills a valid formation") vs the battle's AUTO BATTLE | AUTO BATTLE is locked until Avatar Level 12 (`GameBootstrap`, "Unlocks at Avatar Level 12"). The hint is about the formation AUTO (anchor `Formation.AutoFormation`), which is a different control. If P497's "AUTO on 1-2" means AUTO BATTLE, a level-1 player cannot use it. | Needs the owner / BS to confirm which AUTO is meant. |
| 4 | Defeat on 1-1 | `ftue_callout` anchors on `BattleResultContinue`; if the defeat Result has no such control the callout stays hidden. The flow is not stuck, but the first-result callout is skipped on a loss and appears after the retry's win. | Low. |
| 5 | Locked Cards / Spells / Quests | Each shows "Unlocks after Stage x-y" and a 2.5 s toast on tap, and opens nothing. The only way into the Deck Builder before 1-1 is the Campaign PLAY gate (BlockedNoDeck). | Low: reachable by the deck guide; unreachable by the Home Cards entry by design. |
| 6 | Overlay SKIP | SKIP is part of the overlay, which is hidden whenever the step's anchor is absent, so there is no SKIP on screens where nothing is highlighted. | Low: nothing is blocking there either. |
| 7 | 0:00 Terms + cinematic | Terms continue and the cinematic Skip (150 x 88, top right) both have visible controls. No decline path was read. | Low. |

Nothing found that blocks input: the overlay never blocks input (`SetBlocksInput(false)`), Back and Settings stay usable. Items 1 and 2 are the two places where a player has no visible next action.
