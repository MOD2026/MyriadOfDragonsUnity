# Friends UGS release checklist — for Zihan's Dashboard execution

**No deployment performed or claimed. No live UGS verification performed or claimed anywhere in
this document — every "live" item below is marked as required evidence someone with Dashboard
access must produce, not a result this session obtained.**

## A note on this document's provenance — stated honestly, not glossed over

An earlier deployment handoff (`docs/FRIENDS_ALIAS_ROUTING_DEPLOYMENT_HANDOFF_2026-09-01.md`) and
several seat reports were written to this repo's working tree in a prior turn but **are no longer
present** — checked directly (`ls docs/`, `ls tools/seat_reports/`) before starting this task; they
were never git-committed, only written as loose files, and are gone as of this session (most likely
removed by an untracked-file cleanup between turns; the repo's tracked history and all real code
commits are unaffected and were re-verified directly for this document). This checklist is
**rebuilt fresh from the current source and git state**, not "reviewed" from documents that turned
out not to exist to review — flagged per this task's own instruction against fabricating claims.

## 1. Friends deployment target and version

| Item | Value | Verified how |
|---|---|---|
| Module | `Friends` (single CloudCode module, `netstandard2.1`) | `CloudCode/Friends/Friends.csproj` |
| Candidate commit (server logic) | `be/canonical-final-b33a63f @ 034b1141` | this session's own commit, re-confirmed present this turn |
| Candidate commit (client + server, further integrated) | `lk/revamp-line-r009 @ b8196240` ("fix(ui): re-enable Friends gifting now that BE resolves aliases server-side") | confirmed via `git log`/`git show` this turn — LK has cherry-picked the server fix (`a675ca73`) and re-enabled the client gift button that `c5200634` had defensively disabled |
| On `main`/current HEAD? | **No.** | confirmed via `git merge-base --is-ancestor lk/revamp-line-r009 HEAD` → false, this turn |
| Prior live deployment on record | `nonprod-validation` UGS environment, **LOCKED 2026-08-24** entry in `docs/LOCKED_DECISIONS_REGISTER.md:3617-3620` | tracked file, re-read this turn, still present |
| Is that prior deployment still current? | **No — it predates this fix entirely.** The Aug-24 deployment covered the pre-alias `Friends` module; `034b1141`'s alias-routing logic postdates it by a week. **This is a redeploy, not a first deploy.** | inferred from commit dates, not measured live (no UGS access) |

**Action for Zihan:** decide which candidate to deploy — `034b1141` alone (server-only, minimal) or
`lk/revamp-line-r009`'s current tip (server + the client re-enable). The client re-enable has no
effect until the server fix is live either way, so deploying the server commit first and the client
build second is the safer order if a staged rollout is wanted.

## 2. Alias backfill procedure and rollback

**Why a backfill may be needed:** `034b1141`'s reverse index
(`friends-alias-reverse` Custom Items bucket, alias → real account id) is written only at the
moment a **new** alias is minted (`FriendsOperations.ResolveCounterpartAliasAsync`). Any alias a
client already holds from before this deploys has no reverse-index entry.

**Procedure (specification — not implemented as code, per standing "do not modify production
code for a handoff" discipline from this same design in the prior, now-missing handoff doc):**

1. Deploy the server fix first (§1). Safe on its own — it only affects *new* aliases going forward.
2. Run a one-time backfill: for every account, enumerate its `FriendsIndexState`
   (`friends_index`, per-account Cloud Save — the same data `ListFriendsAsync` already reads) and,
   for each `counterpartId` listed, call the equivalent of
   `FriendsOperations.ResolveCounterpartAliasAsync(context, apiClient, counterpartId)` for **both**
   sides of the pair. This is a load-or-create operation — running it against an account that
   already has an alias is a no-op.
3. Run this as a temporary, removed-after-use script or short-lived `[CloudCodeFunction]` — not a
   permanent addition to `FriendsModule`.

**Idempotency, proven by the existing tested code path, not asserted:** `ResolveCounterpartAliasAsync`
is load-or-create — re-running the backfill (fully, partially, after an interruption, or "just in
case" without confirming it's needed) is safe and produces no duplicate or corrupted state. This is
covered directly by `Friends.ServerTests`' `ListFriends_SameCounterpartAcrossCalls_AlwaysReturnsTheSameAlias`
(re-run fresh this turn — see §6).

**Rollback:** revert the CloudCode deployment to the pre-`034b1141` module. No data cleanup is
required — the `friends-alias-reverse` bucket and any alias entries written by the new code are
additive; the old module code simply stops reading them. **Caveat:** if the client build was also
updated to only ever send/expect aliases (the `lk/revamp-line-r009` re-enable), rolling back the
server alone would break that client — server and client rollback must be paired if both were
deployed together.

## 3. Real gift send/receive verification

No live verification has been performed — this is the exact script Zihan (or whoever executes)
should run post-deploy, using two real accounts:

1. Account A sends a friend request to Account B (`AddFriend`, real account id — this input is
   unaffected by the alias fix, confirmed in `FriendsOperations.cs`).
2. Account B calls `ListFriends`, confirms the incoming request row's `counterpartAliasId` is
   present and is **not** Account A's raw id.
3. Account B calls `AcceptFriend` using that exact alias as the target.
4. Both accounts call `ListFriends` again; confirm each other's alias resolves consistently
   (A's alias for B is stable across calls; same for B's alias for A).
5. Account A calls `SendDailyGift` using B's alias. **Expected: `{"success": true}`** — this is the
   exact call that failed before `034b1141` (server tried to resolve the alias as if it were a raw
   id and found no relationship). A failure here after deploying `034b1141` means either the
   backfill (§2) hasn't run for a pre-existing pair, or the deployed module doesn't actually include
   `034b1141`.
6. Repeat step 5 the next UTC day (or adjust the server clock in a non-prod test) to confirm
   `GIFT_ALREADY_SENT_TODAY` on a same-day repeat and success again the following day.

**Acceptance requires actual output from these six steps against the real deployed environment** —
not a restatement of the unit test results in §6, which prove the logic in isolation, not that it's
live.

## 4. Environment, project, organization, credentials, and service-account prerequisites

| Prerequisite | Status | Source |
|---|---|---|
| Project ID | `72b99c7b-5221-4822-9a04-73677f2c0124` | `ProjectSettings/ProjectSettings.asset:783`, re-confirmed this turn |
| Organization ID | `unity_cdf2fa4cb6a66fc8835b` | `ProjectSettings/ProjectSettings.asset:787`, re-confirmed this turn |
| Environment | Confirm `nonprod-validation` (matches the one real prior deployment on record) vs. `production` (the Editor's own linked environment name) — **these may not be the same target; do not assume** | `docs/LOCKED_DECISIONS_REGISTER.md:3619` vs. `Library/com.unity.services.core/UnityServicesProjectConfiguration.json` |
| `ugs` CLI or Dashboard access | **Absent from this session** — no binary found (`which ugs` → empty), no `.ugs` config anywhere in the repo | checked directly this turn |
| Service-account key | **Absent from this session** — none found anywhere in the repo | checked directly this turn |
| Cloud Code deploy/publish permission | Required for the `Friends` module specifically | standard UGS IAM requirement, not verifiable from here |
| Cloud Save Custom Items permission | Required — the new `friends-alias-reverse` bucket and the existing `friends-graph`/`friends_index` all use it; the module's own `ServiceToken`-for-writes/`AccessToken`-for-reads split is already proven correct for the sibling `friends-graph` bucket | `CloudCode/Friends/CloudSaveFriendsStore.cs`'s own doc comment |
| Named deployment owner | **Zihan** (designated by CC6, per this session's own prior record) | this dispatch is explicitly addressed to Zihan's Dashboard execution |

## 5. Exact live evidence required for acceptance

Not satisfied by anything in this repo today. Acceptance requires, verbatim:

1. Confirmation of which environment (`nonprod-validation` or `production`) actually received the
   deploy, with a timestamp and the deployed commit hash.
2. The real request/response pairs (or Dashboard logs) for all six steps in §3, run against two
   real accounts in that environment — not simulated, not unit-tested.
3. Confirmation the backfill (§2) was run (or a stated decision that it wasn't needed, with the
   reasoning — e.g. "no prior alias-only `ListFriends` deployment existed before this one, so there
   is nothing to backfill").
4. If anything fails: the exact error code returned (this module's real error codes are
   `AUTHENTICATION_REQUIRED`, `INVALID_REQUEST`, `SELF_TARGET_NOT_ALLOWED`, `ALREADY_REQUESTED`,
   `INCOMING_REQUEST_PENDING`, `ALREADY_FRIENDS`, `NOT_RECIPIENT`, `REQUEST_NOT_FOUND`,
   `NOT_AUTHORIZED`, `NOT_FRIENDS`, `GIFT_ALREADY_SENT_TODAY`, `CONFLICT` — confirmed exhaustively
   from `CloudCode/Friends/FriendsOperations.cs`), not a paraphrase.

## 6. Failure/retry/idempotency behavior — real, tested, cited exactly

| Behavior | Mechanism | Test proving it |
|---|---|---|
| Concurrent conflicting writes | Optimistic-concurrency retry, `MaxConflictReconciliations = 1` (one retry, then `CONFLICT`) | `FriendsOperations.cs:19` and its use in `AddFriendAsync`/`RespondToRequestAsync`/`SendDailyGiftAsync` |
| Duplicate/retried `AddFriend` | Rejected as `ALREADY_REQUESTED`/`INCOMING_REQUEST_PENDING`/`ALREADY_FRIENDS` depending on existing state — never double-creates a relationship | `AddFriend_DuplicateOutgoingRequestIsRejected`, `AddFriend_WhileAnIncomingRequestIsPending_IsRejected_NotAutoAccepted`, `AddFriend_AlreadyFriendsIsRejected` |
| Same-day repeated gift | `GIFT_ALREADY_SENT_TODAY`, keyed per direction per UTC day | `SendDailyGift_FirstGiftOfTheDaySucceeds_SecondFromTheSameSenderSameDayIsRejected` |
| Alias resolution idempotency | Load-or-create — re-resolving an existing alias returns the same value, never mints a second one | `ListFriends_SameCounterpartAcrossCalls_AlwaysReturnsTheSameAlias` |
| Alias-vs-literal-id fallback | An unrecognized string (any real target id, e.g. `AddFriend`'s) passes through unresolved rather than erroring | `AddFriend_StillRequiresARealAccountId_AliasResolutionDoesNotApply` |
| Best-effort index bookkeeping | A conflict updating the non-authoritative `FriendsIndexState` is swallowed, never surfaces as an operation failure — the real relationship write is already durable by that point | `FriendsOperations.cs`'s own doc comment on `AddToIndexAsync`/`RemoveFromIndexAsync` |

**Real, executed test totals, re-run fresh this turn:**
```
$ dotnet test   (CloudCode/Friends/Friends.ServerTests)
Passed! - Failed: 0, Passed: 30, Skipped: 0, Total: 30
```
This proves the logic above in isolation. It is **not** live evidence — §5 still applies in full.

## Concrete deployment package for Zihan

1. Commit to deploy: `034b1141` (minimum) or `lk/revamp-line-r009 @ b8196240` (server + client
   re-enable) — Zihan's choice per §1.
2. Confirm target environment (`nonprod-validation` vs `production`) before deploying — §4.
3. Deploy via Dashboard or `ugs` CLI (Zihan's own credentials — none of this session's).
4. Run the backfill per §2.
5. Run the six-step verification script in §3 against two real accounts.
6. Record the exact evidence in §5 as the acceptance artifact.

## Blocker list — everything outside this session's reach

1. No `ugs` CLI, no service-account key, no Dashboard access — this session cannot perform any
   step above itself.
2. Target environment (`nonprod-validation` vs `production`) is not confirmed — must be resolved
   before step 3 above.
3. No live evidence of any kind exists yet for this specific fix — §5 is entirely outstanding.
4. This fix is not yet on `main`/current HEAD — a merge/integration decision (LK's lane) is a
   prerequisite independent of the UGS steps, though the two can proceed in parallel.

## Explicit non-claims

No deployment was performed. No live UGS call was made. No gift send/receive was actually
exercised against a real environment. Every "confirmed" statement in this document traces to a
direct source-code or git citation made this turn, not to an assumption or a prior document (which
no longer exists to cite). No Battle, UI, save-contract, or Daily Login file was read for
modification or changed as part of this task.
