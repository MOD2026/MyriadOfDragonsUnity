# Guild R1–R5 authority contract

Status: design only. Additive contract proposal; no code, endpoint, deployment, permission value, slot count, reward, or gameplay rule is changed by this document.

Revision: BE-05 loophole closure. These additions remain design-only and do not resolve owner, legal, Product, Economy, or provider decisions.

Sources: `docs/MOS_v1.2.md` §11.7/§11.8/§11.10, `docs/Guild_Competition_Rewards_v1.md` §5, `docs/Brand_UI_Art_Guild_Addendum_v1.md`, `docs/AI_CONTRIBUTING.md`, `Assets/Scripts/Social/SocialContracts.cs`, and `Assets/Scripts/Frontier/Cc10Contracts.cs`.

## Owner decisions

| Item | Decision required before implementation | Current safe boundary |
|---|---|---|
| A1 — linked accounts | Approve supported linking providers, anonymous-account migration/recovery, unlink rules, and the BE/MS verification flow. | Guild creation and R4/R5 authority are blocked for unlinked accounts; no provider is assumed. |
| A8 — office benefits | Approve whether office speed/resource benefits are an economy/progression change and how they are settled and capped. | Offices are title/prestige state only until approved; no benefit or economy mutation is inferred. |
| A11 — undefined numbers | Set per-rank hourly caps, reinstatement-window details, R4 slot count, member cap, new-member wait implementation, and social-cap implementation values. | No new numeric values are invented; existing source-stated windows remain unchanged. |
| D1 — protected-state reviewer | Choose the reviewer model: owner with a response time, a named community role, or an automatic fallback offering leadership to the longest-serving linked member after a long freeze. | No support staff or moderation tooling is assumed. Reviewer identity, response-time SLA, freeze duration, and fallback timing are **UNVERIFIED / OWNER DECISION**. |

## 1. Authority principles

- R1 is assigned on joining; R5 is the sole leader and there is exactly one R5 per guild.
- Rank is not combat power and grants no combat bonus.
- All rank, office, membership, research, store, announcement, ownership, disband, and audit state is server-authoritative.
- The authenticated caller and server-owned guild membership are authoritative. Client-supplied rank, guild ID, role, office, score, timestamp, or target ownership is not.
- No officer alters an equal or higher rank. A command must verify same-guild membership, the caller’s current rank, the target’s current rank, state version/CAS, server UTC, and any recent-authentication or confirmation requirement.
- R4/R5 permission is necessary but never sufficient: privacy, block/mute, moderation, guild ownership, eligibility, and feature-specific policy remain separate checks.
- Guild creation and any R4/R5 grant or retention require a server-verified `LINKED` account. An anonymous account may not create a guild, be promoted or appointed to R4/R5, or retain those ranks after the server detects that the link prerequisite is absent.
- The account-linking prerequisite needs owner approval for supported providers, anonymous-member migration/recovery, unlink behavior, and the BE/MS verification and failure flow. No provider or grace period is assumed.

### Leader succession and protected ownership

- Effective account deletion, ban, or suspension places the guild into a server-owned leaderless/succession state and blocks R5-only destructive actions until an eligible linked successor is appointed or an approved disband flow completes.
- Inactivity uses a warning/rotation model benchmarked against [Supercell’s official Clash Royale support guidance](https://support.supercell.com/clash-royale/en/articles/automated-leader-rotation.html): rotation begins after 21 days and transfer occurs after 35 days to the longest-serving eligible Co-leader, with Elder fallback when no Co-leader exists.
- For this game, mapping that benchmark to the longest-serving eligible linked R4 is only a proposal. Candidate ordering, tie-breaks, no-R4 fallback, ban/suspension grace or appeal holds, and the exact 21/35-day numbers are **UNVERIFIED / DECISION NEEDED: owner/legal**.
- A successor must satisfy the linked-account prerequisite and ordinary rank/eligibility checks. Every transition is server-UTC, CAS-protected, idempotent, and audit-recorded.

## 2. Existing permission flags and additive flags

The current `GuildPermissions` enum is in `Assets/Scripts/Social/SocialContracts.cs` and contains:

`None`, `InviteMembers`, `RemoveMembers`, `AssignRoles`, `EditGuildDetails`, `SendChatMessages`, `ModerateChat`, and `DisbandGuild`.

### Fixed server roles

The server owns exactly five fixed role IDs: `R1`, `R2`, `R3`, `R4`, and `R5`. `AssignGuildRole` may assign only these IDs. The server maps each fixed role to its immutable rank and permission policy; a client-supplied `positionId` is not an authority signal and must never determine rank, permission, ownership, or appointment eligibility. Existing `positionId` fields remain for compatibility/display only.

Custom permission bundles, if retained for display or future configuration, must be capped below R5 and may not grant ownership transfer, disband, R5 appointment, R4 management, or any other R5-only authority. They cannot elevate a member to R5 or bypass fixed-role validation.

The following names are the minimum additive permission concepts needed to represent the approved R4/R5 authority. Their numeric enum values and wire serialization are **UNVERIFIED — BE/owner to decide**; existing flag values must not be renumbered.

| Permission concept | Existing/new | R1 | R2 | R3 | R4 | R5 |
|---|---|---:|---:|---:|---:|---:|
| `SendChatMessages` | Existing | Yes | Yes | Yes | Yes | Yes |
| `InviteMembers` | Existing | No | No | No | Yes | Yes |
| `RemoveMembers` | Existing | No | No | No | Yes, targets R1–R3 only | Yes, including R4 subject to rank rule |
| `AssignRoles` | Existing | No | No | No | Yes, promote/demote R1–R3 only | Yes, including R4 subject to rank rule |
| `EditGuildDetails` | Existing | No | No | No | No | Yes |
| `ModerateChat` | Existing | No | No | No | Yes | Yes |
| `DisbandGuild` | Existing | No | No | No | No | Yes, with explicit confirmation |
| `ActivateGuildResearch` | New additive flag | No | No | No | Yes: select/activate/queue/reorder | Yes |
| `EditAnnouncements` | New additive flag | No | No | No | Yes | Yes |
| `SelectDonationTargets` | New additive flag | No | No | No | Yes | Yes |
| `ManageStoreRotation` | New additive flag | No | No | No | Yes, within approved data | Yes |
| `ScheduleGuildActivities` | New additive flag | No | No | No | Yes | Yes |
| `ViewGuildAudit` | New additive flag | No | No | No | Yes, activity/audit summaries | Yes |
| `TransferGuildOwnership` | New additive flag | No | No | No | No | Yes |
| `CancelGuildResearch` | New additive flag | No | No | No | No | Yes |

Baseline capabilities such as viewing the roster/research, ordinary chat, donate, help, request help, and approved Guild Store use are membership/feature gates rather than management permissions in the current enum. **DECISION NEEDED: owner/BE** whether they need explicit read/use flags or remain policy checks outside `GuildPermissions`.

R3 receives no management flag by default. The MOS text allows future event coordination privileges but does not define a concrete command; that remains **UNVERIFIED / DECISION NEEDED: owner**.

## 3. Additive DTO shape

The current client DTOs are:

- `Cc10GuildMemberDto`: `memberId`, `displayName`, `positionId`, `joinedUtcMs`, `online`.
- `Cc10GuildPositionDto`: `positionId`, `name`, `permissions`.
- `Cc10GuildManagementSnapshotDto`: members, store, offices, positions, research, announcements, and related snapshot fields.

The following fields are additive and must not remove, rename, or reinterpret existing fields.

### Member DTO

Add:

```text
rankLevel: string   // R1, R2, R3, R4, or R5; server-owned
```

The exact wire type is **DECISION NEEDED: owner/BE**. If the existing codebase prefers a numeric level, preserve the display/wire mapping and document the enum; do not make the client’s `positionId` carry rank meaning implicitly.

### Management snapshot

Add:

```text
rankPermissions: GuildRankPermissionDto[]
appointedOffices: GuildAppointedOfficeDto[]
```

Proposed additive DTOs:

```text
GuildRankPermissionDto
  rankLevel
  permissions              // server-resolved flags, including additive flags

GuildAppointedOfficeDto
  officeId                 // opaque server ID/type
  officeType               // one of the five approved office types
  holderMemberId           // opaque member ID, or empty only when the approved snapshot says vacant
  appointedAtUtc
  expiresAtUtc
  appointedByMemberId      // recommended additive audit/display field; owner approval required
  state                    // active/revoked/expired, vocabulary owner-approved
```

The five approved office types from MOS §11.10 and `Guild_Competition_Rewards_v1.md` §5 are: `Master Builder`, `Royal Scholar`, `Quartermaster`, `First Envoy`, and `Guild Champion`. The DTO must expose holder, appointment time, expiry time, and authoritative state. The office benefit values are defined by the source docs, but this contract does not add or alter settlement fields.

`Cc10GuildOfficeDto` currently has `officeId`, `positionId`, and `holderMemberId`; those fields remain intact. The new office DTO may be a separate additive collection, or the existing DTO may receive optional additive fields after owner approval. **DECISION NEEDED: owner/BE** which wire shape is preferred.

Every management mutation must also carry or validate the existing snapshot/state version and return the authoritative post-mutation version plus a durable receipt/audit reference if the approved service contract requires it. Exact field names are **UNVERIFIED**.

## 4. Server commands and failure contract

The following command names are the requested design surface. They are **PROPOSED** unless already registered by the owning Guild service; no endpoint is created here.

| Command | Required authority | Confirmation / security | Key failure codes |
|---|---|---|---|
| `PromoteMember` | Caller may promote only an eligible lower-rank same-guild target and never to/equal with caller’s rank ceiling. R5 may promote to R4; R4 may promote R1–R3. | Explicit confirmation; recent authentication where owner policy requires. | `AUTHENTICATION_REQUIRED`, `NOT_GUILD_MEMBER`, `PERMISSION_DENIED`, `TARGET_NOT_FOUND`, `TARGET_RANK_NOT_ELIGIBLE`, `EQUAL_OR_HIGHER_RANK`, `CAS_CONFLICT`, `RATE_LIMITED`, `STORAGE_UNAVAILABLE`, `DISABLED`. |
| `DemoteMember` | Same hierarchy boundary; no officer alters equal/higher rank. | Explicit confirmation; recent authentication for R5-sensitive actions. | Same family plus `LAST_LEADER_PROTECTED`, `INVALID_STATE`. |
| `RemoveMember` | R4 may remove R1–R3; R5 may remove R1–R4; no self-removal shortcut for protected ownership state. | Explicit confirmation; append-only audit reason. | Same family plus `OWNERSHIP_PROTECTED`, `AUDIT_REQUIRED`. |
| `AppointOffice` | Validate event eligibility, personal milestone, active-day requirement, rank authority, one-office-per-account, one-holder-per-office, and replacement cooldown. | Explicit confirmation; server UTC. | `EVENT_INELIGIBLE`, `OFFICE_ALREADY_HELD`, `ACCOUNT_ALREADY_HAS_OFFICE`, `OFFICE_REPLACEMENT_COOLDOWN`, `SELF_APPOINTMENT`, `RANK_NOT_ELIGIBLE`, `CAS_CONFLICT`. |
| `RevokeOffice` | R5 may revoke for moderation/inactivity with a reason; R4 may recommend but cannot remove an R5 appointment. | Reason required; append-only audit. | `PERMISSION_DENIED`, `OFFICE_NOT_FOUND`, `REVOCATION_REASON_REQUIRED`, `OWNER_APPOINTMENT_PROTECTED`, `CAS_CONFLICT`. |
| `TransferOwnership` | R5 only; target must be a valid same-guild member; old owner loses R5 immediately after commit. | Explicit confirmation and recent authentication. | `RECENT_AUTH_REQUIRED`, `TARGET_NOT_FOUND`, `TARGET_NOT_ELIGIBLE`, `OWNERSHIP_TRANSFER_CONFLICT`, `RATE_LIMITED`, `CAS_CONFLICT`. |
| `StartDisband` | R5 only; creates visible 24-hour pending state, subject to server policy. | Explicit confirmation and recent authentication. | `RECENT_AUTH_REQUIRED`, `DISBAND_ALREADY_PENDING`, `PERMISSION_DENIED`, `CAS_CONFLICT`, `RATE_LIMITED`. |
| `CancelDisband` | R5 only during the pending state. | Explicit confirmation; server UTC. | `DISBAND_NOT_PENDING`, `DISBAND_WINDOW_EXPIRED`, `PERMISSION_DENIED`, `CAS_CONFLICT`. |

The exact error strings above reuse established conventions where possible but are not all existing wire codes. **DECISION NEEDED: owner/BE** must freeze the final vocabulary and serialization before implementation. All commands must be authenticated, idempotent where mutation retries are possible, CAS-protected, server-UTC stamped, and fail closed on missing persistence or authority.

### Rate limits and recent authentication

- Every mutation needs a server-side rate limit, but no numeric limit is specified in the source docs. **UNVERIFIED — owner/BE to set per command/category.**
- R5-only destructive actions require explicit confirmation, recent authentication, and audit logs.
- Ownership transfer is rate-limited by MOS; exact window/threshold is **UNVERIFIED**.
- Office replacement has the exact 24-hour cooldown from the approved source.
- Repeated request IDs must replay the original authoritative result; a payload mismatch must return conflict and must not mutate state.

### Rogue-action caps and reinstatement

- The server must apply independent hourly caps by acting rank and action category for removals, promotions/demotions, and other bulk-capable management actions. Cap values and exact categories are **UNVERIFIED / DECISION NEEDED: owner**; reaching a cap returns a typed rate-limit outcome and does not partially apply the request.
- A removed member has a server-owned reinstatement window. Its duration, eligibility, and interaction with bans/suspensions are **UNVERIFIED / DECISION NEEDED: owner**; no local timer may reopen membership.
- Bulk-action activity must append an audit event and alert R5 when the owner-approved bulk threshold is reached. The threshold, channel, and delivery are **UNVERIFIED / DECISION NEEDED: owner**.

### Protected R5 self-actions

R5 cannot leave the guild, remove self, or demote self. The leader must first transfer ownership to an eligible linked member or start the approved disband flow. A server response must use a typed ownership-protection outcome; no client-side workaround is valid.

### Append-only audit record

Every promotion, demotion, removal, office appointment/replacement/revocation/expiry, ownership transfer, research action, donation-target change, moderation action, and disband action must append an audit record. Minimum proposed fields:

```text
auditId, guildId, actorMemberId, actorRankLevel, action,
targetMemberId/targetOfficeId, serverUtcMs, previousStateVersion,
newStateVersion, requestId, receiptId, reason, outcome
```

Audit records must be pseudonymised: ordinary audit rows use opaque actor/target references, not raw account identifiers or display names. Account deletion must be able to remove or unlink the identity mapping while retaining the event, time, guild, action, state transition, request, receipt, reason, and outcome needed for integrity. The mapping and any backups/retention policy require **LEGAL REVIEW / OWNER DECISION**. Audit history is append-only and cannot be erased through Guild commands.

## 4a. Moderation text ordering

Moderation views must show the original player text first. A machine translation, when available, is supplementary and visibly marked as machine-translated; it must never replace the original evidence. Reports and block/mute decisions reference the original message identity/content. If the original is unavailable, moderation fails closed.

## 5. Appointed-office rules

The following are directly from `Guild_Competition_Rewards_v1.md` §5 and MOS §11.10:

- Appointment follows an eligible guild event.
- Eligibility requires the personal event milestone and at least three active event days; an event may add a performance threshold.
- R4 may appoint eligible R1–R3 members.
- R5 may appoint eligible R1–R4 members.
- Nobody may appoint themselves; R4 cannot appoint another R4.
- One account may hold only one temporary office at a time.
- One holder per office per guild; duplicate benefits do not stack.
- The office lasts seven days from server-confirmed appointment.
- Replacement uses server time, has a 24-hour cooldown, and cannot extend the original office window.
- Leaving, removal, suspension, or account archival ends the benefit immediately.
- R5 may revoke for moderation or inactivity with a recorded reason; R4 may recommend revocation but cannot remove an appointment made by R5.
- Appointment, replacement, revocation, and expiry are server-authoritative and auditable.

No office grants direct card Attack/Health, PvP damage, matchmaking advantage, Gems, Event Tokens, Market Credits, or exclusive cards/skills.

The source-described office speed/resource benefits are an economy/progression change. Until A8 is approved, offices grant titles/prestige metadata only; no speed, production, research, reward, currency, or settlement effect is exposed or applied.

## 6. Open items and benchmarked recommendations

| Open item | Current evidence | Recommendation | Status |
|---|---|---|---|
| Inactive/deleted/banned/suspended leader succession | MOS says R5 is sole leader and does not define succession for deletion, ban, suspension, or inactivity. Clash Royale’s official support page says the process begins after 21 days and transfers leadership after 35 days, choosing the longest-serving Co-leader or Elder. | Use an immediate leaderless/succession state for effective deletion/ban/suspension, and a server-UTC warning/rotation model for inactivity benchmarked on 21/35 days and longest-serving eligible linked R4. Candidate fallback, grace/appeal handling, tie-breaks, and exact numbers remain open. | **DECISION NEEDED: owner/legal; benchmark only.** [Supercell official support: Automated Leader Rotation](https://support.supercell.com/clash-royale/en/articles/automated-leader-rotation.html) |
| Does R3 get promotion power? | MOS §11.7 explicitly says R3 cannot manage membership by default. Some Whiteout Survival guides reportedly describe broader officer promotion powers, but those guides are not an authority source. | Keep R3 with no promotion power, preserving MOS and the least-privilege boundary. | **RECOMMENDATION; UNVERIFIED external benchmark.** |
| Number of R4 slots | The supplied sources define R4 as Officer but do not define a numeric slot count. | Do not hardcode a number. Use a server-configured bounded value once Product approves it; show the authoritative remaining-slot state to Management. | **DECISION NEEDED: owner/Product; value UNVERIFIED.** |
| Exact new flag serialization and values | Existing `GuildPermissions` flags are fixed; new concepts are absent. | Append new flags without renumbering existing values, or use a separate server permission DTO if wire compatibility requires it. | **DECISION NEEDED: BE/WH/owner.** |
| Office benefit cap | MOS states a launch target of 20% for combined social speed bonuses, but does not define the implementation field in current DTOs. | Keep the cap server-side and expose only resulting authoritative state; no client calculation. | **DECISION NEEDED: BE/Product; source target exists but DTO mapping UNVERIFIED.** |
| A5 management caps/reinstatement | Sources do not define per-rank hourly caps, bulk threshold/alert channel, or reinstatement-window details. | Add server-owned limits and alerting only after Product/owner supplies values; no client-side enforcement. | **DECISION NEEDED: owner; values UNVERIFIED.** |
| A11 remaining limits | Sources do not define R4 slot count or a complete member-cap/implementation table. Source-stated 24-hour and seven-day windows remain unchanged. | Keep missing limits configuration-driven and fail closed where required. | **DECISION NEEDED: owner; values UNVERIFIED.** |

## 7. WH client work list

The Guild Management screen must consume the server snapshot and render only authoritative state:

1. Show every member’s existing display name/ID and the additive R1–R5 rank level; do not derive rank from `positionId` or color.
2. Show the linked-account requirement and a blocked state for guild creation or R4/R5 actions when the authenticated account is not linked; do not invent a provider flow.
3. Show the caller’s effective permissions and disable controls when the server says the action is unavailable, stale, unauthorized, rate-limited, or disabled.
3. Show the rank-to-permission table as read-only explanation, including the distinction between baseline member capabilities and management permissions.
4. Show the five offices with office type, holder, appointed-at time, expiry time, active/revoked/expired state, and any server-provided audit/eligibility explanation.
5. Show appointment eligibility and the 24-hour replacement cooldown from server state; do not count local time or fabricate open slots.
6. Show promotion/demotion/removal controls only for valid targets and confirmed server permissions; enforce confirmation for destructive actions.
7. Show announcements/settings, research controls, donation-target controls, store rotation, schedule-activity controls, and audit summaries only when the corresponding server permission is present.
8. Show ownership transfer and disband controls only for R5; do not show leave/demote-self controls for R5, and show recent-authentication/confirmation prompts plus the visible 24-hour disband pending state.
9. For moderation, show original text before any machine translation and keep reports tied to the original message.
10. Render unavailable, offline, conflict, stale, storage-failure, and disabled states without optimistic mutation; refresh the authoritative snapshot after reconnect or any mutation conflict.
11. Keep privacy/block/mute/moderation restrictions authoritative and do not expose fields the server omits.

No UI or code change is made by this document.

## 8. D71 incident circuit breaker (design only)

This section records D71 from `handover/CC12_DECISIONS_CLEARED_2026-10-07.md`. It is additive to the rank rules above. MOS v1.2 is GOVERNING (owner approved 2026-10-12, D74), with offices titles-only at launch.

### 8.1 State machine and guild-owned counters

The incident state machine is:

`NORMAL -> PENDING_REMOVALS -> PAUSED -> REVIEWED | HANDED_OVER | RESOLVED`

The incident record and counters belong to the guild, not to the current leader. Ownership transfer cannot reset them, and transfers freeze while an incident is pending. The breaker covers all destructive officer actions and guild-wide destructive sequences, not only one caller or one target.

Let `N` be the roster baseline captured before the removal sequence, excluding R5. The threshold is:

`T = min(N, max(m, ceil(p * N)))`

The BS-10 proposal ranges are `p = 10–20%` and `m = 3–5`; these are design hypotheses, not final values. Bursts are watched over a `1–6 h` window plus a `24 h` aggregate. The removal that crosses T becomes `PENDING` for `24 h`; ordinary removals before the crossing remain instant. Exact window selection, counter reset/decay implementation, and all other parameters are **SERVER CONFIG / UNVERIFIED / OWNER DECISION**.

`PENDING_REMOVALS` freezes further R5 removals. Any R4 may pause the sequence, producing one guild-owned incident hold; PAUSED cannot transfer leadership. R5, affected R4s, and affected members receive the server-owned status, without naming a culprit. System wording is “temporarily restricted”, “under review”, or “cooldown active”.

### 8.2 Review, handover, maintenance and protected state

- Review may resolve the sequence, hand it over after a justified handover, or keep it paused. A kick count alone never selects a successor; inactivity succession remains the separate 21/35-day benchmarked process in §1.
- A pre-reviewed maintenance batch may clean up inactive members only from server-verified inactivity timestamps. An officer-entered reason or label is not evidence and cannot bypass the breaker.
- Removed members may be reinstated within `24–72 h` under the BS-10 proposal range. Reinstatement restores membership only and never mints or duplicates personal contribution. The exact window and eligibility are **SERVER CONFIG / UNVERIFIED**.
- If no eligible linked R4 exists, the guild enters a protected state and support review is required. No automatic takeover, transfer, or disband finalization is allowed from this state.
- R5 cannot leave or finalize disband while members remain; disband finalization is also blocked while any incident is pending. Transfer and disband commands return typed incident/ownership-protection outcomes and do not partially mutate state.

### 8.3 Incident audit

Each state transition, threshold observation, pending removal, pause, review decision, handover, maintenance batch, reinstatement, protected-state entry, and blocked transfer/disband attempt appends an audit event. The event uses the pseudonymised audit boundary in §4: guild incident ID, opaque actor/target references, prior/new incident state, roster baseline N, observed counters, threshold inputs, server UTC, stateVersion, requestId, receiptId, reason/outcome, and disable generation where applicable. Raw account identity is not retained in ordinary audit rows; legal review remains required.

## 9. Guild Treasury and officer-stocked Store (conditional design)

The treasury is a server-owned ledger separate from each member’s personal `Contribution`. No new currency and no exchange rate are invented. A donation may credit only its approved destination once: it must not be double-credited to both treasury and research. Treasury funds cannot be withdrawn personally by any rank. Committed research funds are reserved before they are spendable elsewhere.

### 9.1 Funding, catalog and stock

Funding sources are the approved server-defined guild funding entries and approved donation/research flows; exact source rows are **UNVERIFIED / OWNER-ECONOMY DECISION**. R4/R5 allocate a bounded shared weekly budget to server-approved listings only. There are no arbitrary items, targeted buyers, or officer-defined prices.

Each `STOCK` listing is server-approved and contains an opaque SKU, uniform server price, stock count, per-SKU ceiling, collective spend/budget accounting, account-wide weekly limit, and authoritative state. Account limits do not reset when a member switches guilds. Stock persists across weekly allowance resets; the allowance resets separately. The minimum-stock rule may restock within a pre-authorised budget. Members may submit one restock request per member/item state; requests aggregate into a demand count. Large allocations require an independent approver. Exact prices, ceilings, budgets, limits, and approver identity are **UNVERIFIED / OWNER-ECONOMY DECISION**.

Candidate v1 catalogue boundaries from D71 are ordinary consumables, bounded Gold, ordinary crafting materials, and guild cosmetics. Gems, Event Medals, Market Credits, tradeable property, exclusive combat power, random packs, and unapproved Permits are excluded. Speedups remain gated until timer authority is reconciled. These are category boundaries, not authorization to create SKUs or values.

The public history exposes stock/budget events such as stocked, purchased, treasury spent, and treasury earned, without officer notes or private identity. Disband stops store activity, archives collective stock and history, and makes no payout.

### 9.2 Atomic mutations

`PurchaseGuildStock` and `RestockGuildStock` are server-authoritative, authenticated, CAS-protected and receipt/idempotency keyed. A purchase atomically checks membership, SKU approval, stock, price, account-wide weekly limit, guild budget/reserve and incident/disable state before decrementing stock and recording the ledger/receipt. Restock atomically checks officer authority, independent approval where required, SKU ceiling, treasury budget and request state before increasing stock and recording the receipt. Any persistence failure rolls back the whole transaction; retries replay the original receipt, while a payload mismatch returns conflict. No payout, client grant, or optimistic stock mutation is valid.

## 10. Additive DTOs and error vocabulary

Existing Guild DTOs remain unchanged. Proposed optional fields are additive only:

```text
GuildManagementSnapshotDto.incidentState
GuildManagementSnapshotDto.incidentId
GuildManagementSnapshotDto.incidentCounters
GuildManagementSnapshotDto.incidentReviewUntilUtc
GuildManagementSnapshotDto.treasuryState
GuildManagementSnapshotDto.stockListings
GuildManagementSnapshotDto.restockRequests
GuildManagementSnapshotDto.stockHistory
```

Suggested additive DTOs are `GuildIncidentDto`, `GuildTreasuryDto`, `GuildStockListingDto`, `GuildRestockRequestDto`, `GuildStockHistoryEntryDto`, and `GuildReceiptDto`. Their fields must be server-owned: opaque IDs, state/version, server UTC, approved SKU/category, stock/budget/reserve state, account-limit state, incident status, requestId, receiptId, and outcome. No account identity, price, limit, cooldown, reward, or currency value is invented here.

Additional typed outcomes are proposed: `INCIDENT_PENDING`, `INCIDENT_PAUSED`, `PROTECTED_GUILD_STATE`, `OWNERSHIP_ACTION_REQUIRED`, `DISBAND_BLOCKED`, `TREASURY_RESERVED`, `SKU_UNAVAILABLE`, `OUT_OF_STOCK`, `BUDGET_EXHAUSTED`, `ACCOUNT_LIMIT_REACHED`, `RESTOCK_NOT_APPROVED`, `INDEPENDENT_APPROVAL_REQUIRED`, `RECEIPT_REPLAY`, `PAYLOAD_CONFLICT`, `STORAGE_UNAVAILABLE`, `DISABLED`, and `OFFLINE`. Final wire strings are **DECISION NEEDED: BE/owner**. Rate limits for removals, bulk actions, purchases, restocks, requests and alerts are **UNVERIFIED**; no numbers are supplied.

## 11. WH client work list

WH should render only optional server fields and preserve legacy behavior when they are absent:

1. Incident panel: state, class, server countdown when supplied, what remains available, and what is restricted; never blame or identify a member.
2. Pending removals: neutral review copy, no optimistic removal, and authoritative refresh after reconnect or resolution.
3. Protected state: support-review status and disabled transfer/disband controls when no eligible R4 exists.
4. Treasury: visible balance/reserve, stock per SKU, budget history, stock history, out-of-stock explanation, weekly allowance state, and request aggregation.
5. Officer store controls: show who may restock and independent-approval state; never let clients set SKU, price, stock, budget, target buyer, or limits.
6. Purchase/restock: confirmation, receipt replay/conflict/error states, and no local balance or stock mutation before server success.
7. Disband: show stop/archive/no-payout behavior and block finalization while an incident is pending.

## 12. Simulation specification before economy lock

Before any price, limit, treasury funding rule, or stock ceiling is final, the Economy owner must run the approved production-code simulation and report at least:

- weekly inflow/outflow per active member;
- stock-out frequency and minimum-stock behavior;
- F2P versus paying share at the proposed limits;
- conservation of every approved currency/material/resource ledger;
- treasury reserve sufficiency for committed research;
- officer withholding, treasury drain, alt-account dumping, guild switching, restock-request aggregation, and disband archive behavior;
- incident false-positive/false-negative behavior across the BS-10 proposal ranges (`p 10–20%`, `m 3–5`, `1–6 h` burst window, `24 h` aggregate, `24–72 h` reinstatement).

The simulation must use the real authoritative economy/state code where available, deterministic seeds, and relationship assertions rather than invented target magnitudes. Exact trial count, seed set, active-member mix, price rows, limit rows, and acceptance bands are **UNVERIFIED / OWNER-ECONOMY DECISION**. No simulation result authorizes production values. MOS v1.2 is governing (D74).

## 13. BE-08 second-pass corrections

These corrections address section D of `handover/CC12_GUILD_LOOPHOLES_2026-10-12.md` and preserve all preceding rules.

### D1 — protected-state reviewer and finite fallback

“Support review” is not a staffed capability in the current project. The owner must choose one of these reviewer authorities before the protected state can leave design:

1. **Owner reviewer:** the owner receives the incident/protected-state record and has an owner-defined response-time SLA.
2. **Named community role:** a server-authenticated, owner-named community/moderation role reviews it; the role, access policy, and response-time SLA are owner decisions.
3. **Automatic fallback:** after a long server-UTC freeze, the system offers leadership to the longest-serving eligible `LINKED` member, subject to confirmation and the ordinary eligibility/CAS rules.

The response-time SLA, long-freeze duration, candidate tie-breaks, offer expiry, and what happens when no linked member accepts are **UNVERIFIED / OWNER DECISION**. Until chosen, the protected state remains read-only and does not silently freeze forever or auto-transfer.

### D2 — small-guild pause transitions

When fewer than two eligible officers exist, the following state transitions apply:

`PENDING_REMOVALS -> PAUSED` only when the pause request is made by an eligible R4 **and** confirmed by a second linked member who is not the pausing officer. A second linked member is confirmation authority, not an officer or ownership bypass.

If that independent confirmation is unavailable, the incident remains `PENDING_REMOVALS` through the server-owned 24-hour pending window and then auto-resolves to `RESOLVED` without applying further destructive actions. It does not transfer leadership, finalize disband, or reset the guild-owned counters. If confirmation arrives during the window, it transitions to `PAUSED`; from there it may become `REVIEWED`, `HANDED_OVER`, or `RESOLVED` under §8. The exact confirmation timeout beyond the 24-hour pending window is **UNVERIFIED**.

### D3 — complete destructive-sequence counters and UGC hooks

The guild-owned incident counters and threshold sequence include, in addition to removals:

- mass demotions and other rank-reducing officer actions;
- guild identity edits, including guild name and emblem changes;
- announcement deletion and other guild-wide announcement destructive actions.

The counters use the same roster baseline, threshold formula, burst/aggregate windows, pending crossing, CAS, audit, and transfer/disband freeze as §8. Exact event weights, batching, and configuration are **UNVERIFIED / SERVER CONFIG**.

Guild names, emblems, and announcements are user-generated content. Identity edits and announcement mutations therefore require the same server moderation boundary as chat: original text/content is shown first, translated or transformed text is supplementary, reports reference the original object/version, and block/mute/report hooks remain available where the owner-approved UGC policy requires them. A moderation or report failure must not be replaced by a client-only success state.

### D4 — store outcomes

Add these typed outcomes beside `OUT_OF_STOCK`, `BUDGET_EXHAUSTED`, and `ACCOUNT_LIMIT_REACHED`:

- `NEW_MEMBER_WAIT` — the server-owned new-member waiting rule has not elapsed;
- `CONTRIBUTION_INSUFFICIENT` — the member’s personal Contribution is insufficient, distinct from the guild treasury budget.

The waiting duration, contribution threshold, and any display copy are **UNVERIFIED / OWNER-ECONOMY DECISION**. Guild switching cannot reset a server-owned account-wide limit or bypass the wait.

### D5 — simulation acceptance relationships

The economy simulation in §12 must assert these relationships for every accepted transaction and every tested sequence, without substituting magnitude assertions:

- treasury balance never becomes negative;
- stock count never becomes negative;
- the signed ledger entries sum to zero per atomic transaction;
- no premium-value faucet is created by treasury, stock, restock, donation, or research flows;
- each donation is credited exactly once to its approved destination and is never double-credited to both treasury and research.

Failures are simulation blockers even when aggregate values look plausible. Trial counts, seeds, prices, limits, and acceptance bands remain **UNVERIFIED / OWNER-ECONOMY DECISION**; no production value is implied.
