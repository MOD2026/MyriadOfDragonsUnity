# Gmail cleanup proposal, 2026-10-24 (PROPOSAL ONLY: nothing was deleted, trashed, archived or unsubscribed)

Account: the Google account that owns the tester forms (`zihan.poh@gmail.com`), 13.39 GB of 15 GB used (89%). Read-only look done 2026-10-24 by MT in the owner's signed-in browser.
This file names no personal contacts on purpose: it is committed to the project repo. Senders that are personal, family, work, banks, Google, Play Console or thebridged.co are excluded from every proposal below (hard stops).

## 1. Where the 13.39 GB really sits (Google One > Storage)

| Service | Used | Note |
|---|---:|---|
| Google Photos | 5.30 GB | The second biggest block; nothing here is a Gmail job. Review it in Google Photos (Free up space / large videos), separately. |
| Gmail | 6.17 GB | This proposal. Inbox shows 16,428 unread. |
| Other | 1.51 GB | Not itemised by Google One (shared items, WhatsApp, system data). |
| Google Drive | 0.30 GB | Small: the forms and response sheet are tiny. |
| Device backup | 0.10 GB | Two phones (Galaxy S20+ 21 MB, Galaxy S23 81 MB). |

So even a perfect Gmail cleanup frees at most about 6 GB; Photos (5.3 GB) is an equal target.

## 2. What the numbers can and cannot tell us

- Gmail's website does not show size per sender. Google One's "Emails with large attachments" tool gives real sizes, but only for large items: it lists **32 emails** (each over 3 MB) that add up to about **253 MB**. So large attachments are only about 4% of Gmail's 6.17 GB. The rest is **thousands of small to medium emails** (newsletters, alerts, notifications) plus their embedded images.
- Counts below were read from Gmail search result pages by a script (50 per page). Gmail search returns at most about 150 results per query and shows leftover rows for queries with no match, so each count is a **lower bound**, and a query whose list contained no sender that matches it is reported as "none found". Sizes marked "not measured" are exactly that; no size is invented.
- Because of this, the proposals are by sender or category with an age cut (`older_than:`), not by size. After approval, the Google One tool can be rerun to measure the real gain.

## 3. Proposal table (owner approves by row number)

"Trash" means Gmail's Trash only (recoverable for 30 days). Nothing is ever emptied or deleted forever.

| # | Sender or search query | Messages seen (lower bound) | Size | What it is | Proposal |
|---:|---|---:|---|---|---|
| 1 | `from:ED-SO@ntu.edu.sg` | 21 (since Dec 2022) | 6 of them are 3.8 to 9 MB (about 38.5 MB); rest not measured | NTU Sustainability Office newsletter, many embedded images | **Trash older than 90 days** |
| 2 | `from:GAIN-Events@ntu.edu.sg` | 44 | 4 of them are 3.2 to 3.6 MB (about 13.7 MB); rest not measured | NTU GAIN event newsletter (GAINSIGHTS issues) | **Trash older than 90 days** |
| 3 | `from:mom_newsletter@notify.gov.sg` | 13 | one is 5.8 MB; rest not measured | Government newsletter (employment) | **Trash older than 90 days** |
| 4 | `from:hdbhousingscene@notify.gov.sg` and `from:HDB-eAlert@notify.gov.sg` | 6 + 5 | one is 4.8 MB; rest not measured | Government housing newsletters and alerts | **Trash older than 90 days** |
| 5 | `category:promotions` | 150 seen (more exist) | not measured | Marketing mail | **Trash older than 90 days** |
| 6 | `category:social` | 150 seen (more exist) | not measured | Social network notifications | **Trash older than 90 days** |
| 7 | `category:forums` | 101 | not measured | Mailing lists | **Trash older than 1 year** |
| 8 | `category:updates` | 150 seen (more exist) | not measured | Mixed: receipts, bank and travel confirmations, alerts | **Keep** (receipts and bank alerts live here); only revisit sender by sender |
| 9 | Large attachments (Google One tool, 32 emails over 3 MB, about 253 MB) | 32 | 3 to 33 MB each; biggest: a 33 MB investor-deck email, 22 MB zip and deck, 22 MB deck, 14 MB grant application, 14 MB and 12 MB PDF bundles | Work, family and personal documents | **Keep** (not newsletters); owner may point at any single one to trash |
| 10 | `in:spam` | 144 | not measured | Spam | **No action**: Gmail deletes spam by itself after 30 days |
| 11 | `in:trash` | 100 (page limit) | not measured | Trash | **No action**: Gmail deletes Trash by itself after 30 days; we never empty it |
| 12 | Inbox overall | 16,428 unread | the bulk of the 6.17 GB | Mixed | Do the rows above first, then re-measure; the unread count alone is not a reason to delete |

### "MOD related" mail (Myriad of Dragons, Unity, builds, Tencent, GitHub, Kickstarter)

| # | Sender or search query | Messages seen | What it is | Proposal |
|---:|---|---:|---|---|
| M1 | `from:noreply@github.com` | 8 | GitHub notifications | **Trash older than 90 days** |
| M2 | `from:hunyuan_playground@tencent.com` | 6 | Tencent Hunyuan 3D service mail (terms, credits, receipts) | **Keep**: the AI-disclosure decision depends on Tencent's terms; revisit after the release |
| M3 | `subject:(MOD OR Myriad) OR "Myriad of Dragons"` from the account itself | 13 | Self-sent notes and attachments about the game | **Keep** until the owner has read them; offer to list them |
| M4 | `no_reply@email.apple.com` with "Myriad" in the subject | 10 | Apple receipts / developer mail | **Keep** (receipts) |
| M5 | `from:unity.com OR from:unity3d.com`, `from:anthropic.com OR from:claude.ai`, `from:openai.com`, `from:kickstarter.com` | none found | No mail from these senders turned up in the search pages (they may arrive on a different address) | Nothing to do |
| M6 | one outside sender (an Android developer address) | 6 | Subject mentions Myriad; unknown sender | **Ask the owner** before any action |
| M7 | `from:thebridged.co`, `from:thebridged.com` | 15 (7 + 8) | The company's own mail | **Never touch** (hard stop) |

## 4. Never touched, whatever the owner approves

Mail from banks and payment services (including bank alert senders and insurers), Google, Play Console, any thebridged.co / thebridged.com address, family, and any sender not on the approved list. Nothing is unsubscribed from without asking first. After approval the only action is Move to Trash; never Empty trash, never Delete forever.

## 5. How the approval and the cleanup would run

1. Owner replies with the row numbers to approve (for example "1, 2, 3, 4, 5, 6, M1").
2. MT runs one Gmail search per approved row (for example `from:ED-SO@ntu.edu.sg older_than:90d`), checks the first page shows only that sender, selects all matching conversations and clicks Move to Trash. It reports the count moved per row.
3. MT reruns Google One > Storage to report the real GB freed.
4. Photos (5.3 GB) is a separate decision: the owner opens Google Photos > Free up space, or tells MT what to look for.
