# First-run flow (MT-49 step 1)

Verified from code on 2026-10-20 (paths under `Assets/Scripts/`, line numbers at that commit). Tests: `Tests/Editor/FirstRunFlowTests.cs`.

The order is **language -> consent -> Landing -> (Welcome: guest or sign-in -> age only when a provider is chosen) -> Home -> opening story**. It differs from "language -> consent/age -> guest or sign-in" in one deliberate way: a guest is never asked for a date of birth (owner decision 2026-10-13, `StartupSoftLandingPresenter.cs:285`), so the age question sits inside the sign-in path, not before it.

| # | Step | Where | Can it be skipped or repeated? |
|---|---|---|---|
| 1 | **Language**: no screen. The device language picks a table before any scene (`StringTable.cs:61`), a saved choice applies after the scene loads (`StringTable.cs:64`); the Settings chip changes it later. A fresh phone starts in its own language; an English default in the profile is not read as a choice. | `UI/StringTable.cs` | not a screen |
| 2 | **Consent** (region-aware privacy choices), real build only, before the Landing: shown while `ConsentGate.NeedsPromptNow` (`UI/StartupSoftLandingPresenter.cs:71`, `ConsentPresenter.Show` at `:73`). ACCEPT, DECLINE and MANAGE all save a choice, and `BuildStartupUI` (`:101`) runs only after it is saved. | `UI/StartupSoftLandingPresenter.cs`, `UI/ComplianceModals.cs` | cannot be skipped (no close); never repeated once saved |
| 3 | **Landing**: terms line and CONTINUE. CONTINUE records the terms acknowledgement (`:283`). | `UI/StartupSoftLandingPresenter.cs` | CONTINUE is required |
| 4 | **Welcome**: shown only when a provider is configured and integrated, the player is not linked, accounts are allowed and the player has not already chosen guest (`:291`, `UI/LoginProviderConfig.cs` `ShouldShowWelcome`). PLAY AS GUEST is always one tap and is remembered (`UI/LoginFlowController.cs:121`). **Fixed in MT-49:** before, a guest saw the Welcome screen on every launch. | `UI/LoginFlowController.cs`, `UI/LoginProviderConfig.cs` | skippable only by choosing guest; no longer repeated for a guest |
| 5 | **Age** (date of birth): asked inside Create Account when a provider is first chosen (`UI/LoginFlowController.cs:81`, answered at `:91`). An under-13 date shows the Restricted screen, then guest play. Social screens stay closed until the age is answered and the player is old enough (`UI/AgeGate.cs:31`). | `UI/LoginFlowController.cs` | asked once (`AgeGate.HasAnswered`); a guest is never asked |
| 6 | **Returning player**: an already-linked player whose cloud holds progress this device lacks sees LOAD MY PROGRESS (`UI/StartupSoftLandingPresenter.cs:302`). | `UI/CloudSaveUi.cs` | only for linked players |
| 7 | **Home built** and the loading sigil hidden (`UI/StartupSoftLandingPresenter.cs:311`); a fresh player is flagged for the opening story (`:337`). | `UI/StartupSoftLandingPresenter.cs` | not skippable |
| 8 | **Opening story**: Home's `Start()` (`UI/HomePagePresenter.cs:318`) starts it when onboarding is incomplete (`:351`, `IsOnboardingIncomplete` at `:103`, `OnStartTutorialClicked` at `:2822`). Finishing or skipping it records the chapter as seen (`OnTutorialStoryCompleted` `:2857`, `MarkChapterSeen` `:2867`), so it never starts again; a second tap while it plays is ignored. If the app is closed mid-story it starts again next launch (it was not finished). | `UI/HomePagePresenter.cs` | the story has its own SKIP; once seen it never repeats |

Other starts of the same story (Campaign object on Home, Quests GO, Settings "replay tutorial") are guarded by `IsOnboardingIncomplete` or are an explicit replay.

How to play: the opening story hands off into the Stage 1-1 tutorial battle (`HomePagePresenter.cs` `BeginCampaignOnboarding`); there is no separate How to play screen.

## Offline start (MT-49 step 3)

Home opens from the local save with no network. Every call on the startup path that waits on the network is limited to 8 s (`Realm/RealmGateway.cs` (NetworkTimeout), `MaxMs = 8000`); a late answer is dropped, the caller sees "offline" and the screens show `OfflineRetryState.Line` ("We can't connect right now. Check your connection and try again.").

| Call | Where | Limit |
|---|---|---|
| Realm sign-in + Cloud Code (all Realm routes, grant recovery at launch, daily login, mail through Realm) | `Realm/RealmGateway.cs` `CallRawAsync` | 8 s |
| Wallet balance / spend | `Purchasing/WalletModels.cs` | 8 s |
| Account export / deletion | `Account/AccountServerGateway.cs` | 8 s |
| Cloud save read / write | `Account/CloudSaveProviders.cs` | 8 s |
| Chat history / post | `Metagame/ChatSocialGateway.cs` | 8 s |
| Mail module calls | `Frontier/MailGateway.cs` `TimeoutMs` | 8 s (was 15 s) |
| Telemetry flush | `Metagame/RetentionTelemetryOutbox` `FlushDeadline` | 8 s (already) |

Test: `OfflineStartTests` (a transport that never answers). Store purchase recovery at launch reads the local ledger only.
