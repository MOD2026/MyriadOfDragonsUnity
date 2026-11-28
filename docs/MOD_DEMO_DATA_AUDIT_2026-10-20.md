# MOD_DEMO_DATA off audit (MT-55 step 3)

Method: `tools/mod_demo_audit.py Assets/Scripts out.json` reads every `.cs` file with a small preprocessor (every define false: release build, not the editor), lists the types and members that exist only in code compiled under `MOD_DEMO_DATA` (or any other define), and reports any code that is still active with the define off and names one of them. Re-run it after adding demo code. It is a static check, NOT a compile: FR's Unity batchmode run is the only compile check.

Result (HEAD at MT-55): **0 active references to a demo-only type; 0 real member references** (the 11 member hits the script prints are name collisions: `Academy` the building enum value, `statusMessage`, `Power`). Test code: the four `DemoFixtureWordingTests` hits are path strings, not code.

## Classes that exist only under a define (release build does not contain them)

| Type | File | Define | Owner |
|---|---|---|---|
| DemoBazaarGateway | Metagame/DemoData/DemoBazaarGateway.cs | MOD_DEMO_DATA | Metagame |
| IDemoDataSource, DemoDataTag | Metagame/DemoData/DemoDataTag.cs | MOD_DEMO_DATA | Metagame |
| DemoGuildHallSummary | Metagame/DemoData/DemoGuildHallSummary.cs | MOD_DEMO_DATA | Metagame |
| DemoHomeBannerSource | UI/DemoHomeBannerSource.cs | MOD_DEMO_DATA | Metagame |
| DemoMailGateway | Frontier/DemoMailGateway.cs | MOD_DEMO_DATA | Metagame (Mail) |
| MailMockComposerPresenter, MailMockMessageDto, MailMockSendResult, MailMockService | UI/MailMockDev/ | MOD_DEMO_DATA | Metagame |
| ScreenTourRunner | UI/ScreenTourRunner.cs | MOD_DEMO_DATA | UI/capture seat |
| DemoGuildExpeditionGateway, DemoGuildExpeditionBonusQuery, DemoPermitWeekKeyGateway | Empire/DemoEmpireGateways.cs | MOD_DEMO_DATA | Empire |
| DemoCc10FrontierGateway (3 partial files) | Frontier/DemoCc10FrontierGateway.*.cs | MOD_DEMO_DATA | Frontier |
| EmpireLivingDebugGraphic | UI/EmpireLivingSceneView.cs | MOD_DEMO_DATA | Empire |
| UnityCloudSaveGateway | Account/CloudSaveProviders.cs | MOD_CLOUD_SAVE | Metagame |
| AndroidNotificationScheduler | Notifications/LocalNotifications.cs | MOD_MOBILE_NOTIFICATIONS | Metagame |
| UnityIapProvider | Purchasing/UnityIapProvider.cs | MOD_STORE_IAP | Metagame |

Define-gated members without a release branch (each is a tag, a debug control or a demo-only line; the release build simply does not have it): `IsDemoData` on `Cc10FrontierClient` and `MailClient` (no active caller), the `DemoDataTag.AttachIfDemo` calls in the presenters, `EmpireDemoBuildings.TryGet` calls in Empire display files, the F9 / Btn_LivingDebug controls.

## What the release build relies on without the define

* Gateways: each presenter builds its real Cloud Code gateway; the demo gateway is chosen only inside `#if MOD_DEMO_DATA`.
* `ReleaseFlags` reads `Resources/Config/release_flags.json` (not the all-ON editor default); `TelemetrySwitch` and `AgeGate` take their real-build branch.
* Consent, age gate and the startup order are the real ones (`docs/FIRST_RUN_FLOW.md`).

Needs from other seats: none found. Nothing in the Metagame files needed a fix. Not verifiable without Unity: that the player boots (FR's build).
