# LOGIN PLAN for the public beta (MT room, 2026-10-18)

Owner: MT room (LOCKED_DECISIONS_REGISTER row 2026-10-18 "BETA SCOPE DECISIONS" (2)). Status: PLAN + client scaffolding. Nothing is posted, deployed or configured in any console. Facts marked NOT VERIFIED were not checked against a primary source or a device.

## 1. Decision (provider set)

| | Android | iOS |
|---|---|---|
| First run | Guest (Unity Authentication anonymous) | Guest |
| Link later | **Google**, **Facebook** | **Sign in with Apple**, **Facebook** |
| Email | Wave 2 (see 3.3) | Wave 2 |
| Not offered | Apple (no native flow) | Google (not needed; extra SDK, no benefit) |

Rules that fix the set:
- iOS: if Facebook (or Google) is offered, an equivalent login must also be offered (guideline 4.8: limits data to name + email, lets the user hide the email, no ad tracking without consent). Sign in with Apple meets all three. So on iOS Apple is mandatory whenever Facebook is shown; if Apple is not configured, Facebook is hidden on iOS (fail closed). Verified against the live guideline text.
- Guest-first satisfies 5.1.1(v): "If your app doesn't include significant account-based features, let people use it without a login" and "If your core app functionality is not related to a specific social network... you must provide access without a login or via another mechanism".
- 5.1.1(v) also requires, when a social login is used, "a mechanism to revoke social network credentials and disable data access ... from within the app": Settings needs Unlink Facebook / Unlink Google (UnlinkFacebookAsync, UnlinkGoogleAsync exist in package 3.7.3).
- 5.1.1(v) adds "An app may not store credentials or tokens to social networks off of the device": Unity Authentication receives the Facebook/Google token to verify it. Whether it persists it is NOT VERIFIED; ask Unity support before Facebook ships on iOS.

## 2. Why not Email now (3.3 detail)
The owner asked for Email and Facebook (2026-10-13). The UX91 mock shows Create Account (email + date of birth), Verify Email, Resend. Unity Authentication 3.7.3 has username/password (AddUsernamePasswordAsync) but NO email verification and NO email recovery in the package API. True email login therefore needs one of: (a) an external identity provider via SignInWithOpenIdConnectAsync (new vendor, new privacy terms, cost), or (b) a BE-built email-OTP flow in Cloud Code with a mail module (gap register says the Mail module is not built), plus sending-domain setup (SPF/DKIM on thebridged.co) and rate limiting. Size L, not S. Recommendation: Wave 2, after the first public beta build, unless the owner overrides. Until then the UX91 Email buttons are hidden by config (AccountLinkConfig already hides anything not configured).

Facebook on iOS risk (NOT an owner decision, a technical one): when the player denies App Tracking Transparency, Facebook's SDK returns a Limited Login ID token, not the access token that Unity's SignInWithFacebookAsync/LinkWithFacebookAsync expect. Unity staff said support is "under evaluation" (community report, discussions.unity.com thread, not official docs). Plan: ship Facebook on Android in the beta; on iOS ship it only after a real-device test of the denied-ATT path, otherwise hide it (Apple stays).

## 3. First-run flow (guest first, link later)
1. Landing (exists): one Continue + the Terms/Privacy line. Continue signs in anonymously (exists via UnityAuthenticationSocialService) and records consent.
2. Welcome (UX91 panel 1) is NOT a gate: it appears only when at least one provider is configured, with providers for the platform (section 1) and a clear PLAY AS GUEST action. With none configured the player never sees it.
3. Account creation or linking (any non-guest provider) shows the age step INSIDE the same flow (section 5), then the link.
4. Link prompt (exists, AccountLinkPrompt) is offered after the first won battle and from Settings > Account. NOT NOW is always visible.
5. Returning player (UX91 panel 4): shows the linked account name; Switch account opens Welcome.
6. Sign out (panel 6) writes the local save first (exists) and warns that guest progress stays on the device.

## 4. Account recovery rule
- Guest: progress lives on this device only (existing copy "guest.progress.device_only"). Uninstall or a new phone loses it. No recovery. The link prompt says so in one line.
- Linked (Google / Apple / Facebook): the same Unity player id is kept when a guest links (LinkWith*Async upgrades the anonymous player). On a new device, signing in with the same provider restores that player and its Cloud Save.
- Recovery of a lost provider account is the provider's own recovery; we hold no passwords.
- Conflict (UX91 panel 5): linking fails with AuthenticationErrorCodes.AccountAlreadyLinked (10003) when that provider identity already belongs to another player. The player chooses: "Use the other account" (SignInWith*, this guest's progress stays orphaned on the device) or "Link this account to my progress" (LinkOptions.ForceLink = true). Default highlight = use the other account when the other player has progress. No merge, ever (panel 5 states it).
- Account link limit (10004) and banned user (10009) get their own plain messages. Offline = "no connection", never a silent failure.
- Deleting an account removes the identity; the same provider can create a new account later.

## 5. Age gate placement
Owner rule 2026-10-13: no standalone age screen. Placement: month + year of birth is a field of the account step (UX91 panel 2 "Date of birth"), shown before the first non-guest link and for every provider (Apple/Google/Facebook give no birth date). Guests are not age-asked; the Landing consent line states the minimum age and the player's Continue is the acknowledgement. Under the minimum age -> UX91 panel 7 "Account restricted" (OK returns to guest play with no account features). Minimum age: proposed 13 (matches the Play target-audience draft); OWNER DECISION and counsel check, NOT VERIFIED. Today the gate is device-clock based (gap register 14); the server-validated version is BE work and is not built here.

## 6. Deletion path (store requirements)
- In app: Settings > Account > Delete Account (DeleteAccountFlow, UX85, exists, fails closed with "Deletion cannot be requested until the service is connected").
- Backend: AuthenticationService.Instance.DeleteAccountAsync() deletes only the Unity Authentication account (Unity docs: "you must delete all associated player data connected to the player's Unity Authentication account and other UGS services you use"). Cloud Save and feature records need the BE-09 deletion endpoint first. Client scaffolding is built but gated until that endpoint exists (AccountDeletionService.ServerDataDeletionReady = false).
- Web: Google Play requires a public web resource where users can request account and data deletion, referenced in the Data safety form, working even when the app is uninstalled (Google Play Help 13327111, verified). Facebook Login also requires a data-deletion instructions URL or callback. One page serves all three. Hosting: thebridged.co is the owner's domain (Search Console domain property verified 2026-10-17) but is a "Launching soon" placeholder with no policy pages. OWNER/BE: publish /privacy and /delete-account.
- Apple: in-app deletion required (5.1.1(v)); revoking Sign in with Apple tokens on deletion is server-to-server (NOT VERIFIED whether Unity does it).

## 7. What each provider needs from the owner (nothing here is done)
Common first: accept the Apple Developer Program License Agreement (Account Holder), keep package/bundle id `com.myriadofdragons` identical on every console, publish privacy-policy and deletion URLs.
- **Google (Android)**: Google Cloud project in the Bridged org; OAuth consent screen (app name, privacy URL, authorised domain thebridged.co); an Android OAuth client (package com.myriadofdragons + SHA-1 of the UPLOAD key and, once the Play app exists, the Play App Signing key); a Web OAuth client (its client id is the ID-token audience); then Unity Dashboard > Authentication > Identity Providers > Google with the client id (which id/secret exactly: NOT VERIFIED). Needs a Google sign-in SDK in the project (Credential Manager based; choice is an FR/WH task).
- **Apple (iOS)**: App ID with the Sign in with Apple capability for the bundle id of the App Store Connect record (the record found 2026-10-17 is the legacy 2016 app "Myriad of Dragons Saga" id 1117733069; its bundle id was NOT checked); Unity Dashboard Apple provider takes the bundle id (Unity supports bundle id only, not service ids; verified from docs). Needs an Apple sign-in Unity plugin and a Mac with Xcode for the build.
- **Facebook**: Meta for Developers app (business verification), Facebook Login product, Android key hashes (debug and release), iOS bundle id, Client Token, `public_profile` and `email` (standard access), privacy-policy URL, data-deletion URL, Facebook logo rules (C5). Unity Dashboard Facebook provider takes the app id and secret. Needs the Facebook SDK for Unity.
- **Email (Wave 2)**: owner picks (a) external IdP or (b) BE email-OTP; sending domain DNS records on thebridged.co; a monitored support mailbox.

## 8. Screens needed (UX91_LoginOnboarding, 7 panels; art at APPROVED_ART/SCREENS_PAINTED/Approved_2026-10-12b)
| Panel | Exists in code | Work |
|---|---|---|
| 1 Welcome | Landing Continue exists; provider list = AccountLinkConfig (labels only) | S: platform provider list from AccountProviderPolicy, PLAY AS GUEST action |
| 2 Create Account (email + DOB + ToS) | no | M for DOB + terms step (all providers); email field only in Wave 2 |
| 3 Verify Email | no | Wave 2 (L with email backend) |
| 4 Returning Player | no | S |
| 5 Link Your Progress (conflict) | AccountLinkPrompt has linked state only | M: AccountAlreadyLinked branch (service built, screen not) |
| 6 Sign Out | TryLogout exists, no confirm panel | S |
| 7 Account Restricted | no | S |
Also: Settings > Account row "Linked accounts" with Unlink (S) and the deletion link (exists).

## 9. Sizes (dev-days, one person, excluding owner console time and review waits)
| Part | Size | Built in this change |
|---|---|---|
| A Provider policy + link/unlink/delete result service, tests | S (1) | YES, compile-only |
| B Account deletion client (gated) | S (1) | YES, compile-only, gated off |
| C Google adapter (SDK + token source) | M (3) | no (needs client ids) |
| D Apple adapter (plugin + Mac build) | M (3) | no |
| E Facebook adapter (SDK, ATT path test) | M (3-4) | no |
| F Screens 2, 4, 5, 6, 7 + Settings rows | M (4) | no |
| G Age step + server validation | M (3) + BE | no |
| H Email (Wave 2) | L (8-10) + BE | no |
| I Web deletion + privacy pages | S + owner | no |
Gate order: policy/service (A, B) -> owner consoles -> adapters (C, D, E) -> screens (F) -> age server check (G) -> store forms.

## 10. NOT VERIFIED (consolidated)
Unity Dashboard field names per provider; whether Unity stores social tokens; Apple revocation on delete; Facebook Limited Login with Unity Authentication; username/password recovery behaviour; minimum age 13 and the neutral-age-gate sufficiency (legal); the legacy App Store record's bundle id; real-device behaviour of every flow (no device test was run).
