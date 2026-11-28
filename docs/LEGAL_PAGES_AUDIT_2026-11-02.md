# Legal pages audit (MT-182)

Pages: `docs/WEBSITE/privacy.html`, `terms.html`, `delete-account.html` (read in full). Compared with `docs/CLOSED_TEST_STORE_PACK_2026-11-02.md` and the code at integration `38d172c15`. **No HTML was changed**: nothing below is proven wrong by code in a way that has one safe correction, and the rest is the owner's legal wording.

## Main finding

The pages describe the full public game (accounts, Google and Facebook sign-in, chat, Guild, mail, World Map, wallet, purchases with Google Play Billing, Unity Gaming Services, Cloud Run and Cloud SQL). The closed-test build has every network flag false (`release_flags.json`), so most of that does not happen in the build. The pages do not say "closed test", so a reader sees a larger data collection than the build does. That is over-disclosure, not under-disclosure, but the Data safety form in Play Console must match the build, not the page, and the two will differ.

## Statements: wrong, missing or UNVERIFIED

| Statement | Status |
|---|---|
| "We collect account and guest identifiers, device identifiers…" (privacy) | Not true of the closed-test build as far as the code shows (Auth is gated off). Over-broad. Device identifiers: **UNVERIFIED** (no code path found, AAB not inspected). |
| Guild, mail, chat, daily login, World Map, wallet, safety-report data (privacy) | Features are off in the build. True for the public game only. |
| "Analytics and crash reports are collected only after you accept them" (privacy) | Crash capture follows consent (`ReleaseDiagnosticsBootstrap.cs`); telemetry needs the flag and consent (`TelemetrySwitch.cs`). Consistent with code. Native crash dumps may not stop at runtime: **UNVERIFIED**. |
| Unity Gaming Services provides Authentication, Cloud Save, Cloud Code, Analytics and Cloud Diagnostics | Packages are present; Analytics is off in `UnityConnectSettings.asset`; the others are gated off in the build. |
| Cloud Run and Cloud SQL (PostgreSQL) in Singapore | Not in the repo. **UNVERIFIED** (BE-127 says no deployed module is evidenced). |
| Google Play Billing; Gems purchased; refunds | `store_iap` false. No purchase in the closed test. Billing library in the AAB: **UNVERIFIED**. |
| Google Sign-In and Facebook Login (privacy, terms) | Not in the closed-test build. Whether the build contains the provider code: **UNVERIFIED**. |
| "Analytics events are retained for 13 months; chat and mail 90 days" | Server settings, not in the repo. **UNVERIFIED**. |
| "Deletion in-app… Download my data" | The deletion service exists but is gated off with `account` false. In-app deletion is not reachable in the closed test. Email route (privacy@thebridged.co) works. |
| "13+ age gate" | The age screen is asked only inside Create Account, which a guest never sees (`StartupSoftLandingPresenter.cs:306`). In the closed test there is no age question. The page's wording is wrong for this build. |
| "Random-item odds are disclosed in-game" | True: `PackOddsCopy.cs`, Shop odds section. |
| Company name, address, contacts, Singapore law | From the owner (README); not checkable in code. |
| Malay text | Both Malay sections say they are a draft awaiting native review. |

## /ms/ pages

The app opens `thebridged.co/ms/privacy`, `/ms/terms`, `/ms/delete-account` (`Assets/Scripts/Account/PrivacyUrls.cs`). The repo has no separate Malay files: each page already holds English and Malay together, switched by `#en` / `#ms` links. So the `ms/` copies are the same three files. They are in the upload package.

## Links and assets

The three pages reference only `#en`, `#ms`, `privacy.html`, `terms.html`, `delete-account.html`. No image, script, font or stylesheet file. Every link resolves inside one folder, including the `ms/` copy. No broken relative link. Email addresses are text, not mailto links.

## Live site

On 2026-11-02, `https://thebridged.co/privacy` and `/privacy.html` both returned HTTP 404 and `/ms/...` also 404. The pages are not live. The game opens addresses without `.html`; the host must serve them that way. **UNVERIFIED** until uploaded.

## Google Play rule for closed-test testers

Google Play Console Help, "Test your app" (https://support.google.com/googleplay/android-developer/answer/14151465): for **personal** developer accounts created after 13 November 2023, a closed test needs at least 12 testers opted in continuously for at least 14 days. The page I read does not say the same applies to organisation accounts. The owner states the Play Console account is an ORGANISATION account; Google's page names only personal accounts, so this rule does not apply unless the Play Console production-access page shows it (checklist item 12 in CLOSED_TEST_STORE_PACK_2026-11-02.md).

## Smallest fixes

1. Add a short line on each page, "Closed test: accounts, chat, Guild, mail and purchases are not active." Owner: owner (legal wording).
2. Change the 13+ age sentence to say the age question appears only when creating an account. Owner: owner.
3. Upload and test the six addresses. Owner: owner.

## Changes made (MT-183, wording only)

- All three pages: a closed-test notice at the top, English and Malay, above the language sections. The Malay line is a **draft** (no native review).
- `privacy.html`: the "13+ age gate" sentence is now "for players aged 13 and over; where the app asks for a date of birth (Create Account), players under 13 cannot use chat, Guild chat or friends and cannot make purchases", English and Malay. The rest of the paragraph is unchanged.
- `delete-account.html`: one added line, English and Malay: in-app deletion only when accounts are on; in the closed test, deletion by email to privacy@thebridged.co.
- Not changed: `terms.html` still says "The game uses a 13+ age gate" (English and Malay). MT-183 did not ask for it; the same fix applies (owner decision).
- Links re-checked on all three pages: only `#en`, `#ms` and the three page names, all resolving. No asset files. The upload package (root and `ms/`) was rebuilt from these files and compared byte for byte.

- MT-184: `terms.html` now has the same age wording as `privacy.html` (English and Malay): for players aged 13 and over; where the app asks for a date of birth (Create Account), players under 13 cannot use chat, Guild chat or friends and cannot make purchases. The rest of the paragraph is unchanged. Package rebuilt and compared byte for byte; link check repeated with no broken link.

- MT-187: on GoDaddy Website Builder the pages live at `/privacy`, `/terms` and `/delete-account`, so the in-page links must have no `.html`. The pages in `docs/WEBSITE/` keep `privacy.html` etc. for a plain static host; the builder variants (`BUILDER/` in the upload folder, HTML and text) link to `https://thebridged.co/privacy`, `/terms` and `/delete-account`. A script found no `.html` in any href, no script tag and no asset reference in the BUILDER files, and every link is one of the three addresses or an `#en`/`#ms` anchor.

- MT-188: the company name is now "Bridged Private Limited" (was "Bridged Pte Ltd") on the three pages and in `docs/WEBSITE/README.md`, English and Malay lines. The registered address "24 Bukit Batok Street 52 #14-02, Singapore 655290" is unchanged (owner confirmed). The pages are also published on a free Google Site (public): https://sites.google.com/thebridged.co/myriad-of-dragons/privacy , /terms , /delete-account.
