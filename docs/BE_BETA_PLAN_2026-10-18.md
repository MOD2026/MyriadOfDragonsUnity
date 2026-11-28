# BE beta implementation plan — 2026-10-18

Source: `docs/BETA_GAP_REGISTER_2026-10-18.md`. This note records the smallest safe server work. Values, rewards, retention, providers and deployment are not invented.

## 1. Mail Cloud Code module

Exists: Chat/Friends module patterns and the client mail gateway shape. Missing: authenticated private inbox/detail/read/attachment-claim/delete authority and durable storage. Size: L. Owner must provide: approved mail schema, attachment/reward policy, expiry/retention, and Cloud Save/Cloud Code deployment permission. Safe work: fail-closed DTOs and endpoint registration only; no fake messages or claims.

## 2. Guild membership and writ

Exists: Guild DTOs/research/ranking seams and World Map enclave contract. Missing: authoritative membership lifecycle, R1–R5 permissions, enclave region ownership, and Guild Shop writ settlement. Size: L. Owner must provide: guild persistence owner, role/permission rules, enclave-change authority, contribution ledger and writ SKU/price/limit. Safe work: read-only/fail-closed interfaces; no membership or economy success path.

## 3. Daily Login and quests

Exists: DailyLogin module/client service and existing server UTC primitives. Missing: server day-key claim ledger and authoritative quest completion source. Size: M. Owner must provide: approved reward rows, reset timezone/day boundary, claim retention and persistence authority. Safe work: typed UTC-day contract and unavailable adapter; no client-clock grant.

## 4. Account deletion/export

Exists: Account module boundary is deliberately unavailable and deletion/export design documents. Missing: UGS player deletion/export orchestration and retention/legal policy. Size: M. Owner must provide: legal retention rules, recent-auth policy, provider deletion API permissions and deployment configuration. Safe work: authenticated fail-closed request/status DTOs.

## 5. Report/block SocialSafety

Exists: block/mute contract and SocialSafety module pattern. Missing: report evidence snapshot store, moderation queue, rate-limit configuration and deployment. Size: M. Owner must provide: moderation owner, evidence retention, reason policy, rate limits and service identity. Safe work: typed report request and unavailable result; no auto-penalty.

## 6. Deployment checklist

Exists: module gates are present and default false; UGS module projects exist. Missing: release `release_flags.json`, dev/staging/prod environment IDs, deployed module evidence, secrets and rollback owner. Size: S for documentation, L for deployment. Owner must provide: environment approvals, service credentials, module deploy clicks, production separation, and final gate values. BE must not enable gates from repository presence alone.
