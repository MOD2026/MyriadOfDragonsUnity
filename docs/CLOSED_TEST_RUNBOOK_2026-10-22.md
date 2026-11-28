# 14-day Play closed-test runbook

## Day 0 — prepare and record

Create the closed-testing track, upload the signed AAB, add the private tester group, and record the opt-in link. Confirm the uploaded version code, package ID, target API, and Play App Signing status. Each hotfix must use a higher integer from `ProjectSettings/AndroidVersionCode.txt`; never reuse a Play version code.

### Exact owner upload sequence

1. **OWNER:** open Google Play Console → select the application → Testing → Closed testing → Create track (or open the existing closed-test track).
2. **OWNER:** choose the tester country/region if requested, create the track, and open Releases → Create new release.
3. **DEV:** run `tools/cc13_release_candidate.ps1` from the canonical checkout after CU reports a green signed build. The gate checks target API 36, minSdk 26, ARM64-only settings, `android:appCategory="game"`, Billing/notification package presence, version code, AAB file length, and Play download size. It does not handle secrets or signing keys. Native 16 KB alignment remains an upload evidence check.
4. **OWNER:** upload the generated signed AAB from `C:\Users\zihan\Builds\Release\<yyyymmdd_hhmm>_<hash>.aab` using the upload area. If Play App Signing is new, select **Let Google manage and protect your app signing key** and upload the owner-created upload key certificate when prompted.
5. **OWNER:** review the release name, version code, package ID, supported countries, and Play warnings. Do not promote a measure or demo artifact.
6. **OWNER:** add release notes, then click **Save** and **Review release**. Resolve only owner-controlled warnings; do not invent URLs, permissions, signing values, or product data.
7. **OWNER:** click **Start rollout to closed testing** (or the equivalent rollout button), confirm the dialog, then open Testers → Email lists/Google Groups and add the private tester group.
8. **OWNER:** copy the generated opt-in link from the tester page and send it to the approved testers. Verify one tester can join, install, launch, pass age/consent, and reach Home.
9. **OWNER:** record the Play version code, release status, opt-in URL, tester group, upload timestamp, and Play App Signing status in the launch checklist.

Owner-only inputs are the Play Console application/track, countries, tester group and 12 testers, release approval, legal/privacy/terms/delete-account URLs, IARC/Data Safety declarations, Play App Signing choice, and the upload keystore. If a keystore path is needed locally, the owner creates and supplies `C:\Users\zihan\secrets\myriad-upload-keystore.jks` through the approved secret store; never paste the password or keystore in chat. The release script reads no password and never changes keys.

Give testers the opt-in link and ask them to install, launch, answer the age screen, and report device model/Android version. Export the initial tester list and keep a private date log.

## Daily routine — Days 1–14

Spend ten minutes each day:

1. Check Play Console → Testing → Closed testing for installs, crashes, ANRs, feedback, and review warnings.
2. Check Crash/ANR vitals for new clusters, affected devices, and trend changes.
3. Read new tester feedback, reproduce only the highest-impact reports, and label each as crash, ANR, blocker, defect, or copy/art issue.
4. Record tester count, continuous opt-in count, devices, build version code, and owner decision.

Suggested focus: Days 1–2 first launch/Story/Battle; Days 3–4 Cards/Deck; Days 5–6 Empire; Days 7–8 Guild/chat/mail; Days 9–10 Shop and test purchases; Days 11–12 varied devices and offline/online; Day 13 fresh-player route; Day 14 final regression and survey.

## What counts as a release blocker

- **Crash:** the app closes unexpectedly or a reproducible fatal exception prevents a route.
- **ANR:** Play reports an application-not-responding event, or the app is unresponsive long enough that the OS offers to close it.
- **Blocker:** a tester cannot install, launch, pass age/consent, reach Home, finish the first Battle, save, restore, delete an account, or complete an owner-approved purchase test; or a safety/privacy/legal issue is exposed.
- **High defect:** major data loss, duplicated purchase grant, unsafe chat behavior, broken back navigation, or a store declaration mismatch.

Cosmetic clipping, translation, or balance issues are not release blockers unless they hide controls, misstate price/odds, or prevent progression.

## Hotfix rule

Ship a hotfix only for a crash, ANR, blocker, data/purchase integrity defect, or compliance/security issue. Fix, compile-check, and create a new signed AAB. Advance the integer in `ProjectSettings/AndroidVersionCode.txt`; the release builder consumes the current value and advances the counter after a successful release build. Record old/new version code, commit, AAB hash, and Play release notes. Do not overwrite an existing uploaded version code.

## Reading Play vitals and feedback

In Play Console open the test track and inspect Android vitals → Crashes and ANRs. Compare affected users/sessions, OS/device clusters, first-seen time, and the version code. Treat a new cluster after a hotfix as unresolved until the new version is verified. Export tester feedback from the testing track/feedback view; retain the export with date, version code, device, severity, reproduction steps, and resolution. Remove personal email addresses before sharing with the wider team.

## Day 14 go/no-go

Go only when at least 12 eligible testers have remained continuously opted in for the required period where the account policy requires it; there are no open crash/ANR/blocker or purchase/data-safety/legal issues; guest, age/consent, Story, Battle, Empire, Cards, Guild, Shop, restore and deletion routes have evidence; vitals are stable; the final AAB, signing, URLs, Data Safety, IARC, listing, permissions, version code and server readiness are frozen.

No-go if the tester clock is incomplete, any critical cluster is unresolved, the release artifact changed without retesting, or any Play declaration is still unsupported. Record the owner decision and next date.
