# Friends alias-reverse-index backfill tool — run instructions for nonprod-validation

**Temporary tool. Delete `CloudCode/Friends/FriendsAliasBackfillTool.cs` and redeploy the `Friends`
module once this has been run and accepted — it is not a permanent production endpoint.**

## What it is

`BackfillFriendsAliasReverseIndex`, a `[CloudCodeFunction]` in the same `Friends` module
(`be/canonical-final-b33a63f @ 5b93e50`), added specifically because the Dashboard's Deployment
window cannot run the backfill itself. It does not modify `FriendsOperations.cs` or any other
existing Friends file — it's a standalone addition, reusing the same alias store calls the real
module already ships with.

## Why it needs an account-id list as input

Cloud Save has no "enumerate every player" API this tool (or anything else in this codebase) can
call — stated plainly rather than assumed away. You need to supply the account-id list yourself,
e.g. an export from the Dashboard's player list or analytics. If you don't have a full list, a
reasonable starting set is every account that has ever used Friends — the tool is safe to re-run
later with a longer list as you obtain one; anything already resolved is reported as skipped, not
re-processed.

## How to run it

Via the Dashboard's Cloud Code "Run function" test tool (or `ugs cloud-code run`, if using the
CLI), call:

```json
{
  "function": "BackfillFriendsAliasReverseIndex",
  "params": {
    "request": {
      "accountIds": ["<account-id-1>", "<account-id-2>", "..."]
    }
  }
}
```

against the `nonprod-validation` environment (the same one `034b1141` was deployed to per your
2:17 AM GMT+8 confirmation).

## What you'll get back

```json
{
  "accountsScanned": <int>,
  "aliasesUpdated": <int>,
  "aliasesSkipped": <int>,
  "accountsFailed": <int>,
  "failedAccountIds": [ ... ],
  "errors": [ "<accountId>: <reason>", ... ]
}
```

- `accountsScanned` — how many entries in your input list were actually processed (blank entries
  are skipped before counting; duplicates in your input are each counted).
- `aliasesUpdated` — distinct accounts (the ones you listed, plus every counterpart found in their
  friends index) for which something new was written this run.
- `aliasesSkipped` — distinct accounts that already had both an alias and a reverse-index entry —
  a true no-op.
- `accountsFailed` / `failedAccountIds` / `errors` — anything that threw a storage error partway
  through; safe to re-run the same list afterward, since everything already written stays written.

## Proving the second run is a no-op — do this as part of acceptance

1. Run the function once with your real account-id list. Record the full response.
2. Run it again, **with the exact same list**, immediately after.
3. **Expected on the second run:** `aliasesUpdated: 0`, and `aliasesSkipped` equal to the total
   number of distinct accounts touched by the first run (your scanned accounts plus every
   counterpart their friends index listed). If the second run reports any nonzero
   `aliasesUpdated`, something is wrong — stop and report it rather than proceeding to gift
   verification.

## What this does NOT do

It does not enumerate accounts for you, does not touch `FriendshipRecord`/relationship data itself
(only the alias and reverse-index buckets), and does not call `SendDailyGift` or anything else —
running the actual gift verification script is a separate step
(`docs/FRIENDS_UGS_EXECUTION_LIST_2026-09-02.md` §3), to be done after this backfill and its
no-op-on-second-run proof are both complete.

## After acceptance

Delete `CloudCode/Friends/FriendsAliasBackfillTool.cs` (and its test file,
`CloudCode/Friends/Friends.ServerTests/FriendsAliasBackfillToolTests.cs`, if you want the test
suite to stay minimal) and redeploy `Friends` without it.
