# Compliance without a lawyer (owner decision 2026-10-20) - CC13 web check
Owner will not engage a lawyer. This lists what the platform and Malaysian law actually require, what is covered, and who closes each gap. Web sources are secondary summaries; items marked VERIFY must be checked on the official page by the owner before submission.

| # | Requirement | Source | Status | Owner room |
|---|---|---|---|---|
| 1 | Privacy policy URL live, matching Data Safety form | Play policy | Draft exists (ST-STORE-01), needs publishing | owner |
| 2 | Account deletion in-app AND web link; Data Safety deletion questions; deactivation is not deletion | Play User Data policy (bleepingcomputer, Play help) | In-app flow exists; web page drafted; BE purge step in BE-68 | BE, owner |
| 3 | UGC (guild chat, mail): terms accepted before posting, in-app report AND block, timely action | Play UGC policy (support.google.com/googleplay/android-developer/answer/9876937) | Report/Block wired (MT-38 tests); terms acceptance before chat to confirm | MT |
| 4 | Odds disclosure for random paid items before purchase | Play Monetization policy (Fenwick 2019 summary) | PackOddsCopy.cs / CollectionPackOdds.cs exist; verify shown on every pack purchase screen | CR |
| 5 | Content rating questionnaire (IARC): answer honestly: users interact, in-app purchases with random items | Play Console | owner fills in | owner |
| 6 | Target API 36 for new apps/updates from 2026-08-31 (extension to 2026-11-01 possible) | developer.android.com target-sdk | FR-118 step 1 | FR |
| 7 | Android 16 (API 36): on screens 600dp+ apps cannot lock orientation/aspect; check games exemption (appCategory=game) and large-screen layout | Android 16 behaviour changes (blog summaries, VERIFY) | not checked | FR |
| 8 | 16 KB page size support | Play requirement | FR-118 step 1 | FR |
| 9 | New personal Play account: closed test with 12 testers for 14 days before production; organisation account (D-U-N-S) exempt per third-party guides | Play help answer 14151465 | owner picks account type, VERIFY exemption | owner |
| 10 | Malaysia PDPA 2024 amendment: privacy notice in English AND Bahasa Malaysia; breach notification to the Commissioner and to affected users (72 h reported in secondary sources, VERIFY); DPO appointment for thresholds (VERIFY); cross-border transfer needs substantially similar law or adequate protection, or consent; fines up to MYR 1,000,000 | Baker McKenzie, Sidley, PwC summaries | notice exists in English only; no Malay | ST (Malay), BE (breach runbook), owner (DPO/threshold check at pdp.gov.my) |
| 11 | Age 13+ gate, chat limits under 18, no ad targeting of children | own decision | built; wording to confirm | MT |
| 12 | Sign-in provider rules: Facebook needs privacy URL, terms URL, data-deletion URL, Data Use Checkup; Apple Sign-In only if iOS ships | Meta/AD-57 | owner | owner |

Low-cost substitutes for the lawyer review: use the ST drafts as written; keep every promise in the policy true to what the code does (retention, deletion, export); keep a dated change log of the policy; run the Play Console pre-launch report and policy-status page before submitting; ask Google's own Policy Center and pdp.gov.my for anything marked VERIFY.
