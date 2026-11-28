# Account authority module

This module defines the Cloud Code boundary for account deletion status, deletion requests, and data-export requests. Its default store is deliberately unavailable: the repository does not prove the Unity Authentication deletion primitive, Cloud Save key registry, feature-store deletion hooks, retention policy, recent-authentication provider, or export assembler. It therefore cannot return success or fabricate a deletion/export receipt.

Functions: `RequestAccountDeletion`, `GetAccountDeletionStatus`, `RequestAccountDataExport`.

No cancel function is exposed because `ACCOUNT_DELETION_AND_DATA_2026-10-12.md` defines no approved grace period. Add cancellation only after the owner/legal decision defines one. Deployment requires owner approval of the identity/deletion authority, recent-authentication mechanism, Cloud Save and feature-store key registry, purchase/telemetry retention rules, export scope, web deletion path, and UGS environment configuration. Deployment is not claimed.
