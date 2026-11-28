# Moderation Runbook

This runbook is for the service owner operating the service-key-protected moderation routes. It does not create an automatic penalty policy.

## Daily routine

1. Confirm the service is healthy and use `GET /v1/admin/reports?status=open&limit=50` with the service key.
2. Review the original report context and the server-captured excerpt. Preserve the report id and audit trail; do not copy sensitive text into ordinary logs.
3. Record the response time and review outcome. The response-time target is an owner/legal decision and is not hardcoded by the service.
4. Resolve each report with `POST /v1/admin/reports/{id}/resolve`, using `dismiss`, `mute` with a duration, or `ban` with a duration. Use the account ban/unban routes for an account-level action.
5. Check the audit record after action and escalate repeated or uncertain cases to the owner/support process.

## Choosing an action

- Dismiss when the report is unsupported, out of scope, duplicated, or already handled.
- Mute for confirmed lower-severity or repeated conduct where temporary loss of chat access is proportionate.
- Ban for severe, repeated, or clearly policy-breaking conduct when the owner-approved enforcement policy supports it.
- These thresholds, durations, appeal handling, and response-time targets remain owner/legal decisions.

## Play UGC complaints

Preserve the report id, target account reference, original captured evidence, timestamps, and moderation audit entry. Review the original text before any translated or summarized view. Apply the game's approved policy, document the action, and use the appropriate Play developer/support complaint process when a complaint is received. Do not promise a result or disclose another player's private data; legal/support owns the external response and retention decision.

## Operational safeguards

Keep the service key in the configured secret store and rotate it through the deployment process. Use the audit trail for who acted, when, what action was taken, and which report was resolved. If storage is unavailable, do not claim an action succeeded; retry after service health is restored.
