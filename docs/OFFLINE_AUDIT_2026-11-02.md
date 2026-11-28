# Offline-first network audit — closed-test build

Date: 2026-11-02  
Checkout: detached integration HEAD `739a17a5d5f93dda20e6e8feeaf182143db3fa49`  
Scope: `Assets/Scripts/**`; no deployment and no Unity run.

## Result

`Assets/Resources/Config/release_flags.json` sets `social_network`, `realm`, `wallet`,
`account`, `mail`, `guild`, `chat`, `friends`, `safety`, `daily_login`, `world_map`,
`vein_relay` and `telemetry` to `false`. `ReleaseFlags.RouteEnabled` requires both the
Realm gate and the route's module gate (`Assets/Scripts/Realm/RealmGateway.cs:93-94`).
Therefore no Unity Services, Authentication, Cloud Code or Cloud Save request is made
by the closed-test network surfaces. The local World Map gateway is deliberately an
in-memory fallback when its gate is off; it is not a network call.

## Call-site matrix

| Call family / file:line | Guard | Timeout | Main-thread / first-screen behavior | Verdict |
|---|---|---|---|---|
| Realm Cloud Code, `RealmGateway.cs:96-110` (Guild, Mail, DailyLogin, Safety, Account, Chat and generic Realm routes) | `RouteEnabled` at `:100`; module mapping at `:81-90` | `NetworkTimeout.Run`, max 8 s, `:101-102,123-155` | Awaited asynchronously with `ConfigureAwait(false)`; callers receive offline/null | PASS; closed flag returns before auth/Cloud Code |
| World Map Cloud Code, `WorldMapGateway.cs:170-183` | World Map module gate at `:170`; global master gate is part of the module gate | `NetworkTimeout.Run` at `:172`; shared limit is 8 s | Gateway call is async; local fallback is used when the flag is off | PASS for closed build |
| Mail Cloud Code, `MailGateway.cs:149-165` | Mail gate and `ModuleDeployed` check at `:149-152` | bounded helper at `:161` (8 s in the current file) | Async gateway path; unavailable result when disabled/not deployed | PASS for closed build |
| Frontier/CC10 Cloud Code, `Cc10FrontierGateway.cs:65-76,117-122` | `ModuleDeployed` plus master network gate | `Task.WhenAny` timeout in each adapter (`:74-76,120-122`) | Async adapter; not entered with master gate false | PASS for closed build |
| Friends Cloud Code, `FriendsGateway.cs:76-116` | Friends module gate before initialization/call at `:76,88,101` | **No local `NetworkTimeout.Run` around the enabled call**; feature is unreachable with the shipped flags | Async, but enabled-build timeout is not proven here | CLOSED-BUILD PASS; enabled-build follow-up required |
| Bazaar Cloud Code, `BazaarGateway.cs:86-155` | Master gate before initialization/call at `:86,98,111,124,134` | **No local `NetworkTimeout.Run` around the enabled call**; feature is unreachable with the shipped flags | Async, but enabled-build timeout is not proven here | CLOSED-BUILD PASS; enabled-build follow-up required |
| Guild Expedition Cloud Code, `GuildExpeditionGateway.cs:157-198` | Master gate before initialization/call at `:157,172,184` | **No local `NetworkTimeout.Run` around the enabled call** | Async; not reachable in closed build | CLOSED-BUILD PASS; enabled-build follow-up required |
| Permit Cloud Code, `PermitWeekKeyGateway.cs:58-86` | Master gate before initialization/call at `:58,71` | **No local `NetworkTimeout.Run` around the enabled call** | Async; not reachable in closed build | CLOSED-BUILD PASS; enabled-build follow-up required |
| Social Safety Cloud Code, `UnityAuthenticationSocialService.cs:710-732` | Safety module gate at `:713,725` | **No local `NetworkTimeout.Run` around the direct call** | Async; not reachable with `safety=false` | CLOSED-BUILD PASS; enabled-build follow-up required |
| Retention telemetry Cloud Code, `RetentionTelemetryGateway.cs:74-113` | Telemetry switch, telemetry module gate and deployment gate at `:79-83` | Outbox hard deadline 8 s at `RetentionTelemetryOutbox.cs:37-42,79-107`; gateway call is awaited by the bounded outbox | Fire-and-forget callers do not block; disabled outbox does no file/network work (`:60-62,82`) | PASS; the former missing `FlushAsync` timeout is fixed |
| Cloud Save load/save, `CloudSaveProviders.cs:175-202` | `CloudSaveServices.Available` and Account gate (`ClosedTestFlagsTests.cs:40-44`) | `NetworkTimeout.Run`, 8 s, at `:185,201` | Service is not available in the closed configuration | PASS for closed build |
| Wallet Cloud Code, `WalletModels.cs:153-179` | Wallet gate before the wrapped calls at `:166-179` | `NetworkTimeout.Run`, 8 s, at `:167,179` | Async; store/IAP is also off | PASS for closed build |
| Unity Authentication bootstrap, `UnityAuthenticationSocialService.cs:909-925` | Master network gate at `:911-912` | Bootstrap itself has no independent 8 s wrapper; it is not entered when the master gate is false | No closed-test call; enabled-path timeout remains unproven | CLOSED-BUILD PASS; enabled-build follow-up required |
| Account linking/deletion Authentication calls, `AccountLinkService.cs:62-106` | Reached only from the account-link UI; the bootstrap master gate is checked by `EnsureSessionAsync` at `:59-60` | Provider link/delete calls have no independent timeout in this file | Not part of closed first-screen flow; provider actions are user initiated | CLOSED-BUILD PASS; enabled-build follow-up required |

Static scan found no `UnityWebRequest`, `HttpClient`, `HttpRequestMessage` or direct
analytics network API in `Assets/Scripts/**`; Cloud Code is the network transport.

## Plain-logic evidence

- `Assets/Tests/Editor/ClosedTestFlagsTests.cs:20-28` asserts every network module is
  disabled, the master switch is false, and IAP is unavailable.
- `Assets/Tests/Editor/WorldMapGatewayTests.cs:181-196` asserts a gated World Map call
  makes no call when off and a never-answering call returns offline within the shortened
  timeout when enabled.
- `Assets/Tests/Editor/OfflineStartTests.cs:34-84` asserts the timeout ceiling is 8 s,
  a never-answering Realm call returns offline, and startup network call sites use the
  timeout helper.
- `Assets/Tests/Editor/ClosedTestFlagsTests.cs:40-44` asserts Cloud Save is unavailable
  when the Account module is off.

No Unity tests were run for this audit (static/plain-logic review only). The existing
tests are the source evidence; they are not re-run here.

## First launch and captive portal

In airplane mode, the shipped flags prevent network initialization and the game proceeds
with its local save. Network surfaces remain unavailable/hidden; no account, Cloud Save,
Cloud Code or telemetry request is attempted. The first screen is therefore not held by
network I/O.

On captive-portal Wi-Fi, the same flag-off behavior applies: the game does not attempt to
authenticate or call a service, so it does not open the portal or wait for it. If a future
build enables a network flag, the covered gateway calls fail closed after the bounded
timeout and show their existing neutral offline/unavailable state; captive-portal UX is
not implemented by this audit.

## Remaining ownership note

The closed-test verdict is PASS because all affected routes are unreachable. Before any
network flag is enabled, BE/WH should add an 8-second wrapper around the enabled-only
Friends, Bazaar, Guild Expedition, Permit, direct Social Safety and Authentication
bootstrap/provider paths listed above. `WorldMapRealmScreen.cs:43,193,210,279-280,303,
323,350,491` also uses `GetAwaiter().GetResult()` when World Map is enabled; this is a
client/UI main-thread issue, not a closed-test network call, and should be removed before
that feature is enabled. No BE-owned runtime fix was made because the closed build has no
reachable missing guard or timeout.
