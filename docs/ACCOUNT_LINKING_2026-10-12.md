# Account linking and guest-to-linked flow

Status: design only. No provider account, endpoint, code, Save migration, deployment, or purchase is introduced here.

Authority: D73 in `handover/CC12_DECISIONS_CLEARED_2026-10-07.md`, the existing deletion design in `docs/ACCOUNT_DELETION_AND_DATA_2026-10-12.md`, and the installed Authentication package `com.unity.services.authentication` `3.7.3` in `Packages/manifest.json`. Any item marked **UNVERIFIED** or **OWNER DECISION** must be confirmed before implementation.

## 1. Player states and feature gates

| State | Meaning | Allowed scope |
|---|---|---|
| `GUEST` | Anonymous Unity Authentication identity; progress is device-bound until linked. | First-run tutorial and offline Chapter 1 only. No online/account-bound feature. |
| `LINKED` | An authenticated Unity player with at least one approved external identity or Unity Player Account identity. | Guild and guild creation, Chat/DMs, Friends, Bazaar, Frontier, Cloud Save, event rewards, and Gem purchases, subject to each feature’s own server authority. |

The linked requirement is server-enforced, not a client toggle. The server binds the caller from the authenticated execution context and ignores client-supplied account/player IDs. A guest attempting a gated feature receives an explicit authentication/link-required state and no optimistic mutation. Exact wire error names are **PROPOSED / OWNER DECISION**.

## 2. Sign-in and linking options

D73 proposes Google on Android, Apple on iOS, and email through Unity Player Accounts. This is a product flow, not proof that all providers are configured.

Unity’s current documentation says Unity Authentication supports anonymous and external identities, and that an anonymous player can later link an external identity. It also says external identity linking is one-to-one per provider identity and that Unity Player Accounts is integrated with Authentication, offering email/password and Google/Apple social sign-in through a browser flow:

- [Unity Authentication approaches](https://docs.unity.com/en-us/authentication/approaches-to-authentication)
- [Unity Player Accounts](https://docs.unity.com/en-us/authentication/unity-player-accounts)
- [Manage linked external identities](https://docs.unity.com/en-us/authentication/identity-management)

The installed package version is `3.7.3`. Exact C# method names, package namespaces, provider configuration, callback lifecycle, token handling, and platform setup must be checked against that installed SDK and Dashboard configuration; method names in current Unity documentation can differ between SDK versions and are **UNVERIFIED** here. The design must not hardcode a method name until that check is complete.

Proposed platform presentation:

- Android: Google sign-in through the owner-approved Unity Authentication/Player Accounts configuration.
- iOS: Apple sign-in through the owner-approved Unity Authentication/Player Accounts configuration.
- Any platform: email through Unity Player Accounts if the owner enables it.

Whether direct Google/Apple Unity Authentication providers or Unity Player Accounts is the primary route is **OWNER DECISION**. The selected provider must be configured in the correct UGS environment before the client presents it as available.

## 3. First-run flow and merge boundary

1. Start as `GUEST` for the permitted tutorial/offline Chapter 1 scope.
2. After the tutorial win and before the first cloud feature, show the link prompt.
3. The player chooses an enabled provider and completes the provider flow.
4. The server/Authentication SDK attempts to attach the external identity to the current anonymous player.
5. On success, perform the approved one-time merge, persist the linked state, and only then unlock gated features.
6. On cancellation, timeout, offline, or unavailable provider, remain `GUEST`; do not claim `LINKED`.

### EntityExists / identity already linked

Unity’s identity-management guidance says a linking operation fails when the external identity is already linked to another player and recommends offering: keep the current account, switch/sign in to the existing account, or cancel. The documented force-link option can remove the initial link and make the original account unrecoverable, so this design does not expose force-link by default.

The player-facing choices are:

- **Sign in to existing account:** authenticate the existing linked account and load its authoritative state.
- **Keep current guest:** cancel and remain on the anonymous account.
- **Support/recovery path:** if the player cannot identify or access the existing account, use the owner-approved recovery path; never ask for passwords or accept a client assertion of ownership.

The exact SDK exception/type and wire mapping for `EntityExists` are **UNVERIFIED** against package 3.7.3.

### One-time merge

Merge is a server-owned, idempotent operation with a durable merge receipt and a one-time confirmation. It must not silently overwrite the existing linked account or create duplicate rewards/claims.

The merge policy must be approved before implementation. The safe contract boundary is:

- identity: the linked account remains authoritative;
- purchases and verified purchase receipts: never lose or duplicate; reconcile by durable receipt identity;
- claims, rewards, currencies, stamina, event keys, and other consumable grants: union only through server idempotency/receipt rules; conflicting grants are held for reconciliation, never duplicated;
- progression, collection, decks, settings, quests, and other profile fields: per-field winner rules are **OWNER DECISION**, not inferred here;
- conflicting values: return a review/conflict state rather than silently choosing a side;
- merge replay: the same request returns the original merge receipt; a different payload for the same request conflicts;
- failure: no `LINKED` success is reported until the durable merge state is committed or a resumable authoritative state is returned.

This merge necessarily touches the frozen save boundary: `Assets/Scripts/Save/PlayerProfile.cs`, `SaveSystem.cs`, `SaveMigration.cs`, `Assets/Scripts/Data/SaveManager.cs`, and the related frozen tests. The document proposes **no edits** to those files. The owner must coordinate Battle and Metagame seats before any merge implementation because Save and PlayerProfile are frozen and the battle→metagame contract must remain intact.

## 4. Log Out and switch account

`Log Out` must be account-safe only after the player is linked. It signs out the current session, clears only session-scoped local authentication state, and returns to the account entry screen. It must not silently delete server data or claim that local guest data was merged.

Switch account requires an explicit confirmation, completes or abandons any pending merge according to its authoritative state, signs out, then signs in to the selected account and reloads server-owned state. The client must not display old account data while the new account is loading. Offline sign-out/switch behavior, local cache clearing, and whether an unlinked guest can be discarded are **OWNER DECISION**; no destructive offline action is implied.

## 5. Account deletion and Guild safeguards

The deletion design in `docs/ACCOUNT_DELETION_AND_DATA_2026-10-12.md` remains the controlling deletion boundary: Settings → Account → Delete Account, explicit confirmation, server-owned deletion, resumable status, no client-only success, and a web/support path where required. Apple and Google requirements below mean account creation must be paired with an in-app deletion path; exact retained records remain owner/legal decisions.

Deletion must unlink external identities, invalidate sessions, and invoke the approved deletion workflow for player-scoped and feature-owned data. Guild ownership and audit behavior must follow the Guild contract: R4/R5 and guild creation require `LINKED`; deletion of an R5 triggers the server-owned succession/protected-state flow, with no client-side transfer. The successor must be a linked account. Audit rows use pseudonymous references so deletion can remove the identity mapping without rewriting the integrity record; legal review remains required.

## 6. Store and policy mapping

Official references reviewed for this design:

- [Apple App Review Guideline 4.8 — Login Services](https://developer.apple.com/app-store/review/guidelines/#guideline-4.8-login-services)
- [Apple account deletion guidance](https://developer.apple.com/help/app-review/guideline-reference/5-1-1-account-deletion/)
- [Google Play account deletion requirements](https://support.google.com/googleplay/android-developer/answer/13327111)
- [Google Play Data safety section](https://support.google.com/googleplay/answer/11416267)

Apple Guideline 4.8 requires an equivalent privacy-preserving login when a third-party/social login is used for the primary account, subject to the current guideline wording and its exceptions. The owner must confirm the final provider combination and Apple review interpretation. Apple’s current account-deletion guidance requires an in-app initiation path for apps supporting account creation; if Sign in with Apple is used, token revocation/server notification handling must be reviewed.

Google Play requires an in-app account-deletion path and an external web resource for apps that allow account creation, with Data safety disclosures covering the actual data practices. The exact current Play form classifications, SDK declarations, regional treatment, retention answers, and privacy-policy wording remain **OWNER/LEGAL TO VERIFY**.

## 7. Client and backend work list

### MS

1. Add a first-run sign-in/link screen and a post-tutorial/first-cloud-feature link prompt.
2. Show only provider options configured for the current platform/environment; do not hardcode availability.
3. Add clear guest-gated prompts for Guild, Chat/DMs, Friends, Bazaar, Frontier, cloud save, event rewards, and Gem purchases.
4. Implement EntityExists choices: sign in to existing account, keep guest, or recovery/support; never force-link silently.
5. Show merge confirmation, progress, conflict, offline, retry, and receipt-replay states without local success mutation.
6. Add Settings → Account → Log Out, Switch Account, and Delete Account entry points using owner/legal-approved copy.
7. On reconnect or account switch, reload authoritative state and prevent cross-account cache display.

### BE / Platform

1. Confirm the provider path and configure it in each approved UGS environment.
2. Bind all authority to the authenticated player identity; never trust account IDs in requests.
3. Implement the one-time merge ledger/receipt and the approved per-field merge policy only after Save-seat coordination.
4. Provide typed `GUEST`, `LINK_REQUIRED`, `ENTITY_ALREADY_LINKED`, `MERGE_CONFLICT`, `MERGE_IN_PROGRESS`, `AUTHENTICATION_REQUIRED`, `OFFLINE`, `STORAGE_UNAVAILABLE`, and `DISABLED` outcomes; final wire names are **PROPOSED / OWNER DECISION**.
5. Add account deletion hooks for Authentication, Cloud Save, Guild, Chat, Friends, Mail, Frontier, purchases/receipts, telemetry, and pseudonymous audit mappings where each authority owns them.
6. Publish provider configuration, token expiry/revocation behavior, monitoring, recovery, and privacy/deletion evidence before enabling gated features.

## 8. Abuse, recovery, and open decisions

- Lost phone/device: recovery must use the linked provider’s approved recovery process or owner support verification; device possession alone is not proof of account ownership.
- Shared device: every account switch requires explicit sign-out and authoritative reload; cached data must be isolated per account.
- Children: age gating, parental consent, provider eligibility, and child-account restrictions are a separate **OWNER/LEGAL DECISION**. No age threshold or consent flow is invented.
- Multiple accounts per device: allowed only if the selected provider identities are distinct and the server recognizes them; linking one external identity to multiple players is rejected.
- Account recovery, provider unlinking, merge conflicts, chargeback/purchase history, abuse holds, and support response times are **UNVERIFIED / OWNER DECISION**.

No provider account is purchased, no Unity Dashboard provider is changed, and no production or staging mutation is enabled by this design.
