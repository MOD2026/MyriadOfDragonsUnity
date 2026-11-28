# Server secrets and deployment checklist

This checklist is derived from `CloudCode/RealmService/deployment.env.example` and the
RealmService environment reads. Values and credentials must be supplied by the owner through
the deployment secret manager, never committed to Git.

| Variable | Secret/config | Source or owner action |
|---|---|---|
| `REALM_PG_CONN` | Secret | Production Cloud SQL/PostgreSQL connection string; create `realm-db-connection`. |
| `REALM_SERVICE_KEY` | Secret | Generate a private service-to-service key; create `realm-service-key`. |
| `REALM_PLAY_SERVICE_ACCOUNT_JSON` | Secret | Google Play Developer API service-account JSON with the minimum required purchase-verification access; create `google-play-service-account-json`. |
| `REALM_PLAY_PACKAGE` | Config | Owner confirms the final Play package ID. |
| `REALM_CLOUD_SQL_INSTANCE` | Config | GCP project, region and Cloud SQL instance. |
| `REALM_RUNTIME_SERVICE_ACCOUNT` | Config/identity | GCP runtime service account; grant database and secret access. |
| `REALM_SCHEMA_VERSION` | Config | Deploy the matching schema version, currently `beta_schema_v1`. |
| `REALM_RUN_MIGRATIONS` | Config | Set `true` only for an intentional migration deployment, then return to `false`. |
| `REALM_SCHEMA_PATH` | Config | Path to the deployed schema, normally `schema.sql`. |
| `REALM_ECONOMY_CONFIG` | Config | Path to the approved economy configuration, normally `economy.json`. |
| `REALM_EVENT_MEDAL_LEDGER_ENABLED` | Feature flag | Owner decision; keep `0` unless the ledger is approved and deployed. |
| `REALM_BODY_LIMIT_BYTES` | Config | Request body ceiling. |
| `REALM_MAX_BODY_BYTES` and `REALM_MAX_BODY_BYTES_<route>` | Config | Per-route request ceilings where used. |
| `REALM_RATE_LIMIT_PER_MINUTE`, `REALM_MAP_READ_RATE_LIMIT_PER_MINUTE`, `REALM_MAP_READ_RATE_LIMIT_CAPACITY`, `REALM_STRICT_RATE_LIMIT_PER_MINUTE`, `REALM_STRICT_RATE_LIMIT_CAPACITY` | Config | Operational rate limits; tune with load evidence. |
| `REALM_MAX_CHUNKS_PER_CALL` | Config | World Map chunk request ceiling. |
| `REALM_PG_MAX_POOL` | Config | PostgreSQL pool size. |
| `REALM_MAP_CHUNK_CACHE_MS`, `REALM_MAP_OVERVIEW_CACHE_MS` | Config | World Map cache durations. |
| `REALM_CHAT_RETENTION_DAYS`, `REALM_MAIL_RETENTION_DAYS`, `REALM_REPORT_RETENTION_DAYS` | Config/privacy | Owner confirms retention policy and legal basis. |
| `REALM_IAP_RETRY_SECONDS`, `REALM_IAP_VOID_SECONDS` | Config | IAP retry/void policy approved by BE/owner. |
| `REALM_TEST_UTC_NOW`, `REALM_TEST_UTC_DAY` | Test-only | Leave unset in production. |

## Deployment controls

- Store secrets in the platform secret manager and inject them as environment variables.
- Restrict the Google Play service account to purchase verification; do not reuse the runtime key.
- Confirm database backups, TLS, migrations, service identity, package ID, retention policy and
  rollback before deployment.
- Rotate `REALM_SERVICE_KEY`, database credentials and Play service-account keys on the owner’s
  security schedule; revoke old credentials after verification.
