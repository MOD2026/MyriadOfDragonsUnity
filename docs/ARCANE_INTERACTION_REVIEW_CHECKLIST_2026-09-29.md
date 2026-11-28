# Arcane Interaction Review Checklist — 2026-09-29

**Status:** Checklist only. No Home integration, no new Home layout, no code change in this doc.
**Authority:** `docs/ARCANE_UI_INTERFACE_LOCK_2026-09-28.md` (interface contract), `docs/LOCKED_DECISIONS_REGISTER.md`
(standing orders/pending dispatch — read both tables there before acting on this checklist).

## Why this exists

- Home commit `a28abeed` is **not integrated** and **not reviewed here**. It stays out until MS approves it
  visually. No Home layout work is dispatched under this checklist.
- Deck Builder still needs a built-player capture (real device/window build, not an EditMode/PlayMode
  screenshot) before the tile-geometry patch (`handover/gui_patches/metagame_deckbuilder_arcane_tile_geometry_on_fr_303c77cd.patch`,
  sha256 `c459386651b11a9e7b05b3f37edbb50d18994a2e7ae6077090e614f780d55ef9`) is treated as production-verified.
- The Arcane interaction lock and the current Frontier work (`ExplicitlyUnowned` neutral/inert, the beacon
  hit-region fix, `Cc10ArcaneInteractionLanguageTests`) stay as committed — this checklist does not ask
  anyone to touch them.

This is a **review instrument**: five yes/no gates, each pointing at the real proof already in the repo
(a test, a file, a capture) rather than a subjective look. Use it to review a screen/build; do not use it
to justify a new mockup or layout change.

## How to use it

For each item: name the actual evidence (test name + result, file + line, or capture filename) — not "looks
right." A gate with no evidence is a fail, not a pass-by-default. Record the verdict per screen reviewed
(World Map, Empire, Tavern/Missions/Cargo/Research/Guild Territory scenes, Deck Builder, Collection,
Training, Evolution) — a pass on one screen never implies a pass on another.

---

## 1. No dashboard-style boxes

- [ ] No screen is a stack of framed rectangular cards, menu rows, or a flat background with buttons
      laid over it (Arcane lock §2 Forbidden).
- [ ] No `Outline` component on a card tile, prompt, or scene object beyond the one approved frame/scrim
      family (see `Cc10ArcaneInteractionLanguageTests.TheWorldIsTheSurface_MinimalHud_NothingFramedUntilSelected`
      and `EverySceneKeepsTheSameLanguage_NoRowShell_NoPanels_NoInventedMechanics` for the pattern to repeat
      against the reviewed build).
- [ ] Card tiles across Deck Builder/Collection/Training/Evolution use ONE frame family, no mixed legacy
      borders (`CardTileFamily`/`CardTileCollectionScreensCapturePlayModeTests`, `DeckBuilderTileGeometryPlayModeTests`
      pattern: no second border, no plate shadow, single `card_tile_frame_v1`).
- [ ] The row-list (`Scroll`) is confirmed inactive/hidden as the real interface, not merely present
      underneath (`p.Root.Find("Scroll").gameObject.activeSelf` must be false on every world-first screen).

## 2. World-first interaction

- [ ] Screen opens INTO the world/location, not into a title bar + tab strip + menu (no `Title`, no
      `Tab_*` children — see `OpensIntoTheWorld_NoTabBarTitleBarOrFramedPanels`).
- [ ] Real pan/drag and zoom/wheel input works and stays clamped to the approved bounds (not a static
      background image with buttons over it — Arcane lock §3, Frontier World Map section).
  - [ ] `RealDrag_PansTheMap_InTheDragDirection_ClampedToTheRealm` and
        `RealWheelZoom_StaysInTheApprovedRange_AndDoubleTapTogglesScale` pass against the build under
        review, or the equivalent for a non-Frontier world screen.
- [ ] Nodes/districts/hotspots/buildings/beacons are selectable objects in the space, not rows in a list.
- [ ] Persistent HUD is small and peripheral: count active always-visible Buttons on the canvas root; more
      than ~2 is a fail (`TheWorldIsTheSurface_MinimalHud_NothingFramedUntilSelected`).

## 3. Frameless contextual prompts

- [ ] No detail/action panel is visible before something is selected
      (`PromptVisibleForTests` false on open).
- [ ] The prompt that appears after selection carries no `Outline`, and its background is at most a light
      scrim (color alpha < 0.5 on any sprite-backed chrome image), never an opaque bordered plate.
- [ ] The prompt shows only the ONE currently-allowed server-backed action — verify against the real
      authoritative state (offline/stale/locked/ineligible/full-cap states read from the real snapshot,
      never invented locally — Arcane lock §4 step 4).
- [ ] Prompt text (`Text` components) never has `raycastTarget = true` — text is not itself a hidden button.

## 4. Correct raycast ownership

- [ ] Decorative art (beacons, gems, pulses, rings, terrain, backdrop layers) is never a raycast target.
      Pattern: every `Graphic.raycastTarget == true` on the canvas resolves to either (a) a `Button`'s own
      `targetGraphic`, or (b) the map's `Cc10WorldMapInputSurface` — nothing else
      (`Raycast_DecorativeArtNeverTakesAPress_EveryControlKeeps56` is the reusable pattern; re-run its
      offender-scan against the reviewed screen).
- [ ] Every active, interactable control keeps a real ≥56×56 hit region after layout — not just a nominal
      size in source (`AssertEveryControlKeeps56` pattern; check `rect.width`/`rect.height` post-layout, not
      `sizeDelta` alone, since a `GridLayoutGroup`/anchor stretch can silently shrink or grow the rendered
      rect).
- [ ] An inert/neutral object (e.g. `ExplicitlyUnowned` districts, a locked node, a disabled action) has
      `raycastTarget = false` and `Button.interactable = false` — not just a disabled-looking color with a
      live hit box underneath (`NoOwnerOrUnknownDistrict_StaysNeutral_AndInert_...` is the reference case).
- [ ] Reduced Motion changes motion only — the same raycast ownership and the same 56×56 hit regions hold
      with `MotionPolicy.ReduceMotion = true` (`ReducedMotion_ChangesMotionOnly_LayoutPromptAndOutcomeAreIdentical`).

## 5. No wells, base placement, or identity labels

- [ ] No text anywhere on the reviewed screen contains: "well", "base placement"/"place base",
      "relocat(e/ion)", "teleport", "pseudonym", "global occupancy", "occupied by" — scan every visible
      `Text.text` (`Forbidden` word list in `Cc10ArcaneInteractionLanguageTests`/`AssertNoInventedMechanics`
      is the reusable scan; extend the word list per-screen only if a new invented term appears, never
      narrow it to make a fail pass).
- [ ] No GameObject name matches `well*`/`*well_*`/`*baseplace*`/`*relocat*`.
- [ ] `ExpandNode` remains the only territory-mutating action reachable from the UI — no relocation,
      teleport, or player-placeable base control anywhere in the flow.
- [ ] No raw guild pseudonym or other identity field is rendered; only the approved presentation tokens
      (`GC01`..`GC12`) and copy the shared view-model already produces.
- [ ] Occupancy/ownership state shown always traces to the real server snapshot
      (`Cc10FrontierClient.WorldMap`/`Snapshot`) — never a locally invented flag.

---

## Verdict table (fill in per review)

| Screen | Gate 1 | Gate 2 | Gate 3 | Gate 4 | Gate 5 | Evidence refs |
|---|---|---|---|---|---|---|
| World Map | | | | | | |
| Empire | | | | | | |
| Tavern/Missions/Cargo/Research/Guild Territory | | | | | | |
| Deck Builder | | | | | | |
| Collection | | | | | | |
| Training | | | | | | |
| Evolution | | | | | | |

A screen is APPROVED only when every gate in its row is checked with a named test result, file, or capture
— not a general impression. An unchecked gate blocks that screen regardless of how the others read.

---

*Prepared per owner instruction 2026-09-29: do not integrate the rejected Home build, do not make new Home
layout changes, keep the Arcane lock and current Frontier work intact, wait for MS approval of Home
`a28abeed` and the Deck Builder built-player capture before further action.*
