# ST-STORE-05 — Google Play forms and listing copy

Owner-submission worksheet. This is not legal advice. Items marked `TO CONFIRM`
require owner or platform confirmation.

## 1. Data Safety form

### 1a. FINAL closed-test build (MT-128): matches `Assets/Resources/Config/release_flags.json` after CR-427

Flags in that file: `social_network`, `realm`, `wallet`, `store_iap`, `account`, `mail`, `guild`, `chat`, `friends`, `safety`, `daily_login`, `world_map`, `memory_expedition`, `vein_relay`, `preview` and `telemetry` are all **false**. Only `ms_ready` (language picker) is true. `ReleaseFlags.cs` makes `social_network` the master gate, so no game network feature runs and the game plays offline on its local save. The Cloud Save row in Settings is hidden (BE-127: `docs/CLOSED_TEST_SERVER_TRUTH_2026-10-24.md`, commit 914b5dd6c).

**Declare as collected or shared** (Play's rule: when in doubt, declare; over-declaring does not break policy, under-declaring does):

| Play data type | Declare? | Purpose | Who processes it | Optional? | Why it is declared / evidence |
|---|---|---|---|---|---|
| Purchase history (in-app purchases) | Yes (conservative) | App functionality (in-app purchases) | Google Play Billing (Google) | Not applicable | The Unity IAP package (`com.unity.purchasing` 5.4.4, `Packages/manifest.json`) brings the Google Play Billing library into the AAB and `link.xml` keeps it. Real purchases are off in this build (`store_iap` false, `wallet` false), so the app makes none, but the library is present: declare, and re-check on the final AAB. |
| Crash logs / diagnostics (App info and performance) | Yes, as optional and only with consent | Analytics, app stability | Unity Cloud Diagnostics (Unity) | Yes (player consent screen, off until accepted) | `ReleaseDiagnosticsBootstrap` enables capture only after the player agrees (`ConsentGate`). `ProjectSettings/UnityConnectSettings.asset` has `m_EnableCloudDiagnosticsReporting: 0`, so the crash handler may not run at all; it is still declared because the code path exists and cannot be proven off without a device test. |
| Device or other IDs; App interactions (Unity SDK data) | Yes (conservative, TO CONFIRM) | Analytics, app functionality | Unity Technologies (service provider) | No | `com.unity.analytics` 3.8.2 and the Unity Services packages are in the build, and `UnityConnectSettings.asset` has `m_PackageRequiringCoreStatsPresent: 1`. With `social_network` false the game never calls `UnityServices.InitializeAsync`, and `UnityAnalyticsSettings.m_Enabled` is 0, so we expect none, but nobody has captured the AAB's network traffic. Declare until a real device capture shows no Unity network calls. |

**Do not declare** (the build does not collect or send these; each is off by flag or never existed):

| Data type | Why not collected in this build |
|---|---|
| Account ID / player ID, email, name | `account`, `realm`, `social_network` false: no account is created, guest play only, nothing is sent. No email login exists. |
| Device-unique ID of our own | None found in the client source (`Assets/Tests/Editor/ConsentCopyTests.cs`). |
| Chat messages, friends, mail, guild, safety reports | `chat`, `friends`, `mail`, `guild`, `safety` false. |
| Gameplay and progression data | Stays on the phone (local save); Cloud Save not live; `account` false. Not transmitted, so not "collected" under Play's definition. |
| Wallet, daily login, world map, Vein Relay claims | `wallet`, `daily_login`, `world_map`, `vein_relay` false. |
| Analytics events (our own funnel) | `telemetry` false and also consent-gated; nothing queued or sent. |
| Consent and age-gate choices | Stored on the phone only, not transmitted. |

If any flag is turned on for a later build, use the reference table in 1b for that feature and update this section before submitting that build.

### 1b. Reference: rows for a build with the server features on (previous worksheet, kept for later)

| Data type | Collected | Purpose | Shared or service-provider processing | Encrypted in transit | Deletion path | Evidence |
|---|---|---|---|---|---|---|
| Account ID / player ID | Yes | Authentication, account access, server ownership | Unity Authentication and Bridged services | TO CONFIRM | Account deletion flow | `Assets/Scripts/Account/AccountLinkService.cs`; `Assets/Scripts/Social/UnityAuthenticationSocialService.cs` |
| Email | No email login is implemented | No current in-game purpose | None identified | TO CONFIRM | Not applicable | `Assets/Scripts/Account/AccountLinkService.cs:55` |
| Device ID | No device-unique identifier collection found | Not collected by the inspected client code | N/A | Evidence-backed static result; verify again in the final AAB if a plugin is added | N/A | `Assets/Tests/Editor/ConsentCopyTests.cs:9,36`; repository grep found no `SystemInfo.deviceUniqueIdentifier` or equivalent |
| Purchase history / receipts | Yes | Play Billing client purchases and server-verified receipt settlement | Unity IAP plus Realm `IapBackgroundService` | TO CONFIRM for deployed retention/accounting policy | Account deletion; accounting retention may apply | `Assets/Scripts/Purchasing/UnityIapProvider.cs:11-74`; `Assets/Scripts/Purchasing/GooglePlayReceipt.cs:8-45`; `Assets/Scripts/Purchasing/IapBackgroundService.cs`; `Packages/manifest.json:12` |
| Chat messages | Yes when chat is used | Social messaging, safety (Guild is off in the closed-test build) | Bridged social services; translation provider is TO CONFIRM | TO CONFIRM | Account deletion; retention policy TO CONFIRM | `Assets/Scripts/Social/UnityAuthenticationSocialService.cs`; `Assets/Scripts/Social/SocialValidation.cs` |
| Analytics events | Collected only after the player opts in (off in every region until ACCEPT or the switch is turned on; nothing is queued or sent before an answer) | Product and funnel measurement | Unity Gaming Services Analytics | TO CONFIRM | Account deletion; analytics retention 13 months | `Assets/Scripts/Account/ConsentState.cs`; `Assets/Scripts` analytics call sites |
| Crash and diagnostic data | Collected only after the player opts in (off in every region until ACCEPT or the switch is turned on) | Stability and crash diagnosis | Unity Cloud Diagnostics | TO CONFIRM | Account deletion; retention TO CONFIRM | `Assets/Scripts/Diagnostics/ReleaseDiagnosticsBootstrap.cs` |
| Gameplay and progression data | Closed-test build: kept on the player's phone only, not sent to Unity Cloud Save or a Bridged server (Cloud Save is not live; see the note below) | Local save and gameplay | Not shared | Not applicable (stays on the device) | Uninstalling the app or changing phone erases it | `docs/CLOSED_TEST_SERVER_TRUTH_2026-10-24.md` (BE-127, commit 914b5dd6c on `be/work-2026-10-21`); the Cloud Save code is `Assets/Scripts/Account/CloudSaveService.cs` and is not used for the closed test |
| Consent / age-gate state | Yes | Record consent and age-gate choices | Local storage and applicable service flows | TO CONFIRM | Local wipe and account deletion | `Assets/Scripts/Account/ConsentState.cs` |

### Data Safety submission notes (apply to 1a unless they name a server feature)

- **Closed-test build (MT-127, from BE-127):** BE-127 found no verified live Cloud Save service or real Cloud Save call. The Cloud Save row in Settings is hidden for the closed test, so gameplay and progression data stay on the phone. The rows that still apply to what the build really sends are: account or guest ID, purchase records, consent and age-gate choices, chat messages only if chat is on, and analytics events and crash reports only with consent. If Cloud Save or any server module is later verified live and turned on, restore the earlier progression row (Unity Cloud Save and Bridged server services, account deletion path) before submitting the form for that build.

- Encryption in transit is not proven by the inspected client source: mark `TO CONFIRM` unless platform/vendor evidence is supplied.
- Google Play’s “shared” definition must be checked for service providers, sign-in providers, diagnostics, and billing before submission.
- The deletion flow fails closed until server-side deletion is deployed and verified: `Assets/Scripts/Account/AccountDeletionService.cs`. In the final closed-test build `account` is false and no account is created, so the Play Console account-deletion question should be answered as "the app does not let users create an account" (owner to confirm on the form); the delete-account web page is still published for the later build.
- Analytics retention of 13 months comes from the approved project facts; confirm the deployed service setting before submission.

## 2. IARC questionnaire worksheet

| Question | Proposed answer | Evidence / status |
|---|---|---|
| Violence | Fantasy card battles and combat presentation are present. Exact IARC level: `TO CONFIRM`. | `Assets/Scripts/Battle/BattleController.cs`; `Assets/Scripts/UI/GameBootstrap.cs` |
| Blood or gore | `TO CONFIRM` from the final release build and art review. | Code alone cannot establish the visual rating. |
| User-generated content | Yes — Guild/social chat messages can be submitted. | `Assets/Scripts/Social/UnityAuthenticationSocialService.cs`; `Assets/Scripts/Social/SocialValidation.cs` |
| User interaction | Chat and social features are present. | Same chat sources above. |
| In-app purchases | Yes (Play Billing client flow in progress, MT-85; confirm after it lands) | `Assets/Scripts/Account/AccountServerGateway.cs`; `Packages/manifest.json` (no Play Billing package) |
| Random rewards | `TO CONFIRM` against the final Shop/cache catalog and odds panel. | Do not submit “Yes” without final economy evidence. |
| Gambling | `TO CONFIRM` through IARC review; no gambling claim inferred from code. | Owner review required. |
| Age gate | 13+ | `Assets/Scripts/UI/AgeGate.cs` and age-screen sources |

## 3. Store listing copy

The following removes beta-planning and Malaysia-soft-launch wording.

### English

```text
Short: Build your empire. Command cards. Face a dark fantasy war.

Full: Myriad of Dragons is a mobile fantasy card battler by Bridged for Android.
Build your Empire, prepare your deck, and lead your Avatar through a dark fantasy campaign. Play battles, manage your cards, and use Guild features including chat and mail. Guest play is available. Cloud save and account features use Unity Gaming Services and Bridged’s game services. Gems are virtual currency purchased through Google Play Billing.

What's new: First release of Myriad of Dragons on Android. Explore Battle, Campaign, Empire, Cards, Guild, Shop, Quests and Avatar screens.
```

### 日本語

```text
短い説明: 帝国を築き、カードを指揮し、闇の幻想戦争に挑め。

説明: Myriad of Dragonsは、Bridgedが提供するAndroid向けファンタジーカードバトルゲームです。Empireを築き、デッキを整え、Avatarを率いて闇の幻想世界の戦いへ挑みます。バトル、カード管理、成長要素を楽しみ、Guildのチャットやメール機能を利用できます。ゲストプレイを利用できます。クラウドセーブとアカウント機能にはUnity Gaming ServicesとBridgedのゲームサービスを使用します。GemsはGoogle Play Billingで購入する仮想通貨です。

新着情報: Android版Myriad of Dragonsの初回リリースです。Battle、Campaign、Empire、Cards、Guild、Shop、Quests、Avatarを確認できます。
```

### 한국어

```text
짧은 설명: 제국을 세우고 카드를 지휘하며 어둠의 판타지 전쟁에 맞서세요.

설명: Myriad of Dragons는 Bridged가 제공하는 Android용 판타지 카드 배틀 게임입니다. Empire를 건설하고 덱을 준비해 Avatar를 이끌고 어둠의 판타지 캠페인에 도전하세요. 전투, 카드 관리, 성장 기능을 즐기고 Guild 채팅과 우편 기능을 이용할 수 있습니다. 게스트 플레이를 이용할 수 있습니다. 클라우드 저장과 계정 기능에는 Unity Gaming Services와 Bridged 게임 서비스를 사용합니다. Gems는 Google Play Billing으로 구매하는 가상 화폐입니다.

새로운 기능: Android용 Myriad of Dragons 첫 출시입니다. Battle, Campaign, Empire, Cards, Guild, Shop, Quests, Avatar 화면을 확인할 수 있습니다.
```

### Português do Brasil

```text
Descrição curta: Construa seu império, comande cartas e enfrente uma guerra sombria.

Descrição: Myriad of Dragons é um card battler de fantasia para Android, desenvolvido pela Bridged. Construa seu Empire, prepare seu deck e conduza seu Avatar por uma campanha de fantasia sombria. Participe de batalhas, gerencie suas cartas e use recursos de Guild, incluindo chat e correio. O modo convidado está disponível. O salvamento na nuvem e os recursos de conta usam Unity Gaming Services e os serviços da Bridged. Gems são uma moeda virtual comprada pelo Google Play Billing.

Novidades: Primeiro lançamento de Myriad of Dragons para Android. Explore as telas Battle, Campaign, Empire, Cards, Guild, Shop, Quests e Avatar.
```

### Español latinoamericano

```text
Descripción corta: Construye tu imperio, dirige cartas y enfrenta una guerra oscura.

Descripción: Myriad of Dragons es un card battler de fantasía para Android desarrollado por Bridged. Construye tu Empire, prepara tu mazo y guía a tu Avatar en una campaña de fantasía oscura. Participa en batallas, administra tus cartas y usa funciones de Guild, incluidos chat y correo. El juego como invitado está disponible. El guardado en la nube y las funciones de cuenta usan Unity Gaming Services y los servicios de Bridged. Gems es una moneda virtual comprada mediante Google Play Billing.

Novedades: Primer lanzamiento de Myriad of Dragons para Android. Explora las pantallas Battle, Campaign, Empire, Cards, Guild, Shop, Quests y Avatar.
```

### Deutsch

```text
Kurzbeschreibung: Baue dein Imperium, führe Karten und stelle dich einem dunklen Krieg.

Beschreibung: Myriad of Dragons ist ein Fantasy-Kartenspiel für Android von Bridged. Baue dein Empire auf, stelle dein Deck zusammen und führe deinen Avatar durch eine düstere Fantasy-Kampagne. Spiele Kämpfe, verwalte deine Karten und nutze Guild-Funktionen wie Chat und Mail. Das Spielen als Gast ist möglich. Cloud-Speicher und Kontofunktionen verwenden Unity Gaming Services und Bridged-Spieldienste. Gems sind eine virtuelle Währung, die über Google Play Billing gekauft wird.

Neuigkeiten: Erstveröffentlichung von Myriad of Dragons für Android. Entdecke die Bildschirme Battle, Campaign, Empire, Cards, Guild, Shop, Quests und Avatar.
```

### Bahasa Malaysia — native review required

```text
Penerangan ringkas: Bina empayar, arahkan kad dan hadapi perang fantasi gelap.

Penerangan: Myriad of Dragons ialah permainan card battler fantasi untuk Android oleh Bridged. Bina Empire anda, sediakan deck anda dan pimpin Avatar melalui kempen fantasi gelap. Sertai pertempuran, urus kad anda dan gunakan ciri Guild termasuk sembang dan mel. Permainan tetamu tersedia. Simpanan awan dan ciri akaun menggunakan Unity Gaming Services serta perkhidmatan permainan Bridged. Gems ialah mata wang maya yang dibeli melalui Google Play Billing.

Apa yang baharu: Pelancaran pertama Myriad of Dragons untuk Android. Terokai skrin Battle, Campaign, Empire, Cards, Guild, Shop, Quests dan Avatar.
```

Malay copy requires native-speaker review before publication.
