# Progress sync contract

Status: design only. D114 explicitly keeps progress local: login restores identity, not progress on a new device. No Cloud Save sync, endpoint, migration, deployment, or frozen-save edit is authorized by this document.

## 1. Authority and scope

The local `PlayerProfile` remains the current source for offline progress. A future sync service would store an opaque, versioned snapshot under the authenticated account, never under a client-supplied account ID. Authentication alone must not imply that a new device has recovered progress.

Unity documents Cloud Save as player-associated key/value storage and describes protected data as server-authoritative. It also documents write locks for preventing an update from overwriting a newer value and Cloud Save Files for larger BLOB saves:

- [Cloud Save player data](https://docs.unity.com/en-us/cloud-save/concepts/player-data)
- [Cloud Save write locks](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
- [Cloud Save Files](https://docs.unity.com/en-us/cloud-save/concepts/files)
- [Cloud Code save/load data](https://docs.unity.com/en-us/cloud-code/modules/use-cases/save-and-load-data)
- [Cloud Save API specification](https://docs.unity.com/en-us/oas-cloud-save/1.0.0)

The exact Cloud Save access class, key limits, serialization limits for this snapshot, regional residency, quota, pricing, backup lifecycle, and whether the chosen API is appropriate for this profile are **UNVERIFIED** and must be checked against the current UGS environment and SDK.

## 2. Proposed stored snapshot

The service should store one server-owned `ProgressSyncSnapshot` per linked account:

```text
schemaVersion
snapshotVersion
accountId              // bound from authenticated context; never request authority
createdUtcMs
updatedUtcMs
sourceDeviceGeneration // opaque, non-authoritative provenance
payloadHash
profilePayload
```

`profilePayload` is the serialized, versioned representation of the existing `PlayerProfile` fields, not a second gameplay schema. The initial field inventory is:

| Group | Existing fields to include in a future snapshot |
|---|---|
| Identity/progression | `playerName`, `level`, `hasSeenIntro`, `seenChapters`, `unlockedStageIds`, `claimedStageRewardIds` |
| Wallet/stamina | `gold`, `gems`, `eventMedals`, `guildContribution`, `dragonRelics`, `stamina`, `maxStamina`, stamina-window/purchase fields |
| Subscription/claims | VIP fields, login claim/streak fields, daily quest fields, pass/battle-pass fields, loyalty fields, pending claim IDs |
| Collection | `collectionSchemaVersion`, `cardCollection`, `cardProgression`, `collectionMigrationUnknownIds`, pity counters, permit fields, `collectionWallet` |
| Assets/spells/deck | `inventoryAssets`, `activeDeckCardIds`, `ownedSpellIds`, `equippedSpellIds` |
| Empire | Avatar/building levels, `empireConstruction`, expedition day/cap fields, temporary research fields, `Empire` projection |
| Settings | audio, notifications, reduce-motion, language settings |
| Activities | memory-expedition fields, tactical puzzle records/rules version, match totals/win streak, and any other existing serialized activity records |

This is a field inventory, not approval to change `PlayerProfile`. Exact inclusion/exclusion, sensitive fields, derived `Empire` projection handling, receipt/ledger treatment, and whether any server-owned feature record is outside this snapshot are **OWNER + Save-seat DECISIONS**.

### Size estimate

No trustworthy byte estimate is available without serializing representative real profiles across progression states. The service must measure UTF-8 JSON and any compressed/BLOB representation from real `PlayerProfile` fixtures, including worst-case collection, inventory, puzzle, and activity lists. Do not use a guessed limit. Cloud Save documentation states that protected player data has a 5 MB total value limit in the API reference, while Cloud Save Files documents up to 1 GiB per player; applicability to this exact design and current product plan is **UNVERIFIED**. The chosen representation must remain below the confirmed service limit with headroom and return an explicit `PAYLOAD_TOO_LARGE`/unavailable result rather than truncating.

## 3. Conflict and version rules

Every snapshot has a monotonic `snapshotVersion` and Cloud Save write-lock/version metadata. The client sends the version it last downloaded only as an expected value; the server binds the account and compares the authoritative version.

- Never silently overwrite a newer cloud snapshot.
- A stale upload returns `CONFLICT` with the authoritative version metadata, without mutation.
- A stale download returns the current authoritative snapshot or a typed conflict according to the approved flow; it must not overwrite local data automatically.
- A missing cloud snapshot is an explicit `NOT_FOUND`/`NO_REMOTE_PROGRESS` state, not proof that the local profile should be deleted.
- The default policy is **ask the player** when both device and cloud have divergent changes. Last-writer-wins and automatic field merge are not approved.
- A future merge policy must classify fields: consumable claims/receipts require durable server ledgers and never duplicate; scalar progression and settings require an owner-approved winner rule; lists require deterministic identity-aware merge or user choice; incompatible schema versions fail closed.
- Reconnect reloads the authoritative account snapshot and presents the conflict/choice state. No optimistic local upload is reported as successful.

## 4. Idempotent service calls

The future Cloud Code boundary is provider-neutral and proposed only:

### `UploadProgressSnapshot`

Request: `requestId`, `expectedSnapshotVersion`, `schemaVersion`, `payloadHash`, `profilePayload` (or approved file reference).

Response: `state`, `requestId`, `receiptId`, `snapshotVersion`, `serverUtcMs`, `payloadHash`, and conflict metadata when applicable.

### `DownloadProgressSnapshot`

Request: `requestId` or read correlation ID, optional `knownSnapshotVersion`.

Response: `state`, `snapshotVersion`, `serverUtcMs`, `schemaVersion`, `payloadHash`, and the server-owned profile snapshot only when the caller is authenticated for that account.

Both calls require authenticated account binding, server UTC, request-ledger replay, payload-hash mismatch detection, write-lock/CAS checks, and fail-closed `AUTHENTICATION_REQUIRED`, `CONFLICT`, `STORAGE_UNAVAILABLE`, `DISABLED`, `OFFLINE`, `SCHEMA_UNSUPPORTED`, and `PAYLOAD_TOO_LARGE` outcomes. A repeated identical `requestId` returns the original receipt/result; the same ID with a different payload conflicts. Exact wire names are **PROPOSED / OWNER DECISION**.

Receipts cover accepted upload/merge decisions, not a client claim that a local save was uploaded. No success receipt exists for an unavailable or failed persistence attempt.

## 5. Per-account local save slot

The current local save is not safely multi-account by design. A future implementation needs a Save-owned slot key/path derived from the authenticated account identity:

```text
local slot = SaveManager-owned namespace + server-validated accountId
guest slot = separate anonymous identity namespace
```

The exact `SaveManager` path/key format is **UNVERIFIED / OWNER + Save-seat DECISION**. It must use a collision-safe encoding or hash, never a raw path fragment, and must not allow a client-provided display name or arbitrary ID to select a slot.

Rules:

- Never load another account’s local save.
- On first link, the guest slot is linked/migrated once under an explicit merge confirmation; it is not copied blindly into the linked slot.
- If the linked account already has a local or remote snapshot, invoke the approved conflict/merge flow; do not overwrite it.
- On logout or account switch, unload the old profile before loading the new account’s slot.
- If the account is unavailable/offline, do not guess which slot is authoritative.
- A guest slot remains device-local unless and until the owner approves the one-time link migration.

This is a contract boundary only. It does not authorize edits to `SaveManager.cs`, `SaveSystem.cs`, `SaveMigration.cs`, or `PlayerProfile.cs`.

## 6. BE-09 deletion and export hooks

Account deletion must enumerate and process the account’s progress-sync snapshot, request/receipt ledger, local-slot mapping metadata if any server copy exists, and export record. The deletion workflow must be idempotent and resumable; it must not report completion while a progress snapshot or receipt ledger remains in scope.

Data export must include the current progress snapshot only after authentication and entitlement checks, with schema version, timestamps, and a clear indication of whether data is local-only, cloud-backed, unavailable, or already deleted. Export format, redaction, expiry, download mechanism, and legal retention are **OWNER/LEGAL/BE DECISIONS**. No account ID, raw token, or another player’s data is returned.

## 7. Frozen-file coordination list

Any implementation of this design may touch the following frozen files and therefore requires explicit owner coordination before edits:

- `Assets/Scripts/Save/PlayerProfile.cs` — snapshot field inventory, schema/version compatibility, and any additive migration marker.
- `Assets/Scripts/Save/SaveSystem.cs` — local slot selection, load/save ordering, atomic local writes, conflict staging, and reconnect behavior.
- `Assets/Scripts/Save/SaveMigration.cs` — migration of old single-slot saves and linked/guest slot formats.
- `Assets/Scripts/Data/SaveManager.cs` — account-scoped path/key routing and active-profile isolation.
- `Assets/Tests/Editor/SaveSystemTests.cs` and related frozen-save tests — cross-account isolation, migration, corruption recovery, and conflict cases.

Battle-facing contracts and the Battle/Metagame handoff must remain unchanged. The owner must coordinate Battle and Metagame seats before any sync or merge implementation.

## 8. Unresolved owner/deployment checklist

Before implementation, the owner must decide or verify: authoritative conflict UI and merge policy; exact snapshot field list; schema and migration versions; local slot key format; Cloud Save access class/API; size/quota and compression; server receipt ledger; deletion/export ownership; Cloud Save key registry; account-link merge semantics; offline behavior; provider region/residency; monitoring and recovery; and whether sync is enabled for the first store build. No Cloud Save sync is deployed or promised by this document.
