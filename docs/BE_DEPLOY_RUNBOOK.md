# Realm beta deployment runbook

## Cheap staging options for 12–50 Southeast Asia testers

Prices are indicative planning ranges, not quotes; verify current regional pricing before purchase.

| Option | Shape | Estimated monthly cost | Trade-off |
|---|---|---:|---|
| Google Cloud Run + Cloud SQL PostgreSQL | scale-to-zero service plus small managed database | USD 25–60 | simplest production-like path; database is the fixed cost |
| Railway or Render service + managed PostgreSQL | one small web service and one small database | USD 15–40 | fast setup; confirm Singapore/SEA region and backup terms |
| Small Singapore VPS + Docker Compose | service and PostgreSQL on one VM | USD 8–25 | cheapest; owner manages patching, backups and failover |

These estimates exclude taxes, egress and paid support. Production must use separate credentials and a separate database.

## Local smoke deployment

1. Copy `CloudCode/RealmService/deployment.env.example` to a secret-managed environment; do not commit a real key.
2. Set `REALM_SERVICE_KEY`, `REALM_PG_CONN`, `REALM_SCHEMA_VERSION`, `REALM_RUN_MIGRATIONS=true`, and the rate/body-limit settings.
3. Run `docker compose up --build` from the repository root.
4. Confirm `GET http://localhost:58080/health` returns `status=alive` and `/ready` returns HTTP 200.
5. Keep `/metrics` and `/v1/admin/metrics` service-key protected; rotate the local key before sharing access.

## Cloud Run + managed PostgreSQL (asia-southeast1)

The following commands are an owner-run checklist. They contain placeholders only and must not be run until the owner supplies the project, database and secret bindings:

```powershell
gcloud auth login
gcloud config set project <GCP_PROJECT_ID>
gcloud services enable run.googleapis.com sqladmin.googleapis.com artifactregistry.googleapis.com secretmanager.googleapis.com
gcloud artifacts repositories create realm --repository-format=docker --location=asia-southeast1
gcloud builds submit --tag asia-southeast1-docker.pkg.dev/<GCP_PROJECT_ID>/realm/realm-service -f CloudCode/RealmService/Dockerfile .
gcloud run deploy realm-service --image asia-southeast1-docker.pkg.dev/<GCP_PROJECT_ID>/realm/realm-service:latest --region asia-southeast1 --platform managed --min 0 --max 5 --concurrency 40 --service-account <RUNTIME_SERVICE_ACCOUNT> --add-cloudsql-instances <CLOUD_SQL_INSTANCE_CONNECTION_NAME> --set-env-vars REALM_SCHEMA_VERSION=beta_schema_v1,REALM_RUN_MIGRATIONS=true,REALM_BODY_LIMIT_BYTES=65536,REALM_RATE_LIMIT_PER_MINUTE=60,REALM_MAX_CHUNKS_PER_CALL=9,REALM_MAP_READ_RATE_LIMIT_PER_MINUTE=120 --set-secrets REALM_SERVICE_KEY=REALM_SERVICE_KEY:latest,REALM_PG_CONN=REALM_PG_CONN:latest,REALM_PLAY_SERVICE_ACCOUNT_JSON=REALM_PLAY_SERVICE_ACCOUNT_JSON:latest,REALM_PLAY_PACKAGE=REALM_PLAY_PACKAGE:latest
```

The owner creates the non-production project, approves `asia-southeast1`, creates the managed PostgreSQL instance/database and runtime service account, and grants the runtime identity Secret Manager access plus Cloud SQL Client. The Cloud SQL connector/private path must be selected by the owner; no network or credential value is committed here. Verify `/health`, `/ready`, `/metrics`, and `/v1/admin/metrics`; run `tools/be_e2e.ps1` against the deployed URL before enabling any client gate.

## Backup and restore

```powershell
pg_dump --format=custom --file=realm.backup "$env:REALM_PG_CONN"
createdb realm_restore
pg_restore --clean --if-exists --dbname="$env:REALM_PG_RESTORE_CONN" realm.backup
```

Keep encrypted daily backups and a separate recovery copy; the exact retention period and PITR policy are owner/provider decisions.

## Owner credentials required

The owner must provide, in this order:

1. A billing-enabled non-production GCP project ID and approval for `asia-southeast1`.
2. A Cloud SQL PostgreSQL instance connection name, database name and Secret Manager binding for `REALM_PG_CONN`.
3. Secret Manager secret names (values never enter Git): `REALM_SERVICE_KEY`, `REALM_PG_CONN`, `REALM_PLAY_SERVICE_ACCOUNT_JSON`, and `REALM_PLAY_PACKAGE`.
4. The Cloud Run runtime service-account name and grants for Secret Manager and Cloud SQL Client.
5. Artifact Registry repository access and the Cloud Run service URL after deployment.
6. Play Console service-account setup for the Android application, including permission to validate purchases; the JSON is stored only as `REALM_PLAY_SERVICE_ACCOUNT_JSON`.
7. Cloud Save deletion permission for the service account used by the account purge job.

No account-create or Cloud Save snapshot endpoint is invented by this kit. The local E2E script therefore verifies the deployed Realm service's existing account deletion/export boundaries and reports those two external prerequisites explicitly.
