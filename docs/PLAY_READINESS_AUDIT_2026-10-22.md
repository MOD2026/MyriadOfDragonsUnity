# Play-readiness audit — 2026-10-22

Static audit only; no Unity build, install, or test was run. Evidence is from the integration HEAD at audit time: `37ce3a40012a7f952a53fb1775eb2c3acf9248c4`.

| Area | Status | Evidence and finding |
|---|---|---|
| Target API | PASS | `ProjectSettings/ProjectSettings.asset:181` sets `AndroidTargetSdkVersion: 36`; the release builder also sets API 36 at `Assets/Editor/AndroidReleaseBuild.cs:100`. |
| Minimum SDK | PASS | `ProjectSettings/ProjectSettings.asset:180` is 26; release builder sets API 26 at `Assets/Editor/AndroidReleaseBuild.cs:99`. |
| 64-bit ARM64 only | PASS | Project setting is `AndroidTargetArchitectures: 2` (`ProjectSettings/ProjectSettings.asset:272`), and the release path explicitly assigns `AndroidArchitecture.ARM64` at `Assets/Editor/AndroidReleaseBuild.cs:103`. No ARMv7 setting was found in the inspected release path. |
| IL2CPP | UNKNOWN | `ProjectSettings/ProjectSettings.asset:710` is `scriptingBackend: {}` and does not identify the Android backend. A build-time verification is required. |
| AAB output | PASS | Release path sets `EditorUserBuildSettings.buildAppBundle = true` at `Assets/Editor/AndroidReleaseBuild.cs:105`. |
| Signing configuration | UNKNOWN | Keystore/keyalias fields exist but are empty at `ProjectSettings/ProjectSettings.asset:275-276`; no secret values were inspected or reported. Owner must configure signing/Play App Signing. |
| Custom manifest permissions | PASS | `Assets/Plugins/Android/AndroidManifest.xml:2-4` declares the application/category only and no `<uses-permission>`. |
| Final merged permissions | UNKNOWN | Packages include Purchasing 5.4.4, Mobile Notifications 2.5.0, Analytics, Authentication, Cloud Save, Cloud Diagnostics and other Unity services (`Packages/manifest.json:7-18`). Their generated manifests were not available as a final merged Android manifest in this read-only audit. A release build or Gradle manifest merge is required. |
| Dangerous/unneeded permissions | UNKNOWN | No custom dangerous permission was found. Whether package-generated permissions (especially notification, billing, network, or diagnostics permissions) are present and necessary requires inspecting the merged manifest. Do not remove any until that merge is recorded. |
| Data Safety — account/player ID | UNKNOWN | Store form says collected (`docs/STORE_FORMS_2026-10-21.md:10`), while the cited Authentication/account code exists; encryption and deployed retention/deletion behavior remain `TO CONFIRM`. |
| Data Safety — device ID | FAIL | Store form claims Device ID for Cloud Save (`docs/STORE_FORMS_2026-10-21.md:12`), but this audit found no verified `SystemInfo.deviceUniqueIdentifier` evidence in the inspected source. The answer needs correction or concrete implementation evidence. |
| Data Safety — purchases/receipts | FAIL | Store form says Play Billing flow is in progress and cites no package (`docs/STORE_FORMS_2026-10-21.md:13`), but the current manifest now includes Purchasing 5.4.4 (`Packages/manifest.json:12`) and the project contains `UnityIapProvider`. Reconcile the form with the current build and receipt/server flow. |
| Data Safety — chat/UGC | PASS | Chat/social collection is declared at `docs/STORE_FORMS_2026-10-21.md:14,33-34`, with social service and validation evidence in the cited code paths. Retention/translation details remain confirmation items. |
| Data Safety — analytics | UNKNOWN | Form says analytics is consent-gated (`docs/STORE_FORMS_2026-10-21.md:15`); telemetry is explicitly switch-gated in `Assets/Scripts/Metagame/TelemetrySwitch.cs:6` and the outbox is consent/config dependent, but deployed retention and exact event inventory are not proven here. |
| Data Safety — crash diagnostics | PASS | `Assets/Scripts/Diagnostics/ReleaseDiagnosticsBootstrap.cs:11-24` gates exception capture and metadata on `ConsentGate.CrashReportingAllowedNow`; native crash-dump suppression remains explicitly not verified at line 12. |
| Data Safety — gameplay/progression/cloud save | PASS | Form declares this at `docs/STORE_FORMS_2026-10-21.md:17`; Cloud Save gateway implementation is present in `Assets/Scripts/Account/CloudSaveProviders.cs:175-201`, with deployment/retention still requiring confirmation. |
| Data Safety — consent/age state | PASS | Form declares it at `docs/STORE_FORMS_2026-10-21.md:18`; purchase gating is implemented in `Assets/Scripts/Account/ConsentState.cs:98-104`. |
| Account deletion | UNKNOWN | The client fails closed when server deletion is unavailable (`Assets/Scripts/Account/AccountDeletionService.cs:28-40`; also `docs/STORE_FORMS_2026-10-21.md:24`). Deployment of the server endpoint and public URL are not proven. |
| Content rating / IARC | UNKNOWN | The game contains mature dark-fantasy campaign content, chat/UGC, purchases, and random pack rewards. The store form still marks random rewards `TO CONFIRM` at `docs/STORE_FORMS_2026-10-21.md:36`; final IARC answers are not evidenced. |
| Odds disclosure | PASS | Shop code exposes an `ODDS & CONTENTS` control and opens the odds overlay at `Assets/Scripts/UI/ShopPresenter.Kit.cs:197-198,272-305`; final runtime coverage of every purchase surface should still be captured before submission. |
| Privacy/delete URL placeholders | FAIL | `[FILL IN]` remains in `docs/WEBSITE/privacy.html`, `docs/WEBSITE/delete-account.html`, and `docs/WEBSITE/terms.html`; `docs/PLAY_LAUNCH_GUIDE.md:27` says the five fields must be completed before submission. |
| Current version | PASS | Current bundle version/code are `0.1.0` and `1` at `ProjectSettings/ProjectSettings.asset:179-181`; the release builder repeats them at `Assets/Editor/AndroidReleaseBuild.cs:97-100`. |
| Versioning strategy | FAIL | The release method hardcodes version code 1 (`Assets/Editor/AndroidReleaseBuild.cs:98`), so no update-safe increment strategy is encoded. The owner must choose a monotonically increasing Play versionCode policy before closed-test uploads and every later update. |

## Permission inventory and removal decisions

| Source | Static result | Decision |
|---|---|---|
| Custom `Assets/Plugins/Android/AndroidManifest.xml` | No permissions; `appCategory="game"` at line 3 | Keep. |
| Unity Purchasing 5.4.4 | Package present at `Packages/manifest.json:12`; billing permission is generated/package-dependent | Keep only if Play Billing is enabled in the release; verify merged manifest. |
| Mobile Notifications 2.5.0 | Package present at `Packages/manifest.json:10`; runtime requests `POST_NOTIFICATIONS` at `Assets/Scripts/Notifications/LocalNotifications.cs:234` | Keep only if notifications are shipped and consent-gated; verify generated permission. |
| Analytics/Auth/Cloud Save/Diagnostics | Packages present at `Packages/manifest.json:7,13-16` | No static permission removal is justified without the merged manifest. |
| Location, camera, microphone, phone state, advertising ID | No custom declaration found in the inspected manifest; package-generated result UNKNOWN | Remove if found in the merged manifest unless an owner-approved feature proves need. |

## Fix list, ordered by risk

1. Produce the final merged release manifest and remove any permission not required by a shipped feature; confirm Billing and notification behavior.
2. Set and verify an explicit IL2CPP Android backend and run a release build check.
3. Replace all `[FILL IN]` legal/privacy/deletion fields and publish stable HTTPS privacy and deletion URLs.
4. Reconcile the Data Safety form with the current Purchasing package, device-ID evidence, crash/analytics consent behavior, retention, and deletion deployment.
5. Define a monotonically increasing Play `versionCode` policy; do not reuse code 1 for updates.
6. Complete IARC answers for dark-fantasy content, chat/UGC, purchases, and random rewards after confirming the odds panel in the shipped purchase flow.

## One-line ProjectSettings change to await

No safe one-line ProjectSettings change is authorized by this audit. Target API 36, minSdk 26, ARM64, and `appCategory="game"` are already evidenced; IL2CPP and merged permissions need build evidence first.
