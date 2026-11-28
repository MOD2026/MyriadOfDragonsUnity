# Realm deployment runbook

## First deployment and rollback

1. Build the `CloudCode/RealmService` image from the repository and publish it to the owner-approved registry; never place secrets in the image or YAML.
2. Create the Cloud SQL database and apply `schema.sql`, then `beta_schema.sql`, using `REALM_RUN_MIGRATIONS=true` for the first controlled startup. The migration runner takes a database advisory lock and is safe to rerun.
3. Create Secret Manager entries for the database connection and `REALM_SERVICE_KEY`; grant access only to the runtime service account.
4. Substitute the owner-approved project, region, image, Cloud SQL instance, service account, and secret names in `CloudCode/RealmService/cloudrun.service.yaml`, then deploy the revision with gradual traffic.
5. Verify `/health` for liveness and `/ready` for database connectivity plus schema version before enabling any client gate.
6. Roll back by routing traffic to the last known-good revision. Do not roll back database migrations unless the owner has a tested reverse migration and backup restore plan.

## Migration idempotence and rollback

`MigrationRunnerTests` covers an empty database, a second application of the same migration, two concurrent runners using the advisory lock, and a failed migration that does not claim success. Production migration execution is still an owner-controlled step: run the ordered `schema.sql` and `beta_schema.sql` files with `REALM_RUN_MIGRATIONS=true`, then verify `REALM_SCHEMA_VERSION` and `/ready` before traffic is enabled.

There is no automatic destructive down-migration. If a migration must be reversed, stop writes, take or identify the approved point-in-time backup, restore a separate recovery instance, validate `/ready` and the smoke checks there, and cut traffic to the reviewed recovery revision. The owner must approve any data repair before changing the production database.

## Backup and restore

Run these owner-approved commands from a secured operator workstation; replace placeholders and never put passwords in shell history:

```powershell
$env:PGPASSWORD = '<OWNER_DB_PASSWORD>'
pg_dump --host <CLOUD_SQL_HOST> --port 5432 --username <OWNER_DB_USER> --format=custom --file realm-service-<UTC_TIMESTAMP>.dump <OWNER_DB_NAME>
pg_restore --host <RECOVERY_DB_HOST> --port 5432 --username <OWNER_DB_USER> --clean --if-exists --dbname <RECOVERY_DB_NAME> realm-service-<UTC_TIMESTAMP>.dump
```

For Cloud SQL, enable automated backups and point-in-time recovery according to the owner’s approved recovery objective. Keep backups encrypted and access-controlled; the owner must choose the retention period and verify it against legal and cost requirements. Perform a restore drill on a separate recovery instance, run `/ready` and the smoke checks, and record the result before relying on the backup for rollback.

Required environment variables are listed in `CloudCode/RealmService/deployment.env.example`; values remain deployment-owned.

Chat moderation requires `REALM_SERVICE_URL` and `REALM_SERVICE_KEY` in the Chat Cloud Code module. Chat calls `POST /v1/moderation/chat-send-allowed` with the authenticated sender in `X-Account-Id`; the Realm service reads `safety_mute`. Missing configuration or a moderation lookup failure is logged without the secret and fails open only for the moderation lookup; chat persistence failures still fail closed.

## Owner checklist

- Account deletion must also delete the Unity Cloud Save data for that account (grace period 30 days, cancel allowed, then deletion).
- The Cloud Code service account needs permission to delete the player's Unity Cloud Save data; the owner must grant and verify this permission before enabling deletion execution.
- Google Play verification requires an owner-created service account JSON in Secret Manager under `REALM_PLAY_SERVICE_ACCOUNT_JSON`, linked in Play Console > Users & Permissions with access to the approved application. Set `REALM_PLAY_PACKAGE` to the final package ID; the repository default is only a placeholder. Never commit or log the JSON.
- Google Play consumable acknowledgement/consume failures remain grant-success with `ACK_PENDING`; deploy a retry worker using the stored receipt/order identifier and verify the purchase is acknowledged within the store's required window.
- Active retention defaults are chat 90 days, mail 90 days (unclaimed attachments are retained until claimed or 90 days after expiry), and safety reports 180 days. Override only through the named `REALM_*_RETENTION_DAYS` deployment variables and verify the startup retention log line.
- The local capacity harness is `tools/realm_load_test.ps1`; it sends one valid 3x3 (nine-chunk) read per simulated account. Run it only against a non-production endpoint with `REALM_SERVICE_KEY` supplied through the shell/secret store. It does not create cells or player state.
- BE-95 local measurement: 1,000 simulated accounts, one nine-chunk request each, `p50=16.02 ms`, `p95=35.30 ms`, `OK=1000`, `RATE_LIMITED=0`, other errors `0`. This is localhost evidence only, not staging evidence.
- BE-96 expanded local run: Scenario A issued 2,418 chunk reads, 1,982 overview reads, 1,000 march starts, and 1,000 claims. Measured `chunks p50=10,207.83 ms/p95=14,513.29 ms/p99=15,223.40 ms`, `overview p50=13,124.67 ms/p95=19,889.20 ms/p99=22,784.12 ms`, `march-start p50=6,468.00 ms/p95=14,941.43 ms/p99=15,350.71 ms`, and `march-claim p50=10,618.23 ms/p95=15,354.78 ms/p99=15,452.38 ms`. Scenario A outcomes included HTTP 500s under this overload. Scenario B issued 6,250 reads: `OK=6250`, `RATE_LIMITED=0`; the configured limit did not trigger in this local process and needs investigation before capacity approval. Scenario C was not executed because no real relocation target/cargo IDs were configured. Database connection usage was not exposed by the service and is **NOT MEASURED**. These are local-only results, not staging evidence.
- BE-97 local re-measurement and fixes (commits b270e60aa, fce454aea, 631bad717; harness `tools/realm_load_test.ps1` -> `tools/RealmLoadTest`, 1,000 simulated players, 60 s, a throwaway PostgreSQL 17 instance on port 55433 with the same 160,000-cell map, `Maximum Pool Size` default 100 before / 40 after). The old script needs PowerShell 7 and could not be run on this machine (Windows PowerShell 5.1 only); the new .NET generator reproduces the same traffic. Before (HEAD 3dca9b4ae, `--client-mode shared`, seeded: `chunks p50=37.6/p95=5,338 ms`, `overview p50=4,856/p95=15,044 ms`, `march-start p50=10,168/p95=17,154 ms`, `march-claim p50=106/p95=6,983 ms`, HTTP 500 on 23 + 403 + 259 calls). After (same load, 2 runs): `chunks p95=18.9-26.4 ms`, `overview p95=112-187 ms`, `march-start p95=650-758 ms`, `march-claim p95=197-415 ms`, zero HTTP 500, PostgreSQL connections capped at 40-41. Causes: overview did a full-table scan plus an external merge sort per call; the Npgsql pool (100) equalled PostgreSQL `max_connections` (100) so the pool exhausted (`53300`/pool timeout -> HTTP 500); chunk reads rebuilt and serialized about 358 KB per call; a claim for an unknown cargo threw (HTTP 500). Scenario C (100 relocations to one cell, 100 claims of one reward) passes: one winner each, one grant row, zero PostgreSQL deadlocks. The local development database `realm_be` (template of the test databases) also has a 1.2 GB `realm_cell` heap for 160,000 rows from earlier bulk updates; run `VACUUM FULL realm_cell` on a copy before measuring. Local-only evidence, not staging evidence.

## Exact owner-provided deployment values

Before any non-production deployment, the owner must provide or approve:

| Item | Required value/configuration |
|---|---|
| Database | `REALM_PG_CONN` from Secret Manager; never commit the URL or password. |
| Schema | `REALM_SCHEMA_VERSION` and the ordered `schema.sql`, `beta_schema.sql` migrations. |
| Service authentication | `REALM_SERVICE_KEY` in Secret Manager, injected into Cloud Run and Cloud Code; never log it. |
| Cloud SQL | `REALM_CLOUD_SQL_INSTANCE` in `PROJECT:REGION:INSTANCE` form and the runtime service account `REALM_RUNTIME_SERVICE_ACCOUNT`. |
| Rate/body policy | `REALM_BODY_LIMIT_BYTES` (default 65536), `REALM_RATE_LIMIT_PER_MINUTE` (default 60), `REALM_STRICT_RATE_LIMIT_PER_MINUTE` (default 10), `REALM_MAP_READ_RATE_LIMIT_PER_MINUTE` (default 120), and `REALM_MAX_CHUNKS_PER_CALL` (default 9). |
| DB pool / map read caches | `REALM_PG_MAX_POOL` (default 40 connections per instance, used only when the connection string sets no `Maximum Pool Size`; size it so instances x pool stays below Cloud SQL `max_connections`), `REALM_MAP_CHUNK_CACHE_MS` (default 2000) and `REALM_MAP_OVERVIEW_CACHE_MS` (default 5000); 0 disables a cache. When the pool or server is saturated the service answers 503 + `Retry-After` instead of 500. |
| IAP | `REALM_PLAY_SERVICE_ACCOUNT_JSON` secret and final `REALM_PLAY_PACKAGE`; Play Console access must be granted by the owner. |
| Jobs | `REALM_IAP_RETRY_SECONDS` (default 300) and `REALM_IAP_VOID_SECONDS` (default 3600); the owner must confirm scheduler/background-service operation. |
| Retention | `REALM_CHAT_RETENTION_DAYS=90`, `REALM_MAIL_RETENTION_DAYS=90`, `REALM_REPORT_RETENTION_DAYS=180`. |

## Owner-only Cloud Run commands (do not run from this repository)

```powershell
gcloud auth login
gcloud config set project <OWNER_PROJECT_ID>
gcloud builds submit --tag <REGION>-docker.pkg.dev/<OWNER_PROJECT_ID>/<REPOSITORY>/realm-service:OWNER_TAG .
gcloud run deploy realm-service --region asia-southeast1 --image <REGION>-docker.pkg.dev/<OWNER_PROJECT_ID>/<REPOSITORY>/realm-service:OWNER_TAG --service-account <REALM_RUNTIME_SERVICE_ACCOUNT> --add-cloudsql-instances <REALM_CLOUD_SQL_INSTANCE> --env-vars-file <OWNER_ENV_FILE> --min-instances 0 --max-instances 5 --concurrency 40
gcloud run services describe realm-service --region asia-southeast1
```

The owner must replace every angle-bracket placeholder, create the Artifact Registry repository, grant Secret Manager/Cloud SQL access to the runtime identity, and verify `/health` then `/ready`. No deployment or credential provisioning was performed by this change.

## Beta status

| Capability | Status |
|---|---|
| EventComplete | **NOT VERIFIED** — no deployment evidence for the Realm Cloud Code function. |
| Hosted IAP cleanup/retry jobs (BE-88b) | **DONE in code** — `5f1c3a78`; staging invocation is not verified. |
| Retention cleanup and purge/export (BE-89) | **DONE in code** — `bb91521b`, `d474c0cd`, `1cdb5623`; staging execution is not verified. |
| Cloud Code deployment (BE-82) | **NOT VERIFIED** — deployment files/checklist exist, but no owner credentials or deployment was run. |

## Security incident response

This section is an owner-operated response checklist. It does not send notifications and does not itself force sign-out.

### Detect and contain

1. Confirm the environment and incident window. Do not run these queries against production unless the incident owner has explicitly approved it.
2. Check `/health` and `/ready`, HTTP 5xx/429 rates, latency, authentication failures, service-key failures, database connection errors, and unusual receipt or mail mutation volume. Compare the same interval with the previous normal interval.
3. If compromise is suspected, disable player-facing mutations with the existing emergency-disable control, preserve logs, and stop automated retries that could amplify writes.
4. Rotate `REALM_SERVICE_KEY`, database credentials, and any Cloud Code/Cloud Run identity credentials through the secret store. Never paste secret values into logs or this repository.
5. Force sign-out by revoking the affected authentication sessions through the configured identity provider. If that provider does not expose a server-side revocation operation, the owner must disable the affected account(s) and require re-authentication at the client; do not claim sign-out completion from a local flag.

### Identify affected accounts

Use `docs/realm_incident_accounts.sql` with a UTC start and end timestamp. It returns opaque account IDs and event source/timestamp only, from the receipt ledger and mail tables. Restrict access to the incident responders, retain the output under the approved incident store, and delete the working copy according to the owner's legal retention decision.

### 72-hour owner checklist

- 0–1 h: declare the incident, record UTC start time and environment, preserve logs/metrics, identify the on-call owner, and disable mutations if integrity is uncertain.
- 1–4 h: rotate service/database credentials, review authentication and service-key failures, run the affected-account query, and compare receipts/mail mutations against expected request volume.
- 4–24 h: inspect affected accounts and request IDs, reconcile duplicate/conflicting receipts, preserve database evidence, and document any account or grant remediation. Do not manually grant or deduct value without an approved transaction and receipt.
- 24–48 h: complete root-cause review, verify least-privilege identities and network allowlists, restore or replay only from a reviewed backup/transaction plan, and re-run `/ready` and the server smoke checks.
- 48–72 h: obtain owner/legal approval for player communication and retention handling, publish the incident record through the approved channel, re-enable mutations gradually, and monitor error/auth/receipt/mail metrics for recurrence.

### Evidence and privacy rules

Keep timestamps in UTC, use opaque IDs, and do not export message bodies, authentication secrets, payment tokens, or raw credentials into incident tickets. The query is read-only; it does not delete, revoke, block, or modify player state.
