# Myriad of Dragons beta launch checklist

Evidence-only snapshot. `DONE` means the named repository evidence proves the gate; otherwise
the status is `IN PROGRESS`, `BLOCKED`, `NOT STARTED`, or `UNKNOWN` as stated below. No live
Play Console, deployment, signing, device, or production evidence is inferred from code.

| Gate | Who | Status | Evidence | Next action |
|---|---|---|---|---|
| Developer account type and verification | OWNER | UNKNOWN | `docs/PLAY_LAUNCH_GUIDE.md` says the account choice and verification remain owner actions | Choose account type, complete verification, record accepted status |
| Public privacy, terms and account-deletion URLs | OWNER | BLOCKED | `docs/PLAY_LAUNCH_GUIDE.md`; `docs/OWNER_RELEASE_CHECKLIST_AD57_2026-10-20.md` say pages/mailboxes still need publishing | Publish stable HTTPS pages and verify deletion request path |
| Store listing copy and support contact | OWNER | IN PROGRESS | `docs/STORE_FORMS_2026-10-21.md`; `docs/PLAY_LAUNCH_GUIDE.md` | Fill approved listing, screenshots, feature graphic, support email and URLs |
| Content rating / IARC | OWNER | NOT STARTED | `docs/PLAY_LAUNCH_GUIDE.md` says the questionnaire must be completed from final build/art | Submit the final-build questionnaire |
| Ads declaration and target audience | OWNER | NOT STARTED | `docs/PLAY_LAUNCH_GUIDE.md` marks these as owner submissions | Decide ads and 13+ audience answers |
| Data Safety form | OWNER + DEV | IN PROGRESS | `docs/STORE_FORMS_2026-10-21.md` contains the worksheet and TO CONFIRM items | Reconcile final SDK, server, encryption, sharing, retention and deletion evidence |
| Android target API 36, min SDK 26, ARM64 and IL2CPP | DEV | IN PROGRESS | `docs/ANDROID_RELEASE_RUNBOOK.md` records the intended settings; final artifact is not verified there | Verify the exact release AAB settings |
| 16 KB native-library compatibility | DEV | NOT VERIFIED | `docs/PLAY_LAUNCH_GUIDE.md` and `docs/COMPLIANCE_NO_LAWYER_CHECKLIST_2026-10-20.md` require final-build verification | Inspect `libil2cpp.so` and `libunity.so` alignment and Play pre-launch results |
| Release signing and Play App Signing | OWNER | NOT STARTED | `docs/OWNER_RELEASE_CHECKLIST_AD57_2026-10-20.md` lists upload-key/App Signing setup as owner work | Supply upload keystore, enable Play App Signing, protect backups |
| AAB size under 200 MB base limit | DEV + OWNER | BLOCKED | `docs/ANDROID_SIZE_PLAN_2026-10-20.md`: measured AAB 386,656,867 bytes; PAD/loader work remains | Approve unused-art/compression cuts or implement the documented PAD/Addressables split, then remeasure |
| Billing package and BILLING permission | DEV | BLOCKED | `docs/ANDROID_RELEASE_RUNBOOK.md` and `docs/ANDROID_SIZE_PLAN_2026-10-20.md` say billing/release inclusion is not verified | Resolve package, compile Android release and inspect merged manifest |
| Seven Play products and subscription | OWNER + DEV | IN PROGRESS | `Assets/Scripts/Purchasing/PurchaseModels.cs`; `docs/PLAY_LAUNCH_GUIDE.md`; `docs/PLAY_PRODUCTS.csv` | Owner creates IDs/prices/terms; DEV verifies receipt/restore flow |
| Purchase-verification service account and secrets | OWNER + DEV | NOT STARTED | `docs/SERVER_SECRETS_CHECKLIST.md`; `docs/REALM_DEPLOY_RUNBOOK.md` | Create least-privilege Play service account, store JSON in Secret Manager, inject env vars |
| Realm database, schema and Cloud Run deployment | DEV + OWNER | BLOCKED | `docs/REALM_DEPLOY_RUNBOOK.md` says deployment and credentials were not performed/verified | Provision Cloud SQL/secrets, migrate, deploy, verify `/health` and `/ready` |
| Server environment and secret rotation | DEV | IN PROGRESS | `CloudCode/RealmService/.env.production.example`; `docs/SERVER_SECRETS_CHECKLIST.md` | Fill deployment-managed values without committing secrets; test rollback/rotation |
| Closed-test track and tester cohort | OWNER | NOT STARTED | `docs/PLAY_LAUNCH_GUIDE.md` specifies Malaysia track and 12 testers for 14 continuous days where applicable | Create track, add eligible testers, record opt-in dates |
| Real-device smoke and purchase/restore test | OWNER + DEV | NOT STARTED | `docs/OWNER_RELEASE_CHECKLIST_AD57_2026-10-20.md` lists the required real-phone pass | Test guest, age, sign-in, offline, links, purchase, restore, deletion and notifications |
| Compliance review: UGC, odds, privacy and retention | OWNER + DEV | IN PROGRESS | `docs/COMPLIANCE_NO_LAWYER_CHECKLIST_2026-10-20.md` marks several items VERIFY; `docs/REALM_DEPLOY_RUNBOOK.md` contains retention/incident controls | Confirm Malay notice, UGC moderation, odds display, retention, export/deletion and incident contacts |
| Production-access application | OWNER | NOT STARTED | `docs/PLAY_LAUNCH_GUIDE.md` places this after the qualifying closed test | Apply only after tester evidence and all submission gates are complete |
| Staged production rollout and monitoring | OWNER + DEV | NOT STARTED | `docs/PLAY_LAUNCH_GUIDE.md` describes the post-approval rollout plan | Freeze artifact, roll out gradually, monitor crashes/ANRs/auth/IAP/server metrics |

## Immediate critical path

1. Owner supplies legal URLs, account verification, signing, package ID, Play account and product
   decisions.
2. DEV completes and verifies the release AAB, size/PAD plan, billing permission, target/API and
   16 KB checks.
3. DEV deploys Realm with owner-managed secrets; verify `/health`, `/ready`, purchase validation,
   deletion and retention paths.
4. Owner runs the closed test and records the required tester evidence before production access.
