# Account deletion and data inventory

Status: design only. No deletion endpoint, export endpoint, retention policy, provider, legal conclusion, or deployment is introduced here.

Scope: current repository evidence for Myriad of Dragons, plus a provider-neutral design for an owner-approved deletion flow. Items marked **UNVERIFIED** require confirmation from the current Unity, store, provider, or legal documentation before publication.

## 1. Current collection and storage inventory

This inventory distinguishes data visible in the client/repository from data whose Unity Dashboard processing or retention is not evidenced locally. “Linked” means linked to an authenticated player/account or a player-scoped record; anonymous/guest linkage must still be confirmed in the deployed environment.

| Package/service | Data evidenced by current code/contracts | Purpose evidenced by code | Linked to player? | Storage/processing location | Status / owner action |
|---|---|---|---|---|---|
| Unity Authentication | Authentication service sign-in state and the authenticated player ID used by Cloud Code calls; the client may sign in anonymously in gateways. | Authenticate Cloud Code calls and bind server ownership/permissions. | Yes when an authenticated player ID exists; anonymous account linkage is **UNVERIFIED**. | Unity Authentication service; client reads `AuthenticationService.Instance`. | **UNVERIFIED:** account profile fields, provider-side retention, deletion behavior, and guest-to-account conversion must be confirmed in Unity Dashboard and current Unity documentation. |
| Cloud Save / local Save boundary | Player profile fields such as progression, settings, currencies, stamina, quests, claims, collection/deck and other game state; Cloud Code modules also define player-scoped keys such as the existing Frontier state and module-specific records. | Persist player progression, settings, receipts/state owned by each approved feature, and reconnect state. | Yes; player-scoped by account/player identity. | Client SaveSystem/PlayerProfile local boundary and Unity Cloud Save where the deployed service uses it. Exact runtime split is **UNVERIFIED**. | Do not delete or alter frozen Save contracts in this design. Owner/BE must inventory deployed Cloud Save keys and schema owners before implementing deletion. |
| Cloud Code | Authenticated execution context, module request fields, server UTC/state versions, receipts/request ledgers, and module-owned feature state as defined by each deployed module. | Server authority, validation, CAS/idempotency, private reads, and settlement. | Usually yes through authenticated execution context and player-scoped storage; exact module data residency/retention is **UNVERIFIED**. | UGS Cloud Code runtime plus the configured persistence stores (Cloud Save or another approved store). | Cloud Code code is not itself the complete data inventory. Each deployed module owner must enumerate keys, receipts, audit records, and deletion hooks. |
| Analytics / retention telemetry | `RetentionTelemetryOutbox` queues typed events such as feature entry, mode run completed, reward claimed, and daily-cap reached; event DTOs include event identity, event type, mode/stage/outcome fields and a player ID when available. | Product/retention measurement and delivery retry. | Potentially yes when `RetentionTelemetryPlayerId.CurrentOrEmpty()` supplies a player ID; event linkage and guest behavior are **UNVERIFIED**. | In-memory/client outbox until flushed; configured Telemetry Cloud Code/sink if deployed. `NotConfiguredTelemetrySink` is the fail-closed default in source. | Exact analytics provider, retention, deletion propagation, IP/device metadata, and whether event payloads are linked in the sink are **UNVERIFIED**. |
| Purchasing / in-game purchases | Repository evidence includes local Shop/catalog purchase flows, SKU/item IDs, receipt IDs for idempotent pack/open handling, price/currency fields, and wallet/progression mutation paths. | Purchase selection, fulfillment, duplicate prevention, receipt replay, and economy settlement. | Yes when associated with the player profile and platform receipt/account. | Client Save/profile boundary and any platform store/UGS purchase verification service; exact live product and receipt backend is **UNVERIFIED**. | Do not infer a live IAP provider, price, retention, refund policy, or deletion exemption. Owner/Economy/Platform must confirm store records and financial/legal retention requirements. |
| Chat | Chat request/response shapes include channel/message identifiers, sender/account identity as returned by the server, text, and sent server time. | Read/post social messages and enforce server access. | Yes for sender and potentially recipient/channel membership. | Chat Cloud Code module and its configured store; deployment/retention evidence is **UNVERIFIED**. | Message deletion, moderation/audit retention, reports, blocks/mutes, and account deletion propagation require Chat owner/legal decisions. |
| Friends | Friend relationship records include counterpart alias/account reference, status, request direction, gift eligibility, and created UTC time. | Social graph, friend list, requests, removal, and daily gift gating. | Yes for both relationship participants. | Friends Cloud Code module and its configured store; deployment/retention evidence is **UNVERIFIED**. | Confirm graph deletion, counterpart visibility after deletion, moderation records, and any alias backfill behavior with owner/legal. |
| Mail | Approved Mail contract contains private System/Support message IDs, kind, subject/body, created/expiry times, read state, and unread count; the client gate is fail-closed when the module is not deployed. | Private notices and read state. | Yes: player-private. | Mail Cloud Code module and player-scoped store if deployed; deployment/storage evidence is **UNVERIFIED**. | Confirm expiry, backup, moderation, and deletion behavior. No player-to-player mail or reward claims are assumed. |
| Frontier / World Map / Guild / Cargo | Existing contracts can carry player-scoped state, authenticated identity, map/research/guild/cargo snapshots, versions, participant locks, and receipts. | Frontier gameplay reads/actions and authority boundaries. | Yes for caller and private state; guild/cargo records may reference other participants. | CC10Frontier/Frontier Cloud Code and configured persistence stores; deployment and exact keys are **UNVERIFIED**. | World Map, Guild, Cargo, and Research deletion/retention boundaries require each authority owner. Do not treat `frontier_authority_state` as a universal deletion schema without confirmation. |

### Data not established by repository evidence

The repository does not prove the live provider, region, retention period, backups, logs, IP/device identifiers, crash reporting, support systems, store account linkage, or legal holds. These are **UNVERIFIED — owner/legal/Platform** and must not be filled with assumed values.

## 2. Provider-neutral in-app deletion design

### User flow

Settings → Account → Delete Account → warning/confirmation step → authenticated server request.

The confirmation must clearly explain that deletion is consequential, identify what will be removed, identify any data that may be retained for legal/payment/security reasons, and require an explicit final confirmation. Copy, grace period, re-authentication requirement, and whether deletion is immediate or scheduled are **DECISION NEEDED: owner/legal**; no period is invented here.

### Proposed server boundary

No deletion endpoint exists in the inspected contract map. The following names are **PROPOSED**, not existing endpoints:

- `DeleteMyAccount` — authenticated mutation that creates a deletion request and executes the approved deletion workflow.
- `GetAccountDeletionStatus` — authenticated read for pending/completed/failed state.
- `ExportMyData` or an equivalent support/web workflow — **PROPOSED** only if owner/legal requires an in-app export.

The route should live in the approved account/identity authority, not in a feature module. **DECISION NEEDED: owner/BE/Platform** for the owning module and deployment target.

### Request and response requirements

The server binds the account from the authenticated execution context. The client must not submit an account/player ID as authority.

Proposed request fields:

```json
{
  "requestId": "client-generated idempotency key",
  "confirmation": true,
  "expectedStateVersion": 0
}
```

The exact field names and whether re-authentication evidence is required are **DECISION NEEDED: owner/legal/BE**. The request must not contain a password, payment credential, or arbitrary account ID.

Proposed response fields:

```json
{
  "state": "Pending | Completed | Unavailable | Conflict | Failed",
  "requestId": "same request id",
  "serverUtcMs": 0,
  "stateVersion": 0,
  "retainedCategories": []
}
```

The enum and field names are **PROPOSED**. No success response should be emitted until the server has durable evidence of the required deletion steps or a clearly defined resumable settlement state.

### Deletion transaction and ownership

The account authority should coordinate, in an idempotent/resumable workflow:

1. authenticate and confirm the caller’s account;
2. reserve the deletion request by `accountId + requestId`, rejecting a payload mismatch;
3. disable new gameplay mutations and sensitive reads for the account while the request is pending;
4. delete the player’s UGS Authentication account or invoke the approved Unity account-deletion primitive;
5. delete player-scoped Cloud Save records and approved feature stores, including Chat/Friends/Mail/Frontier records where the authority owns them;
6. invalidate active sessions/tokens and prevent re-creation through a stale client session;
7. record only the minimum deletion audit/status needed to resume, prove completion, handle support, security, payment, or legal obligations;
8. return the final state only after all required steps succeed, or return a typed failure/unavailable state with no claim of completion.

The actual Unity API, ordering, transaction boundary, retry behavior, backup deletion, and cross-service acknowledgement are **UNVERIFIED / DECISION NEEDED: Platform/BE/owner/legal**. A partial failure must be resumable and must not silently report success.

### What may be retained

Do not invent a legal basis or retention period. Potential categories requiring an explicit owner/legal decision include:

- payment transaction and refund/tax/accounting records;
- fraud, abuse, security, moderation, and deletion-audit records;
- legally required business records or active legal holds;
- aggregated/anonymised metrics that no longer identify the player, if verified as truly anonymised;
- provider backup copies and disaster-recovery replicas until their documented lifecycle completes.

For each retained category, the owner/legal record must state the purpose, legal basis, exact fields, access controls, region, retention period, deletion trigger, and whether it remains linked to the player. All are **OWNER/LEGAL TO DECIDE**.

### Offline and unavailable behavior

- If offline, authentication is unavailable, the account authority is not deployed, or any required deletion store cannot be reached, do not claim deletion succeeded.
- Show a typed `UNAVAILABLE`/`STORAGE_UNAVAILABLE`/`AUTHENTICATION_REQUIRED` state and provide the web/support path.
- Do not locally erase only part of the account while presenting a completed state.
- If a deletion request was durably accepted before disconnect, reconnect must query authoritative status and resume/retry safely; duplicate `requestId` returns the original status.
- No client-only deletion of Save/Profile data is a substitute for server deletion.

## 3. Web/form deletion path

Provide a public HTTPS deletion-request page linked from the privacy policy and store listing. The page/form should collect only what is needed to locate and verify the account, use a secure verification flow, issue a server-side deletion request, and return a case/request reference without exposing account data.

The URL, provider, authentication method, verification evidence, support mailbox, response SLA, regional routing, and accessibility/language requirements are **UNVERIFIED — owner/legal/Platform to decide**. The web path must not ask users to send passwords, payment credentials, or raw authentication tokens by email.

## 4. Export / “what we hold” note

The owner/legal decision must determine whether applicable law or store policy requires a self-service export or a support-mediated “what we hold” response. If required, expose only data the authenticated user is entitled to receive, in a durable downloadable format with an expiry controlled by the server.

The export must distinguish:

- profile/progression/save records;
- social records and message content;
- purchase/receipt records;
- telemetry/analytics events;
- support, moderation, security, or legally retained records;
- data not held or already deleted.

Export scope, format, expiry, rate limits, identity verification, and redaction are **OWNER/LEGAL TO DECIDE**. Do not promise an export endpoint until the owner approves it.

## 5. Store disclosure mapping

This is a planning map, not a completed submission. Current Google Play and Apple forms were not consulted in this design; all store classifications are **UNVERIFIED**.

### Google Play Data safety

The owner should review the current Play Console sections for:

- whether Authentication account identifiers count as collected/shared personal data;
- whether account management, Cloud Save, Chat/Friends/Mail, and gameplay data are collected;
- whether messages/user-generated content are collected or shared;
- whether analytics/telemetry identifiers and usage data are collected;
- whether crash, diagnostics, device, or IP metadata is collected by Unity/provider SDKs;
- whether purchasing/payment information or purchase history is collected/shared;
- purposes such as app functionality, analytics, fraud/security, personalization, communications, and account management;
- encryption in transit/at rest claims and whether data deletion is available;
- the account deletion URL and in-app deletion path;
- retention/deletion answers and regional differences.

The exact Play category names, “collected” versus “shared” treatment, SDK declarations, and deletion wording are **UNVERIFIED** until checked in the current Play Console form and provider documentation.

### Apple privacy nutrition label

The owner should review the current App Store Connect categories for:

- contact info/account identifiers or user IDs;
- purchases/payment information;
- user content, including chat/mail and support content;
- gameplay/progression and other user-generated or app-functionality data;
- identifiers and usage data used for analytics or product improvement;
- diagnostics/crash data;
- tracking or cross-app/web linkage, if any SDK does so;
- data linked to the user versus not linked;
- purposes such as app functionality, analytics, personalization, developer advertising/marketing, and security/fraud;
- the account deletion URL and privacy-policy URL.

Exact Apple category names, linkage/tracking answers, SDK declarations, and retention/deletion wording are **UNVERIFIED** until checked in the current App Store Connect form and provider documentation.

## 6. MS client work list

MS should implement only after the owner/legal contract is approved:

1. Add Settings → Account → Delete Account entry and a clearly worded confirmation screen.
2. Add loading, pending, completed, unavailable, offline, authentication-required, conflict, and failure states.
3. Send only the approved request fields; never send a client-authoritative account ID, password, payment data, or deletion claim.
4. On reconnect, refresh authoritative deletion status rather than assuming local completion.
5. Link the approved web deletion form/page from Settings and the relevant privacy/help surfaces.
6. Add a “what data we hold”/export entry only if owner/legal approves the scope and workflow.
7. Use owner/legal-approved copy for consequences, retained legal/payment records, support route, and any non-immediate processing.
8. Add no local Save deletion shortcut that could diverge from server deletion authority.

## Open decisions and blockers

Owner/legal/Platform must still decide or verify: live data inventory from Unity Dashboard; account-deletion API and ownership; Cloud Save key registry; feature-store deletion hooks; payment/refund/legal retention; analytics provider and retention; backups; export requirement; web-form ownership; regional/privacy basis; current Play and Apple form classifications; and final copy. No retention period or legal claim is made here.
