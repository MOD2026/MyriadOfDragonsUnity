# MS-64 Login Spike (Android) - 2026-10-13

Docs only. No code, csproj or credentials touched. Nothing here was run on a device or against Unity services.
Tags: **[PKG]** = VERIFIED-IN-PACKAGE-SOURCE (Library/PackageCache/com.unity.services.authentication@4e591ebe4d6b, version 3.7.3 per its package.json),
**[PKG-repo]** = verified by reading this repo's source, **[DOCS]** = FROM-DOCS / recalled Unity and Meta documentation, NOT re-fetched in this spike, **[UNTESTED]**.

## Summary
- Unity Player Accounts (email sign-up/sign-in via browser) is bundled INSIDE com.unity.services.authentication 3.7.3. No extra package needed. [PKG]
- Facebook: the auth package only takes a Facebook access-token STRING; the Facebook Unity SDK is NOT in manifest/Assets. Adding it is the main blocker. [PKG]
- Linking an anonymous player works for both (LinkWithUnityAsync / LinkWithFacebookAsync); already-linked-elsewhere = error 10003 AccountAlreadyLinked. [PKG]
- Repo has no linking code yet: AccountLinkPrompt is a fail-closed stub; provider buttons answer "not available yet". [PKG-repo]
- Session resume is built in: anonymous sign-in reuses the cached token. [PKG]

## 1. Unity Player Accounts (email)
- Namespace `Unity.Services.Authentication.PlayerAccounts`, asmdef `Unity.Services.Authentication.PlayerAccounts` (autoReferenced) under `Player Accounts/Runtime/`. [PKG]
- `PlayerAccountService.Instance` implements `IPlayerAccountService`: `StartSignInAsync(bool isSigningUp=false)`, `RefreshTokenAsync()`, `SignOut()`, props `AccessToken`, `IdToken`, `IdTokenClaims`, `IsSignedIn`, `AccountPortalUrl`, events `SignedIn`, `SignedOut`, `SignInFailed(RequestFailedException)`. [PKG]
- Flow: `StartSignInAsync` opens the SYSTEM BROWSER (Android: `Application.OpenURL` in AndroidBrowserUtils.cs, not an in-app webview); user signs up/in with email there; deep link returns; `SignedIn` fires; then pass `PlayerAccountService.Instance.AccessToken` to Authentication. [PKG]
- Auth bridge: `AuthenticationService.Instance.SignInWithUnityAsync(string token, SignInOptions)`, `LinkWithUnityAsync(string token, LinkOptions)`, `UnlinkUnityAsync()`. XML doc: token must be retrieved via PlayerAccountService. [PKG]
- Android deep link: editor post-process `AndroidBuildPostProcess` injects an intent-filter (VIEW/DEFAULT/BROWSABLE, scheme `unitydl`, host `com.unityplayeraccounts.<cloudProjectId>`) into the main activity of AndroidManifest. If settings/scheme/host are empty it only logs a warning and skips. Custom scheme/host supported via settings. [PKG]
- Settings asset `UnityPlayerAccountSettings` (Resources) holds `ClientId` + scope mask (openid, email, ...). Missing ClientId gives `PlayerAccountsErrorCodes.MissingClientId` 10102; codes span 10100-10110. [PKG]
- minSdk: project is 26 (ProjectSettings AndroidMinSdkVersion: 26). Player Accounts ships no Android native plugin (only an iOS Plugins folder), so no Gradle/EDM4U need for it. [PKG / PKG-repo]
- Package declares `unity: 2022.3`; it is already a manifest dependency here, but a Player Accounts player build on Unity 6000.5.6f1 was not run. [UNTESTED]

## 2. Facebook
- Auth API: `SignInWithFacebookAsync(string accessToken, SignInOptions)`, `LinkWithFacebookAsync(string accessToken, LinkOptions)`, `UnlinkFacebookAsync()`. IdProvider key Facebook. [PKG]
- There is NO Limited Login / OIDC-token overload on the Facebook methods; they take a plain access token string. iOS Limited Login (ATT-driven, returns an OIDC JWT, not a Graph access token) is therefore not covered; Android uses the classic access token and is unaffected. A JWT would need generic `SignInWithOpenIdConnectAsync(idProviderName, idToken)` plus a custom OIDC provider config. [PKG for signatures; Limited Login behaviour DOCS]
- Facebook Unity SDK (`Facebook.Unity.FB.LogInWithReadPermissions`, `AccessToken.CurrentAccessToken.TokenString`) is NOT present: no match in Packages/manifest.json or Library/PackageCache; Assets/Plugins and ExternalDependencyManager do not exist. [PKG-repo]
- SDK comes as a .unitypackage (or scoped registry), pulls Facebook Android SDK through EDM4U/Gradle, needs AndroidManifest `com.facebook.sdk.ApplicationId` meta-data, `FacebookActivity`, and a client token. [DOCS]
- Meta app must be Live (or user a listed tester in Dev mode) for real players. [DOCS]

## 3. Linking the current anonymous player
- Anonymous player: `LinkWithUnityAsync(PlayerAccountService.Instance.AccessToken)` or `LinkWithFacebookAsync(fbAccessToken)`. Same PlayerId is kept (documented semantic of linking; not exercised here), after which `PlayerInfo.Identities` is non-empty. [PKG for API; keep-PlayerId UNTESTED]
- `LinkOptions.ForceLink` (bool) moves a provider identity from another player onto the current one: destructive to the other account. Never default it. [PKG]
- Same family also has Google, Google Play Games, Apple, Apple Game Center, Steam, Oculus, OIDC link/unlink. Repo `AccountLinkConfig` is modelled on Google (Android) / Apple (iOS) per D84, so Google or Google Play Games is the closer match to that decision than Facebook. [PKG]
- Link throws `ClientInvalidUserState` 10000 unless signed in. [PKG]

## 4. EntityExists / already linked
- Server `ENTITY_EXISTS` is mapped to `AuthenticationErrorCodes.AccountAlreadyLinked` = 10003 (AuthenticationExceptionHandler.cs ~197-200; comment says it is the only reason ENTITY_EXISTS is returned). Catch `AuthenticationException ex when ex.ErrorCode == AuthenticationErrorCodes.AccountAlreadyLinked`. Related: `AccountLinkLimitExceeded` 10004 (second identity of same provider type). [PKG]
- Suggested resolution (proposal only): on 10003 offer "Continue with that account" -> `SignOut()` then `SignInWith*Async(token)` (existing account; `SignInOptions.CreateAccount` false is the default = SignInOnly), abandoning the anonymous profile; or cancel. Do NOT auto ForceLink. [flags PKG; flow is design]
- Repo today: `Assets/Scripts/UI/AccountLinkPrompt.cs` contains no LinkWith* call; provider buttons just set status "Account linking is not available yet."; `IsAlreadyLinked()` = `PlayerInfo.Identities.Count > 0`; "Use another account" is also the unavailable stub. `AccountLinkConfig` reads Resources/Config/account_link.json {google,apple,email}: only google (non-iOS) / apple (iOS) are added to the button list; `email` is parsed but never used; no Facebook flag. [PKG-repo]
- `Assets/Scripts/Social/UnityAuthenticationSocialService.cs` only bootstraps: use signed-in PlayerId if `IsSignedIn`, else `SignInAnonymouslyAsync()`; `MapException` classifies failures; no handling of 10003 and no link calls. [PKG-repo]

## 5. Session resume
- `SessionTokenExists` (non-empty cached token) and `SessionToken` exist. `SignInAnonymouslyAsync` XML doc: with a stored session token the player is signed back in regardless of anonymous or not, so a linked player resumes as their linked identity with no re-prompt. Code (AuthenticationServiceInternal.cs ~158-170): token present -> continue cached session; token empty -> clear and fail with a session-token-not-exists exception. [PKG]
- `ClearSessionToken()` only legal while SignedOut (else invalid-state exception). `SignOut(bool clearCredentials=false)`; with clearCredentials the cached token is dropped so the next anonymous sign-in makes a NEW player. [PKG]
- Reinstall / cleared app data / new device loses the anonymous token: why linking matters. [PKG-derived]
- Whether `PlayerAccountService.IsSignedIn` survives restart was not verified. [UNTESTED]

## Owner configuration steps
Prereq: project linked to a Unity Cloud project (cloudProjectId drives the deep-link host).
1. Unity Dashboard > Authentication > Identity Providers: Unity Player Accounts needs no secret; add Facebook with Meta App ID + App Secret. [DOCS]
2. Player Accounts: create/enable the product and a client, copy ClientId into Project Settings > Services > Player Accounts (UnityPlayerAccountSettings); register redirect `unitydl://com.unityplayeraccounts.<cloudProjectId>` (or a custom scheme matching settings); configure email verification/branding. [DOCS + PKG for scheme/host]
3. Meta developer console: create app; Android platform with package `com.myriadofdragons` and the launcher activity class; add Key Hashes (Base64 SHA1) for debug keystore, release keystore AND the Play App Signing certificate (convert the SHA1 shown in Play Console); enable Facebook Login/Single Sign On; privacy policy and data-deletion URL; ask only for public_profile; switch to Live. [DOCS]
4. Add Facebook Unity SDK to the project, run EDM4U Android resolver, fill Facebook settings (App ID, client token), verify merged manifest. [DOCS]
5. Update `Resources/Config/account_link.json` only for providers actually wired (gate is already fail-closed). [PKG-repo]

## Blockers / risks
- Facebook SDK absent: brings EDM4U, third-party Gradle deps, larger AAB, Meta privacy/data-deletion obligations. minSdk 26 should be compatible with current Facebook SDK. [absence PKG-repo; rest DOCS]
- Player Accounts browser round trip: app may be backgrounded or killed; return works only if the manifest intent-filter was injected (post-process silently skips on empty settings). Check the merged manifest of a real AAB. [PKG]
- Email via Player Accounts leaves the game for the browser; there is no in-game email/password UI. `SignInWithUsernamePasswordAsync` exists but is a separate username/password system, not email, with no verification/reset. [PKG]
- Frozen files: link state lives in UGS `PlayerInfo`, so no PlayerProfile/Save shape change should be required. [repo policy]
- Auth package targets Unity 2022.3; Player Accounts asmdef in a 6000.5.6f1 player build untested. [UNTESTED]

## NOT testable without owner credentials/device
- Any real sign-in or link: needs Dashboard ID provider config, Player Accounts ClientId, Meta App ID/secret/key hashes, test Facebook and Player Accounts users.
- Deep-link return and Custom Tab behaviour on a physical Android device; process-death recovery.
- Real 10003 behaviour with a second account; ForceLink effects; token expiry/refresh timing; PlayerId continuity after link.
- Presence of the unitydl intent-filter in a built AAB.
- Facebook SDK integration (not installed), Limited Login, Meta review gates.
- Whether `PlayerAccountService` compiles and runs in a 6000.5.6f1 Android player.
