# Arcane UI Interface Lock — MOD

**Status:** AUTHORITATIVE INTERFACE CONTRACT — implementation gate  
**Date:** 2026-09-28  
**Owner:** Game Director / System Architect  
**Reference tutorial:** [Doomsday: Last Survivors — Complete guide](https://www.youtube.com/watch?v=1J30KzZYS8w)

## 1. What was learned from the reference

The reference is useful for its interaction model, not as a visual or mechanical template. It presents a living game space where the player repeatedly:

- enters a spatial location rather than a generic menu;
- selects buildings, heroes, missions, resources or territory objects in context;
- receives an action-specific panel or prompt only for the selected object;
- keeps construction, research, training, gathering and missions active as queues;
- follows a main objective while optional activities remain visible;
- returns to the world and sees the consequence of an action in place;
- uses map, alliance, campaign, research, hero and resource surfaces as connected parts of one game loop.

MOD adopts this **world-first, contextual interaction model**.

MOD does **not** copy the reference game's art, branding, terminology, economy, alliance rules, 3D presentation, or older box-heavy visual treatment.

## 2. Locked MOD visual language

### Required

- The world or activity is the primary surface; controls support it.
- Use Arcane environmental art, depth, lighting, silhouettes, markers and local feedback.
- Use frameless or lightly scrimmed contextual prompts rather than permanent bordered panels.
- Reveal detail after selection, hover, approach or an explicit action.
- Keep persistent HUD information small and peripheral.
- Use one coherent Arcane card-frame family, with deliberate state/rarity variants only.
- Keep decorative art non-raycast and preserve presenter-owned minimum hit regions of 56×56.
- Reduced Motion changes motion and transition treatment, not layout, interaction meaning or outcome.

### Forbidden

- A full-screen PNG used as a substitute for a playable world.
- A screen made primarily of stacked rectangular cards, framed buttons or menu rows.
- A generic background swapped beneath an identical menu for every feature.
- Mixed legacy card borders that do not belong to the approved Arcane card-frame family.
- Duplicate HUD, duplicate skip controls, debug rectangles, watermarks or test overlays in production.
- Copying the reference video's dated UI boxes simply because they are visible in the source.

## 3. Locked screen interfaces

### Home

The approved Home reference is the Arcane world hub with:

- Sovereign identity and compact resource HUD;
- a scenic, spatial world rather than a flat menu page;
- large interactive world objects for Campaign, Collection, Shop and Empire;
- minimal navigation and contextual object actions;
- no replacement by the current background-plus-button menu.

The Home owner is the Metagame seat. Other seats may provide assets or review, but must not rewrite `HomePagePresenter.cs` without that owner's scope.

### Empire and Frontier

Empire and Frontier are locations/activities, not dashboard pages. Entry should lead to a spatial or activity surface. Actions appear in context and return the player to the location after completion.

The Frontier World Map is an interactive private per-player expansion graph:

- pan and zoom are real input;
- nodes, districts and hotspots are selectable objects;
- selection reveals a contextual action prompt;
- `ExpandNode` is the only beta territory mutation;
- no player-placeable bases, wells, relocation, teleport, global occupancy or cross-player base conflicts;
- occupancy and Central contest state come from the approved server snapshot;
- Central colors follow the final Accepting/Frozen/Published/Archived contract;
- no identity fields or raw guild pseudonyms are rendered.

The World Map must not be represented by a single 1920×1080 image with buttons over it.

### Tavern, Missions, Cargo, Research and Guild

Each surface must feel like its own location or activity:

- Tavern: a place where the player selects a project or upgrade in context.
- Missions/Cargo: a board or route activity with selectable opportunities and stateful actions.
- Research: a connected progression space where selecting a node exposes requirements and the action.
- Guild/Territory: a spatial or territorial activity using only server-authoritative state.

Shared assets may establish atmosphere, but must not flatten the feature into a repeated row-list shell.

### Collection and Cards

- Card art and card frames must belong to one coherent Arcane visual family.
- Training and Evolution expose requirements, costs, state and action contextually.
- Existing production training/evolution rules remain authoritative.
- Do not invent card levels, costs, stats or persistence fields.

### Battle

The approved Battle reference is the **single-board September 22 authority**:

- one shared battlefield;
- Front/Middle/Back lanes;
- player and enemy formations represented within that model, not on two separate boards;
- cards anchored to lanes and readable as active game objects;
- combat resolution and spell areas integrated into the battlefield;
- contextual guidance tied to the relevant card or lane;
- no oversized empty side panels or box-heavy dashboard treatment.

Battle logic, `MatchResult`, `BattleController.OnMatchCompleted` and the battle-to-metagame contract remain unchanged unless separately authorized.

### Story and tutorial

Every animation returns to a live Story/game presentation. No clip starts another clip directly:

`animation → live Story/game state → dialogue/gameplay beat → explicit trigger → next animation`

The Titan-Vein Awakening is a first-tutorial-only event. It is not shown on every startup, retry or ordinary battle entry. Completion, Skip and Reduced Motion share one exactly-once handoff through `StoryGameplayHandoffAdapter`, then Formation.

During cinematic playback:

- remove unrelated top instructional/HUD text;
- show only one valid Skip control;
- use the clean canonical video asset without a logo or watermark;
- do not show debug rectangles or legacy tutorial overlays;
- do not mutate rewards, progression, SaveSystem, economy or campaign state.

## 4. Interaction contract

Every interactive feature follows this sequence:

1. Enter the live location/activity.
2. Select an actual object, card, node, lane, mission, district or research item.
3. Show a compact contextual description using server/game state.
4. Enable only the action currently allowed by authoritative state.
5. Execute the existing endpoint or production action.
6. Refresh the state and visibly update the object/location.
7. Return to the live surface without unexpectedly resetting the player's context.

Offline, stale, locked, ineligible and full-cap states must be visibly explained without inventing local authority.

## 5. Ownership and implementation gate

| Area | Owner | Gate |
|---|---|---|
| Home layout and `HomePagePresenter.cs` | Metagame seat | Use the approved Arcane Home reference |
| Battle presentation and tutorial overlay | Battle/CR seat | Use the single-board authority; preserve battle contracts |
| Frontier contract/client/view-model | WH | Consume the final BE export |
| Frontier spatial presenter and runtime art binding | GUI | No wells/base placement; provide built-player captures |
| Story route and animation sequencing | ST/Story + FR | Use the multi-animation handoff contract |
| Card frame/art consistency | GUI with UIUX/AE support | One approved Arcane family; no mixed legacy borders |
| Server authority and occupancy/economy rules | BE | Client never invents authority |
| Contract validation | MS | Validate current BE/WH pins only |
| Release integration and captures | FR | Integrate only dependency-closed, capture-verified bundles |

No room may use a stand-in asset, stale DTO, invented placement mechanic or unapproved full-screen mockup to bypass this gate.

## 6. Acceptance evidence

Before a feature is accepted, provide:

- a built-player capture of the real entry path;
- a selected-object interaction and resulting state update;
- proof of the offline/locked/ineligible state where applicable;
- Normal and Reduced Motion behavior;
- 56×56 hit-region verification;
- no duplicate overlays, debug rectangles, watermarks or stale legacy text;
- tests for state/action relationships;
- a scoped diff showing ownership boundaries were preserved.

Automated tests alone do not prove that a screen feels like a game. Runtime captures are required for visual acceptance.

## 7. Source and non-supersession note

This lock records the interaction model learned from the supplied tutorial reference. It does not supersede MOS v1.1, the Arcane story packet, the approved CC10 World Map decisions, the Battle single-board authority, or the final Story handoff contract. Where those documents define mechanics or ownership, they remain authoritative.
