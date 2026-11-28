# Closed-test store pack (MT-181)

Draft only. Nothing is published, no code changed. Source: integration HEAD `e795f68fb12d4d530c038b40b89f1e524c1f36b6`. Every line below was checked against the code or the config named beside it; a line I could not prove from code says **UNVERIFIED**. This is not legal advice and adds no privacy-policy wording beyond what the code supports.

## 1. Play listing text (closed-test variant)

Files already in the repo (`docs/PLAY_LISTING_PACKAGE/{en,ms,zh-Hans}_closedtest/`): the text below is copied from them by script, so it is the same text that passed the limit and banned-word checks. The Malay and Chinese texts still await the owner's approval.

Facts used (from `Assets/Resources/Config/release_flags.json`): every network flag false (offline, one device, no account); `max_chapter` 3; `battle_3d_figures` true. Not mentioned: Guild, chat, mail, friends, World Map, cloud save, accounts, real-money purchases, sign-in.

Two points for the owner:
- The text says "story chapters" and does not print "three". The chapter count waits for the owner's screenshots (CC13's decision). If you want "three chapters", it is one word to add in each language.
- "Card packs in the Shop with in-game currency" is true of the build; no real-money buying is offered (`store_iap` false).

### English

Title: Myriad of Dragons

Short description (58 of 80):

```
Build your Empire. Command cards. Face a dark fantasy war.
```

Full description (912 of 4000):

```
Myriad of Dragons is a mobile fantasy card battler by Bridged for Android. This closed test lets you play the early game on one device, offline, with no account.

Build your Empire in a living 3D city and lead your Avatar through a dark fantasy campaign of story chapters and stages.

Fight three-lane card battles with 3D figures. Place your cards, set your lineup and watch the clash unfold. Shape your collection in the deck builder, evolve your cards and equip spells to change how each battle plays out.

Check your daily quests and open card packs in the Shop with in-game currency.

What to try in this test:
- Explore the 3D Empire and tap your buildings.
- Play the opening story and your first battles.
- Build a deck, set your lineup and try AUTO.
- Evolve a card and equip spells.
- Tell us where text is cut, wrong or hard to read.

Your progress stays on this device. Thank you for helping us test.
```

### Malay (awaits owner approval)

Title: Myriad of Dragons

Short description (58 of 80):

```
Bina empayar, arahkan kad dan hadapi perang fantasi gelap.
```

Full description (1047 of 4000):

```
Myriad of Dragons ialah permainan kad fantasi mudah alih oleh Bridged untuk Android. Ujian tertutup ini membolehkan anda bermain permainan awal pada satu peranti, secara luar talian dan tanpa akaun.

Bina Empire anda dalam bandar 3D yang hidup dan pimpin Avatar anda melalui kempen fantasi gelap yang merangkumi bab cerita dan peringkat.

Lawan dalam pertempuran kad tiga lorong dengan figura 3D. Letakkan kad, susun barisan dan saksikan clash berlangsung. Bentuk koleksi anda dalam pembina Deck, evolusikan kad dan lengkapkan jampi untuk mengubah cara setiap pertempuran dimainkan.

Semak misi harian anda dan buka pek kad di Kedai menggunakan mata wang dalam permainan.

Perkara untuk dicuba dalam ujian ini:
- Terokai Empire 3D dan ketik bangunan anda.
- Mainkan cerita pembukaan dan pertempuran pertama anda.
- Bina Deck, susun barisan dan cuba AUTO.
- Evolusikan kad dan lengkapkan jampi.
- Beritahu kami jika teks terpotong, salah atau sukar dibaca.

Kemajuan anda kekal pada peranti ini. Terima kasih kerana membantu kami menguji permainan.
```

### Chinese Simplified (awaits owner approval)

Title: Myriad of Dragons

Short description (19 of 80):

```
建立帝国，指挥卡牌，迎战黑暗奇幻战争。
```

Full description (363 of 4000):

```
Myriad of Dragons 是 Bridged 为 Android 打造的移动奇幻卡牌战斗游戏。本次封闭测试让你在一台设备上离线体验前期内容，无需账号。

在充满生机的 3D 城市中建设帝国，带领化身踏上由故事章节和关卡组成的黑暗奇幻战役。

在拥有 3D 角色的三路卡牌战斗中交锋。放置卡牌，安排阵容，见证交锋展开。在卡组构建器中打造你的卡牌收藏，进化卡牌并装备法术，改变每场战斗的进行方式。

查看每日委托，并使用游戏内货币在商店开启卡牌包。

本次测试可以尝试：
- 探索 3D 帝国并点击你的建筑。
- 体验开场故事和你的首场战斗。
- 构建卡组，安排阵容并尝试 AUTO。
- 进化一张卡牌并装备法术。
- 告诉我们哪些文字被截断、显示错误或难以阅读。

你的进度会保留在这台设备上。感谢你帮助我们进行测试。
```

## 2. Data safety form: answers drafted from the code

Rule I used: "collected" means the data leaves the device in this closed-test build. In this build every network flag is false and `telemetry` is false, so by default nothing is sent. Items that depend on a switch are marked.

### 2a. What the code shows

| Item | Evidence | Result |
|---|---|---|
| Unity Analytics | `ProjectSettings/UnityConnectSettings.asset`: `UnityAnalyticsSettings m_Enabled: 0`, Ads 0, Purchasing 0, Insights 0, Performance reporting 0. The package `com.unity.analytics` 3.8.2 is in `Packages/manifest.json`. | Off by project setting. Whether the package sends nothing at runtime: **UNVERIFIED** (needs a network capture of the release build). |
| Retention and funnel telemetry | `Metagame/TelemetrySwitch.cs`, `FunnelTelemetry.cs`, `RetentionTelemetryGateway.cs:79`: needs `telemetry: true` in `release_flags.json` AND analytics consent. `telemetry` is false. | Not sent in this build. |
| Telemetry content, if it were on | `RetentionTelemetryEvents.cs`: events ModeRunCompleted, ModeRewardClaimed, FeatureEntry, DailyCapReached, FunnelStep. Fields: a player id (the Unity Authentication player id, only when signed in), a mode name, a run id, an outcome, a session id, a time, a funnel choice. | Not sent now. Exact field list: **UNVERIFIED** (I read the factory names, not every field). |
| Unity Authentication / Cloud Code / Cloud Save | Gateways (`Realm`, `Frontier`, `Empire`, `Account`, `Metagame/*Gateway.cs`) call `UnityServices.InitializeAsync` and `SignInAnonymouslyAsync`. Each is behind a `ReleaseFlags` module gate; all gates are false. | Not called in this build. That every call site checks its gate: **UNVERIFIED** (8 gateway files reference the flags; I did not trace each caller). |
| Crash logs | `Diagnostics/ReleaseDiagnosticsBootstrap.cs`: exception capture is set to the player's crash-reporting consent (`ConsentGate.CrashReportingAllowedNow`). The Cloud Diagnostics package is present (`com.unity.services.cloud-diagnostics` 1.0.12); `UnityConnectSettings` has cloud diagnostics reporting `m_EnableCloudDiagnosticsReporting: 0`. The code comment itself says native crash dumps may not stop at runtime. | Crash data: **UNVERIFIED**. Treat as "may be collected" unless a release build is shown to send nothing. |
| Purchases | `com.unity.purchasing` 5.4.4 is in the manifest; `store_iap` false; Purchasing disabled in `UnityConnectSettings`. | No purchases offered. Whether the Play Billing library still sits in the AAB (it can change the Play Console "Purchases" answer): **UNVERIFIED** (check the AAB, not the code). |
| Local data on the device | Profile save, `consent.json` and funnel flags under `Application.persistentDataPath` (`ConsentState.cs:46`, `FunnelTelemetry.cs:51`); settings in PlayerPrefs. | Stays on the device. |
| Links that open a web page | `FeedbackLink.cs:147` (Google Form), privacy links (`ComplianceModals.cs:62,392`). | The player leaves the game for a browser page. Data the player types there goes to that page, not to the game. |
| Feedback with the save attached | `FeedbackLink.cs:130` lists save files in `persistentDataPath`. | What is attached and whether the player sends it: **UNVERIFIED** (I did not read the whole method). |
| Device id, location, contacts, photos, microphone | No code path found in the greps I ran (UnityWebRequest, UnityServices, OpenURL, Analytics). | No collection found. A full permission list of the built AAB: **UNVERIFIED**. |

### 2b. Proposed answers for the Play Console form

| Data type | Collected | Shared | Purpose | Status |
|---|---|---|---|---|
| Personal info (name, email, address, contacts) | No | No | none | No code path found. **UNVERIFIED** until the AAB permissions and a network capture are checked. |
| Financial info (purchases, payment) | No | No | none | `store_iap` false. **UNVERIFIED** for the Billing library in the AAB. |
| Location | No | No | none | No code path found. **UNVERIFIED** (manifest permissions not read). |
| App activity (in-app actions, funnel) | No in this build | No | Analytics (if telemetry were turned on) | `telemetry` false. Say "No" only while the flag stays false. |
| App info and performance (crash logs, diagnostics) | **UNVERIFIED** | Not shared with another company beyond Unity as the processor | App functionality / diagnostics | Consent-gated in code; native dumps unproven. |
| Device or other IDs | No in this build | No | none | The Unity Authentication player id is created only by gateways that are gated off. **UNVERIFIED** that nothing else creates one. |
| Data encrypted in transit | Yes if anything is sent | | | **UNVERIFIED** (Unity services use HTTPS; not checked in code). |
| Deletion request | Offered by email | | | The tester guide gives privacy@thebridged.co. The in-app deletion path (`AccountDeletionService`) is gated off with `account` false. |

How to settle every **UNVERIFIED** above in one step: install the release AAB on a phone, run the first launch and a battle with a network capture on, and read the AAB manifest for permissions and the Billing library. Owner of that check: CU (build) with MT.

## 3. Content rating questionnaire: draft answers

For the owner to confirm in the Play Console (IARC). Based on the build, not on a feeling.

| Question | Draft answer | Basis |
|---|---|---|
| Violence | Yes, fantasy violence: cartoon-style creatures and characters fight with weapons and spells; no realistic human injury, no blood claim | Card battles, dark fantasy art. Whether any art shows blood or gore: **UNVERIFIED** (needs a look at the art, not the code). |
| Sexual content or nudity | No | No such feature in the code or listing. Art review: **UNVERIFIED**. |
| Profanity or crude humour | No | Not searched in all text. **UNVERIFIED**. |
| Controlled substances | No | Not found. **UNVERIFIED**. |
| Gambling or simulated gambling | No real-money gambling. The Shop opens card packs with in-game currency; random results exist. | Real-money buying is off (`store_iap` false). Answer the "simulated gambling / loot box" question honestly as the form asks: random card packs with in-game currency only. |
| Real-money random items (loot boxes) | None in this build | `store_iap` false. |
| Pack odds wording | The odds are shown before opening. `UI/PackOddsCopy.cs` prints each rarity chance from the code that rolls the pack (basis points / 100, up to two decimals), the draw counts and the pity rule. The Shop has an odds section (`ShopPresenter.cs:960`). | Odds text exists. Whether every pack the tester sees has the odds one tap away: **UNVERIFIED**. |
| User-generated content or chat | No | Chat, mail, friends and guild are all off. |
| Sharing location | No | No such code found. |
| Users can interact or exchange data | No | Social flags off. |
| Digital purchases | No in this build | `store_iap` false. |
| Ads | No | `UnityAdsSettings m_Enabled: 0`. No ads package in the manifest. |

## 4. Owner checklist: what only the owner can do in Play Console

Tick when done. I cannot and did not do any of these.

1. Sign in to the Play Console account (D-U-N-S and identity verification are the owner's; I never see them).
2. Create the app entry if it is not there, with the default language English.
3. Paste the listing text from section 1 for en, then ms and zh-Hans after the owner approves the Malay and Chinese text. Upload the icon and the 8 screenshots (24-bit RGB, 1920x1080, from the release build with no watermark).
4. Fill the Data safety form from section 2. Do not answer a row marked UNVERIFIED until the capture and AAB check are done.
5. Fill the content rating questionnaire from section 3 and keep the certificate.
6. Set the privacy policy URL on the App content page. The policy text is the owner's; this pack adds none.
7. Complete the other App content declarations (ads: no; target audience and age; news app: no; government app: no; health: no).
8. Create the closed testing track, add the tester list and the opt-in link, and upload the signed AAB.
9. Accept the Play Console terms the account owner is asked to accept.
10. Send the opt-in link to testers. Recruitment posts only after the owner says "post it".
11. Promise no rewards to testers in any text.
12. Play Console shows if production access is gated: read the Dashboard message before planning the launch date. (The owner states the account is an ORGANISATION account, so the personal-account "12 testers for 14 days" rule is not listed here; the repo cannot prove the account type.)
