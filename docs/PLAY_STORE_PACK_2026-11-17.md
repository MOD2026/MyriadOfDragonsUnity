# Google Play closed-test pack — draft only

Nothing in this document has been submitted to Google Play.

## 1. Store listing

### Short description (80 characters maximum)

Three-lane fantasy card battles, deck building and a living Empire home.

### Full description

Myriad of Dragons is a fantasy card battler with simultaneous three-lane battles, collectible cards, deck building, Formation, and an Empire home.

Build your deck, place cards across Front, Middle and Back lanes, and watch both sides resolve their attacks. Use spells when the Energy pool is ready, then improve your collection and formation between battles.

The closed test includes campaign content through Chapter 3, plus the Home, Campaign, Battle, Empire, Collection and Deck Builder flow. The Battle Pass and Memory Expedition are not shown in this test.

The game offers English, Bahasa Malaysia and Simplified Chinese in the current closed-test configuration.

The Windows build is available for testing. Android access is coming. Device requirements and compatibility are still being measured; see the tester instructions for the current targets.

This is a closed test. Real-money purchases are disabled in the current configuration. Features and content may change during testing.

## 2. Privacy policy draft

This is a draft, not legal advice. The owner/legal reviewer must approve and publish the final policy and retention periods.

### Information stored on the device

- The game stores local profile/progression data under Unity `Application.persistentDataPath`. The profile can include progression, settings, currencies, stamina, quests, claims, collection, deck and other game state. Source: `Assets/Scripts/Save/SaveSystem.cs:122-129`; the exact complete field inventory is the frozen save contract.
- Account-slot side files can include `active_slot.json`, `account_links.json`, `slot_journal.json`, and per-slot profile files. Source: `Assets/Scripts/Save/AccountSaveSlots.cs:95-102`.
- Settings and some small device/session flags use PlayerPrefs. Exact key inventory is **[UNVERIFIED]**.
- When telemetry is disabled, the retention telemetry outbox does not read or write its local queue. Source: `Assets/Scripts/Metagame/TelemetrySwitch.cs:5-7`; `Assets/Scripts/Metagame/RetentionTelemetryOutbox.cs:60-67`.

### Information sent or potentially sent by code

- **Retention telemetry:** no telemetry is sent under the supplied release configuration because `telemetry` is false. Source: `Assets/Resources/Config/release_flags.json:45-46`; the gateway also returns `TELEMETRY_OFF` before sign-in or Cloud Code when the sandbox/telemetry gate is off (`Assets/Scripts/Metagame/RetentionTelemetryGateway.cs:88-103`). The telemetry payload, if deliberately enabled in another build, contains event id, player id, event type, UTC time, schema version, app build, mode, run id and outcome (`RetentionTelemetryGateway.cs:106-117`).
- **Authentication:** when a live social/network gateway is used, the code initializes Unity Services and can sign in anonymously; source: `Assets/Scripts/Social/UnityAuthenticationSocialService.cs:936-963`. The exact deployed authentication provider, retention and account linkage are **[UNVERIFIED]**.
- **Realm/social modules:** the release configuration has social/network and several module flags enabled (`Assets/Resources/Config/release_flags.json:4-26`), but `ReleaseFlags.Gate` opens the closed-test sandbox route and `RealmCloudCode.CallRawAsync` returns before a live call when `closed_test_sandbox` is true (`Assets/Scripts/Metagame/ReleaseFlags.cs:31-62`; `Assets/Scripts/Realm/RealmGateway.cs:96-103`). Therefore this source snapshot proves the sandbox short-circuit, not a deployed production network exchange. Any live non-sandbox exchange of Realm, Mail, Guild, Chat, Friends, Safety or Daily Login data is **[UNVERIFIED]**.
- **Feedback form:** the form URL receives app version, device model, operating-system version, language, and a 12-character salted hash of the player id; the clear player id is not placed in the URL (`Assets/Scripts/Metagame/FeedbackLink.cs:87-88,130-155,200-223`). The class itself opens the external URL and makes no network call (`FeedbackLink.cs:87-88`). Form-provider retention and access are **[UNVERIFIED]**.
- **Copy diagnostics:** the closed-test diagnostics copy app version, device, OS, language, save size, frame-time placeholder and the last 40 local log lines to the clipboard (`FeedbackLink.cs:169-197,226-229`). This is a local clipboard action; whether a tester later submits it is their choice.
- **Cloud Save:** the source contains a Cloud Save sync service that can upload/download a snapshot through an injected gateway; its snapshot includes synced local files, hash, counter, device id and timestamps (`Assets/Scripts/Account/CloudSaveService.cs:98-100`; `CloudSaveProviders.cs:100-113`). Whether this gateway is constructed and deployed in the closed-test package is **[UNVERIFIED]**. The sanitizer intentionally excludes paid/free Gems, VIP, Dragon Relics and Guild Contribution from the uploaded copy (`CloudSaveProviders.cs:73-96`).

### What the closed-test config proves

- `closed_test_sandbox=true`, `offered_languages=en,ms,zh-Hans`, `max_chapter=3`, `store_iap=false`, `wallet=false`, and `telemetry=false`: `Assets/Resources/Config/release_flags.json:3,8-10,27,42,46`.
- The config does not prove final server deployment, privacy retention, data residency, crash-reporting behavior, or Google account linkage. Those remain **[UNVERIFIED]**.

## 3. Google Play Data safety draft answers

These are proposed answers based on the source and the supplied configuration. The owner must verify the Play Console wording and the final packaged build.

| Play field | Draft answer | Evidence / status |
|---|---|---|
| Does the app collect or share data? | **Potentially yes for feedback and any enabled social/cloud modules; telemetry is off in this config.** | FeedbackLink explicitly builds device/app/OS/language/player-hash fields; source lines above. Final form submission and module deployment are **[UNVERIFIED]**. |
| App activity: app interactions | **Potentially collected if retention telemetry is enabled; not collected by the supplied closed-test telemetry path.** | `release_flags.json:45-46`; `RetentionTelemetryGateway.cs:88-117`. |
| App info and performance | **Potentially included in feedback/diagnostics: app version, device, OS, language, logs and frame-time placeholder.** | `FeedbackLink.cs:143-197`. Whether logs are uploaded by the form is **[UNVERIFIED]**. |
| Device or other identifiers | **A salted short player hash is appended to the feedback URL; the clear player id is not.** | `FeedbackLink.cs:130-155`. Exact Play category and provider handling are **[UNVERIFIED]**. |
| Personal info | **No real name or email is requested by the in-game FeedbackLink code.** | `FeedbackLink.cs:97-100,200-218`; external form fields are **[UNVERIFIED]**. |
| Financial info / purchases | **No real-money purchase path is enabled in this closed-test config.** | `release_flags.json:9-10`; final store SDK behavior is **[UNVERIFIED]**. |
| Messages | **Chat/social data can exist in source contracts, but closed-test sandbox routing is local/short-circuited in the inspected path.** | `release_flags.json:17-20`; `RealmGateway.cs:96-103`; deployed behavior is **[UNVERIFIED]**. |
| Is data encrypted in transit? | **[UNVERIFIED].** | The inspected client uses HTTPS/Cloud Code APIs in live gateways, but the final deployed transport and all form handling need confirmation. |
| Is deletion supported? | **[UNVERIFIED].** | Account deletion classes/contracts exist, but final endpoint deployment and deletion scope/retention are not proven by this checkout. |
| Is data required or optional? | **Feedback fields are optional until a tester submits the external form; local gameplay save is needed for progress.** | Source supports the local save; exact Play declarations need owner/legal confirmation. |
| Data shared with third parties | **[UNVERIFIED] for the external form provider and any live UGS modules.** | No provider/retention contract is proven in the inspected source. |

## 4. Content-rating questionnaire draft

- Product type: fantasy card battler / strategy game.
- Fantasy violence: **Yes.** Battles show fantasy figures attacking, hit effects, damage feedback and defeat animations. There is no claim of realistic human violence in the inspected materials.
- Violence against fantasy creatures: **Yes.**
- Blood/gore: **No evidence of realistic blood or gore in the reviewed code/config; confirm from the final build: [UNVERIFIED].**
- Sexual content: **No evidence in the reviewed scope; [UNVERIFIED] for every shipped asset and screen.**
- Gambling or betting with real money: **No** in the closed-test configuration; `store_iap=false` (`release_flags.json:9-10`).
- Randomized rewards / pack opening: **Yes, the game has pack-opening and randomized-reward code.** Whether Google’s current questionnaire classifies this as “simulated gambling” is **[UNVERIFIED]**; owner must answer according to the final Play questionnaire and the exact shipped purchase state.
- Real-money purchases: **Disabled in this closed test** (`release_flags.json:9-10`).
- User-generated content: **Potentially yes** because Chat exists in the social module flags; closed-test sandbox routing and moderation deployment must be confirmed (**[UNVERIFIED]**).
- Users can report/block content: Safety/report/block contracts and flags exist in source; final closed-test availability is **[UNVERIFIED]**.
- Online interaction: **[UNVERIFIED] for final packaged behavior.** The config contains social/network flags, while the closed-test sandbox short-circuits the inspected Realm call path.
- Advertising: **No advertising path was found in the inspected source; [UNVERIFIED] for the final package.**

## 5. Owner-only fields

- Google Play developer account type and creation date: **[OWNER]**.
- Support email or Discord URL: **[OWNER: add support contact]**.
- Final privacy-policy URL and published policy: **[OWNER]**.
- Final Data safety answers after checking the packaged AAB: **[OWNER]**.
- Content-rating submission after the final build review: **[OWNER]**.
- Keystore, upload key, certificate SHA-256 and Play App Signing setup: **[OWNER]**.
- Application ID confirmation: **[OWNER: confirm `com.myriadofdragons`]**.
- Final Android min/target SDK and supported-device list: **[OWNER/CU]**.
- Final cloud/social/form providers, retention periods, deletion process and data-residency answers: **[OWNER/BE/LEGAL]**.

