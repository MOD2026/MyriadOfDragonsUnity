-- Read-only incident triage query. Supply :incident_start_utc and :incident_end_utc
-- as UTC timestamps in the psql session. Run only in the approved incident environment.
SELECT account_id, source, touched_utc
FROM (
    SELECT account_id, 'iap_receipt'::text AS source, created_utc AS touched_utc
    FROM iap_receipt
    WHERE created_utc >= :'incident_start_utc'::timestamptz
      AND created_utc < :'incident_end_utc'::timestamptz
    UNION ALL
    SELECT account_id, 'realm_grant_receipt'::text, created_utc
    FROM realm_grant_receipt
    WHERE created_utc >= :'incident_start_utc'::timestamptz
      AND created_utc < :'incident_end_utc'::timestamptz
    UNION ALL
    SELECT recipient_account_id, 'mail_recipient'::text, created_utc
    FROM mail_message
    WHERE created_utc >= :'incident_start_utc'::timestamptz
      AND created_utc < :'incident_end_utc'::timestamptz
    UNION ALL
    SELECT sender_account_id, 'mail_sender'::text, created_utc
    FROM mail_message
    WHERE created_utc >= :'incident_start_utc'::timestamptz
      AND created_utc < :'incident_end_utc'::timestamptz
) affected
WHERE account_id IS NOT NULL
GROUP BY account_id, source, touched_utc
ORDER BY touched_utc, account_id, source;
