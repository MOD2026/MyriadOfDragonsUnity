# Friends UGS execution list — split by who performs each step

**No deployment performed or claimed. No live verification performed or claimed.** This document
splits `docs/FRIENDS_UGS_RELEASE_CHECKLIST_2026-09-02.md`'s content into two lanes: what only
Zihan can do (Dashboard/owner access this session doesn't have), and what BE provides (the package
and the exact verification commands/expected results). No Friends code or UI file was reopened,
re-read for editing, or changed to produce this document — confirmed by `git status` before and
after.

Current state, re-confirmed this turn: commit `034b1141` (server fix) is not on `main`; LK's
`lk/revamp-line-r009 @ b8196240` carries it further (cherry-picked as `a675ca73`, plus a client
gift-button re-enable) and is also not yet on `main`.

---

## ZIHAN — Dashboard-only actions (owner access required, cannot be performed from this session)

### Z1. Environment/project confirmation
- [ ] Open Unity Dashboard, confirm access to org `unity_cdf2fa4cb6a66fc8835b`, project
      `72b99c7b-5221-4822-9a04-73677f2c0124`.
- [ ] Confirm which environment is the actual current CloudCode deployment target for the
      `Friends` module today: `nonprod-validation` (the one environment with a real prior
      deployment on record, per `docs/LOCKED_DECISIONS_REGISTER.md`'s LOCKED 2026-08-24 entry) or
      `production` (the Editor's own linked environment name, per
      `Library/com.unity.services.core/UnityServicesProjectConfiguration.json`). **Do not assume
      these are the same environment** — confirm on the Dashboard before deploying.

### Z2. Deploy
- [ ] Choose which commit to deploy (BE package §1 below has both options and the tradeoff).
- [ ] Deploy the `Friends` CloudCode module via Dashboard or `ugs` CLI, to the environment
      confirmed in Z1.
- [ ] Record: exact commit hash deployed, environment, timestamp.

### Z3. Run the backfill
- [ ] Execute the one-time alias backfill (BE package §2 below has the exact procedure) against
      the same environment, immediately after Z2.
- [ ] Record: whether it ran, how many accounts/pairs it touched (if the tooling reports this), or
      the explicit decision that it wasn't needed (e.g. no prior alias-only deployment existed to
      backfill from).

### Z4. Run the live verification script
- [ ] Execute the six-step script (BE package §3 below) against two real accounts in the deployed
      environment.
- [ ] Capture the actual request/response pairs or Dashboard logs for each step — not a summary,
      the real output.

### Z5. Accept or roll back
- [ ] If all six steps in Z4 succeed as specified: accept, using BE package §5's evidence-bundle
      format to record it.
- [ ] If any step fails: capture the exact error code (BE package §3 lists the module's real,
      exhaustive error-code set), then follow BE package §4 (rollback) if the failure isn't
      resolvable by re-running the backfill.

---

## BE — deployment package and verification commands/results (provided here, this turn)

### §1. What to deploy — two options, tradeoff stated

| Option | Commit | Contents |
|---|---|---|
| Minimal | `be/canonical-final-b33a63f @ 034b1141` | Server-side alias-to-account routing only |
| Further-integrated | `lk/revamp-line-r009 @ b8196240` | Same server fix (cherry-picked as `a675ca73`) + the client gift button re-enabled (was defensively disabled by `c5200634` pending this fix) |

Deploying the minimal option alone is safe — the client button stays disabled until the
further-integrated client build ships separately. Deploying the further-integrated option requires
shipping that client build alongside the server deploy, or players will see an enabled button
hitting a server that isn't ready yet (if deployed out of order).

### §2. Alias backfill — exact procedure

**Trigger condition:** any account holding a `counterpartAliasId` minted before `034b1141`
deploys has no entry in the new `friends-alias-reverse` reverse-index bucket.

**Procedure:**
1. Deploy the server fix first (§1) — safe standalone, only affects aliases minted from that point
   forward.
2. One-time pass: for every account, read its `FriendsIndexState` (`friends_index`, per-account
   Cloud Save item — the same data `ListFriendsAsync` already reads) and for each listed
   `counterpartId`, invoke the load-or-create alias resolution
   (`FriendsOperations.ResolveCounterpartAliasAsync`'s real, already-shipped logic) for **both**
   sides of the pair.
3. Run as a temporary script or short-lived function, removed after use — not a permanent module
   addition.

**Idempotency (real, tested, not asserted):** load-or-create means re-running this against an
account that already has an alias is a no-op. Proven by
`Friends.ServerTests`'s `ListFriends_SameCounterpartAcrossCalls_AlwaysReturnsTheSameAlias` — see
§5 verification commands below for the exact re-run.

### §3. Real gift send/receive verification — exact script and expected results

Run against two real accounts (A, B) in the deployed environment:

| Step | Call | Expected result |
|---|---|---|
| 1 | A calls `AddFriend` targeting B's real account id | `{"success": true, "status": "Pending"}` |
| 2 | B calls `ListFriends` | Response contains a `Pending` row with a `counterpartAliasId` that is **not** A's raw account id |
| 3 | B calls `AcceptFriend` using that exact alias as the target | `{"success": true, "status": "Accepted"}` |
| 4 | A and B each call `ListFriends` again | Each side's alias for the other is the same value as in step 2/3 (stability) |
| 5 | A calls `SendDailyGift` using B's alias | `{"success": true}` — **this is the exact call that failed before `034b1141`** |
| 6 | A repeats step 5 same UTC day | `{"success": false, "errorCode": "GIFT_ALREADY_SENT_TODAY"}` |
| 7 | A repeats step 5 the next UTC day | `{"success": true}` again |

**Exhaustive real error-code set** (confirmed from `CloudCode/Friends/FriendsOperations.cs`, so a
result outside this list means something is actually broken, not just "an error"):
`AUTHENTICATION_REQUIRED`, `INVALID_REQUEST`, `SELF_TARGET_NOT_ALLOWED`, `ALREADY_REQUESTED`,
`INCOMING_REQUEST_PENDING`, `ALREADY_FRIENDS`, `NOT_RECIPIENT`, `REQUEST_NOT_FOUND`,
`NOT_AUTHORIZED`, `NOT_FRIENDS`, `GIFT_ALREADY_SENT_TODAY`, `CONFLICT`.

### §4. Rollback

Revert the CloudCode deployment to the pre-`034b1141` module version. No data cleanup required —
the `friends-alias-reverse` bucket is additive; old module code simply never reads it.
**Paired-rollback caveat:** if the further-integrated client build (§1) was also shipped, it must
be rolled back together with the server — a client that only ever sends aliases will break against
a rolled-back server that expects raw ids for `Accept`/`Decline`/`Remove`/`SendDailyGift`.

### §5. Live evidence bundle — exact format required for acceptance

Not satisfiable from this session. The bundle Zihan produces during Z2-Z4 must contain:
1. Deployed commit hash + environment + timestamp (Z2).
2. Backfill run confirmation or the explicit not-needed decision + reasoning (Z3).
3. The real request/response pairs for all 7 steps in §3 (Z4) — actual output, not a restatement.
4. Any error codes hit, verbatim, cross-checked against the exhaustive list in §3.

### Verification commands BE can run right now (logic-level, not liveness — re-run fresh this turn)

```
cd CloudCode/Friends/Friends.ServerTests
dotnet build
dotnet test
```
Real result, executed this turn:
```
Build succeeded. 0 Warnings. 0 Errors.
Passed! - Failed: 0, Passed: 30, Skipped: 0, Total: 30
```
This proves the routing/idempotency/alias-stability logic in isolation. **It is not, and is never
presented as, evidence of a live deployment** — §5's bundle is the only thing that closes this.

## Explicit non-claims

No deployment performed. No live UGS call made. No gift send/receive actually exercised against a
real environment. No Friends code or UI file was reopened or modified to produce this document.
