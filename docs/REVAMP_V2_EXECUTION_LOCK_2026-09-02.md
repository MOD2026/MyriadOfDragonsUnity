# Revamp V2 execution lock — 2026-09-02

Status: ACTIVE — owner execution rule

## Purpose

This document prevents the 70+ UI inventory from being mistaken for 70+ approved runtime
replacement packages. It is the execution gate for Revamp V2 work until the release candidate has
valid visual evidence.

## Governing order

1. Running code and tests define what is currently live.
2. `docs/MOS_v1.1.md` and `docs/AI_CONTRIBUTING.md` define engineering and ownership boundaries.
3. `docs/REVAMP_V2_APPROVAL_REGISTRY.md` is the approval authority for artwork.
4. `docs/UI_VERIFICATION_GATE_v1.md` is the mandatory visual evidence gate.
5. Handoffs and implementation indexes are execution aids; they cannot grant approval or override
   a rejection.

Any contradiction must be recorded and assigned to the document owner. No room may silently pick
the convenient interpretation.

## Current production-approved art

Only these four entries are eligible for runtime binding, subject to the visual evidence gate:

| Surface | Approved runtime/source | Current implementation state |
|---|---|---|
| Home | `UI/RevampV2Approved/Home/home_v2` / `02_home.png` | bound/queued through Home work |
| Empire | `UI/RevampV2Approved/Empire/empire_v2` / `empire_revamp_v2_conditional.png` | bound/queued through Empire work |
| Friends | `friends_roster_aligned_to_chat_v1_native_1920x1080_logo_removed_v3.png` | binding commit `942cf371` queued, not in rc9 |
| Solo Circuit | `UI/SoloCircuitV1/solo_circuit_backdrop_landscape_v1` | binding/capture remains to be verified |

The 70+ screen inventory is not an approval list. Every other surface remains conditional,
reference-only, rejected, superseded, or missing until the registry records a dated owner approval
for that exact asset.

## Rejected and forbidden art

Do not bind or use as production references:

- `chat_thread_states_reference_v1.png` — rejected as too messy/web-like.
- `friends_state_empty_v2.png` — rejected because the lock treatment misrepresents empty Friends.
- `home_revamp_v2_conditional.png` — rejected; `02_home.png` is canonical Home art.
- `Social_RevampV2_012/*` — rejected for exceeding the eight-contact-point mobile limit.
- superseded/logo-bearing Friends visuals.

## Evidence gate

No UI change may be called complete without relevant EditMode tests, native capture, geometry/input
assertions, before/after contact-sheet comparison, and individual human inspection. VE evidence
must identify the exact candidate using `Runtime.dll`, never the launcher `.exe` hash.

The rc9 candidate is:

- HEAD `b040700725846583c6ab5a60965afafd4bfdcc39`
- Runtime.dll SHA-256 `4ea9d107b58cf87419b4c398a4d711b2f2500eace2d2a3fa51c75cfcee1abfb5`
- tag `lk/FROZEN-capture-candidate-rc9`

The existing VE Startup frame is not accepted: although its sidecar provenance is correct, its
pixels are byte-identical to stale r014 evidence and its dimensions are `1707x1067`, not the
required native `1920x1080`. VE must recapture fresh pixels before AN validation.

## Integration order

1. VE captures and AN validates rc9 without treating the expected old Friends logo as a defect.
2. LK integrates approved queued UI commits, including `942cf371` and the verified Home/Empire work.
3. LK produces a new final candidate.
4. VE recaptures changed screens, especially Friends, against that final candidate.
5. AN validates the final evidence; only then is the slice release-ready.

## Room boundaries

- UI/UX: approval registry, existing-art audit, and alignment documentation; no invented art.
- MS: Home/Campaign/Shop/DeckBuilder implementation; no Save-schema changes.
- VS: Startup/Empire/Solo Circuit implementation within its assigned files; no Metagame-owned files.
- FR: Friends presenter seam and binding; no Chat/Save/Cloud Code changes.
- WH: existing-art search and packaging only after approval.
- VE: capture/evidence tooling and native capture; no production presenter edits.
- AN: provenance and visual-evidence validation.
- LK: release-lane integration and candidate freeze.

## Explicit no-conflict rule

No room may:

- bind conditional or rejected art;
- generate replacement art before a complete existing-art search;
- claim a test-only result is visual approval;
- integrate into LK's frozen candidate;
- change a file owned by another room;
- reopen a completed task merely because the inventory still contains unimplemented screens.

Until VE and AN clear the candidate, work may proceed only in isolated branches, documentation,
tests, packaging audits, and independent backend validation.

## Continuous room dispatch rule

When a room reports **free** or **idle**, Command Centre must immediately issue the next scoped
task from the queue; an idle room is not treated as a reason to pause the project. Prompts must
name the exact owner, files or documents in scope, required evidence, and the current blocker.

Rooms must continue with parallel safe work while another room is blocked. A blocked room receives
the next actionable subtask or a precise evidence request, not a duplicate audit. No room may
cross an ownership boundary, bind conditional/rejected art, or integrate into LK while the VE/AN
gate is open. If no safe task remains, the room must report **NO ACTIONABLE TASK** and name the
exact missing prerequisite.

For every dispatch, the room must return:

- `STATUS: COMPLETE`, `BLOCKED`, or `NO ACTIONABLE TASK`;
- exact files changed (or `none`);
- tests/evidence actually produced;
- commit/hash if applicable;
- the next owner and prerequisite.
