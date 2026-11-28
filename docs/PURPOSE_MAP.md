# Server data purpose map

| Category | Stored server data | Purpose | Player-linked | Purge/export behavior |
|---|---|---|---|---|
| Wallet | `wallet_paid`, `wallet_ledger` | Paid-Gems balance and audit trail | Yes | Balance is deleted; ledger is retained with an opaque `deleted:<hash>` owner key. |
| Purchases | `iap_receipt`, `iap_grant`, `iap_subscription` | Receipt validation, grants, subscription claims | Yes | Account identity is anonymised during purge. |
| Guild | `guild_member`, contribution and writ rows | Membership and guild authority | Yes | Membership/contribution rows are deleted; succession runs first. |
| Mail | `mail_message`, `mail_attachment`, receipts | Inbox and attachment claims | Yes | Purged with the account; scheduled retention also applies. |
| Safety | `safety_report`, `safety_reports`, blocks/mutes/bans | Abuse handling and moderation | Yes | Authored report identity is anonymised; blocks and moderation state are removed. |
| Progress | Daily login, quests, realm base/action/fog/offer/march/receipts | Server-authoritative claims and world state | Yes | Player rows are deleted; realm occupancy is released. |
| Profile/deck/consent/age band | No corresponding Realm server table | These are not currently server-owned in this service | Not stored here | Not included as server records; export reports null. |
| Chat | No `chat_message` table in this service schema | Chat is owned by the Chat/UGS path | Not stored here | Export returns an empty `chatSent` section; provider retention is owner-controlled. |

No retained wallet ledger row contains the original account ID, device ID, email, IP address, or chat text after purge. Legal identity-linkage and retention decisions remain owner/legal decisions.
