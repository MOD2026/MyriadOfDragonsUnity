# Account data export contents

`POST /v1/account/export/data` and the Realm Cloud Code export route are caller-scoped by the authenticated account context and service boundary. The response envelope is `AccountDataExport { state, errorCode, requestId, serverUtcMs, json }`; `json` contains:

- `accountId`: the authenticated caller only;
- `profile`, `deck`, `consent`, `ageBand`: `null` because this Realm service does not own those records;
- `walletLedger`: the caller's wallet entries;
- `purchases`, `iapGrants`, `subscriptions`: the caller's receipt, grant and subscription records;
- `guildMembership`: the caller's guild memberships;
- `mail`: messages sent or received by the caller;
- `chatSent`: empty because chat is not stored by this service;
- `safetyReports`: reports authored by the caller;
- `dailyLogin`, `quests`: the caller's claim records;
- `worldMap`: the caller's base, Frontier Action and fog rows.

The endpoint is rate-limited by account and returns no other player's rows. Existing tests cover caller scoping, rate limiting and the complete field envelope. Cloud Save snapshot contents are outside this server export and require the Cloud Save owner/service-account integration.
