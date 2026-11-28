# Funnel telemetry (MT-36, register 630f351f)

One event type, `funnel_step`, added to `RetentionTelemetryEvents` next to `mode_run_completed`, `mode_reward_claimed`,
`feature_entry` and `daily_cap_reached`. It uses the same consent-gated outbox (`RetentionTelemetryOutbox`) and the same Cloud
Code gateway. No new SDK.

## The event

| Field | Value |
|---|---|
| `eventType` | `funnel_step` |
| `step` | one of the nine step names below |
| `utcMs` | the time of the step, Unix milliseconds UTC |
| `sessionId` | a random 32-character id made once per session; derived from nothing stored |
| `choice` | only on `next_stage_or_home`: `next`, `retry`, `map` or `home`; null on every other step |

The envelope fields every retention event already has (`eventId`, `schemaVersion`, `appBuild`, `clientOccurredAtUtc`) are kept.
`playerId`, `mode`, `runId` and `outcome` are left empty: no account data and no device id. (If the Telemetry module rejects an
empty `playerId`, BE needs to allow it for this event type.)

## Rules

* Each step is queued at most once per session (`FunnelTelemetry.Fire`).
* Nothing is queued before the player has answered the consent prompt, and nothing when they declined analytics
  (`TelemetrySwitch.Enabled`, the `telemetry` module gate in `release_flags.json`, and `ConsentGate.AnalyticsAllowedNow`).
* A step blocked by the consent gate is not marked as fired, so it can still fire once consent exists in the same session.
* In EditMode (no Play session) nothing is recorded unless a test injects a funnel (`FunnelTelemetryServices.SetForTests`).
* The outbox re-reads its file before each enqueue, so the funnel, Home and any other instance sharing the file never overwrite each other.

## The nine steps and where each is fired

| Step | Fired when | File and method |
|---|---|---|
| `session_start` | the game reaches the Landing (or Home, whichever first) | `UI/StartupSoftLandingPresenter.cs` `BuildStartupUI`; `UI/HomePagePresenter.cs` `Start` |
| `home_open` | Home is shown for the first time | `UI/HomePagePresenter.cs` `Start` |
| `campaign_open` | the Campaign map is opened | `UI/HomePagePresenter.cs` `OpenStoryCampaign(Action)` |
| `formation_open` | the Battle Formation phase begins | `Battle/BattleController.cs` `StartMatch` |
| `formation_confirm` | the player confirms the placement and the battle starts | `Battle/BattleController.cs` `ConfirmFormation` |
| `battle_start` | combat tick 1 | `Battle/BattleController.cs` `AdvanceCombatTick` (`TickCount == 1`) |
| `first_clash_resolved` | the first tick that resolved a lane clash | `Battle/BattleController.cs` `AdvanceCombatTick` |
| `match_result` | the result screen is shown | `UI/GameBootstrap.cs` result presentation (`_lastResultPlayerWon = playerWon`) |
| `next_stage_or_home` | the player taps a result-screen button; `choice` says which | `UI/GameBootstrap.cs` `OnNextStagePressed` (`next`), `OnPlayAgainOrRetryPressed` (`retry`), `OnReturnToCityPressed` (`map` for a Campaign stage, `home` otherwise) |

The result-screen buttons only record while the result overlay is visible, so LEAVE during a fight does not count.

## Code

* `Metagame/FunnelTelemetry.cs`: `FunnelSteps`, `FunnelTelemetry` (once-per-session and consent logic), `FunnelTelemetryServices.Record`.
* `Metagame/RetentionTelemetryEvents.cs`: `FunnelStep(...)` builder. `Metagame/RetentionTelemetryGateway.cs`: the four optional fields on the event.
* Tests: `Tests/Editor/FunnelTelemetryTests.cs`, and `BattleLogicTests.FunnelSteps_FormationOpen_Confirm_BattleStart_FireFromTheController`.

## MT-37: first-session, Shop and wallet steps

Twelve more steps on the same `funnel_step` event and under the same rules (consent first, no account data, once per session). Steps
marked "per install" are remembered in a small device file (`funnel_flags.json` in `persistentDataPath`, never the save profile) and
are remembered only once the event was really queued, so a step blocked by consent can still fire later.

| Step | Fired when | Call site (file:line) | Owner |
|---|---|---|---|
| `app_open` | the session starts (with `session_start`) | `Metagame/FunnelTelemetry.cs:158` (inside `Record(SessionStart)`) | Metagame |
| `d1_return` | the first session of the day after the first-seen day, per install | `Metagame/FunnelTelemetry.cs:105` (`OnSessionStart`) | Metagame |
| `tutorial_step` (`choice` = `opening_story_start` / `opening_story_done`) | the opening story starts and ends | `UI/HomePagePresenter.cs:2824`, `:2861` | Metagame |
| `first_battle_start` | first battle start on this install | `Metagame/FunnelTelemetry.cs:159` (inside `Record(BattleStart)`) | Metagame (the `BattleStart` call site itself is the Battle seat's `Battle/BattleController.cs` `AdvanceCombatTick`) |
| `first_battle_end` | first result screen on this install | `Metagame/FunnelTelemetry.cs:160` (inside `Record(MatchResult)`) | Metagame (call site `UI/GameBootstrap.cs:12185` is the Battle/UI seat's) |
| `first_pack_open` | first pack opened, per install | `Save/CollectionPackReceiptService.cs:64`, `:79` | Metagame/Collection |
| `first_building_upgrade` | first Empire building upgrade, per install | NOT WIRED: `Save/EmpireConstructionService.cs` (Empire seat's) | Empire seat |
| `shop_open` | the Shop (or the Gems tab) is opened | `UI/ShopPresenter.cs:105`, `UI/ShopGemsPresenter.cs:27` | Metagame |
| `iap_start` | a Gems purchase begins | `Purchasing/PurchaseService.cs:63` | Metagame |
| `iap_success` | the purchase finished (also a recovered one) | `Purchasing/PurchaseService.cs:65`, `:56` | Metagame |
| `iap_fail` (`choice` = outcome name) | the purchase failed | `Purchasing/PurchaseService.cs:66` | Metagame |
| `gem_spend` (`choice` = the kind word of the reason, e.g. `pack`) | a Gems spend succeeded | `Purchasing/GemsWallet.cs:96` | Metagame |

`gem_spend` carries only the kind word (never an id or an amount); `iap_fail` only the outcome name.

Tests: `FunnelTelemetryTests` (MT-37 section): once per session, once per choice, once per install, d1 day arithmetic, the live consent gate
(`FunnelTelemetryServices.GateFor`) blocking everything before consent and after a decline, and the real call sites in `PurchaseService`
and `GemsWallet`. Not run (no-test-runs order).
