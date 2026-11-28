# Friends backfill deployment package — commit 5b93e50

**No live completion claimed. Deployment remains Zihan-owned — every action below is either
already-executed local build/test evidence (labeled as such) or a Dashboard/CLI step for Zihan to
perform, never something this session performed against `nonprod-validation`.**

## 1. Exact module source / commit

| Item | Value |
|---|---|
| Module | `Friends` (`CloudCode/Friends/Friends.csproj`, `netstandard2.1`) |
| Commit | `be/canonical-final-b33a63f @ 5b93e50` |
| Files added by this commit | `CloudCode/Friends/FriendsAliasBackfillTool.cs` (188 lines), `CloudCode/Friends/Friends.ServerTests/FriendsAliasBackfillToolTests.cs` (203 lines) — both new, additive only |
| Files modified by this commit | **none** — `FriendsOperations.cs` and every other existing Friends production file are untouched, confirmed by the commit's own diffstat (`2 files changed, 391 insertions(+)`, zero deletions) |
| Parent commit | `034b1141` (the alias-routing fix already confirmed live in `nonprod-validation` as of 2026-09-02 02:17 GMT+8, per Zihan's own report) |

## 2. Build result — fresh, executed this turn

```
$ dotnet build   (CloudCode/Friends)
Build succeeded. 0 Warnings. 0 Errors.

$ dotnet test    (CloudCode/Friends/Friends.ServerTests)
Passed! - Failed: 0, Passed: 35, Skipped: 0, Total: 35
```

35 = 30 carried (unaffected — no existing test touched by this commit) + 5 new, covering: first-run
resolution of both sides of every counterpart pair, second-run no-op, the specific
alias-exists-but-reverse-missing gap this tool targets, partial-batch failure handling not
stopping the rest of the batch, and blank/duplicate input safety. **This is local logic proof
only — not live evidence, and not presented as such.**

## 3. Temporary function name

```
BackfillFriendsAliasReverseIndex
```
Declared in `FriendsAliasBackfillModule` (same file), deployed as part of the `Friends` module
alongside its five permanent functions. Not itself permanent — see §8.

## 4. Input account-ID JSON shape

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
No player-enumeration API exists for this tool to self-discover accounts — Zihan supplies the
list (e.g. a Dashboard/analytics export). Safe to re-run later with a longer list; already-resolved
accounts report as skipped, not reprocessed.

## 5. Expected first-run response — shape and real example

```json
{
  "accountsScanned": <int>,
  "aliasesUpdated": <int>,
  "aliasesSkipped": <int>,
  "accountsFailed": <int>,
  "failedAccountIds": [],
  "errors": []
}
```
From the local test fixture `FirstRun_ResolvesBothSidesOfEveryCounterpartPair_AndReportsAccurateCounts`
(3 accounts: a scanned directly, b and c reached via a's counterpart list) — **local test output,
not a live example**:
```json
{ "accountsScanned": 1, "aliasesUpdated": 3, "aliasesSkipped": 0, "accountsFailed": 0, "failedAccountIds": [], "errors": [] }
```
The real live response's exact numbers depend entirely on Zihan's actual input list and existing
data state in `nonprod-validation` — this example illustrates the shape, not a prediction of real
counts.

## 6. Expected second-run no-op response — shape and real example

Same request, run again immediately after §5, with **`aliasesUpdated` at exactly `0`**:
```json
{ "accountsScanned": 1, "aliasesUpdated": 0, "aliasesSkipped": 3, "accountsFailed": 0, "failedAccountIds": [], "errors": [] }
```
(from `SecondRun_OverTheSameInput_IsACompleteNoOp`, local test output). **If the real second run
against `nonprod-validation` reports any nonzero `aliasesUpdated`, stop — do not proceed to gift
verification.** That is the acceptance gate for idempotency, not this document's local numbers.

## 7. Rollback pairing

Revert the `Friends` module deployment to the commit immediately before `034b1141`. No data
cleanup required — the `friends-alias-reverse` bucket this backfill writes to is purely additive;
reverted code simply never reads it again.

**Pairing requirement:** if the client build was also updated to the further-integrated state
(`lk/revamp-line-r009 @ b8196240`, which re-enables the Friends gift button), that client build
must be rolled back in the same action — an alias-only client talking to a rolled-back server that
expects raw ids on `Accept`/`Decline`/`Remove`/`SendDailyGift` will fail those calls. Server-only
rollback is safe by itself only if the client was never advanced past the pre-`034b1141`,
gift-disabled state.

## 8. Deletion-and-redeploy step after backfill

Once §5 and §6 are both confirmed live and accepted (per the exact evidence list already given for
this deployment):

1. Delete `CloudCode/Friends/FriendsAliasBackfillTool.cs`.
2. Delete `CloudCode/Friends/Friends.ServerTests/FriendsAliasBackfillToolTests.cs` (optional —
   keeps the test suite minimal, has no effect on the deployed module either way since test files
   are never deployed).
3. Redeploy the `Friends` module without the temporary function. `BackfillFriendsAliasReverseIndex`
   must not remain reachable in `nonprod-validation` (or any environment) after this point — it is
   not a permanent production endpoint.

## Explicit non-claims

No deployment, backfill run, or gift verification was performed by this session. Every JSON
response shown in §5/§6 is local test output, explicitly labeled as such, not a live result. The
real live evidence required to close this deployment is unchanged from the prior report: the two
real backfill responses (run 1, run 2), the 7-step gift verification's real request/response pairs,
and any real error codes encountered — all to be supplied by Zihan from `nonprod-validation`
itself.
