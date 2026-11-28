# CC10 Room Dispatch Map — Beta Execution

**Routing authority:** `docs/CC8_ROOM_ROLES_AND_SHOWCASE_PLAN_2026-09-14.md`  
**Product authority:** `docs/CC10_BETA_AUTHORITY_2026-09-27.md`  
**Rule:** paste each prompt only into the named room. Do not send the full packet to every room. No room is being asked to audit or reconfirm the contract.

## Paste destinations

| Paste into this room | Work it owns | Do not send it |
|---|---|---|
| **BE / Cloud Code coding room** | CC10 server state, DTOs, UTC, receipts, CAS, settlement, anti-cheat, emergency disable | Battle code, Save schema, UI art |
| **CR / Battle coding room** | Frozen `MatchResult` attestation adapter and Battle integration | Save schema, economy values, UI direction |
| **WH / Working Hands coding room** | Tavern/map/NPC/guild/minigame/cargo client integration and tests in an isolated worktree | Server authority, Battle-owned code, Save schema |
| **MS / Economy Codex room** | Production-code simulation and economy evidence | Battle edits, server implementation |
| **GUI / UI coding room** | Presenters and DTO-driven UI integration after the approved contract | New mechanics, art direction, Save/backend |
| **UI/UX room** | Only visual assets/mockups/asset handoff for the frontier screens | Code, mechanics, economy, audit |
| **AD room** | Only visual provenance/composition/accessibility acceptance for the submitted art | Code, mechanics, backend approval |
| **VE room** | Native runtime capture after implementation build exists | Validator-only rechecks, code changes |
| **AN room** | Acceptance of the complete VE packet | Code changes, replacement evidence |
| **LK room** | Isolated integration/release gate after tests and evidence | New mechanics or design |

BS, ST and MT receive no CC10 implementation prompt: BS authority is already recorded, ST has no new copy scope, and MT is marketing-only.

## Prompt 1 — BE / Cloud Code coding room

```text
BE TASK — implement the CC10 beta authority layer

Use:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\MOS_v1.1.md

Work in an isolated coding worktree. Implement the server-authoritative CC10 foundation for all nine beta systems. Do not create an audit or ask for confirmation.

Implement:
- CC10FrontierService and server-owned CC10 state;
- DTOs for Tavern, missions, map nodes, NPC spots, guild territory, individual/guild research, individual/guild rankings, minigame, and cargo;
- GetServerUtc() returning serverUtcMs, utcDayKey and authorityGeneration;
- requestId/stateVersion/CAS handling;
- durable receipts and idempotency;
- atomic settlement and rollback-safe validation;
- shared 900 Gold UTC-day cap with Empire Expedition;
- frozen-MatchResult attestation envelope;
- offline/reconnect rejection/retry behavior;
- anti-cheat validation;
- emergency-disable generation.

Use existing currencies and existing reward contracts only. Campaign Materials source is the current production 2,300 Materials total. No new PlayerProfile fields, currencies, card types, combat rules, client-authoritative rewards, or local clock authority.

Implement all beta state transitions from the authority document, including cargo custody and permanent-progression protection. Do not defer guild, ranking, minigame or cargo systems.

Add focused contract tests for transitions, receipts, duplicate requests, two-client races, atomic rollback, cap boundaries, reconnect/offline rejection, clock rollback/advance, anti-cheat and emergency disable.

Return exact files, isolated worktree/branch, commit hash, test counts, and concrete blockers only.
```

## Prompt 2 — CR / Battle coding room

```text
CR TASK — implement the CC10 Battle attestation adapter

Use:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\BATTLE-SEED-REPLAY-SPECIFICATION-0.7.1.md

Work in an isolated Battle worktree. Do not create an audit or ask for confirmation.

Preserve MatchResult, OnMatchCompleted, replay contracts, Save files, and existing Battle mechanics. Add only the adapter needed for CC10 server verification.

Produce the deterministic attestation payload binding:
missionId, encounterId, battleAttemptId, encounterSeed, deckSnapshotHash, rulesetVersion, matchResultHash, replayTranscriptHash and outcome.

The adapter must distinguish valid victory, valid loss, invalid/tampered result, retry and duplicate submission. It must never grant rewards or mutate CC10 state locally. Client result data is advisory until BE verifies it.

Add focused tests for deterministic replay, payload binding, tampering rejection, duplicate submission, invalid outcome, reconnect retry and unchanged MatchResult behavior.

Return exact files, isolated worktree/branch, commit hash, test counts and concrete blockers only.
```

## Prompt 3 — WH / Working Hands coding room

```text
WH TASK — implement CC10 beta metagame integration

Use:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md

Work in an isolated Unity worktree. Do not create an audit or ask for confirmation.

Implement client integration for all nine CC10 systems against BE DTOs. Keep client code presentation/input only; never make the client authoritative for time, ownership, rewards, rankings, guild state, cargo, or settlement.

Implement:
- card-level Training presentation using existing CardProgressionRecord;
- Tavern 1–10 and mission assignment;
- world-map region/node discovery;
- NPC Patrol, Relic Rescue and Vein Convoy spots;
- guild territory and research projections;
- individual/guild ranking projections;
- optional minigame session/result presentation;
- cargo custody, delivery, interception, expiry and reconnect states.

Use the locked rows: Tavern total 5,400 Gold + 5,400 Materials over 26h45m; Patrol 10 Stamina/30m/300 Gold + 200 Materials/3/day/8h; Rescue 10/60m/300 + 200/2/day/12h; Convoy 10/120m/300 + 200/1/day/24h. Share the 900 Gold UTC-day cap. No new Save fields, currencies, card types, combat rules or local completion paths.

Add focused EditMode/PlayMode tests for DTO rendering, transitions, disabled/error states, duplicate response, reconnect, offline read-only behavior and no local reward mutation. Do not enable production rewards without BE authority.

Return exact files, isolated worktree/branch, commit hash, test counts and concrete blockers only.
```

## Prompt 4 — MS / Economy Codex room

```text
MS TASK — run the CC10 beta economy simulation

Use:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\MOS_v1.1.md

Run production-code simulations only. Do not create a design audit, propose new values, or edit Battle/backend/UI files.

Simulate the locked Tavern and mission rows, the current Campaign Materials faucet of 2,300, and the shared 900 Gold UTC-day cap across CC10 and Empire Expedition.

Cover:
- new, regular and high-retention pacing;
- Gold/Materials affordability;
- Tavern upgrade costs and duration;
- mission cost/reward faucet-sink balance;
- duplicate claims and two-client races where covered;
- restart/reconnect and offline completion rejection;
- UTC reset, clock rollback and clock advance;
- bot/farm loops;
- economy-neutral 0/0 rows for guild/research/ranking/minigame/cargo when no existing reward contract is bound.

Return exact production test classes/counts, parameters, results per row, failures/skips/error-CS count, simulation report path, and only concrete balance or contract failures. Do not approve runtime implementation; provide evidence for BE/WH integration.
```

## Prompt 5 — GUI / UI coding room

```text
GUI TASK — integrate CC10 beta presenters from approved DTOs

Use:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md

Work in an isolated UI worktree after the DTOs exist. Do not create an audit or invent visual direction.

Implement presenters for Tavern, missions, map nodes, NPC spots, guild territory/research, rankings, minigame and cargo using server response states only.

Show truthful loading, empty, error, disabled, reconnect, conflict, already-claimed and expired states. Never show locally completed rewards or client-derived server time. Preserve existing navigation, Save, Battle and PlayerProfile contracts.

Use the UIUX handoff only for layout constraints and approved asset paths. Do not create or bind new art from prose. Add focused presenter/input tests and report exact files, commit hash and results.
```

## Prompt 6 — UI/UX room

```text
UI/UX TASK — produce the CC10 beta visual handoff only

Use the mechanics authority at:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md

Create actual visual artifacts only for Tavern, map/NPC spots, guild territory/research, rankings, minigame and cargo states. Do not invent mechanics, costs, rewards, currencies, timers, ownership, PvP rules or copy.

Use landscape 1920x1080, safe-area and hit-target rules from:
C:\Users\zihan\Documents\Codex\CC10_Frontier_Systems_Visual_Studies_2026-09-27\CC10_FRONTIER_SYSTEMS_VISUAL_STUDIES_HANDOFF.md

Deliver PNG/mockups plus a manifest with dimensions, hashes, asset paths, normal/reduced-motion treatment and state coverage. Mark only genuinely art-specific items as candidate/needs AD review. Do not implement Unity code or package assets.
```

## Prompt 7 — AD room

```text
AD TASK — clear the CC10 visual package only

Review the submitted CC10 visual artifacts against:
C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\CC10_BETA_AUTHORITY_2026-09-27.md
C:\Users\zihan\Documents\Codex\CC10_Frontier_Systems_Visual_Studies_2026-09-27\CC10_FRONTIER_SYSTEMS_VISUAL_STUDIES_HANDOFF.md

Do not reopen mechanics, economy, persistence, guild, ranking, minigame or cargo rules. Review only provenance, composition, readability, safe area, reduced motion, asset path and visual differentiation. Return the exact accepted/rejected asset paths and concrete visual defects. No code changes.
```

## Prompt 8 — VE / native evidence room

```text
VE TASK — capture CC10 beta runtime evidence after implementation

Use the approved CC10 beta authority and the exact integrated build supplied by LK. Do not create a validator-only audit and do not capture from a dirty checkout.

Verify the supplied build identity, then capture the complete playable route at the required native profile: Home → Tavern → map/NPC mission → Battle → result/journal/claim → guild territory/research → rankings → minigame → cargo terminal states.

Produce PNG plus JSON sidecar for every required state, with exact route label, commit/build identity, UTC timestamp, dimensions and independent PNG SHA-256. Visually inspect every capture. Report only concrete runtime failures or missing evidence.
```

## Prompt 9 — AN / acceptance room

```text
AN TASK — accept the complete CC10 beta evidence packet

Use the CC10 beta authority and the complete VE packet. Do not accept from code inspection, mockups, screenshots without provenance, or EditMode results alone.

Accept only when the packet contains real evidence for all nine systems, authority-bound settlement, offline/reconnect behavior, duplicate/race handling, emergency disable, MOS/Save compatibility, and the required normal/reduced-motion visual states.

Return ACCEPTED or BLOCKED with exact missing artifact, file, test or runtime failure. Do not reopen settled product rules.
```

## Prompt 10 — LK / release integration room

```text
LK TASK — integrate the CC10 beta implementation only after BE/CR/WH/MS/AN evidence exists

Use the CC10 beta authority and the exact completed room reports. Work in an isolated release worktree. Do not modify rc31 or any frozen release candidate without the established owner gate.

Integrate only the listed commits after checking parent lineage, tracked dirt, tests, simulation report, MOS/Save record and VE/AN evidence. Run the release gate, record build identity and hashes, and report exact integrated HEAD, test totals, skipped/failed counts, error-CS count, and any release blocker.

Do not change mechanics, art, Save schema or contracts during release integration.
```

## Current execution overlay — 2026-09-27

This section supersedes stale prompt status above; the prompts remain the ownership
and scope reference, while these records identify the current implementation state.

### Completed handoffs

- **BS:** superseding mechanics packet is authoritative:
  `CC10_BETA_MECHANICS_PACKET_SUPERSEDING_BE_b49d1bd6_2026-09-27.md`.
- **BE:** `5ca919f6` reconciles NPC pools, per-band interception, research,
  minigame states and client read DTOs; `253834ab` adds the approved NPC pool
  binding, research cancellation/refund, minigame naming and related contract tests.
- **MS:** `aee37ca5` validates the reconciled `5ca919f6` catalog. A final rerun is
  still required after `253834ab` because that commit changes NPC binding,
  Tavern-slot exposure and season/cancellation behavior.
- **WH:** `0e91c40c` consumes `5ca919f6` and passes 59 EditMode / 10 PlayMode;
  it must be updated against `253834ab` before GUI integration.
- **UI/UX:** the World Map two-scale handoff and CC10 state mockup package are
  complete; no Unity registration is implied.
- **CR:** Battle music coordination is covered by `013594b5`; the pure
  attestation core is `a23c8bce`, but production replay execution remains a BE /
  Platform dependency.

### Audio ownership overlay

- **CR owns:** the existing Battle music source and Battle lifecycle. It must not
  be duplicated by a second runtime owner.
- **GUI owns:** the future shared BGM owner, Settings BGM/mute binding and
  non-Battle screen transitions. Only `Audio/Music/Battle_Theme.wav` is currently
  approved; no new music asset is authorized by this record.
- A complete BGM implementation must prove one active source, no Battle/Home
  leak, Settings volume/mute persistence and Startup/Home/Tavern/World Map/Story
  transition behavior before it is considered beta-complete.

### Productive next assignments

- **WH:** update the client from `5ca919f6` to `253834ab`, including NPC pool
  binding, Tavern active-slot rows, research cancellation/refund and current
  minigame/catalog DTOs.
- **MS:** rerun the full mechanics simulation after the `253834ab` update,
  including the corrected cargo band, Tavern slots and UTC season timing.
- **CR/BE:** finish the executable server-side Battle replay verifier; the pure
  verifier alone is not production attestation.
- **GUI:** integrate only after the WH `253834ab` handoff, and implement the
  shared BGM owner without duplicating CR's Battle AudioSource.

No new room, branch or worktree is authorized by this overlay. VE, AN and LK
remain downstream evidence/release gates and must not start from unintegrated
room branches.
