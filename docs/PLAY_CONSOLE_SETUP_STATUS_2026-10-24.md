# Play Console setup: status table and walkthrough (MT-124, 2026-10-24)

Account: **Organisation**, Bridged Pte Ltd, 24 Bukit Batok Street 52 #14-02, Singapore 655290. Mailboxes: support@thebridged.co, privacy@thebridged.co.
The owner does every Console step himself. This file is the checklist and the status table. Update the **Status** column (TODO / DONE / BLOCKED) as steps finish.

## Finding, 2026-10-24: a developer account already exists under zihan.poh@gmail.com

While the sign-up forms were being built, opening https://play.google.com/console in the browser signed in as `zihan.poh@gmail.com` redirected to "New Play Console Terms of Service" (`/console/u/0/accept-terms`). So a Play developer account already exists under that Gmail address. **Nobody accepted those terms.** The owner opens Settings > Developer account > Account details himself and reads whether it is Personal or Organisation; he does not accept or change anything on that account for this project.

**Plan (owner decision, MT-133):** the Organisation account is created fresh from the **thebridged.co Google account** (`zihan.poh@thebridged.co`), with the D-U-N-S number, as in step 1a below. The app is created and owned only by that Organisation account. The `zihan.poh@gmail.com` developer account is not used for Myriad of Dragons (a Play developer account type cannot be changed after creation, and an app cannot be moved to a different account's ownership without Google's transfer process). Consequences:
- Step 1a below: sign in to Play Console with `zihan.poh@thebridged.co` (a separate browser profile, or sign out of Gmail first, so the wrong account is not picked).
- The listing, products, forms and the test track all live in the Organisation account; the first app creation (step 2) happens only there.
- Any Play Console invitation, tester list or opt-in link must come from that account.
- If Google refuses a second developer account for the same person, report the exact message (screenshot, no personal details) before doing anything else.

## Rules for this walkthrough

- Nobody here enters, stores or asks for a password, signing key, keystore, 2FA code or D-U-N-S login. The owner types those himself in Play Console / his browser.
- The owner sends back only: statuses, IDs, URLs, and screenshots with secrets hidden (no keystore passwords, no 2FA codes, no payment details, no D-U-N-S login).
- The upload keystore is created and kept by the owner at `C:\Users\zihan\secrets\myriad-upload-keystore.jks`. It is never read, copied, committed or uploaded by anyone else.
- Where this file says "confirm on screen", the writer could not see Play Console; Google's screens change. The owner should trust the screen over this file and report the difference.

## Facts read from the project (not invented)

| Item | Value | Source |
|---|---|---|
| Package ID | `com.myriadofdragons` | Pending CU update to `ProjectSettings/ProjectSettings.asset` line 172; release constants and server defaults are updated in this change |
| App name | Myriad of Dragons | `PlayerSettings.productName` (set by the release build) |
| Category / price | Game, free, with in-app purchases | this brief |
| Listing languages | 17: en, ms, ja, ko, pt-BR, es-419, de, fr, it, nl, pl, id, th, zh-Hans, vi, ru, tr | `docs/PLAY_LISTING_PACKAGE/README.md` |
| Approved listing copy | only en, ja, ko, pt-BR, es-419, de, ms (ms needs native review). The other 10 are marked NEEDS-ST. | `docs/PLAY_LISTING_PACKAGE/README.md` |
| Country scope for the first test | Malaysia only; add countries only after the owner approves | `docs/PLAY_LAUNCH_GUIDE.md` (section 5) |
| Age rating input | 13+ age gate | `docs/STORE_FORMS_2026-10-21.md` section 2 |
| Listing check | `python -I tools/check_listing.py` printed `PASS: 17 languages, 85 files, 8 captions per language` on 2026-10-24 | run for this file |
| Website pages | `docs/WEBSITE/privacy.html`, `terms.html`, `delete-account.html` (English + Bahasa Malaysia draft) | `docs/WEBSITE/README.md` |

## Things to settle BEFORE the owner creates the app (these cannot be undone)

1. **Package ID `com.myriadofdragons`.** Play does not let a package ID be changed or reused after the app is created. Confirm this is the permanent ID before the first upload; CU must update `ProjectSettings/ProjectSettings.asset:172` before signing.
2. **In-app product IDs** (`gems_150` ... `first_muster_bundle`) cannot be changed or reused once created (`docs/PLAY_LAUNCH_GUIDE.md`).
3. **Country scope** is Malaysia only for the closed test; add no other countries until the owner approves expansion.
4. **Subscription setup.** Do not import `monthly_gem_ledger` as an in-app product. In Play Console → Monetize with Play → Subscriptions, create subscription `monthly_gem_ledger`, add the monthly base plan, and configure the 50 Gems/day for 30 days server grant against Play expiry.
5. **CSV prices.** The six in-app product rows now use USD micros: 990000, 4990000, 9990000, 19990000, 49990000, and 9990000. The owner still creates/activates them and verifies regional pricing in Console.

## Status table

| # | Step | Exact place in Play Console | What the owner types or picks | What to send back | Status |
|---|---|---|---|---|---|
| 1a | Create the developer account as **Organisation** from the **thebridged.co Google account** (a developer account already exists under zihan.poh@gmail.com: do not use or change it; see the finding above) | play.google.com/console -> sign in with the owner's Google account -> create developer account (or Settings -> Developer account -> Account details if it already exists) | Account type: **Organisation**. Developer name: the verified legal name of Bridged Pte Ltd. Address as above. D-U-N-S number (typed by the owner). Contact details. Pays the one-time registration fee himself. | Screenshot of Settings -> Developer account -> Account details showing type "Organisation" and verification status (hide phone, D-U-N-S and payment details). | TODO |
| 1b | Complete verification | Same wizard, then the verification prompts/emails | Whatever Google asks. Expected (confirm on screen): the legal name must match the D-U-N-S record, a public developer email and website, a verified contact phone and email, a payments profile, 2-step verification on the Google account. | List of every item Google asked for that is NOT in this table (so CC13 can add it). Status line: "pending / verified". | TODO |
| 2 | Create the app | All apps -> Create app | App name: **Myriad of Dragons**. Default language: English (US) (confirm). App or game: **Game**. Free or paid: **Free**. Accept the declarations. Package ID is bound at the first AAB upload (see settle-first item 1), not typed here. | Screenshot of the app dashboard (app name, no secrets). | TODO |
| 3 | Play App Signing + upload key | Test and release -> Setup -> App signing (shown when the first release is created) | Choose **Let Google manage and protect your app signing key**. When asked for the upload certificate, upload the **public certificate (.pem)** exported from the owner's own keystore. The keystore file and its passwords never leave the owner's machine. Create the keystore himself at `C:\Users\zihan\secrets\myriad-upload-keystore.jks` per `docs/CLOSED_TEST_RUNBOOK_2026-10-22.md`. | "App signing: enabled" and the SHA-256 fingerprint of the upload certificate (a fingerprint is public). Never the keystore, never a password. | TODO |
| 4 | Privacy policy, Terms, delete-account URLs | Policy and programs -> App content -> Privacy policy; App content -> Data safety (account deletion URL); store listing -> Terms where requested | Owner publishes the three pages from `docs/WEBSITE/` first (static HTML, same folder on any host), then types the three HTTPS URLs. Before going live, check the two mailboxes work and the page text is final (`docs/WEBSITE/README.md`). | The three final HTTPS URLs. Confirmation that each page loads over HTTPS. | TODO |
| 5a | Data safety form | App content -> Data safety | Use section 1 of `docs/STORE_FORMS_2026-10-21.md` row by row. Rows marked `TO CONFIRM` (encryption in transit, retention periods, service-provider sharing) are owner decisions; do not answer them from guesses. Analytics and crash data: collected only after the player opts in. | Screenshot of the submitted summary (no secrets). List of any row the owner could not answer. | TODO |
| 5b | Content rating (IARC) | App content -> Content rating -> Start questionnaire | Use section 2 of the forms file. Open items for the owner: violence level, blood/gore (inspect the release build), random rewards (check against the Shop odds screen), gambling. User-generated content and user interaction: Yes (guild chat). In-app purchases: Yes. | The resulting rating per region (screenshot). | TODO |
| 5c | Target audience | App content -> Target audience and content | Age groups: 13+ only. Do not select children's age groups (no Families review done). | Screenshot of the selected age groups. | TODO |
| 5d | Ads declaration | App content -> Ads | Answer from the shipped build: the guide says purchase offers are not ads. Inventory the SDKs in the AAB before answering. | The answer given (Yes/No). | TODO |
| 5e | Account creation and deletion (Data safety / App content) | App content -> Data safety (account deletion question) and App content -> account-related declarations, wherever the Console shows the question | In the closed-test build `account`, `realm` and `social_network` are false (CR-427, `Assets/Resources/Config/release_flags.json`): the game creates no account and sends nothing to a server. If the Console offers the answer, declare **"the app does not allow users to create an account"**; then there is no in-app deletion route to describe. The delete-account page URL from step 4 is **optional**: enter it if the Console has the field, and leave it empty if the field is not shown. **Answer = confirm on screen** (the writer could not see the Console; the wording and where the question sits may differ). If a later build turns accounts on, switch the answer to "yes, accounts can be created", require the URL, and describe the deletion route; that route fails closed until the server side is deployed (`docs/OWNER_TO_CONFIRM_STORE_FORMS.md`), so do not claim it works before it is verified. | Which answer the Console offered (screenshot) and whether the URL field was shown. | TODO (confirm on screen) |
| 6 | Products and subscription | Monetize with Play -> Products -> In-app products (6 products), then Monetize with Play -> Subscriptions (`monthly_gem_ledger`) | Create six in-app products from `docs/PLAY_PRODUCTS.csv`, then create the monthly subscription with its monthly base plan. Set the subscription's server grant to 50 Gems/day for 30 days from Play expiry. Malaysia only for the closed test. | Six product states, subscription/base-plan state, and a redacted console screenshot. | TODO |
| 7 | Store listing | Grow users -> Store presence -> Main store listing, then Manage translations | Run `python -I tools/check_listing.py` first (done 2026-10-24: PASS, 17 languages). Upload text and the 8 captions/screenshots per language from `docs/PLAY_LISTING_PACKAGE/<locale>/`. Only en, ja, ko, pt-BR, es-419, de, ms have approved copy; the other 10 are NEEDS-ST. Do not publish the 10 unapproved languages. Malay needs native review before publishing. | Screenshot of the listing languages list; the locales actually published. | TODO |
| 8 | Production access / closed-test requirement | Dashboard -> "Get production access" / Test and release -> Production | Open the Production access screen and read what it asks. Some sources say Organisation accounts are exempt from the closed test with 12 testers for 14 days; this is not confirmed in our docs. **The owner screenshots the screen** and sends it. If required: create a closed test track (Test and release -> Testing -> Closed testing -> Create track, e.g. `Malaysia Closed Test`, country Malaysia), then follow `docs/CLOSED_TEST_RUNBOOK_2026-10-22.md`. | The Production access screenshot (decides the rest). If required: the testers' Gmail addresses (12+ opted in for 14 days continuously) and the opt-in link copied from the track's Testers page. | TODO |

## What Google may ask that our docs do not cover (report these back)

- A **payments profile** and the **registration fee** (owner-only, financial details: not to be sent to anyone).
- **Phone and email verification** for the organisation contact, and the **public developer contact** (email/website shown on the store page).
- **Organisation legal-name match** against the D-U-N-S record. A mismatch (for example "Bridged Pte. Ltd." vs "Bridged Pte Ltd") is a common reason for verification to stall; the owner should compare the spelling before submitting.
- **App access** declaration (Play asks how reviewers can reach restricted parts of the app). The game starts as a guest, which should satisfy it; the owner confirms on screen.
- **Government/financial/health app** and **news app** declarations (answer No for a game).
- **Data safety "shared" classification** for Unity services and Bridged services (listed as `TO CONFIRM` in the forms file).

None of the above is in `docs/STORE_FORMS_2026-10-21.md`. Add anything new Google asks to this list.

## Blocking right now

1. Package ID permanence (item 1 above): owner decision.
2. Prices for the 7 products: owner decision.
3. `monthly_gem_ledger` is a subscription with a monthly base plan; owner must create it under Subscriptions and verify the 50 Gems/day for 30 days grant.
4. Account question (5e): answer "app does not allow account creation" for the closed-test build; confirm on screen. Server-side account deletion is only needed for a later build with accounts on.
5. Public pages (step 4) not yet published.
6. 10 of 17 listing languages have no approved copy (blocks publishing those locales only; en/ms/ja/ko/pt-BR/es-419/de can proceed, ms after native review).
7. A signed upload build (AAB) is still needed for step 3 and for the closed test; the stripping/size builds were handed to the MS room and have not run.

## MT-137 item 2, 2026-10-24: account type of the existing zihan.poh@gmail.com developer account

Result: **not readable without accepting terms.** play.google.com/console, signed in as `zihan.poh@gmail.com`, redirects again to `/console/u/0/accept-terms` ("New Play Console Terms of Service ... Review Terms of Service"). Nothing was clicked or accepted; Settings > Developer account is behind that page. Account type (Personal / Organisation): **UNKNOWN, waiting on owner.** Owner must click Accept himself if he agrees (developer terms update), then tell MT Personal or Organisation; MT records it here. The plan above (fresh Organisation account from the thebridged.co Google account) is unchanged.

## MT-138, 2026-10-24: owner's answer

Owner states: the `zihan.poh@gmail.com` developer account is an **ORGANISATION** account and the terms are accepted (owner's word, recorded as given). Check at 2026-10-24 ~21:00: the built-in browser still redirects play.google.com/console to `/console/u/0/accept-terms`, so the acceptance did not take effect in that browser session (it may have been done in another browser). MT does not click Accept. Production access and closed-test requirements for this account: NOT YET READ, blocked on that page.
