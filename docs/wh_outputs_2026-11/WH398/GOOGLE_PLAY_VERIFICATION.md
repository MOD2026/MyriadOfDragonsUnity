# Google Play Data Safety verification draft

Scope: static verification of the current source. This is not a declaration to Google Play; publisher, SDK and release-build review are still required.

## Consent and build-path result

Every funnel call reaches `FunnelTelemetryServices.Record` or `RecordFirst`. The live funnel uses `ConsentGate.AnalyticsAllowedNow`, `TelemetrySwitch.Enabled`, and the Telemetry release module gate (`Assets/Scripts/Metagame/FunnelTelemetry.cs:172-173`). `ConsentGate` returns true only for a saved consent choice with `analytics=true` (`Assets/Scripts/Account/ConsentState.cs:79-91`). Therefore, with consent OFF or unanswered, these calls return without enqueueing an event.

The demo/editor switch is different: `TelemetrySwitch` defaults on under `MOD_DEMO_DATA` or `UNITY_EDITOR` and its consent helper returns true (`Assets/Scripts/Metagame/TelemetrySwitch.cs:19-42`). This means a demo-data build can record into the telemetry outbox when the funnel is exercised; the outbox/gateway still needs release-build confirmation before making a store claim.

## Row-by-row verification

| Data Safety row / event | Call site(s) | Consent OFF result | Status |
|---|---|---|---|
| App/session start | `FunnelTelemetryServices.Record` and `OnSessionStart` (`Assets/Scripts/Metagame/FunnelTelemetry.cs:98-108,155-160`); bootstrap caller must be checked in the release build | `GateFor` denies queueing | PROVEN for the funnel gate; exact Android startup invocation remains [UNVERIFIED] |
| Home open | `Assets/Scripts/UI/HomePagePresenter.cs:452` | No event queued | PROVEN |
| Campaign open | `Assets/Scripts/UI/HomePagePresenter.cs:2625` | No event queued | PROVEN |
| Formation open / confirm | `Assets/Scripts/Battle/BattleController.cs:513,611` | No event queued | PROVEN |
| Battle start / first battle start | `Assets/Scripts/Battle/BattleController.cs:685`; first-event logic `FunnelTelemetry.cs:158-160` | No event queued or marked fired | PROVEN |
| First clash resolved | `Assets/Scripts/Battle/BattleController.cs:706` | No event queued | PROVEN |
| Match result / first battle end | `Assets/Scripts/UI/GameBootstrap.cs:12527`; first-event logic `FunnelTelemetry.cs:159-160` | No event queued or marked fired | PROVEN |
| Result choice (next/retry/map/home) | `Assets/Scripts/UI/GameBootstrap.cs:12671,12737,12775` | No event queued | PROVEN |
| Tutorial step | `Assets/Scripts/UI/HomePagePresenter.cs:3092,3129` | No event queued | PROVEN |
| Shop open | `Assets/Scripts/UI/ShopPresenter.cs:105`; `ShopGemsPresenter.cs:27` | No event queued | PROVEN |
| First pack open | `Assets/Scripts/Save/CollectionPackReceiptService.cs:64,79` | No event queued or marked fired | PROVEN |
| First building upgrade | `Assets/Scripts/Save/EmpireConstructionService.cs:89` | No event queued or marked fired | PROVEN |
| Gems spend | `Assets/Scripts/Purchasing/GemsWallet.cs:96` | No event queued | PROVEN |
| IAP start/success/fail | `Assets/Scripts/Purchasing/PurchaseService.cs:59,66-69` | No event queued | PROVEN as telemetry; actual purchase availability is separate and not inferred here |
| Account/device identifiers | `FunnelTelemetry.cs:66-126` | No event queued | PROVEN for funnel payload: step, time, session-random id and optional choice only; outbox/gateway payload review still [UNVERIFIED] |

## Release-path caveats

- Without `MOD_DEMO_DATA`, `TelemetrySwitch` reads `Resources/Config/release_flags` and requires both the telemetry flag and saved analytics consent (`TelemetrySwitch.cs:19-42`). The exact Android resource and final manifest are not proven by this source-only pass: [UNVERIFIED].
- With `MOD_DEMO_DATA`, the switch is compile-time enabled; do not describe the demo build as “no telemetry” unless the release configuration disables the module or the publisher has verified the gateway/outbox behavior.
- No ad SDK call was found in the searched source paths. Ad-network declarations and Play Console SDK inventory remain [UNVERIFIED].
- No real-money purchase should be claimed as absent solely from telemetry rows; purchase UI/build configuration needs a separate release check.

