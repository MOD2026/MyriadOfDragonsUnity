# Closed-test readiness, checked against the real build (MT-156, 2026-10-25)

Method: the five checklists (`BETA_LAUNCH_CHECKLIST.md`, `CLOSED_TEST_BUILD_CHECKLIST_2026-10-24.md`, `CLOSED_TEST_RUNBOOK_2026-10-22.md`, `BETA_GAP_REGISTER_2026-10-18.md`, `PLAY_LAUNCH_GUIDE.md`) were taken item by item and each fact was checked in the code, the settings, the build files on this PC or a test result. Integration HEAD at the check: `d329608f3`. No Unity run, no code edit.

Status words: **DONE** (evidence proves it) / **NOT DONE** / **OWNER-ONLY** (only the owner can do it; the status after the dash says where it stands) / **UNVERIFIED** (no proof either way).

The most important facts:
- The only Android artifact on this PC is `C:\Users\zihan\Builds\MyriadOfDragons_RC3_universal.apk` (220 MB, versionName `0.1.0-measure`, label "MYRIAD OF DRAGONS MEASURE"). It is a measuring build, not the release candidate. **There is no signed AAB, and the upload keystore folder `C:\Users\zihan\secrets` does not exist.**
- **All three legal URLs the app opens return HTTP 404 today** (`thebridged.co/privacy`, `/terms`, `/delete-account`; also `/myriad/privacy` and `/ms/privacy`). The pages exist in `docs/WEBSITE/` but are not hosted.
- No store screenshots, feature graphic or icon image exist in the repo (only captions and copy).

## 1. The table

### 1a. Items from BETA_LAUNCH_CHECKLIST.md

| # | Item | Status | Evidence |
|---|---|---|---|
| 1 | Developer account type and verification | OWNER-ONLY, UNVERIFIED | Owner says Organisation and terms accepted (MT-138, owner's word). The built-in browser still showed the terms page, so nothing was read from the Console (`docs/PLAY_CONSOLE_SETUP_STATUS_2026-10-24.md`, MT-146 stopped). |
| 2 | Public privacy, terms and delete-account URLs | NOT DONE, OWNER-ONLY | curl 2026-10-25: `https://thebridged.co/privacy`, `/terms`, `/delete-account`, `/myriad/privacy`, `/ms/privacy` all 404. App constants: `Assets/Scripts/Account/PrivacyUrls.cs` (`Site/privacy`, `/terms`, `/delete-account`, `/ms/...`). GoDaddy upload was dropped. |
| 3 | Store listing copy and support contact | NOT DONE (partly) | `docs/PLAY_LISTING_PACKAGE/` has 17 locales, validated "17 languages, 85 files, 8 captions"; only 7 locales approved (en, ja, ko, pt-BR, es-419, de, ms), 10 are NEEDS-ST (README). Support mailbox `support@thebridged.co` is in `PrivacyUrls.cs`; whether it receives mail is OWNER-ONLY (never tested). |
| 4 | Content rating (IARC) | OWNER-ONLY, NOT DONE | Questionnaire is submitted in Play Console from the final build. |
| 5 | Ads declaration and target audience | OWNER-ONLY, NOT DONE | Evidence for the answer: no ads package in `Packages/manifest.json` (analytics, authentication, cloud code, cloud save, diagnostics, purchasing, notifications only). Audience 13+ decision in `PLAY_LAUNCH_GUIDE.md`. |
| 6 | Data Safety form | DONE in the worksheet, OWNER-ONLY to submit | `docs/STORE_FORMS_2026-10-21.md` section 1a "FINAL closed-test build (MT-128)" matches `release_flags.json` (all network flags false); declares purchase history (conservative), diagnostics (consent only) and Unity SDK data. Items marked TO CONFIRM remain (encryption, service-provider sharing). |
| 7 | Target API 36, min SDK 26, ARM64, IL2CPP | DONE | `ProjectSettings/ProjectSettings.asset`: `AndroidTargetSdkVersion: 36`, `AndroidMinSdkVersion: 26`, `AndroidTargetArchitectures: 2`, `scriptingBackend Android: 1` (IL2CPP). aapt2 on the RC3 apk: `targetSdkVersion 36`, `minSdkVersion 26`, `native-code arm64-v8a`. |
| 8 | 16 KB native-library alignment | DONE for the RC3 libraries, UNVERIFIED for the final AAB | Read from the RC3 apk: `libil2cpp.so`, `libunity.so`, `libmain.so`, `libgame.so`, `lib_burst_generated.so` all have PT_LOAD alignment 0x4000 (16 KB); `zipalign -c -P 16` reports "Verification successful". The final signed AAB must be re-checked; Play pre-launch is OWNER-ONLY. |
| 9 | Release signing and Play App Signing | OWNER-ONLY, NOT DONE | `C:\Users\zihan\secrets` does not exist (path checked; no key file was read or copied). `AndroidKeystoreName` is empty in ProjectSettings. |
| 10 | AAB size under the 200 MB base limit | DONE (earlier measure), UNVERIFIED for the final AAB | MT-119: Play download 179.7 MB measured with bundletool (`docs/MT119_PACKED_ASSETS_BY_FOLDER.md`). The RC3 universal APK is 220 MB, which is not the Play download size. Re-measure with `tools/cc13_play_size.ps1` on the final AAB. |
| 11 | Billing package and BILLING permission | DONE (as a known fact) | `com.unity.purchasing 5.4.4` in `Packages/manifest.json`; aapt2 on RC3 shows `com.android.vending.BILLING` in the manifest. It is declared conservatively in Data Safety (row 6). The purchase code is not compiled in (`MOD_STORE_IAP` is defined nowhere) and `store_iap` is false. |
| 12 | Seven Play products and subscription | OWNER-ONLY, NOT DONE; not needed for the closed test | `store_iap` false, `wallet` false (`release_flags.json`). |
| 13 | Purchase-verification service account | NOT DONE; not needed for the closed test | Same flags; no server deployed. |
| 14 | Realm database and Cloud Run deployment | NOT DONE by design | Owner answered NO (MT-138): `docs/CLOSED_TEST_SERVER_TRUTH_2026-10-24.md`. All modules off. |
| 15 | Server environment and secrets | NOT DONE; not needed for the closed test | As above. |
| 16 | Closed-test track and tester cohort | OWNER-ONLY, NOT DONE | Sign-up forms are published (English, Bahasa Malaysia) and the feedback form; responses 0 (MT-139). Recruitment copy final in `docs/TESTER_RECRUITMENT_KIT_2026-10-22.md`; nothing posted yet. No Play track or tester list exists. |
| 17 | Real-device smoke and purchase/restore test | NOT DONE | No phone test is logged anywhere. The RC3 apk exists for a phone check (it is a measure build). Purchase and restore do not exist in the closed test. |
| 18 | Compliance review (UGC, odds, privacy, retention) | UNVERIFIED | UGC, chat, report and block are hidden by flags (see 1d). Pack odds are shown in the Shop popup (old-build capture `artifacts/ui_sweep_2026-10-25/unseen/shop_featured.png`). Malay notice and retention text are in `docs/WEBSITE/privacy.html`, which is not published. |
| 19 | Production-access application | OWNER-ONLY, NOT STARTED | Whether the closed test (12 testers, 14 days) is required for an Organisation account is **UNVERIFIED**: the guide cites Google's rule for new *personal* accounts; the owner must read the Console message (MT-146 was stopped). |
| 20 | Staged rollout and monitoring | NOT STARTED | After production access. |

### 1b. Items from CLOSED_TEST_BUILD_CHECKLIST_2026-10-24.md

| Step | Item | Status | Evidence |
|---|---|---|---|
| 1 | CU: green signed release AAB, path, HEAD | NOT DONE | No signed AAB. The only logs are the old measure build (`artifacts/cc13_release_candidate_1070ec1a7.log`, 2026-10-21), compile logs (`cu157_compile.log`, `cu158_compile_eade79.log`) and the Windows closed build `C:\Users\zihan\Builds\MyriadClosed_6a3fc787`. |
| 2 | Package ID `com.myriadofdragons` | DONE | `applicationIdentifier Android: com.myriadofdragons` (`ProjectSettings.asset`, commit `ec6af0731`); aapt2 on RC3: `package name='com.myriadofdragons'`. The older docs still name `com.myriadofdragons.chapter1` (docs only). |
| 3 | Upload keystore and Play App Signing | OWNER-ONLY, NOT DONE | See table 1a row 9. |
| 4 | Signed AAB, version code | NOT DONE | Version code is 1 (`AndroidBundleVersionCode: 1`, `ProjectSettings/AndroidVersionCode.txt` = 1), valid for a first upload; no signed AAB exists. |
| 5 | `tools/cc13_release_candidate.ps1` gate on the signed AAB | NOT DONE | The script exists; it has only run on the measure build. |
| 6 | Review gate output | NOT DONE | Depends on 4 and 5. |
| 7 | Upload AAB to the Malaysia closed track | OWNER-ONLY, NOT DONE | No track yet. |
| 8 | Release notes and start rollout | OWNER-ONLY, NOT DONE | Release-note text exists per locale: `docs/PLAY_LISTING_PACKAGE/<lang>/release_notes.txt`. |
| 9 | Tester group, opt-in link, first install | OWNER-ONLY, NOT DONE | No Google Group or opt-in link yet. |

### 1c. Items from CLOSED_TEST_RUNBOOK_2026-10-22.md

| Item | Status | Evidence |
|---|---|---|
| Day 0: track, upload, testers, opt-in link, record version code | OWNER-ONLY, NOT DONE | Owner upload sequence steps 1 to 9 of the runbook. |
| Version code rule (hotfix raises `AndroidVersionCode.txt`) | DONE | File exists (value 1); the release builder consumes it. |
| Release gate script | DONE (exists), NOT RUN on the final AAB | `tools/cc13_release_candidate.ps1`. |
| Feedback path (Settings > Send feedback, triage) | DONE | `Assets/Resources/Config/feedback_url.json` holds the feedback form URL; `Assets/Scripts/Metagame/FeedbackLink.cs`; triage in `docs/TESTER_FEEDBACK_TRIAGE.md`. |
| Tester sign-up form | DONE | English and Bahasa Malaysia forms published; test responses removed (0 responses), MT-139. |
| Daily routine, blockers, hotfix rule | DONE (documented) | Runbook text; nothing to build. |
| 14-day go/no-go with 12 testers | UNVERIFIED for this account type | See table 1a row 19. |

### 1d. The facts the request named, checked in the code

| Fact | Status | Evidence |
|---|---|---|
| Offline flags | DONE | `Assets/Resources/Config/release_flags.json`: `social_network`, `realm`, `wallet`, `store_iap`, `account`, `mail`, `guild`, `chat`, `friends`, `safety`, `daily_login`, `world_map`, `memory_expedition`, `vein_relay`, `telemetry`, `preview` all false. Test `ClosedTestFlagsTests`: 3 of 3 passed (`artifacts/cu152_ClosedTestFlagsTests.xml`). |
| Hidden surfaces (Mail, Chat, Friends, Guild, Cloud save, Restore purchases, Delete Account row, World Map chat) | UNVERIFIED | Code gates are in place (MT-143 `f9ce1cd06`, `deffbd9a7`; MT-149 fixes `15286b6ab`). `ClosedTestEntryPointTests` last run: 7 run, 5 passed, 2 failed (`artifacts/cu152_ClosedTestEntryPointTests.xml`); the fixes were committed but the class has not been re-run. No capture of the closed build exists (the closed build has no autopilot; MT-155 waits for CU-158). |
| Age gate | DONE | `Assets/Scripts/UI/AgeGate.cs`: `RequiresAgeScreen` is true in every build without `MOD_DEMO_DATA`; first-run flow test `FirstRunFlowTests`. Result not re-run in this check. |
| Privacy links in the app | NOT DONE | Settings > Help opens `thebridged.co/...` (`PrivacyUrls.cs`); all 404 (row 2). |
| Data-safety answers vs what the build collects | DONE on paper, UNVERIFIED on a device | Worksheet 1a matches the flags. The RC3 manifest has INTERNET, ACCESS_NETWORK_STATE, POST_NOTIFICATIONS and BILLING, all covered by the worksheet or the permission text; analytics and diagnostics are consent-gated (`ConsentState.cs`, default off). The Unity SDK data (device IDs) is declared "conservative, TO CONFIRM". |
| Target SDK 36, 16 KB alignment | DONE | Rows 7 and 8 above. |
| Version code | DONE | 1; first upload. |
| Package id `com.myriadofdragons` | DONE | Row 2 of 1b. |
| Signing | OWNER-ONLY, NOT DONE | Row 9 of 1a. |
| Screenshots and store assets | NOT DONE | Captions and copy only (`docs/PLAY_LISTING_PACKAGE/*/screenshot_captions.txt`); no PNG or JPG in that folder, no feature graphic, no store icon file found. Real in-game captures exist for the UI board but are not store-sized. |
| 17 languages | DONE with a gap | 17 table files (en + 16) in `Assets/Resources/Localization/`; `release_flags.json` `ready_languages` lists the 10 new ones, `ms_ready` true; tests `LocalisationTablesTests` (not re-run since MT-154). Gap: 239 game-content keys (card, spell, building, story names) are still English in the 16 tables (`docs/NEW_STRINGS_FOR_ST_2026-10-25.md`, section D). |
| Feedback link | DONE | `feedback_url.json`; the form is published. |
| Tester sign-up form | DONE | Row above. |
| No real-money surface visible | DONE in code, UNVERIFIED on screen | `ReleaseFlags.StoreIapAvailable` is false (needs `store_iap` and `MOD_STORE_IAP`, defined nowhere); the Shop GEMS tab and Restore purchases row are gated on it. Not seen in a closed-build capture. |

### 1e. Items from BETA_GAP_REGISTER_2026-10-18.md (the 15 holes, against the closed test)

| # | Hole | Status for the closed test | Evidence |
|---|---|---|---|
| 1 | Real-money IAP missing | NOT DONE, not needed now | `store_iap` false; the closed test sells nothing. |
| 2 | No server deployed | DONE as designed | Owner: no server module (MT-138); `release_flags.json` exists and all flags are off (the hole's "release_flags.json absent" is stale). |
| 3 | AAB over 200 MB | DONE | 179.7 MB Play download (MT-119). |
| 4 | Deletion, privacy, terms URLs, Data Safety, rating | NOT DONE | Pages written but 404; Data Safety worksheet done; rating OWNER-ONLY. |
| 5 | Shared realm / world map server | NOT DONE, hidden | `world_map` false. |
| 6 | Login providers vetting | DONE by absence | `LoginProviderConfig.Available()` returns nothing while `social_network` is false: no provider is offered. |
| 7 | Release keystore and final package id | package id DONE; keystore OWNER-ONLY | Rows 9 and 2. |
| 8 | Daily Login on the device clock | DONE as decided | `DailyLoginQuestsOpenValues.cs`: the closed test uses the on-device date. Risk below. |
| 9 | Empire building levels with no effect but promised copy | UNVERIFIED | Not re-checked here. |
| 10 | Guild with no membership server | DONE (hidden) | `guild` false; Home and Empire gates (MT-143). |
| 11 | Mail, Chat, Friends unproven | DONE (hidden) | Flags and gates as above. |
| 12 | Cinematics chapter 1 only | UNVERIFIED | Not re-checked. |
| 13 | No device-to-device save sync | DONE (disclosed) | The landing screen says "PROGRESS IS SAVED ON THIS DEVICE ONLY" (capture `artifacts/ui_sweep_2026-10-25/unseen/title_landing.png`); the tester guide says so. |
| 14 | Report/block calls nothing; age gate on the device clock | DONE (hidden); clock trust UNVERIFIED | `safety` false hides Report and Block; `AgeGate.cs` is present. |
| 15 | About 30 of 58 mocked screens not rebuilt | NOT DONE | `docs/UI_QA_BOARD.md`: 0 rows SEEN IN BUILD, 29 OPEN, 6 FIXED IN CODE. |

## 2. Three lists

### List 1: only the owner can do (in this order)

1. **Play Console sign-in.** Sign in to Play Console with the account that owns the Organisation developer account. Accept the terms page if it shows. Read the Dashboard message about production access and the closed test and paste its exact wording to CC13 (is "12 testers for 14 days" required for this Organisation account?).
2. **Host the legal pages.** Put `docs/WEBSITE/privacy.html`, `terms.html` and `delete-account.html` online at exactly `https://thebridged.co/privacy`, `/terms`, `/delete-account` (and the Malay copies at `/ms/...` if those files exist), over HTTPS. The app opens those exact paths. Check each loads. Until this is done the Play listing cannot be submitted and the in-app links are dead.
3. **Mailboxes.** Send a test mail to `support@thebridged.co` and `privacy@thebridged.co` and confirm both arrive.
4. **Upload keystore.** Create the upload key at `C:\Users\zihan\secrets\myriad-upload-keystore.jks` yourself (nobody else types its password) and choose Play App Signing.
5. **Create the app.** Play Console > Create app: name `Myriad of Dragons`, Game, free, package `com.myriadofdragons`.
6. **Store listing.** Paste the approved copy from `docs/PLAY_LISTING_PACKAGE/en/` (and ms and the other approved locales). Upload the icon, feature graphic and phone screenshots once a room has made them (list 2). Enter the privacy URL from step 2 and the support email.
7. **App content.** Ads: none. App access: all content open as a guest. Target audience 13+. Content rating (IARC) from the final build. Data Safety from `docs/STORE_FORMS_2026-10-21.md` section 1a, answering the TO CONFIRM items.
8. **Upload.** When CU delivers the signed AAB: Testing > Closed testing > a Malaysia track > Create new release > upload the signed AAB, add the release notes, review the warnings, start the rollout.
9. **Testers.** Create the private Google Group, add the people from the sign-up form responses (12 or more plus a reserve), add the group to the track, copy the opt-in link, send it only to them. Send the tester guide (`docs/TESTER_GUIDE_2026-10-25.md`).
10. **Recruit.** Post the Discord and Facebook posts only after you have seen the text and the clip and said "post it" (Reddit on hold). Kickstarter reads "launching soon".
11. **Run the test.** 14 days, daily check of the Console (`docs/CLOSED_TEST_RUNBOOK_2026-10-22.md`), then apply for production access only if the Console says it is needed.

### List 2: what a room can still do before the first upload

| Room | Task |
|---|---|
| CU | Build the signed release AAB (`com.myriadofdragons`, version code 1 or higher, final flags, no `-measure` label) once the owner's keystore exists; send path, SHA-256, HEAD. Deliver the CU-158 capture build for MT-155. |
| FR | Run `tools/cc13_release_candidate.ps1` on the signed AAB (target API, 16 KB, BILLING, size, version code) and fix any FAIL. |
| CU / queue | Re-run `ClosedTestEntryPointTests` (2 of 7 failed in CU-152, fixes unverified), `LocalisationTablesTests` (MT-154 added a test), `SettingsPopupTests`, `WorldMapScreenTests`. |
| MT | After CU-158 and CR-465: capture the closed build (hidden surfaces, battle, Single Sigil pity note, Home twice) and update the UI board; check the final AAB against the permission list. |
| ST | Translate the 10 listing locales marked NEEDS-ST; return the batch in `docs/ST_BATCH_NEW_2026-10-25.txt` (11 lines, section B hard-coded strings need WH to wire keys). |
| UX / CC13 | Produce the Play store icon (512 px), feature graphic (1024x500) and 4 to 8 phone screenshots under the art gate; the captions are written. |
| WH | Work the OPEN rows of `docs/UI_QA_BOARD.md` that block the first ten minutes (battle clash, Cards/Evolution, Settings, Shop, Daily Login). |
| MS | Merge the content-string translations (239 card, spell, building, story keys) into the language tables. |
| CR | Provide the victory route for MT-155; confirm the clash shows units and numbers on a device. |
| FR / MT | Phone check: install the signed build on one real Android phone and walk the tester guide (nobody has done a device pass). |

### List 3: risks

1. **Legal pages return 404.** Play review and every tester who taps Privacy Policy hit a dead page. The hosting path (GoDaddy) is not done.
2. **No signed AAB and no keystore.** Nothing can be uploaded; the only Android file is a measure build.
3. **Store images are missing.** No icon, feature graphic or screenshots exist as files.
4. **10 of 17 listing locales are unapproved copy** (NEEDS-ST); the English and six others are approved.
5. **Hidden surfaces are proven only by code and a partly failing test class.** No capture of the real closed build exists; two entry-point tests failed in CU-152 and the fixes have not run.
6. **BILLING permission and the purchasing package ship in a build that sells nothing.** Covered by the conservative Data Safety answer, but Play pre-launch or a reviewer may question it.
7. **Closed-test tester rule unknown for this account type.** If it applies, 12 testers must stay opted in for 14 days before production access; if not, the clock is not needed. Only the owner can read the Console.
8. **Untranslated game content in 16 languages** (card, spell, story names read in English).
9. **Game-clock exposure.** Daily Login and stamina use the device date in the closed test; a tester can change the phone clock.
10. **First-ten-minutes quality.** The QA board shows flat, empty or clipped screens (Settings, Cards/Evolution, Daily Login, Shop text, Story, Battle) and nothing is SEEN IN BUILD for the closed build.
11. **No real-phone test.** Performance, touch layout and the age gate have never been checked on a device in this plan.
12. **Single point of contact for testers.** The sign-up form's responses live in the owner's Google account; the privacy page promises deletion on request through `privacy@thebridged.co`, which is untested.
