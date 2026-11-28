# Friends live-execution sheet — paste-ready, for Zihan

No deployment, invocation, or live result is claimed anywhere in this document.

## 1. Confirm the deployment asset contains `5b93e50`

Checked this turn, from this session's side: `be/canonical-final-b33a63f` is at commit `5b93e50`
(`git log --oneline -1` → `5b93e50d feat(friends): add temporary one-time alias-reverse-index
backfill tool`), the working tree is clean, and `CloudCode/Friends/FriendsAliasBackfillTool.cs`
exists on disk at that commit. `dotnet build` against this exact commit succeeds with 0 errors.

**What this session cannot confirm:** what is actually loaded in your Dashboard's Cloud Code
deploy screen — that depends on which local checkout/branch you point the deploy tool at. Before
deploying, confirm on your end that the source you're about to upload is checked out at
`be/canonical-final-b33a63f` (or any branch/commit containing `5b93e50` as an ancestor) and
specifically that `CloudCode/Friends/FriendsAliasBackfillTool.cs` is present in that checkout —
that file's presence is what tells you the backfill function will actually be included in the
deploy.

## 2. Function invocation — location and request JSON

**Location:** Unity Dashboard → your project → **Cloud Code** → environment selector set to
**`nonprod-validation`** → **Modules** → **Friends** → **Functions** tab → select
`BackfillFriendsAliasReverseIndex` → use the Dashboard's built-in **"Run"/"Test"** panel (exact
label may vary by Dashboard version — look for whatever lets you supply a JSON payload and execute
a function directly against the selected environment, without going through the game client).

If your Dashboard version doesn't expose a run/test panel for functions, the CLI equivalent is:
```
ugs cloud-code run --project-id 72b99c7b-5221-4822-9a04-73677f2c0124 --environment-name nonprod-validation --module-name Friends --function-name BackfillFriendsAliasReverseIndex --params-file backfill-request.json
```
(where `backfill-request.json` contains the payload from below) — use whichever of the two your
Dashboard/CLI setup actually supports.

**Request JSON to paste in:**
```json
{
  "request": {
    "accountIds": ["<account-id-1>", "<account-id-2>", "..."]
  }
}
```

## 3. Where to obtain the real account-ID list

This session has no player-enumeration capability and is not supplying or inventing any account
IDs. Source it from whichever of these you actually have access to:
- Unity Dashboard → **Cloud Save** → browse/export player data for the `Friends` module's keys
  (`friends_index`, `friends-graph` items) — the account IDs are the Cloud Save entity/player IDs
  themselves.
- Your analytics/BI export of authenticated player IDs, if one exists.
- If neither is available yet, a minimal valid first pass is the account ID(s) you personally use
  for testing — the tool is safe to re-run later with a longer list (already-resolved accounts
  report as skipped, not reprocessed), so starting small and expanding is fine.

## 4. Required Dashboard/UGS permission

- **Cloud Code:** permission to view and execute/test functions for the `Friends` module in the
  `nonprod-validation` environment (a deploy permission alone may not include "run/test" rights,
  depending on your Dashboard's role model — confirm you have both).
- **Cloud Save:** read/write access sufficient for the module's own service token to operate
  (this is already required for the `Friends` module to function at all — not a new requirement
  introduced by the backfill tool).
- If using the `ugs` CLI instead of the Dashboard UI: an authenticated `ugs login` session scoped
  to org `unity_cdf2fa4cb6a66fc8835b`, project `72b99c7b-5221-4822-9a04-73677f2c0124`.

## 5. Evidence files to return — exact fields, paste-ready template

Return one file (or message) containing all of the following, verbatim from the real run:

```
DEPLOYMENT
  commit hash deployed: 
  environment: 
  deployment timestamp: 

BACKFILL RUN 1 (full JSON response)
  {
    "accountsScanned": ,
    "aliasesUpdated": ,
    "aliasesSkipped": ,
    "accountsFailed": ,
    "failedAccountIds": [],
    "errors": []
  }

BACKFILL RUN 2 (same input, run immediately after — full JSON response)
  {
    "accountsScanned": ,
    "aliasesUpdated": ,      <-- MUST be 0. If not 0, stop here and report it instead of continuing.
    "aliasesSkipped": ,
    "accountsFailed": ,
    "failedAccountIds": [],
    "errors": []
  }

GIFT VERIFICATION — 7 real request/response pairs
  Step 1 (A: AddFriend -> B):        request:            response:
  Step 2 (B: ListFriends):           request:            response:
  Step 3 (B: AcceptFriend, alias):   request:            response:
  Step 4 (A & B: ListFriends again): request:            response:
  Step 5 (A: SendDailyGift -> alias): request:           response:
  Step 6 (A: SendDailyGift again, same day): request:    response:
  Step 7 (A: SendDailyGift, next UTC day): request:      response:

ANY ERROR CODES HIT (verbatim):
```

## 6. Temporary function status

**`BackfillFriendsAliasReverseIndex` remains undeleted right now** — confirmed this turn:
`CloudCode/Friends/FriendsAliasBackfillTool.cs` is present, unmodified, at current HEAD (`5b93e50`).
It stays in place through deployment, both backfill runs, and gift verification. **BE deletes it
and redeploys `Friends` only after you confirm live acceptance** (§5's evidence returned and
accepted) — not before, and not by you.

## Explicit non-claims

No production deployment. No account IDs invented or supplied by this session. No live result
claimed. No local test re-run offered as a substitute for the evidence in §5. The temporary
function has not been deleted.
