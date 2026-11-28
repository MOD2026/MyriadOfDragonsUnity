# Realm client routes

The Cloud Code module is `Realm`. Every Cloud Code function takes one argument object named `request`; the deployed function envelope is `{ "request": { ... } }`. The local service exposes the same names as `/v1/realm/{function}` and accepts the inner object directly. Cloud Code binds the authenticated player from execution context.

Replies use lower-camel JSON on these adapter routes. Same-account, same-requestId retries replay the original receipt; payload mismatches are `Conflict`. HTTP requires `X-Service-Key` and `X-Account-Id`; missing `REALM_PG_CONN` is fail-closed `Unavailable`/503.

| Function | HTTP route | Request object | Reply |
|---|---|---|---|
| SafetyReport | `/v1/realm/SafetyReport` | `reportedAccountId, reason, requestId` | `code, receipt` |
| SafetyBlock | `/v1/realm/SafetyBlock` | `blockedAccountId` | `code, receipt` |
| SafetyUnblock | `/v1/realm/SafetyUnblock` | `blockedAccountId` | `code, receipt` |
| MailClaim | `/v1/realm/MailClaim` | `attachmentId, requestId` | `code, receipt, attachmentKind, attachmentAmount` |
| MailInbox | `/v1/realm/MailInbox` | `page, pageSize` | `messages[]`: `messageId, category, subject, sender, sentUtcMs, isRead, attachments[]` |
| MailMarkRead | `/v1/realm/MailMarkRead` | `mailId, requestId` | `code` |
| DailyLoginClaim | `/v1/realm/DailyLoginClaim` | `requestId` | `result.code, result.receipt, serverUtcMs` |
| GuildCreate | `/v1/realm/GuildCreate` | `name, requestId, linked` | `code, receipt` |
| GuildJoin | `/v1/realm/GuildJoin` | `guildId, requestId` | `code, receipt` |
| GuildLeave | `/v1/realm/GuildLeave` | `guildId, requestId` | `code, receipt` |
| GuildKick | `/v1/realm/GuildKick` | `guildId, targetAccountId, requestId` | `code, receipt` |
| GuildRole | `/v1/realm/GuildRole` | `guildId, targetAccountId, role, requestId` | `code, receipt` |
| GuildTransfer | `/v1/realm/GuildTransfer` | `guildId, targetAccountId, requestId` | `code, receipt` |
| GuildRelocationWrit | `/v1/realm/GuildRelocationWrit` | `guildId, requestId` | `code, receipt` |
| GuildDonation | `/v1/realm/GuildDonation` | `guildId, amount, requestId` | `code, receipt` |

## BE-57 grant routes

| Route | Request | Reply | Authority |
|---|---|---|---|
| `POST /v1/worldmap/march/claim` | `{ cargoId, requestId }` | `{ code, receiptId, kind, payloadJson, replayed }` | Delivered march owner only; one claim receipt |
| `POST /v1/guild/donate` | `{ guildId, amount, requestId }` | `{ code, receiptId, contribution, bankBalance, goldToDeduct, replayed }` | One of each approved amount per account per server UTC day |
| `POST /v1/guild/store/purchase` | `{ guildId, itemId, requestId }` | `{ code, receiptId, kind, payloadJson, replayed }` | Contribution debit with weekly/season limit |
| `POST /v1/realm/GrantAck` | `{ receiptId }` | `{ code, receiptId }` | Account-scoped acknowledgement |
| `POST /v1/realm/GrantUnacked` | `{}` | `[{ receiptId, kind, payloadJson }]` | Account-scoped recovery after a crash |

## BE-63 Cloud Code grant function names

The client calls these by Cloud Code function name on module `Realm`. Each Cloud Code invocation has the exact outer envelope `{ "request": { ... } }`; the local Realm HTTP service accepts the inner object directly. The authenticated account comes from the service context/header, never from the request body.

| Cloud Code function | Local HTTP route | Request inside `request` | Reply | Errors |
|---|---|---|---|---|
| `WorldMarchClaim` | `/v1/realm/WorldMarchClaim` (same authority as `/v1/worldmap/march/claim`) | `cargoId, requestId` | `code, receiptId, kind, payloadJson, replayed` | `ALREADY_CLAIMED`, `NOT_ELIGIBLE`, `CONFLICT`, `NOT_FOUND`, `UNAVAILABLE` |
| `GuildDonate` | `/v1/realm/GuildDonate` (same authority as `/v1/guild/donate`) | `guildId, amount, requestId` | `code, receiptId, contribution, bankBalance, goldToDeduct, replayed` | `LIMIT_REACHED`, `FORBIDDEN`, `INVALID_AMOUNT`, `UNAVAILABLE` |
| `GuildStorePurchase` | `/v1/realm/GuildStorePurchase` (same authority as `/v1/guild/store/purchase`) | `guildId, itemId, requestId` | `code, receiptId, kind, payloadJson, replayed` | `LIMIT_REACHED`, `INSUFFICIENT_CONTRIBUTION`, `FORBIDDEN`, `INVALID_ITEM`, `UNAVAILABLE` |

The client must call `GuildDonate` for the donation grant receipt. The older `/v1/realm/GuildDonation` function is deprecated for this grant flow and must not be used by the client; it is retained only for compatibility with the pre-grant Guild authority surface.

The approved store `itemId` values are exactly: `gold_bundle`, `materials_bundle`, `relocation_writ`, `badge`, and `frame_or_title`.

Examples (Cloud Code argument and reply):

```json
{"request":{"cargoId":"cargo-1","requestId":"claim-1"}}
{"code":"Success","receiptId":"receipt-1","kind":"hotspot","payloadJson":"{...}","replayed":false}
```
```json
{"request":{"guildId":"guild-1","amount":450,"requestId":"donate-1"}}
{"code":"Success","receiptId":"receipt-2","contribution":10,"bankBalance":10,"goldToDeduct":450,"replayed":false}
```
```json
{"request":{"guildId":"guild-1","itemId":"gold_bundle","requestId":"store-1"}}
{"code":"Success","receiptId":"receipt-3","kind":"guildStore","payloadJson":"{...}","replayed":false}
```

Same-account retries with the same request ID replay the original receipt. A different payload or another account cannot reuse that request or receipt; ownership failures remain fail-closed.

Gold and Materials remain client-held. The server never changes those client buckets; `goldToDeduct` and grant payloads are applied once by the client after receipt acknowledgement. Event Medals remain disabled unless the server ledger flag is enabled.
| AccountDeletionRequest | `/v1/realm/AccountDeletionRequest` | `requestId` | `state, receiptId, graceEndsUtcMs` |
| AccountDeletionCancel | `/v1/realm/AccountDeletionCancel` | `requestId` | `state, errorCode, receiptId` |
| AccountDeletionStatus | `/v1/realm/AccountDeletionStatus` | `requestId` | `state, graceEndsUtcMs, receiptId` |

## Full JSON examples

HTTP examples show the inner body. The Cloud Code call wraps each as `{ "request": <body> }`.

```json
{"reportedAccountId":"player-b","reason":"Spam","requestId":"r-safety-1"}
{"code":"Success","receipt":{"receiptId":"receipt-1","replayed":false}}
```
```json
{"blockedAccountId":"player-b"}
{"code":"Success","receipt":{"receiptId":"receipt-2","replayed":false}}
```
```json
{"blockedAccountId":"player-b"}
{"code":"Success","receipt":{"receiptId":"receipt-3","replayed":false}}
```
```json
{"attachmentId":"attachment-1","requestId":"mail-claim-1"}
{"code":"Success","receipt":{"receiptId":"receipt-4","replayed":false},"attachmentKind":"Materials","attachmentAmount":100}
```
```json
{"page":0,"pageSize":20}
{"messages":[{"messageId":"mail-1","category":"System","subject":"Season","sender":"","sentUtcMs":1735689600000,"isRead":false,"attachments":[{"attachmentId":"attachment-1","kind":"Materials","amount":100,"state":"Available"}]}]}
```
```json
{"mailId":"mail-1","requestId":"mail-read-1"}
{"code":"Success"}
```
```json
{"requestId":"login-1"}
{"result":{"code":"Success","receipt":{"receiptId":"receipt-5","replayed":false}},"serverUtcMs":1735689600000}
```
```json
{"name":"Guild","requestId":"guild-create-1","linked":true}
{"code":"Success","receipt":{"receiptId":"receipt-6","replayed":false}}
```
```json
{"guildId":"guild-1","requestId":"guild-join-1"}
{"code":"Success","receipt":{"receiptId":"receipt-7","replayed":false}}
```
```json
{"guildId":"guild-1","requestId":"guild-leave-1"}
{"code":"Success","receipt":{"receiptId":"receipt-8","replayed":false}}
```
```json
{"guildId":"guild-1","targetAccountId":"player-b","requestId":"guild-kick-1"}
{"code":"Success","receipt":{"receiptId":"receipt-9","replayed":false}}
```
```json
{"guildId":"guild-1","targetAccountId":"player-b","role":"R3","requestId":"guild-role-1"}
{"code":"Success","receipt":{"receiptId":"receipt-10","replayed":false}}
```
```json
{"guildId":"guild-1","targetAccountId":"player-b","requestId":"guild-transfer-1"}
{"code":"Success","receipt":{"receiptId":"receipt-11","replayed":false}}
```
```json
{"guildId":"guild-1","requestId":"guild-writ-1"}
{"code":"Success","receipt":{"receiptId":"receipt-12","replayed":false}}
```
```json
{"guildId":"guild-1","amount":100,"requestId":"guild-donation-1"}
{"code":"Success","receipt":{"receiptId":"receipt-13","replayed":false}}
```
```json
{"requestId":"delete-1"}
{"state":"Pending","receiptId":"receipt-14","graceEndsUtcMs":1738281600000}
```
```json
{"requestId":"delete-cancel-1"}
{"state":"Cancelled","receiptId":"receipt-14"}
```
```json
{"requestId":"delete-status-1"}
{"state":"Pending","graceEndsUtcMs":1738281600000,"receiptId":"receipt-14"}
```

Attachment `kind` and `amount` are nullable server-stored metadata; no values are inferred.

## Guild reads

Both routes require `X-Service-Key` and the trusted `X-Account-Id` header. They are read-only and return `code: "Success"` with `serverUtcMs`; missing service configuration remains unavailable.

### GuildGetMine

`POST /v1/realm/GuildGetMine`

Request:

```json
{}
```

Response for a guild member:

```json
{
  "code": "Success",
  "guild": {
    "guildId": "read-a",
    "nameKey": "alpha",
    "emblemKey": "default",
    "enclaveRegionId": null,
    "leaderAccountId": "read-a",
    "stateVersion": 1,
    "myRank": "R5",
    "joinedUtcMs": 0,
    "contribution": 0,
    "researchBankBalance": 0
  },
  "members": [{ "accountId": "read-a", "rank": "R5", "joinedUtcMs": 0, "stateVersion": 1 }],
  "offices": [],
  "storeLimits": [{ "itemId": "gold_bundle", "contributionCost": 160, "limit": "1/week" }],
  "serverUtcMs": 0
}
```

For an authenticated guildless account, `guild` is `null` and `members` is empty. Offices are empty because no office persistence source exists in the current Realm schema; no office state is fabricated.

### GuildList

`POST /v1/realm/GuildList`

Request:

```json
{ "page": 1, "pageSize": 20, "query": "alpha" }
```

Response:

```json
{
  "code": "Success",
  "page": 1,
  "pageSize": 20,
  "query": "alpha",
  "total": 1,
  "guilds": [{ "guildId": "read-a", "nameKey": "alpha", "emblemKey": "default", "leaderAccountId": "read-a", "stateVersion": 1, "memberCount": 1 }],
  "serverUtcMs": 0
}
```

`page` is clamped to at least 1 and `pageSize` is clamped to 1..50. `leaderAccountId` is returned only as the server-owned guild leader reference; no member search or client-supplied ownership is used.

## BE-70 account, IAP and deletion bindings

These names are the current server contract. Cloud Code envelopes use one argument object named `request`; the trusted account is bound from execution context/service headers and is never taken from the request body.

### Data export

The existing Account Cloud Code function is `RequestAccountDataExport` in module `Account`. It creates/returns the export-job authority result; it does not return raw player rows directly. The local Realm service JSON export is `POST /v1/account/export/data` and returns the caller-scoped export payload. `RequestAccountDataExport` is therefore the correct MT function constant, while the downloaded JSON is obtained from the service's export-data response/job path.

Request envelope:

```json
{"request":{"requestId":"export-1"}}
```

Export reply shape when the local service has the export ready:

```json
{"accountId":"player-a","profile":{},"walletLedger":[],"mail":[],"safetyReportsAuthored":[],"guildMemberships":[]}
```

The account ID in the reply is the server-bound caller reference. Other accounts' rows are excluded. Storage-unavailable and unauthenticated calls fail closed; no client-supplied account ID is accepted.

### IAP verification

The Cloud Code module is `Realm`, with functions `IapRedeem` and `IapRefundNotice`. They bind the account from the execution context and forward to the Realm service routes `POST /v1/iap/redeem` and `POST /v1/iap/refund`. If `REALM_SERVICE_URL` or `REALM_SERVICE_KEY` is absent, the adapter returns `Unavailable` and never fabricates a grant.

HTTP request body:

```json
{"receiptToken":"provider-token","productId":"gems_150","requestId":"iap-1"}
```

Cloud Code envelope:

```json
{"request":{"receiptToken":"provider-token","purchaseToken":"provider-token","productId":"gems_150","orderId":"order-1","packageName":"com.example.game","requestId":"iap-1"}}
```

The provider-neutral Google Play payload carried to the validator is:

```json
{"productId":"gems_150","purchaseToken":"provider-token","orderId":"order-1","packageName":"com.example.game"}
```

The current Realm HTTP reply is lower-camel `IapMutationResult`:

```json
{"code":"Success","receiptId":"receipt-1","paidBalance":150,"replayed":false,"detail":null}
```

`granted` and `gemsGranted` are not current server fields. MT must map `code == "Success"` plus `paidBalance` and `receiptId`; a replay is indicated by `replayed == true`. Refund/void calls `IapRefundNotice` with:

```json
{"request":{"receiptId":"receipt-1","requestId":"refund-1"}}
```

and returns the same result family; the authority applies revoke/debt rules server-side. The real Google validator and staging deployment remain external dependencies.

### Account deletion flow

The deployed/local Realm function names are `AccountDeletionRequest`, `AccountDeletionStatus`, and `AccountDeletionCancel`, with local HTTP routes `/v1/realm/AccountDeletionRequest`, `/v1/realm/AccountDeletionStatus`, and `/v1/realm/AccountDeletionCancel`. The separate Account module function is `RequestAccountDeletion`; it is the module-level deletion entry point and uses the same request fields.

Start request:

```json
{"request":{"requestId":"delete-1"}}
```

Start reply:

```json
{"state":"Pending","receiptId":"receipt-2","graceEndsUtcMs":1795057862478}
```

Status request/reply:

```json
{"request":{"requestId":"status-1"}}
{"state":"Pending","graceEndsUtcMs":1795057862478,"receiptId":"receipt-2"}
```

Cancel request/reply inside the 30-day server-UTC grace period:

```json
{"request":{"requestId":"cancel-1"}}
{"state":"Cancelled","receiptId":"receipt-3"}
```

Same-account request replay returns the original receipt/state; a conflicting payload or a cancel after grace fails closed with the existing conflict/error result. Deletion execution is owner-operated and requires the Cloud Save deletion permission documented in the deployment runbook.
