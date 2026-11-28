# ACCOUNT + COMPLIANCE plan (MT room, 2026-10-18)

Source: docs/BETA_GAP_REGISTER_2026-10-18.md items 4 and 14; MT-9 dispatch. Nothing here is deployed, posted or configured in a console. Facts marked NOT VERIFIED were not checked against a primary source or a device. Compile-only; one capture run at the end.

## 1. What exists / what is missing / size

| # | Area | Exists today | Missing | Size |
|---|---|---|---|---|
| 1 | First-run consent (analytics, crash) | TelemetrySwitch (real builds default OFF unless release_flags.json says telemetry:true); ReleaseDiagnosticsBootstrap (only sets metadata when ENABLE_UNITY_CLOUD_DIAGNOSTICS); AgeGate stores a band in PlayerPrefs | Consent screen, a consent store, region policy, the two readers | M |
| 2 | Account deletion UI | DeleteAccountFlow (UX85, 4 steps, fails closed); AccountDeletionService (client, gated); BE module CloudCode/Account (RequestAccountDeletion, GetAccountDeletionStatus, RequestAccountDataExport; default store deliberately unavailable) | Re-auth step, type-to-confirm, status/pending state, result screen, client gateway to the BE module, neutral offline copy | M |
| 3 | Data export | BE function RequestAccountDataExport (returns ExportRequestId) | Client gateway, request/received screen. NO status or download function exists on the server | S (UI) + BE |
| 4 | Settings legal + About | SettingsLinks (terms, privacy_policy, support, deletion_request; empty hides in Available()); Settings HELP AND LEGAL card with 3 fixed buttons that toast when empty | Licences, About (version, build), example config, a page that hides empty rows | S |
| 5 | Age / purchases | AgeGate (13+, band only, social gated by SocialAllowed); no purchase gate | PurchaseGate (pure) + AgeGate.CanPurchase() for the IAP screens | S |
| 6 | Email login (Wave 2) | nothing | see section 7 | L |

## 2. Consent design (item 1)
- Screen before the Landing (real build, not the review build, not DEMO): Scene_Castle_Moon plate, LoginOnboarding3DV1 kit. Neutral wording, two switches (Analytics, Crash reports), buttons ACCEPT, DECLINE, MANAGE (Manage opens the switches; SAVE CHOICES). Decline has equal prominence to Accept (EU practice; NOT a legal opinion).
- Region from the device (RegionInfo.CurrentRegion). Opt-in regions: EU 27 + IS, LI, NO (EEA), GB, BR, KR; an unknown region is treated as opt-in (privacy-first). In those regions both switches default OFF and NOTHING is collected until the player saves a choice. Elsewhere the defaults are ON and collection before the screen is allowed.
- Store: NEW file consent.json under Application.persistentDataPath (PlayerProfile is frozen). Not tied to the account: it survives sign-out and a save reset, like StartupConsent. Versioned so a wording change can re-ask.
- Readers: ConsentGate.AnalyticsAllowed and ConsentGate.CrashReportingAllowed. TelemetrySwitch.Enabled must AND with the first; ReleaseDiagnosticsBootstrap must return before SetUserMetadata when the second is false. BOTH FILES ARE OUTSIDE THIS ROOM'S OVERRIDE: reservation requested (section 6).
- Hard limit (NOT VERIFIED): ReleaseDiagnosticsBootstrap runs BeforeSceneLoad, i.e. before the consent screen can exist; the consent file is read synchronously there, so a player who already answered is honoured from launch; a first launch in an opt-in region is "no consent yet" = off. Unity Cloud Diagnostics itself (crash upload) is enabled by the define ENABLE_UNITY_CLOUD_DIAGNOSTICS and the dashboard, not by code: whether it can be switched off at runtime after init is NOT VERIFIED; the safe route is to not define it in builds shipped to opt-in regions or to call the package's runtime opt-out if present.
- Owner: wording approval (ST), the region list (legal), and whether Decline is allowed to still play (it is: no gate).

## 3. Account deletion (item 2)
Screens (LoginModalBase kit): Explain (what is deleted / what may be kept, from DeleteAccountFlow.DeletedData and RetainedCopy) -> Re-authenticate (linked accounts only: a fresh provider token through LoginProviderConfig.TokenSource; a guest has nothing to re-authenticate and skips it) -> Confirm (type DELETE) -> Result. Status view when the server reports a pending request.
- Server calls: Cloud Code module "Account": RequestAccountDeletion {Confirmation, ExpectedStateVersion, RequestId}, GetAccountDeletionStatus. Client gateway fails closed: network off, any exception, any non-success result shows ONE neutral line ("We couldn't process this right now. Please try again later.") and changes nothing locally.
- GRACE PERIOD: the BE README says no cancel function exists "because ACCOUNT_DELETION_AND_DATA_2026-10-12.md defines no approved grace period". The dispatch asks for 30 days with a Cancel state. The UI for the grace/cancel state is built but SWITCHED OFF (AccountCompliancePolicy.GraceDays = 0, CancelSupported = false) so the app never promises something the server cannot do. To enable: owner/legal approve the period, BE adds CancelAccountDeletion, then set the two constants.
- Typed phrase: the existing flow uses "DELETE MY ACCOUNT"; the dispatch says DELETE. The new flow uses DELETE (shorter, same intent); the old DeleteAccountFlow stays for the review build.
- Web path (store requirement): SettingsLinks.deletion_request URL; owner must publish the page.

## 4. Data export (item 3)
Request screen -> "Request received" with the ExportRequestId. The server contract has no status or download function, so READY cannot be known: the Ready state is built and shown only if the server answers State "Ready"; otherwise the screen says the player will be told when it is ready (delivery channel = BE/owner decision, e.g. email or Mail module). NOT VERIFIED against a deployed server.

## 5. Settings legal + About, purchase gate (items 4, 5)
- settings_links.json gains "licences"; settings_links.example.json holds placeholders; an empty or non-http(s) value hides the row everywhere (a new Legal and About page lists only real links). The Settings HELP CENTER button opens that page (it never dead-ends); TERMS/PRIVACY buttons stay but a reservation for Settings layout (hide-when-empty) is noted.
- About: product name, Application.version, build id (Application.buildGUID), the region code used for consent.
- PurchaseGate: allowed only when the age question has been answered AND the player is 13 or over. A guest who never gave a date of birth is NOT allowed to buy: the IAP screens route them to Create Account (the date of birth step) first. AgeGate.CanPurchase() forwards to it: AgeGate.cs is outside this room's override (reservation requested).

## 6. Reservations requested (CC13)
1. Assets/Scripts/Metagame/TelemetrySwitch.cs: AND with ConsentGate.AnalyticsAllowed (3 lines).
2. Assets/Scripts/Diagnostics/ReleaseDiagnosticsBootstrap.cs: return when !ConsentGate.CrashReportingAllowed (2 lines).
3. Assets/Scripts/UI/AgeGate.cs: add CanPurchase() (1 line).
4. Settings layout for hide-when-empty buttons (UX/WH): not edited in this change.
Held under the existing override: StartupSoftLandingPresenter.cs (consent before Landing), SettingsPresenter.cs (Delete Account, HELP CENTER).

## 7. Email login, Wave 2 (plan only)
- Why not now: Unity Authentication 3.7.3 has username/password but no email verification or recovery (see LOGIN_PLAN section 2).
- Provider options: (A) an OpenID Connect identity provider with email sign-in (Auth0, Firebase Auth, Cognito, Clerk): SignInWithOpenIdConnectAsync / LinkWithOpenIdConnectAsync; cost per monthly active user, a new data processor to list in the privacy policy; (B) BE email one-time-code in Cloud Code plus a mail sender (needs the Mail module, SPF/DKIM on thebridged.co). Recommendation: (A) for speed, decide with BS on cost per MAU. NOT VERIFIED: pricing, and whether the chosen provider's ID token plugs into Unity's OIDC provider config.
- Flows: Create Account (email + date of birth: the DOB step already exists) -> Verify Email (send link/code, resend with a cooldown, change address) -> signed in; Sign in; Forgot password / lost code; change email; link email to a guest; unlink; delete.
- Screens: UX91 panels 2 (email field) and 3 (Verify Email) are the only missing ones; the plates and scenes exist.
- Owner must provide: provider choice and account, sending domain DNS, support mailbox, legal text for the processor.
- Size: L (8 to 10 dev-days) client + BE.

## 8. What the owner must provide
Privacy policy and terms URLs, the deletion-request web page, a support URL, a licences page, consent wording approval, the region list sign-off, the grace-period decision, a BE deployment of the Account module with a real authority store, email provider choice (Wave 2).

## 9. NOT VERIFIED
Cloud Code result field casing (camelCase vs PascalCase) against a deployed module; whether Cloud Diagnostics can be switched off at runtime; legal sufficiency of the consent screen, the region list and the age rule; behaviour on a real device (region detection, file path); everything about the live deletion and export servers.
