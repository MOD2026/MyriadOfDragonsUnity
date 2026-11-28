# Release SDK Inventory — 2026-10-14

Read-only inventory for the real, non-DEMO player build. Audited checkout HEAD: `30b65d74f7dc1ccbbee224ab8880cf5f23decc65`.

This is source/config evidence, not a network capture. Any statement marked `UNVERIFIED` needs a driven REAL-build trace using `tools/network_watch.ps1`.

## 1. Packages shipped by the player

Direct package versions are from `Packages/manifest.json`; resolved versions and transitive packages are from `Packages/packages-lock.json`. Editor-only tooling and test packages are listed for completeness but are not expected in the player payload.

| Package | Resolved version/source | Player relevance and documented behavior | Off-device transmission | Evidence |
|---|---|---|---|---|
| `com.unity.2d.sprite` | 1.0.0, builtin | Sprite runtime/editor support | No player network API identified | `Packages/manifest.json`; builtin package |
| `com.unity.2d.tilemap` | 1.0.0, builtin | Tilemap runtime support | No | manifest; lock |
| `com.unity.ai.navigation` | 2.0.14, registry | Navigation runtime/editor support | No | manifest; lock |
| `com.unity.analytics` | 3.8.2, registry; pulls `com.unity.services.analytics` 6.3.0 | Unity Analytics package | **UNVERIFIED**; real-build kill switch exists | manifest; `Assets/Scripts/Metagame/TelemetrySwitch.cs:7-42`; `ProjectSettings/ProjectSettings.asset:97` |
| `com.unity.collab-proxy` | 2.13.3, registry | Editor collaboration tooling | No player use identified | manifest; lock |
| `com.unity.ide.rider` | 3.0.38, registry | Editor IDE integration | No | manifest; lock |
| `com.unity.ide.visualstudio` | 2.0.26, registry | Editor IDE integration | No | manifest; lock |
| `com.unity.multiplayer.center` | 1.0.1, builtin | Editor/multiplayer tooling | No player call identified | manifest; lock |
| `com.unity.purchasing` | 4.15.1, registry | IAP APIs; current code has Gem/local catalogue paths. UPDATED 2026-10-18 (owner): real-money IAP is NOT in Build 2 and IS in the public beta; no store initialisation exists in code today | **UNVERIFIED**; no store/network trace performed | manifest; lock; `docs/Shop_V1_RELEASE_CONTRACT.md:76` |
| `com.unity.services.authentication` | 3.7.3, registry | Anonymous/account authentication | **Yes when a gated social/network route is enabled; otherwise no code path proven at launch** | manifest; `UnityAuthenticationSocialService.cs:898-948`; `ReleaseFlags.cs:7-31` |
| `com.unity.services.cloudcode` | 2.10.4, registry | Cloud Code gateway calls | **Yes when a gated gateway is enabled; otherwise fail-closed** | manifest; gateway call sites listed below |
| `com.unity.services.core` | 1.18.0, registry | Unity Services initialization substrate | **UNVERIFIED at package level; code initializes only behind route gates** | manifest; `ReleaseFlags.cs:7-31` |
| `com.unity.test-framework` | 1.7.0, builtin/registry | Tests only | No player use | manifest; lock |
| `com.unity.timeline` | 1.8.12, registry | Cinematic/runtime timeline support | No network behavior identified | manifest; lock |
| `com.unity.ugui` | 2.5.0, builtin | Runtime UI | No | manifest; lock |
| `com.unity.xr.legacyinputhelpers` | 3.0.1, registry | Input/XR support | No network behavior identified | manifest; lock |
| `com.unity.modules.accessibility` | 1.0.0, builtin | Accessibility module | No network behavior identified | manifest |
| `com.unity.modules.adaptiveperformance` | 1.0.0, builtin | Device performance adaptation | No network behavior identified | manifest |
| `com.unity.modules.ai` | 1.0.0, builtin | AI/navigation runtime | No | manifest |
| `com.unity.modules.androidjni` | 1.0.0, builtin | Android Java/native bridge | No independent endpoint identified | manifest |
| `com.unity.modules.animation` | 1.0.0, builtin | Animation runtime | No | manifest |
| `com.unity.modules.assetbundle` | 1.0.0, builtin | Asset bundles | No | manifest |
| `com.unity.modules.audio` | 1.0.0, builtin | Audio runtime | No | manifest |
| `com.unity.modules.cloth` | 1.0.0, builtin | Cloth runtime | No | manifest |
| `com.unity.modules.director` | 1.0.0, builtin | Playables/timeline support | No | manifest |
| `com.unity.modules.imageconversion` | 1.0.0, builtin | Image conversion | No | manifest |
| `com.unity.modules.imgui` | 1.0.0, builtin | Editor/runtime immediate UI | No | manifest |
| `com.unity.modules.jsonserialize` | 1.0.0, builtin | JSON serialization | No | manifest |
| `com.unity.modules.particlesystem` | 1.0.0, builtin | VFX particles | No | manifest |
| `com.unity.modules.physics` | 1.0.0, builtin | 3D physics | No | manifest |
| `com.unity.modules.physics2d` | 1.0.0, builtin | 2D physics | No | manifest |
| `com.unity.modules.physicscore2d` | 1.0.0, builtin | 2D physics core | No | manifest |
| `com.unity.modules.screencapture` | 1.0.0, builtin | Capture support | No automatic transmission identified | manifest |
| `com.unity.modules.terrain` | 1.0.0, builtin | Terrain runtime | No | manifest |
| `com.unity.modules.terrainphysics` | 1.0.0, builtin | Terrain physics | No | manifest |
| `com.unity.modules.tilemap` | 1.0.0, builtin | Tilemap runtime | No | manifest |
| `com.unity.modules.ui` | 1.0.0, builtin | Legacy UI | No | manifest |
| `com.unity.modules.uielements` | 1.0.0, builtin | UIElements support | No | manifest |
| `com.unity.modules.umbra` | 1.0.0, builtin | Occlusion data | No | manifest |
| `com.unity.modules.unityanalytics` | 1.0.0, builtin | Legacy Analytics module | Disabled in real builds when telemetry is off; runtime confirmation still needs trace | manifest; `TelemetrySwitch.cs:28-42` |
| `com.unity.modules.unitywebrequest` | 1.0.0, builtin | HTTP transport used by UGS/IAP | Transport only; destinations depend on caller | manifest |
| `com.unity.modules.unitywebrequestassetbundle` | 1.0.0, builtin | AssetBundle HTTP transport | No independent transmission | manifest |
| `com.unity.modules.unitywebrequestaudio` | 1.0.0, builtin | Audio HTTP transport | No independent transmission | manifest |
| `com.unity.modules.unitywebrequesttexture` | 1.0.0, builtin | Texture HTTP transport | No independent transmission | manifest |
| `com.unity.modules.unitywebrequestwww` | 1.0.0, builtin | Legacy WWW transport | No independent transmission | manifest |
| `com.unity.modules.vectorgraphics` | 1.0.0, builtin | Vector rendering | No | manifest |
| `com.unity.modules.vehicles` | 1.0.0, builtin | Vehicle physics | No | manifest |
| `com.unity.modules.video` | 1.0.0, builtin | Video playback | No | manifest |
| `com.unity.modules.wind` | 1.0.0, builtin | Wind simulation | No | manifest |
| `com.unity.modules.xr` | 1.0.0, builtin | XR runtime | No network behavior identified | manifest |

Resolved transitive player-relevant packages include `com.unity.services.analytics` 6.3.0, `com.unity.services.wire` 1.4.4, `com.unity.nuget.newtonsoft-json` 3.2.2, `com.unity.modules.unitywebrequest`, `com.unity.modules.androidjni` and `com.unity.modules.jsonserialize`. The remaining lock entries are editor/test or runtime support libraries with no independent collection behavior identified. Package presence alone is not proof that a service transmits data.

## 2. Plugins, native libraries and service initialization

No authored `Assets/Plugins` directory or Android plugin manifest/library was found outside generated/build intermediates. Unity’s package-provided Android dependencies remain possible and need a generated APK/AAB dependency report for final confirmation.

| Service/call | Location | REAL-build gate | Finding |
|---|---|---|---|
| Unity Services initialization | `Social/UnityAuthenticationSocialService.cs:921-932`; gateway helpers in Friends, Bazaar, Chat, Guild Expedition, Permit, Frontier and Mail | `ReleaseFlags.SocialAndNetworkEnabled` at each route; real build defaults false unless `Resources/Config/release_flags.json` sets `social_network:true` | Not a first-launch call found; route-driven only. A real build with the flag enabled can initialize UGS. |
| Anonymous Authentication | `UnityAuthenticationSocialService.cs:898-948`; gateway helpers listed above | Social/network gate | Anonymous auth can transmit an anonymous account/device-linked identifier when route is enabled. Exact payload requires trace. |
| Cloud Code | Gateway `CallModuleEndpointAsync` sites in `FriendsGateway.cs`, `ChatSocialGateway.cs`, `BazaarGateway.cs`, `GuildExpeditionGateway.cs`, `PermitWeekKeyGateway.cs`, `Cc10FrontierGateway.cs`, `MailGateway.cs`, `RetentionTelemetryGateway.cs` | Social/network gate; telemetry additionally requires `TelemetrySwitch.Enabled` | Fail-closed when disabled. Enabled-route payloads are route-specific and require trace. |
| Cloud Save | No Unity client `CloudSave` API call found in `Assets/Scripts` | N/A | No client Cloud Save initialization/call proven. CloudCode modules may use server-side stores when enabled. |
| Unity Analytics | No script initialization call found; `TelemetrySwitch.DisableAnalyticsInRealBuild()` runs before scene load | `TelemetrySwitch.Enabled`; real default false | Code disables legacy Analytics and tracking in a real build when telemetry is off. Package-level automatic behavior remains a trace item. |
| IAP | `com.unity.purchasing`; local purchase/catalogue code in `ShopPresenter.cs` | No `UnityPurchasing.Initialize` call found in scan | Store SDK behavior and billing network activity are **UNVERIFIED** without a real Android build. |
| Ads | No Advertisement package/API found | N/A | No ads SDK evidence found. |
| Crash reporting | No Crashlytics/Unity Cloud Diagnostics package or explicit initialization found | N/A | No crash-reporting transmission proven; native Unity player diagnostics remain **UNVERIFIED**. |
| Remote Config | No Remote Config package/API found | N/A | No Remote Config call found. `release_flags.json` is a local Resources asset. |
| Retention telemetry | `RetentionTelemetryGateway.cs:74-106` | Both `TelemetrySwitch.Enabled` and `ReleaseFlags.SocialAndNetworkEnabled` | Disabled by default in a real build; when enabled, initializes UGS/auth and sends queued telemetry via Cloud Code. |

## 3. Android permissions

No authored Android manifest or Android plugin permission declaration was found in the scanned project tree. The final merged manifest is generated by Unity/packages and must be inspected from the actual APK/AAB. Expected/configurable sources are:

| Permission | Why it may appear | Evidence/status |
|---|---|---|
| `android.permission.INTERNET` | UnityWebRequest, UGS Authentication/Cloud Code, and store SDK networking | Package/runtime implication; **UNVERIFIED** until merged manifest is inspected |
| `android.permission.ACCESS_NETWORK_STATE` | Network availability checks by Unity/UGS/store SDK | **UNVERIFIED** generated dependency |
| `com.android.vending.BILLING` | Unity Purchasing/Google Play billing | `com.unity.purchasing` is present; **UNVERIFIED** until Android dependency/merged manifest inspection |
| Advertising ID permission | Only if an advertising/measurement SDK contributes it | No Ads package/API found; likely absent, but **UNVERIFIED** without merged manifest |
| Notifications/storage/location/camera/microphone/contacts | No source/plugin declaration found | No evidence requested by current code; final merged manifest still authoritative |

## 4. Data-safety inventory

| Data type | Collected by | Transmitted off device in a REAL first build | Evidence |
|---|---|---|---|
| Email | No email API or field found in release client scan | No code-proven path | No email service/package found; real-build trace recommended |
| Player Account ID | Unity Authentication / Cloud Code when enabled | **UNVERIFIED; yes on enabled social/network route** | `UnityAuthenticationSocialService.cs:944-948`; gateway calls; needs `tools/network_watch.ps1` |
| Anonymous auth ID | Unity Authentication | **UNVERIFIED; yes when anonymous sign-in executes** | `SignInAnonymouslyAsync` call sites; gate evidence above |
| Age month/year | No release-client transmission found | No code-proven path | No matching release call found; inspect any account/age UI in real build if enabled |
| Gameplay/progress | Local save by default; Cloud Code payloads on enabled social/network features | **UNVERIFIED** | Local `PlayerProfile`/SaveSystem; route-specific Cloud Code payloads require trace |
| Device IDs | Unity Services/Authentication or platform SDK may derive identifiers | **UNVERIFIED** | Package behavior cannot be proven from source alone; needs real-build trace |
| Diagnostics/crash | No explicit crash SDK found | **UNVERIFIED** | No Crashlytics/Diagnostics package/API found; Unity/player platform behavior needs trace |
| Purchase history | Unity Purchasing if store initialization is added/triggered | **UNVERIFIED** | Package present; no explicit initialization call found |
| Advertising ID | No Ads package/API found | No code-proven path; **UNVERIFIED** in merged Android manifest | No Ads evidence; inspect generated manifest |

## 5. Future privacy-page changes

The privacy page and store disclosures would change if any of the following are enabled or added:

- `Resources/Config/release_flags.json` sets `social_network:true`: anonymous Authentication, Player ID, Cloud Code route payloads, and associated account/progress data become relevant.
- `release_flags.json` sets `telemetry:true`: retention telemetry, Unity Services initialization, authentication and Cloud Code telemetry transmission become relevant.
- Any real Unity Purchasing initialization/store settlement is enabled: purchase history, billing identifiers, receipts and Google Play billing disclosures need review.
- Unity Analytics is enabled or the telemetry kill switch is bypassed: analytics events, device/app data and Unity tracking disclosures need review.
- Crash reporting/Unity Diagnostics/Crashlytics is added or enabled: crash logs, device identifiers and diagnostics disclosures need review.
- Ads or an attribution SDK is added: advertising ID, device identifiers, profiling and ad-personalization disclosures need review.
- Cloud Save or server persistence is wired from the client: stored profile/progress fields and account linkage need review.
- Email, age/date-of-birth, contacts, microphone, camera, location, notifications or social-account linking is added: the corresponding data category and Android permission disclosures need review.
- Any server-backed Friends, Chat, Guild, Bazaar, Permit, Frontier, Mail or Research route is enabled: account IDs, user-generated content, social graph and gameplay/progress payloads need route-specific review.

## Limitations and next evidence step

This inventory does not claim that a package can never transmit data. It records source/config evidence only. The three largest unknowns are: (1) the final merged Android manifest and package dependency permissions; (2) automatic behavior of Unity Analytics/Purchasing/UGS packages in the exact REAL build; and (3) the exact payload fields emitted by enabled Authentication/Cloud Code/telemetry routes. Resolve these with a driven REAL-build network capture using `tools/network_watch.ps1` and an APK/AAB manifest/dependency report.
