# Release flags (MT-31)

All release switches are read through one class, `MyriadOfDragons.Metagame.ReleaseFlags`
(`Assets/Scripts/Metagame/ReleaseFlags.cs`). The runtime file is
`Assets/Resources/Config/release_flags.json` (`Resources/Config/release_flags`).

## Defaults (MT-55)

| Build | Gates | Notes |
|---|---|---|
| Review build (`MOD_DEMO_DATA`) or the Unity editor | every gate ON, fakes | no network |
| Real player build | `Resources/Config/release_flags.json` | beta defaults: ON where the server route exists, OFF otherwise; an absent file or key is OFF |

The review build flag is compile-time and cannot be turned on from the JSON. The file has a one-line `_key` comment for each flag.

## Flags

| JSON key | API | Meaning | Beta |
|---|---|---|---|
| `social_network` | `SocialAndNetworkEnabled` | Master kill switch: OFF = no network surface, no gateway call, the game plays on the local save | ON |
| `realm` | `Module.Realm` | Realm Cloud Code module (BE-51/57/70); every Realm route needs it | ON |
| `wallet` | `Module.Wallet` | Paid Gems balance and spend | OFF until BE-73 |
| `store_iap` | `StoreIapAvailable` | Real purchases (also needs `wallet` and a store in the build) | OFF until BE-73 |
| `account` | `Module.Account` | Cloud save, deletion, data export (BE-68/70) | ON |
| `mail` | `Module.Mail` | MailInbox / MailClaim / MailMarkRead through Realm | ON |
| `guild` | `Module.Guild` | Guild routes and donations (BE-63) | ON |
| `chat` | `Module.Chat` | Channel history and post | ON |
| `friends` | `Module.Friends` | Friends list, add, gift | ON |
| `safety` | `Module.Safety` | Report / Block through Realm | ON |
| `daily_login` | `Module.DailyLogin` | Server-day Daily Login claim | ON |
| `world_map` | `Module.WorldMap` | World Map Cloud Code adapter | OFF until the routes are deployed |
| `telemetry` | `Module.Telemetry` | Funnel and retention telemetry (also needs consent) | ON |

A Realm route is gated by `RealmCloudCode.ModuleOf(endpoint)` AND `realm` (`RealmCloudCode.RouteEnabled`): one mapping, not one check per caller.
Legacy `ModuleDeployed` gates (Mail module detail, Retention telemetry, Frontier, Cc10Frontier) guard Cloud Code modules that are not deployed; they stay false.

## Which combination is which

* Review build: nothing to configure.
* Offline real build (the shipped file): all false. The game runs on the local save; every network gateway answers a neutral
  failure; no social screen is reachable (test: `ReleaseFlagsTests.ARealBuildWithEveryGateOff_IsACoherentOfflineGame`).
* Online real build: `social_network` true, then each module true as its Cloud Code module is deployed.
  `store_iap` stays false until the Unity IAP package is in the build and `MOD_STORE_IAP` is defined.

## Example (everything on)

```json
{ "social_network": true, "realm": true, "wallet": true, "account": true, "telemetry": true, "store_iap": true }
```
