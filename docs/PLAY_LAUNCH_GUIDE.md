# Myriad of Dragons: Play launch guide

Owner-facing path from an Android App Bundle (AAB) to a Malaysia closed test and then production. Roles are explicit: **OWNER** means a Play Console, legal, account, or release decision; **DEV** means a build, configuration, or server task.

## Before opening Play Console

**OWNER — choose the developer account type.** Use an organisation account if Bridged is publishing as a business. Prepare the organisation’s verified legal identity, D-U-N-S number where requested, organisation details, public developer contact details, and the authorised representative’s identity. Use a personal account only if the owner is publishing as an individual. A new personal account created after 13 November 2023 must complete a closed test with at least 12 testers continuously opted in for 14 days before production access can be requested. Confirm the account’s exact eligibility in Play Console; Google’s help page is authoritative.

**OWNER — complete developer verification.** Finish the identity and organisation verification prompts in Play Console/Android Developer Console, register the package name when prompted, and keep the verified contact details current. Do not publish until the verification status is accepted.

**DEV — prepare the release build.** Upload an AAB signed with the production upload key. For a new app or update submitted from 31 August 2026, target Android 16/API 36 or higher. For apps targeting Android 15/API 35 or higher, verify 16 KB page-size compatibility before submission. The project’s actual target SDK and native-library result are **NOT VERIFIED in this guide**; DEV must confirm them from the final build and Play Console pre-launch checks.

Sources: [Google developer verification](https://developer.android.com/developer-verification/guides/pdf-guides/pdc-guide.pdf), [Target API requirements](https://support.google.com/googleplay/android-developer/answer/11926878?hl=en-US-u-mu-fahren), [16 KB page sizes](https://developer.android.com/guide/practices/page-sizes).

## 1. Create the app

1. **OWNER:** Open [Play Console](https://play.google.com/console) and choose **Create app**.
2. **OWNER:** Enter the app name: `Myriad of Dragons`.
3. **OWNER:** Select **Game**, choose the release language, accept the declarations, and confirm that the app is free or paid as applicable to the actual release. The current pricing choice is **OWNER TO CONFIRM**.
4. **DEV:** Confirm the package name in the AAB matches the package registered for the app. Do not guess it from this guide.
5. **OWNER:** Select Malaysia in the first test distribution configuration. Add other countries only after the owner approves the rollout scope.

## 2. Complete Store presence and App content

**OWNER — store listing.** Copy the approved fields from `docs/STORE_FORMS_2026-10-21.md` in the canonical repository. Use the title, short description, full description, screenshots, feature graphic, support email, and privacy-policy URL exactly as approved. Do not add claims about odds, rewards, schedules, or unavailable sign-in providers.

**OWNER — privacy policy and deletion.** Publish the owner-approved pages from `docs/WEBSITE/privacy.html` and `docs/WEBSITE/delete-account.html` on stable HTTPS URLs. Enter the public privacy URL in the Store listing and App content. Enter the public account-deletion URL wherever Play Console requests it. The five `[FILL IN]` fields must be completed before submission.

**OWNER — content rating.** Go to **Policy and programs → App content → Content rating**, complete the IARC questionnaire from the final release build and art, and submit it. Violence, blood/gore, user-generated content, user interaction, and random-item questions must reflect the shipped app; unresolved ratings are **NOT VERIFIED** by code alone.

**OWNER — ads declaration.** In **App content**, declare whether the shipped app contains ads. The owner must answer from the release build and SDK inventory. Do not treat purchase offers or in-app products as ads for this declaration.

**OWNER — app access.** In **App content → App access**, state whether all content is accessible without sign-in. Guest play is documented, but any restricted social or account area needs reviewer instructions and a test account if Play requests one. **NOT VERIFIED:** final release access configuration.

**OWNER — target audience.** Complete **Target audience and content** using the 13+ product decision and the final audience assessment. Do not select children’s audiences unless the owner has completed the Families review and the build satisfies that policy.

**OWNER — Data Safety.** Complete Data Safety from `docs/STORE_FORMS_2026-10-21.md` and the final shipped SDK/server configuration. Current worksheet items marked `TO CONFIRM` remain owner/engineering decisions: encryption in transit, service-provider sharing, final deletion deployment, retention settings, and release billing. Keep the privacy policy and Data Safety answers consistent.

Google references: [Prepare your app for review](https://support.google.com/googleplay/android-developer/answer/9859455?hl=en-EN), [Content rating](https://support.google.com/googleplay/android-developer/answer/9859655?hl=en_EN), [Data safety and policy requirements](https://support.google.com/googleplay/android-developer/answer/18258653?hl=en).

## 3. Create in-app products

**DEV — confirm the catalog in the release branch.** The client catalog in `Assets/Scripts/Purchasing/PurchaseModels.cs` currently lists these exact product IDs:

| Product ID | Current code classification |
|---|---|
| `gems_150` | Consumable |
| `gems_750` | Consumable |
| `gems_1500` | Consumable |
| `gems_3000` | Consumable |
| `gems_7500` | Consumable |
| `monthly_gem_ledger` | Subscription |
| `first_muster_bundle` | Non-consumable / once per account |

**OWNER — create products.** In Play Console open **Monetize with Play → Products → In-app products**. Create each ID exactly; IDs cannot be changed or reused after creation. Add owner-approved titles, descriptions, prices, tax settings, regions, and subscription terms. Do not infer prices from code or use code’s demo values as Play prices.

**DEV — billing readiness.** The project’s billing client flow is marked in progress in the store-form evidence. DEV must confirm the final AAB includes the required Play Billing client and `com.android.vending.BILLING` permission before the owner activates products.

**OWNER — license testers.** In Play Console use **Settings → License testing** (location may vary by Console layout). Add tester Google accounts and configure the licence-test response as needed. License testers must use the same Google accounts in Play and on the test device. **NOT VERIFIED:** current owner account and exact Console menu placement.

Source: [Create an in-app product](https://support.google.com/googleplay/android-developer/answer/1153481?hl=en).

## 4. Purchase-verification service account

**OWNER — create the identity.** In the owner’s Google Cloud project, create a dedicated service account for Google Play purchase verification. Do not reuse a personal account, do not commit its key, and do not place credentials in the AAB.

**OWNER — grant Play access.** In Play Console open **Users and permissions**, invite the service-account email, and grant only the application-scoped permission required for purchase verification. The exact least-privilege role name is **NOT VERIFIED here**; select the narrowest Play Billing/order/subscription permission Play Console offers for the approved app.

**OWNER — create and protect the key.** Create a JSON key only if the deployed verification path requires one. Store it in Secret Manager, never in Git or logs.

**DEV — wire deployment.** The runbook requires the owner-created JSON in Secret Manager under `REALM_PLAY_SERVICE_ACCOUNT_JSON`, with the final package ID in `REALM_PLAY_PACKAGE`. Coordinate with `docs/REALM_DEPLOY_RUNBOOK.md`; the runtime service account must be able to read the secret. DEV must verify `/health`, `/ready`, and a non-production purchase-verification path before enabling live purchase handling.

## 5. Create and run the Malaysia closed test

**OWNER — create the track.** Open **Test and release → Testing → Closed testing**, create a track such as `Malaysia Closed Test`, choose the countries/regions, and upload the approved AAB. Complete the release notes and review the release summary.

**OWNER — use a Google Group.** Create a private Google Group for testers, add at least 12 eligible tester accounts plus a small reserve, and add the group email under the closed-test testers list. Share the Play opt-in link only with that group. Keep the group private and record the opt-in date for each tester.

**OWNER — invitation text, English:**

> You are invited to the Myriad of Dragons Malaysia closed test. Open the opt-in link with your Google account, install the test, and stay opted in for 14 consecutive days. Please try Campaign, Battle, Empire, Cards and Guild features. Report crashes, blocked flows, confusing copy, missing data, and device/model details to the owner’s approved feedback channel. This is a test build; purchases and store availability are subject to the test configuration.

**OWNER — invitation text, Bahasa Malaysia:**

> Anda dijemput menyertai ujian tertutup Myriad of Dragons di Malaysia. Buka pautan penyertaan menggunakan akaun Google anda, pasang ujian ini dan kekal menyertai selama 14 hari berturut-turut. Cuba ciri Campaign, Battle, Empire, Cards dan Guild. Laporkan ranap, aliran tersekat, teks mengelirukan, data hilang serta model peranti melalui saluran maklum balas yang diluluskan pemilik. Ini ialah binaan ujian; pembelian dan ketersediaan kedai bergantung pada konfigurasi ujian.

**DEV — 14-day test plan.** Keep a private daily log; do not fabricate engagement.

| Day | What to ask testers to try | Feedback to collect |
|---|---|---|
| 0 | Opt in, install, launch, guest/account entry | Installation, launch, sign-in, device/OS |
| 1–2 | Story, Home, Campaign and first Battle | Dead ends, readability, crashes, routing |
| 3–4 | Cards and Deck Builder | Save/persistence, card selection, wording |
| 5–6 | Empire and progression screens | State refresh, unavailable states, copy |
| 7–8 | Guild, chat and mail | Delivery, moderation, privacy concerns |
| 9–10 | Shop and purchase test configuration | Product display, billing errors, receipts; no real-money purchase unless owner approves |
| 11–12 | Repeat core route on varied devices | Regression, performance, offline/online behavior |
| 13 | Full fresh-player route | First-use friction and missing guidance |
| 14 | Final pass and survey | Remaining blockers, crash-free use, release recommendation |

**OWNER — collect evidence.** Use Play Console testing feedback plus the approved private channel. Record tester count, continuous opt-in status, device coverage, defects, fixes, and retest results. A tester who opts out and later opts back in does not provide one continuous 14-day period.

Source: [App testing requirements for new personal developer accounts](https://support.google.com/googleplay/android-developer/answer/14151465?hl=en).

## 6. Apply for production access and release

**OWNER — apply.** After the closed test has at least 12 testers continuously opted in for the preceding 14 days, open the Play Console Dashboard and choose **Apply for production**. Answer the closed-test, app, and production-readiness questions from the evidence log. Google may request more testing.

**DEV — prepare the production candidate.** Freeze the tested AAB, version code, package name, signing configuration, privacy/deletion URLs, product IDs, server environment, and release notes. Re-run the release checklist against the exact artifact.

**OWNER — production staged rollout.** Create the production release, choose Malaysia first if that remains the approved scope, and use a staged rollout. Suggested operational gates are **5% → 25% → 50% → 100%**, with an owner decision between each gate; Play Console may expose different controls for the app/account. The percentages are an operational recommendation, not a Google requirement.

**OWNER + DEV — watch after each gate.** Monitor crash-free users, ANR rate, install/update failures, login failures, purchase verification and acknowledgement, deletion requests, chat safety reports, server 4xx/5xx/latency, refunds, ratings, and tester/user feedback. Pause the rollout on a material regression; do not silently change Data Safety, listing, product IDs, or legal URLs without updating the affected declarations.

## Open items not verified here

- Final Play developer account type and verification status.
- Final package name, version code, target SDK/API, native-library 16 KB result, and signing artifact.
- Final ads declaration and target-audience selection.
- Final IARC answers from the shipped art/build.
- Final Play Billing client inclusion and product activation readiness.
- Exact least-privilege Play Console role for the purchase-verification service account.
- Final license-tester account list and Console menu labels.
- Final deletion deployment and service retention configuration.

