# Account deletion and data-export operator procedure

This procedure is for an authenticated service operator. It does not replace identity, legal, or support review.

## Delete-account request from the public page

When a player cannot open the app, the public page instructs them to email `privacy@thebridged.co` and include their account ID. Verify the requestor's identity using the approved support process before touching any account. Never accept an account ID alone as proof of ownership.

1. Record the ticket, verified identity evidence, UTC time, and environment.
2. Use the authenticated account flow or the service-key-protected account deletion request for the verified account. Do not edit database rows manually.
3. Tell the player that the request enters the documented 30-day grace period and can be cancelled during that period.
4. If cancellation is requested during the grace period, verify identity again and invoke the cancel operation; confirm the returned `Cancelled` state.
5. After the grace period, run the approved due-deletion job. It must report success only after the Cloud Save deletion adapter succeeds and the database transaction commits. Wallet ledger rows are retained only in anonymised form; player-owned rows are purged.
6. Confirm the final status from the server and reply to the verified address. Do not include wallet, mail, report, or guild data in the email.

## Download my data

After verifying identity, the player may request export through the authenticated account flow. The export response is scoped by the server-bound account identity and contains the account's available JSON sections. Check the export request/status and deliver only the generated export through the approved channel. Do not use a client-supplied account ID to retrieve another player's data. Rate-limit responses must be retried later, not bypassed.

## Evidence and safety

Keep request IDs, receipt IDs, operator identity, UTC timestamps, and final status in the ticket. Never log service keys, authentication tokens, purchase tokens, or full chat text. Storage or Cloud Save failure is not a successful deletion; leave the request pending for retry and tell the player the request is still processing.
