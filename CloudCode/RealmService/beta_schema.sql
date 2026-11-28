-- Shared cross-player beta schema. Apply after schema.sql with ON_ERROR_STOP=1.
CREATE TABLE IF NOT EXISTS guild(
 guild_id text PRIMARY KEY, name_key text NOT NULL, emblem_key text NOT NULL,
 enclave_region_id text NULL, state_version bigint NOT NULL DEFAULT 1,
 leader_account_id text NULL, leaderless_since_utc timestamptz NULL,
 created_utc timestamptz NOT NULL DEFAULT now());
CREATE UNIQUE INDEX IF NOT EXISTS guild_unique_name ON guild(name_key);
CREATE TABLE IF NOT EXISTS guild_member(
 guild_id text NOT NULL REFERENCES guild(guild_id), account_id text NOT NULL,
 rank text NOT NULL CHECK(rank IN('R1','R2','R3','R4','R5')),
 linked_account boolean NOT NULL DEFAULT false, joined_utc timestamptz NOT NULL DEFAULT now(),
 state_version bigint NOT NULL DEFAULT 1, PRIMARY KEY(guild_id,account_id));
CREATE UNIQUE INDEX IF NOT EXISTS guild_one_r5 ON guild_member(guild_id) WHERE rank='R5';
CREATE TABLE IF NOT EXISTS guild_receipt(
 account_id text NOT NULL,
 request_id text NOT NULL,
 payload_hash text NOT NULL,
 receipt_id text NOT NULL,
 response_json jsonb NOT NULL DEFAULT '{}'::jsonb,
 created_utc timestamptz NOT NULL DEFAULT now(),
 PRIMARY KEY(account_id,request_id));
CREATE TABLE IF NOT EXISTS guild_contribution(
 guild_id text NOT NULL REFERENCES guild(guild_id), account_id text NOT NULL,
 balance bigint NOT NULL DEFAULT 0 CHECK(balance>=0), state_version bigint NOT NULL DEFAULT 1,
 PRIMARY KEY(guild_id,account_id));
CREATE TABLE IF NOT EXISTS guild_writ_receipt(
 guild_id text NOT NULL, account_id text NOT NULL, utc_day date NOT NULL,
 request_id text NOT NULL, receipt_id text NOT NULL, payload_hash text NOT NULL,
 PRIMARY KEY(guild_id,account_id,utc_day), UNIQUE(account_id,request_id));
CREATE TABLE IF NOT EXISTS mail_message(
 message_id text PRIMARY KEY, recipient_account_id text NOT NULL, sender_account_id text NULL,
 category text NOT NULL CHECK(category IN('System','Support','Player')), subject_key text NOT NULL,
 body_key text NOT NULL, unread boolean NOT NULL DEFAULT true, expires_utc timestamptz NULL,
 deleted_utc timestamptz NULL, created_utc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS mail_attachment(
 attachment_id text PRIMARY KEY, message_id text NOT NULL REFERENCES mail_message(message_id),
 state text NOT NULL DEFAULT 'Available', claim_receipt_id text NULL, claimed_utc timestamptz NULL,
 grant_kind text NULL, grant_amount bigint NULL);
ALTER TABLE mail_attachment ADD COLUMN IF NOT EXISTS grant_kind text NULL;
ALTER TABLE mail_attachment ADD COLUMN IF NOT EXISTS grant_amount bigint NULL;
CREATE TABLE IF NOT EXISTS mail_receipt(
 account_id text NOT NULL, request_id text NOT NULL, payload_hash text NOT NULL,
 receipt_id text NOT NULL, response_json jsonb NOT NULL, created_utc timestamptz NOT NULL DEFAULT now(),
 PRIMARY KEY(account_id,request_id));
CREATE TABLE IF NOT EXISTS daily_login_claim(
 account_id text NOT NULL, utc_day date NOT NULL, state_version bigint NOT NULL DEFAULT 1,
 receipt_id text NOT NULL, request_id text NOT NULL, payload_hash text NOT NULL,
 PRIMARY KEY(account_id,utc_day), UNIQUE(account_id,request_id));
CREATE TABLE IF NOT EXISTS daily_login_progress(
 account_id text PRIMARY KEY, last_claim_day date NOT NULL, cycle_day integer NOT NULL CHECK(cycle_day BETWEEN 1 AND 7));
CREATE TABLE IF NOT EXISTS quest_claim(
 account_id text NOT NULL, quest_id text NOT NULL, utc_day date NOT NULL,
 state_version bigint NOT NULL DEFAULT 1, receipt_id text NOT NULL, request_id text NOT NULL,
 payload_hash text NOT NULL, PRIMARY KEY(account_id,quest_id,utc_day), UNIQUE(account_id,request_id));
CREATE TABLE IF NOT EXISTS safety_report(
 report_id text PRIMARY KEY, reporter_account_id text NOT NULL, reported_account_ref text NOT NULL,
 message_ref text NULL, reason text NOT NULL, evidence_snapshot jsonb NULL,
 request_id text NOT NULL, receipt_id text NULL, created_utc timestamptz NOT NULL DEFAULT now(),
 UNIQUE(reporter_account_id,request_id));
CREATE TABLE IF NOT EXISTS safety_block(
 account_id text NOT NULL, blocked_account_ref text NOT NULL, state_version bigint NOT NULL DEFAULT 1,
 created_utc timestamptz NOT NULL DEFAULT now(), PRIMARY KEY(account_id,blocked_account_ref));
CREATE TABLE IF NOT EXISTS safety_mute(
 account_id text NOT NULL, muted_account_ref text NOT NULL,
 created_utc timestamptz NOT NULL DEFAULT now(), PRIMARY KEY(account_id,muted_account_ref));
ALTER TABLE safety_mute ADD COLUMN IF NOT EXISTS expires_utc timestamptz NULL;
CREATE TABLE IF NOT EXISTS safety_ban(
 account_id text PRIMARY KEY, expires_utc timestamptz NULL, reason text NOT NULL,
 created_utc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS moderation_audit(
 audit_id text PRIMARY KEY, actor text NOT NULL, target text NOT NULL,
 action text NOT NULL, report_id text NULL, note text NULL,
 created_utc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS safety_reports(
 report_id text PRIMARY KEY, reporter text NOT NULL, reported text NOT NULL,
 reason text NOT NULL, note text NULL, status text NOT NULL DEFAULT 'Queued',
 created_utc timestamptz NOT NULL DEFAULT now(), request_id text NOT NULL,
 receipt_id text NOT NULL, UNIQUE(reporter,request_id));

CREATE TABLE IF NOT EXISTS iap_receipt(
 receipt_id text PRIMARY KEY, account_id text NOT NULL, store text NOT NULL,
 provider_transaction_id text NOT NULL UNIQUE, product_id text NOT NULL,
 payload_hash text NOT NULL, purchased_utc timestamptz NOT NULL,
 price_usd_cents integer NOT NULL, state text NOT NULL DEFAULT 'Validated',
 request_id text NOT NULL, created_utc timestamptz NOT NULL DEFAULT now(),
 UNIQUE(account_id,request_id));
ALTER TABLE iap_receipt ADD COLUMN IF NOT EXISTS order_id text NULL;
CREATE INDEX IF NOT EXISTS iap_receipt_order_id ON iap_receipt(order_id);
CREATE TABLE IF NOT EXISTS iap_ack_retry(
 receipt_id text PRIMARY KEY, account_id text NOT NULL, purchase_token text NOT NULL,
 product_id text NOT NULL, next_attempt_utc timestamptz NOT NULL, attempts integer NOT NULL DEFAULT 0,
 created_utc timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS iap_grant(
 grant_id text PRIMARY KEY, receipt_id text NOT NULL REFERENCES iap_receipt(receipt_id),
 account_id text NOT NULL, product_id text NOT NULL, grant_json jsonb NOT NULL,
 state text NOT NULL DEFAULT 'Applied', applied_utc timestamptz NOT NULL DEFAULT now(),
 reversed_utc timestamptz NULL);
CREATE TABLE IF NOT EXISTS iap_subscription(
 subscription_id text PRIMARY KEY, account_id text NOT NULL, product_id text NOT NULL,
 starts_utc timestamptz NOT NULL, expires_utc timestamptz NOT NULL,
 last_claim_day date NULL, state text NOT NULL DEFAULT 'Active', state_version bigint NOT NULL DEFAULT 1,
 UNIQUE(account_id,product_id));

ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS location_id text;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS march_slot integer;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS state text NOT NULL DEFAULT 'Accepted';
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS start_utc timestamptz;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS end_utc timestamptz;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS raid_day_key date;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS raid_index integer;
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS raid_seed text;

CREATE TABLE IF NOT EXISTS deletion_request(
 account_id text PRIMARY KEY, requested_utc timestamptz NOT NULL,
 execute_after_utc timestamptz NOT NULL, status text NOT NULL DEFAULT 'Pending',
 request_id text NOT NULL, receipt_id text NOT NULL, state_version bigint NOT NULL DEFAULT 1);
ALTER TABLE deletion_request ADD COLUMN IF NOT EXISTS cancel_request_id text NULL;
ALTER TABLE deletion_request ADD COLUMN IF NOT EXISTS cancel_receipt_id text NULL;
CREATE TABLE IF NOT EXISTS data_export_job(
 export_id text PRIMARY KEY, account_id text NOT NULL, requested_utc timestamptz NOT NULL,
 status text NOT NULL DEFAULT 'Pending', download_token text NULL, expires_utc timestamptz NULL,
 request_id text NOT NULL, receipt_id text NOT NULL, UNIQUE(account_id,request_id));

CREATE TABLE IF NOT EXISTS wallet_paid(
 account_id text PRIMARY KEY, balance bigint NOT NULL DEFAULT 0 CHECK(balance>=0),
 debt bigint NOT NULL DEFAULT 0 CHECK(debt>=0), version bigint NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS wallet_ledger(
 entry_id text PRIMARY KEY, account_id text NOT NULL REFERENCES wallet_paid(account_id),
 delta bigint NOT NULL, reason text NOT NULL CHECK(reason IN('iap_grant','bundle_grant','ledger_claim','spend','refund_revoke')),
 ref_id text NOT NULL, request_id text NOT NULL, created_utc timestamptz NOT NULL DEFAULT now(),
 UNIQUE(account_id,request_id));
ALTER TABLE wallet_ledger DROP CONSTRAINT IF EXISTS wallet_ledger_reason_check;
ALTER TABLE wallet_ledger ADD CONSTRAINT wallet_ledger_reason_check CHECK(reason IN('iap_grant','bundle_grant','ledger_claim','spend','refund_revoke') OR reason LIKE 'iap:%');
CREATE TABLE IF NOT EXISTS realm_grant_receipt(receipt_id text PRIMARY KEY,account_id text NOT NULL,request_id text NOT NULL,kind text NOT NULL,payload jsonb NOT NULL,acknowledged boolean NOT NULL DEFAULT false,created_utc timestamptz NOT NULL DEFAULT now(),UNIQUE(account_id,request_id));
CREATE INDEX IF NOT EXISTS ix_realm_grant_account_created ON realm_grant_receipt(account_id,created_utc);
CREATE TABLE IF NOT EXISTS guild_research_bank(guild_id text PRIMARY KEY REFERENCES guild(guild_id),balance bigint NOT NULL DEFAULT 0 CHECK(balance>=0),state_version bigint NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS guild_donation(account_id text NOT NULL,guild_id text NOT NULL REFERENCES guild(guild_id),utc_day date NOT NULL,amount bigint NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,PRIMARY KEY(account_id,guild_id,utc_day,amount),UNIQUE(account_id,request_id));
CREATE TABLE IF NOT EXISTS guild_store_purchase(account_id text NOT NULL,guild_id text NOT NULL REFERENCES guild(guild_id),item_id text NOT NULL,period_key text NOT NULL,request_id text NOT NULL,receipt_id text NOT NULL,created_utc timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(account_id,guild_id,item_id,period_key),UNIQUE(account_id,request_id));
ALTER TABLE realm_march_lock ADD COLUMN IF NOT EXISTS claim_receipt_id text NULL;
