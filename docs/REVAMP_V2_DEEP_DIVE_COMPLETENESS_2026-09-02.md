# Revamp V2 deep-dive completeness audit — 2026-09-02

Status: **AUDIT COMPLETE — implementation gaps remain**

This is a read-only audit of the current project checkout, the current in-project approval
registry, the execution lock, the CC6 output tree, runtime presenter bindings, and available UI
tests. It does not grant approval, bind art, or generate new assets.

## Authority and inventory facts

- The governing project record is `docs/REVAMP_V2_APPROVAL_REGISTRY.md`.
- `docs/REVAMP_V2_EXECUTION_LOCK_2026-09-02.md` is active, but its four-item approved-runtime
  table is behind the registry's later approved list and must be reconciled.
- The CC6 output tree contains 218 files, including 186 PNGs. Those files include state boards,
  crops, rejected history, conditional references, and production candidates; the count is not a
  count of implementation-ready screens.
- The current checkout contains 23 UI presenter classes and many existing V1 assets. Existing
  files are not proof that the Revamp V2 replacement is bound.

## Approved assets found but not yet proven bound in the current checkout

| Surface | Approved/package evidence | Current checkout finding | Required next action |
|---|---|---|---|
| Startup / first login | `RevampV2Approved/Startup/startup_first_login_v1.png`; registry source `01_home_first_login.png` | `StartupSoftLandingPresenter.cs` still loads `UI/RevampV2Approved/Home/home_v2` | VS must bind the exact Startup asset and add focused tests |
| Collection | `RevampV2Approved/Collection/collection_v2.png` | `CollectionPresenter.cs` builds a flat procedural background; no Revamp V2 asset load found | MS binds exact approved asset, then tests/capture |
| Bazaar | `RevampV2Approved/Bazaar/bazaar_v2.png` | `BazaarPresenter.cs` still routes through `BazaarUiLibrary` → `UI/BazaarV1/` | MS updates the owned binding after confirming exact registry path |
| Battle Pass | `RevampV2Approved/BattlePass/battle_pass_v2.png` | `BattlePassPresenter.cs` still routes through `UI/BattlePassV1/` | MS updates the owned binding after confirming exact registry path |
| Battle Result | `RevampV2Approved/BattleResult/battle_result_v2.png` | Result overlay is procedural in `GameBootstrap.cs`; no approved V2 result load found | CR/VS verify ownership and bind only the separate approved result surface |
| Tutorial / Story overlay | `RevampV2Approved/TutorialStoryOverlay/tutorial_story_overlay_v2.png` | Tutorial overlays are procedural/data-driven in `GameBootstrap.cs`; no V2 overlay load found | VS/ST define the safe binding seam without changing tutorial mechanics |

Already directly bound in this checkout: Home `home_v2`, Empire `empire_v2`, and Solo Circuit's
approved backdrop. Friends is **not** yet v3-bound in this checkout: `FriendsUiLibrary.cs` still
declares the older `friends_screen_shell_v2_1920x1080_rgba`; the v3 binding exists on a separate
queued branch and must be verified on the release lane.

## Conditional, rejected, superseded, or missing surfaces

These are not implementation-ready without a new exact approval or a non-art owner decision:

- Battle combat art and `Battle_Art_UIUX003`: rejected/conditional; no combat scene may be bound.
- Social art: rejected for the eight-contact-point violation.
- Shop art: rejected; a new owner-approved replacement is required.
- Settings art: rejected.
- Guild, Memory Expedition, Campaign, Mail, and Group F art: rejected, conditional, or
  source-blocked according to the registry; do not promote their state boards.
- Avatar/profile states, Requests/Friends state board, and Empire building-detail roster: remain
  conditional or owner-review items.
- LoadingSigilV1: missing/unclassified; do not bind or generate until separately approved.
- PackOpenOverlay: entry-point decision remains open.

## Runtime surfaces that still need an approved replacement or explicit “keep procedural” decision

Static inspection found presenter surfaces for Avatar, Campaign Map, Empire Building Detail,
Empire Expedition, Chat/Social, Guild Hall, Guild Expedition, Mail, Memory Expedition, Pack Open,
Permit, Settings, Shop, Spell Loadout, Tactical Puzzle, and VIP. Their existence is not a gap by
itself; the gap is that the current registry does not provide an approved Revamp V2 replacement
for many of them, while several already have older V1 art. Each must be classified as one of:

1. bind an exact approved asset;
2. keep the procedural/runtime shell intentionally and document that decision;
3. request new art after a complete existing-art search; or
4. defer/reject the surface for this slice.

No blanket replacement is safe until this classification is recorded per surface.

## Verification gaps

- No valid native rc10 VE evidence has been accepted yet.
- Existing 1707x1067 and stale/duplicate captures remain invalid.
- The current execution lock's approved-art table must be reconciled with the later registry entries
  for Startup, Collection, Bazaar, Battle Pass, Battle Result, and Tutorial/Story.
- Runtime binding tests exist for several surfaces, but static presence of a PNG does not prove the
  presenter loads it. Each new binding needs focused tests plus native VE capture and AN review.
- The current checkout contains substantial peer/untracked noise; no mass staging or cleanup was
  performed during this audit.

## Fastest compliant implementation order

1. VS: correct Startup exact-path binding; verify Empire/Solo; prepare capture metadata.
2. MS: bind Collection, Bazaar, and Battle Pass exact approved assets; add focused tests.
3. CR/VS/ST: bind or explicitly classify Battle Result and Tutorial/Story without changing combat
   mechanics or Save contracts.
4. FR/LK: verify Friends v3 on the current release candidate.
5. VE/AN: capture and validate the changed approved screens against the current frozen candidate.
6. UIUX: produce the next batch only from genuine missing surfaces after this classification.

## Bottom line

There are no grounds to claim the Revamp V2 replacement is complete. The approved art package is
substantially present, but at least six approved assets are not proven bound in the current
checkout, Friends v3 is not bound in the current checkout, and multiple remaining presenters lack
an approved replacement or an explicit procedural-retention decision. Battle combat art remains
blocked by the owner's rejection and cannot be unblocked by BS/UIUX inference.
