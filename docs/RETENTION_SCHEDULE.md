# Server retention schedule

| Data | Current behavior | Evidence / owner dependency |
|---|---|---|
| Chat | `RetentionCleanupJob` deletes `chat_message` rows older than `REALM_CHAT_RETENTION_DAYS` (default 90) when invoked. | `CloudCode/RealmService/RetentionCleanup.cs`; no hosted scheduler is wired in `Program.cs`, so deployment must schedule the job. |
| Mail | Deletes messages older than `REALM_MAIL_RETENTION_DAYS` (default 90), retaining unclaimed attachments until claim or 90 days after expiry. | `RetentionCleanup.cs`, `RetentionCleanupTests.cs`. |
| Safety reports | Default 180 days via `REALM_REPORT_RETENTION_DAYS`. | `RetentionCleanup.cs`; legal retention basis remains owner/legal decision. |
| Analytics | No Realm analytics table or cleanup job exists. The promised 13-month UGS/provider retention is external configuration and remains owner/provider responsibility. | No local server evidence. |
| Account purge | Due deletion executes after the 30-day grace; Cloud Save deletion must succeed or the request remains pending for retry. | `AccountDeletionJob.cs`, `AccountDeletionExecutionTests.cs`. |

The job is idempotent at the SQL delete boundary. A production scheduler/hosted invocation and UGS analytics retention setting are deployment dependencies, not fabricated server behavior.
