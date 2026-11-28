# Google Play Data Safety and content-rating draft

**Draft for publisher review; not a Play Console submission.** This pass corrects the earlier “nothing is sent” statement.

## Closed-test flags and what they mean

`ReleaseFlags.Snapshot.Gate` returns true for Realm, Mail, Guild, Chat, Friends, Safety, DailyLogin and WorldMap when `closed_test_sandbox` is true (`Assets/Scripts/Metagame/ReleaseFlags.cs:29-47`). The shipped config sets `closed_test_sandbox: true`, `social_network: true`, those module flags true, and `account`, `wallet`, `store_iap`, `telemetry` false (`Assets/Resources/Config/release_flags.json`). Wallet, account and telemetry are not included in the sandbox override. The Android release AAB adds `ENABLE_UNITY_CLOUD_DIAGNOSTICS` and `MOD_CLOUD_SAVE`, not `MOD_DEMO_DATA` (`Assets/Editor/AndroidReleaseBuild.cs:109-110,162-168`).

## Data Safety rows — code evidence

| Data category / purpose | Network path and payload | Collection / sharing answer | Status |
|---|---|---|---|
| Account/auth identifier | Unity Authentication initializes and signs in anonymously before real gateway calls (`Assets/Scripts/Metagame/ChatSocialGateway.cs:73-87`; equivalent Friends path `Assets/Scripts/Metagame/FriendsGateway.cs:96-116`, Realm path `Assets/Scripts/Realm/RealmGateway.cs:96-111`) | Collected by the service needed to authenticate network requests; shared with Unity/UGS and the game's Cloud Code modules | PROVEN in code; exact provider retention and account-deletion behavior STILL UNVERIFIED |
| Chat messages / user-generated content | `PostChatMessage` sends `channelId` and player-entered `text` (`Assets/Scripts/Metagame/ChatSocialGateway.cs:53-60`); history fetch sends channel and limit (`:63-69`) | Collected and shared with the Chat service; player-entered text is UGC | PROVEN |
| Guild data | Guild reads return guild/member account IDs, ranks, guild name and contribution (`Assets/Scripts/Realm/GuildGateway.cs:207-244`); mutations send guild/target IDs, names, roles, amounts and request IDs (`:248-255`) | Collected/shared with Realm for guild operation | PROVEN; retention and whether display aliases are server-derived STILL UNVERIFIED |
| Friends/social relationships | Friends list uses authenticated request; gifts send `targetAccountId` (`Assets/Scripts/Metagame/FriendsGateway.cs:74-106`) | Collected/shared with Friends service | PROVEN |
| Reports, blocks and moderation | Safety sends reported/blocked account ID, reason and request ID (`Assets/Scripts/Social/SafetyGateway.cs:54-64`); social report also sends note (`Assets/Scripts/Social/UnityAuthenticationSocialService.cs:710-718`) | Collected/shared with Realm/Social Safety for moderation | PROVEN; staff review/retention period STILL UNVERIFIED |
| Mail and daily-login state | Mail sends page/pageSize, mail ID, attachment ID and request IDs (`Assets/Scripts/Frontier/MailGateway.cs:74-109`); Realm routes include Mail and DailyLogin (`Assets/Scripts/Realm/RealmGateway.cs:80-89`) | Collected/shared with Realm as service state | PROVEN for request fields; exact daily-login payload and retention STILL UNVERIFIED |
| World Map state | Cloud Code module `CC10Frontier` sends location/node IDs, request IDs, expected state version, offer/cargo IDs (`Assets/Scripts/Metagame/WorldMapGateway.cs:157-190,222-237`) | Collected/shared with the world-map service | PROVEN; exact realm/player linkage STILL UNVERIFIED |
| Device/OS/language diagnostics | Feedback form URL includes app version, device model, OS, language and a short player hash (`Assets/Scripts/Metagame/FeedbackLink.cs:132-153,202-223`) | Shared with the configured HTTPS form when SEND FEEDBACK is used | PROVEN; form processor, retention and optionality need publisher confirmation |
| Crash diagnostics | `ENABLE_UNITY_CLOUD_DIAGNOSTICS` is supplied to the Android release build (`Assets/Editor/AndroidReleaseBuild.cs:167`); crash capture is consent-gated (`Assets/Scripts/Diagnostics/ReleaseDiagnosticsBootstrap.cs:15-23`) | Potentially collected/shared with Unity diagnostics when the player opts in | PROVEN as a build path and gate; exact packaged behavior and fields STILL UNVERIFIED |
| Telemetry/funnel events | Funnel calls are consent-gated and module-gated (`Assets/Scripts/Metagame/FunnelTelemetry.cs:155-173`); config has telemetry false | Not enabled by default by the shipped config; if a later release enables it, events include step, timestamp, session-random ID and selected choice | PROVEN disabled by current config; final AAB/config packaging STILL UNVERIFIED |
| Purchases / ads | `wallet` and `store_iap` are false in the shipped config; no ad SDK was established in this pass | No real-money purchase collection intended in closed test; ads status requires SDK/Play inventory review | STILL UNVERIFIED for final package |

## Content rating draft

- Fantasy combat, attacks, impacts and defeats: **Yes**.
- Blood/gore: **[UNVERIFIED] — inspect final scenes and effects**.
- Weapons/magic: **Yes**.
- Fear/horror imagery: **[UNVERIFIED]**.
- Sexual content/nudity: **No evidence found in reviewed code; final asset review STILL UNVERIFIED**.
- Strong language: **No evidence found in reviewed source; final localized-content review STILL UNVERIFIED**.
- User interaction/UGC: **Yes — chat posting and moderation routes are present**.
- Gambling/simulated gambling: **[UNVERIFIED] — review pack/reward presentation and final store questionnaire**.
- Purchases: **Closed-test config says no; final AAB verification STILL UNVERIFIED**.

