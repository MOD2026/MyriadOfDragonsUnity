# Beta client verification — 2026-10-22 (MT-117)

Scope: everything the CLIENT owns in `docs/BETA_LAUNCH_CHECKLIST.md` and `docs/PLAY_READINESS_AUDIT_2026-10-22.md`. Evidence is a test run in this tree, a code reference, or a measurement of the built measure AAB
(`Builds/Android/measure/MyriadOfDragons_MEASURE.aab`, 2026-10-22 01:52, the 248,477,339-byte build).

Status words: **PASS** = proven by a test that ran green or by a measurement. **FAIL** = a defect found. **NEEDS-DEVICE** = the logic is proven but only a real phone can confirm it.
**OWNER** marks work that is not client code.

Test runs behind this file (all EditMode, through the Unity lock): batch of 20 classes `159/159 passed` (one extra class, DeleteAccountFlowTests, crashed Unity once with exit -1 on an unrelated edit and then passed 6/6);
second batch of 11 classes `71/73` before the two fixes below, then `HomeLayoutRegressionTests` + `ConsentDefaultOffTests` `7/7`.

## 1. In-app purchases (client side)

| Item | Status | Evidence |
|---|---|---|
| Purchase succeeds, grant only through the server, store confirm after | PASS | `PurchaseServiceTests.Success_GrantsOnlyThroughTheServer_ThenConfirmsWithTheStore`; `ShopGemsScreenTests.ABuy_GoesThroughTheServiceAndTheServer_AndShowsSuccessWithTheReceiptId` |
| Pending (parent approval) then approved | PASS | `PurchaseServiceTests.Pending_ThenApproved_CompletesThroughTheSamePipeline`; `ShopGemsScreenTests.APendingPurchase_ShowsPending_AndGrantsOnlyWhenTheStoreConfirms` (fixture fixed: the service subscribes in `PurchaseService.InitializeAsync`, as production does through `PurchaseServices.Current`) |
| Cancelled | PASS | `PurchaseServiceTests.Cancel_ChargesNothing_AndNeverReachesTheServer` |
| Failed (store or server) | PASS | `PurchaseServiceTests.ServerRejection_GrantsNothing_AndLeavesTheStoreTransactionUnconfirmed`; `ShopGemsScreenTests.AFailedStore_ShowsFailedAndChargesNothing`; `IapServerVerificationTests.AnInvalidReceipt_IsRejected_AndGrantsNothing` |
| Server unreachable: purchase kept, replayed once | PASS | `IapServerVerificationTests.AServerThatCannotBeReached_LeavesThePurchaseAwaiting_AndRecoveryAsksAgainOnce`; `PurchaseFlowEdgeTests.TheServerThrowingMidPurchase_IsARetryNotAFailure_...` |
| Restore | PASS | `PurchaseServiceTests.Restore_ReplaysAnUnknownTransactionThroughTheServer`; `PurchaseFlowEdgeTests.RestorePurchases_InSettingsAccount_RunsTheRestore_AndShowsTheLine`; `ShopGemsScreenTests.Restore_ReplaysARestorableTransaction_ThroughTheServer` |
| Duplicate delivery never grants twice | PASS | `PurchaseServiceTests.DuplicateReceipt_IsNeverGrantedTwice`, `.ServerReplay_DoesNotGrantTwice`; `PurchaseFlowEdgeTests.TheSameApprovalDeliveredTwice_GrantsOnce`; `IapServerVerificationTests.ARestoredTransactionAlreadyGranted_IsNotSentToTheServerAgain` |
| Age and spend ceiling checked before the store sheet | PASS | `PurchaseServiceTests.Age_BlocksBeforeTheStoreIsOpened`, `.Ceiling_StopsTheNextPurchaseBeforeTheStoreSheetOpens` |
| Google Play token sent, not the Unity wrapper | PASS | `GooglePlayReceiptTests` 5/5 |
| Real Unity IAP v5 adapter compiles against the installed package | PASS | `UnityIapProvider.cs` under `MOD_STORE_IAP` (asmdef versionDefines on `com.unity.purchasing` 5.4.4); 35/35 purchase tests green with it compiled in |
| `com.android.vending.BILLING` in the merged manifest | PASS | read from `base/manifest/AndroidManifest.xml` of the measure AAB |
| A real Play purchase, pending, refund and restore on a phone | NEEDS-DEVICE | no Play-signed build installed from a Play track yet |
| Realm `IapRedeem`/`IapRefundNotice` deployed and verifying with the Play service account | OWNER + BE | `docs/REALM_DEPLOY_RUNBOOK.md`; `UnityPurchaseServerGateway.NamesPending = false` only says the names are registered |

## 2. Consent, analytics and crash reporting

| Item | Status | Evidence |
|---|---|---|
| Analytics and crash reporting OFF in every region until the player opts in | PASS (changed by MT-118, owner decision) | `ConsentState.cs` `ConsentGate.AnalyticsAllowed/CrashReportingAllowed` return `saved != null && saved.x`; `ConsentDefaultOffTests` (5/5) covers MY, US, SG, JP, ID, TH, AU, DE, GB, BR, KR and an empty region; `AccountComplianceTests.EveryOtherRegion_IsOffToo_UntilTheyAnswer` |
| Switches never pre-ticked | PASS | `ConsentGate.DefaultOn` returns false; `ConsentPresenter.Show` reads it (`ComplianceModals.cs:45-46`) |
| Clear Accept / Decline of equal weight | PASS | `ComplianceModals.cs` `Btn_Accept`, `Btn_Decline` both `Primary`; `FirstRunFlowTests.DecliningThePrivacyChoices_StillReachesTheLanding` |
| Nothing queued or sent before an answer or after a decline | PASS | `ConsentDefaultOffTests.AFunnelOnTheLiveGate_QueuesAndSendsNothing_UntilAcceptance_InAnyRegion` (queue and fake gateway both empty); `FunnelTelemetryTests` 15/15; `RetentionTelemetryTests` 16/16 |
| Legacy Unity Analytics module forced off in a real build when consent is missing | PASS (code) | `TelemetrySwitch.cs:18-40` and the `BeforeSceneLoad` hook that sets `Analytics.enabled = false`, `limitUserTracking = true` |
| Crash capture follows consent | PASS (code) | `ReleaseDiagnosticsBootstrap.cs:11-24` gates `enableCaptureExceptions` and the metadata on `ConsentGate.CrashReportingAllowedNow`; re-applied when the player saves a choice (`ComplianceModals.cs` `Save`) |
| Cloud Diagnostics actually enabled, so crashes and ANRs reach the dashboard | **FAIL (OWNER config)** | `ProjectSettings/UnityConnectSettings.asset` has `m_EnableCloudDiagnosticsReporting: 0`; the code path compiles in only with `ENABLE_CLOUD_SERVICES_CRASH_REPORTING`. Needs the Services toggle on a linked UGS project |
| Whether native crash dumps stop when consent is withdrawn | NEEDS-DEVICE | stated as not verified in `ReleaseDiagnosticsBootstrap.cs:12` |
| Data Safety rows say "collected only after the player opts in" | PASS | `docs/STORE_FORMS_2026-10-21.md` analytics and crash rows updated by MT-118 |

## 3. Age gate and community rules

| Item | Status | Evidence |
|---|---|---|
| Age screen, under-13 restricted path still leads on as a guest | PASS | `FirstRunFlowTests.AnUnder13Date_ShowsTheRestrictedScreen_WhichStillLeadsOn_AsAGuest` and the other 5 tests (6/6) |
| Purchases need an answer and an adult | PASS | `AccountComplianceTests.PurchaseGate_NeedsAnAnswerAndAnAdult`; `PurchaseServiceTests.Age_BlocksBeforeTheStoreIsOpened` |
| Social features closed to under-13 and unanswered | PASS (code) | `AgeGate.SocialAllowed` (`AgeGate.cs:31`), used by the Home rail and the Social drawer |
| Community rules gate | PASS | `CommunityRulesGateTests` 6/6 |
| Report and block | PASS | MT-86 `ReportBlockAuditTests` (not re-run today) |

## 4. Account deletion

| Item | Status | Evidence |
|---|---|---|
| Four-step flow, typed phrase, neutral offline line, same request id kept on retry | PASS | `DeleteAccountFlowTests` 6/6; `AccountDeletionGatewayTests.ARetryWithTheSameRequestId_ReplaysInsteadOfRequestingTwice` |
| 30-day grace, server date wins, cancel inside the grace only | PASS | `AccountDeletionGatewayTests` 7/7 |
| Server endpoint deployed and reachable | **FAIL (OWNER + BE)** | not proven; `AccountDeletionService.ServerDataDeletionReady = false` (`AccountDeletionService.cs:19`) and `AccountLoginTests` pins it until BE-09 is verified |
| Public deletion URL live | **FAIL (OWNER)** | `PrivacyUrls.DeleteAccount = https://thebridged.co/delete-account` (`PrivacyUrls.cs:10`); the page must be published; commit 4a5548ef7 says the blanks are filled but publishing is the owner's |

## 5. Settings links and tester feedback

| Item | Status | Evidence |
|---|---|---|
| Privacy, terms, support and delete-account links come from one place, HTTPS, Malay pages in Malaysia | PASS | `PrivacyUrlsTests` 8/8 (`PrivacyUrls.cs:7-26`, `SettingsLinks.cs`) |
| Links open real pages | OWNER | pages on `thebridged.co` must be live |
| Send feedback hidden until a URL is set, parameters carry no personal data | PASS | `FeedbackLinkTests` 8/8; `Resources/Config/feedback_url.json` is empty |
| Feedback URL filled in | OWNER | the closed-test form link |
| Copy diagnostics | PASS | `FeedbackLink.CopyDiagnostics`; same facts as the URL; always shown |

## 6. Back button, pause/resume, offline start, language

| Item | Status | Evidence |
|---|---|---|
| Back router: home asks to quit, popups and leaves close themselves, battle keeps its own confirm, a popup with no Back swallows the key | PASS | `BackButtonRouterTests` 14/14 (`BackButtonRouter.cs:112`) |
| Back on every screen of the real app | NEEDS-DEVICE | the router classifies what is on screen, so it is generic; a walk of all screens needs a device or the player smoke route |
| Pause saves, resume checks the connection, duplicate pause ignored, low memory frees caches | PASS | `AppLifecycleTests` 7/7 (`AppLifecycle.cs:22,73`); stamina ticks on focus (`StaminaRegen.cs:65-66`); Cloud Save syncs on pause (`CloudSaveUi.cs:160`) |
| Pause/resume on a phone | NEEDS-DEVICE | |
| Offline start: every startup call ends within 8 s and offline is shown plainly | PASS | `OfflineStartTests` 6/6 (a Realm call that never answers returns Offline; launch grant recovery returns -1; limit never above 8 s) |
| Language chosen in Settings survives a restart, for every language the picker offers (14 today: en, ja, ko, pt-BR, es-419, de, ms, zh-Hans, id, th, fr, it, nl, pl) | PASS | new `LanguagePersistenceTests` (1/1): save, drop memory, reload, launch language equals the choice and reads translated text. It found and fixed a real bug: `PlayerSettingsCatalog` saved Italian, Dutch and Polish as English |

## 7. Build, manifest and Play requirements (client-owned)

| Item | Status | Evidence |
|---|---|---|
| Target API 36, min SDK 26, ARM64 only, AAB output | PASS | `ProjectSettings.asset:179-181,272`; `AndroidReleaseBuild.cs:99-105` |
| IL2CPP | PASS | `libil2cpp.so` (68 MB) is in the AAB; the release builder now sets it explicitly (`AndroidReleaseBuild.cs:118`) |
| 16 KB native-library alignment | PASS | every `PT_LOAD` segment of `libil2cpp.so`, `libunity.so`, `libktx_unity.so`, `libgame.so`, `libmain.so`, `libc++_shared.so`, `lib_burst_generated.so`, `libswappywrapper.so` has `p_align = 16384` (read from the AAB's ELF headers) |
| Merged manifest permissions | PASS with one check | present: `INTERNET`, `ACCESS_NETWORK_STATE`, `POST_NOTIFICATIONS`, `com.android.vending.BILLING`, `BIND_JOB_SERVICE`. No `AD_ID`, location, camera, microphone or phone-state permission. The string `android.permission.DUMP` also appears; it is most likely the AndroidX profile-installer receiver's guard, not a requested permission. Confirm with a manifest dump of the real release AAB |
| Notification permission asked only after the first reward, once | PASS | `NotificationsWiringTests` 10/10 (`TheOsPermission_IsNotAskedAtLaunch_OnlyAfterTheFirstRewardMoment_AndOnce`); `LocalNotifications.cs:234` |
| Version code increases with every release build | PASS (fixed in MT-117) | the Play AAB method now reads `ProjectSettings/AndroidVersionCode.txt` and advances it after a successful build (`AndroidReleaseBuild.cs:116-118,163`), as FR's counter already did for the development APK |
| No device-unique identifier collected | PASS | zero uses of `SystemInfo.deviceUniqueIdentifier` or an advertising id in `Assets/Scripts`; the store form already says so |
| Odds disclosed in the shop | PASS (code) | `ShopGemsScreenTests.TheScreenHasARestorePurchasesButton_AndAnOddsLink`; a capture of every purchase surface is still wanted |
| Play download under 200 MB | **FAIL** | measured 246.6 MB with `tools/cc13_play_size.ps1` (MT-119 is cutting it) |
| Release signing and Play App Signing | OWNER | keystore fields are empty by design |
| 16 KB check on Play pre-launch | OWNER | Play pre-launch report after upload |

## Counts

53 rows: PASS 40 · FAIL 4 (Cloud Diagnostics off, deletion endpoint, deletion URL publishing, Play download size) · NEEDS-DEVICE 4 · OWNER-only 5. One more NEEDS-DEVICE-style check is the `android.permission.DUMP` string (section 7).

## The five riskiest items

1. **Play download is 246.6 MB against a 200 MB limit** (FAIL). Nothing can be uploaded until this is under; MT-119 is working on it.
2. **Crash reporting is switched off in the project** (FAIL, owner config). Consent is now correct, but with `m_EnableCloudDiagnosticsReporting: 0` no crash or ANR reaches the dashboard during the closed test.
3. **Account deletion has no deployed server side or published URL** (FAIL, owner + BE). Play requires a working in-app path and a web path; the client flow is complete and tested.
4. **Real purchases have never run end to end** (NEEDS-DEVICE + BE). The client pipeline is fully tested against fakes; Play Billing on a phone and the deployed `IapRedeem` with the Play service account are unproven.
5. **Legal and feedback URLs and the signing setup are the owner's and not yet confirmed live** (OWNER). The links in Settings and on the consent screen point at pages that must exist before the closed test.
