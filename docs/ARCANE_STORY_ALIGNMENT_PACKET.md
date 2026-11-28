# Arcane Story Alignment Packet

**Status:** Story authority for future Chapter 1 copy, tutorial dialogue, cinematic continuity,
and Higgsfield animation briefs.

**Scope:** Chapter 1 and its onboarding presentation only. This packet aligns the existing
Olympus/Boiotia story with the requested Arcane presentation. It does not authorize changes to
gameplay costs, rewards, progression, state machines, SaveSystem behavior, or server contracts.

**Authority order:**

1. Locked continuity and naming decisions in `docs/LOCKED_DECISIONS_REGISTER.md`.
2. Implemented authored dialogue in `Assets/Scripts/Story/StoryDatabase.cs`.
3. CC-accepted Chapter 1 continuation text in `docs/CAMPAIGN_NARRATIVE_CH1_3_2026-08-23.md`.
4. Existing story/tutorial data and contributor constraints in `Assets/Resources/Data/Story/` and
   `Assets/Scripts/Story/README_FOR_CONTRIBUTORS.md`.
5. MOS/design documents only for non-narrative context; they never override Story copy or invent
   an unshipped mechanic.

If a future request conflicts with this order, stop and obtain a Story owner decision. A proposed
Arcane term is not player-facing canon until it is moved into the approved terminology table.

## 1. Core world premise

The broken throne has left the human kingdoms exposed. The Titan-veins run open across Boiotia;
Olympus is sending divine legions to claim, control, or destroy what remains. The Sovereign
unites local forces while crossing a border already destabilized by Gorn's authority and the
legions' intervention.

The Arcane retune is a presentation frame for this existing premise: the world is shaped by
buried power, damaged seals, signal stones, relays, beacons, ash, and contested authority. It is
not a new cosmology, a new resource type, or a second progression system.

The central dramatic question for Chapter 1 is: can Boiotia act together long enough to resist
Olympus without replacing one absolute throne with another? The later continuity packet records
this as the Broken Compact principle; Chapter 1 must establish it rather than contradict it.

## 2. Titan-vein and magic rules

The following are safe, source-grounded rules for copy and visuals:

- Titan-veins are exposed beneath/across Boiotia and are the contested source of the crisis.
- Olympus mines, carries, or destroys vein material; the existing Chapter 2 framing says material
  the legions cannot carry is melted into slag so no mortal hand can hold it.
- Vein sites can be represented through ash, heat, stone, damaged seals, signal objects, and
  unnatural light. These are visual/story cues, not new gameplay effects.
- The story may describe power as dangerous, contested, or difficult to interpret. It must not
  specify a new spell taxonomy, extraction process, conversion rate, inventory item, or combat
  modifier without a separate BS decision.
- The established gameplay elements remain Andras, Ktini, and Pnevmas. Story copy must not
  redefine their rules through metaphor.

**BS decision required:** any mechanic implied by mining, transporting, refining, storing,
attuning, relaying, or spending Titan-vein power; any new spell rule; and any tie between a vein
and card, Avatar, Empire, or reward state.

## 3. Realms, factions, and conflict

| Name | Approved use | Boundary |
|---|---|---|
| Boiotia | Human/valley setting and the contested homeland | Do not add a new capital, province, or map route without owner approval. |
| Olympus | Divine political/military authority opposing or manipulating Boiotia | Do not flatten Olympus into one unanimous faction; the story already establishes internal division. |
| Orc territory | Border territory under High Warlord Gorn's decree in the 1-1 opener | Do not turn the Orcs into a new playable faction or guild system. |
| Gorn's host | The military force attached to High Warlord Gorn; Gorn is dead by the Ch1 continuation | Preserve the distinction between the dead enemy and the later use of his banner, memory, or command. |
| The Crown Below | An established buried mystery revealed during the Chapter 1 continuation | Do not define its origin or turn it into an item or reward. |
| The Ash Regent | A title passed between bodies in the Chapter 2 authority | Do not identify a bearer early or spend the mystery in Chapter 1. |

Chapter 1 conflict is therefore political, military, and supernatural in consequence, but the
player-facing action remains the existing campaign and battle path. “Guild” is a future social
direction in contributor guidance, not a license to write Chapter 1 around multiplayer,
trading, guild authority, or other unconfirmed systems.

## 4. Vaelor

No inspected Story authority currently defines Vaelor's speaker identity, faction, title,
history, relationship to the Sovereign, or Chapter 1 action. The current authoritative Chapter 1
cast is the Sovereign, Orc Scout Patrol, Wyvern Tamer Kaelen, High Warlord Gorn, Thaleia, Rusk,
and Ione, with later supporting names listed below.

**Story owner decision required before use:** Vaelor's role, allegiance, exact display name/title,
speaker ID, portrait, first appearance, and whether the existing Vaelor visual is diegetic or
presentation-only. Until that decision exists, do not add Vaelor dialogue, captions, lore, faction
claims, or a new continuity bridge. Existing artwork or a runtime portrait reference is not
evidence of an approved narrative role.

## 5. Chapter 1 story beats

The authoritative Chapter 1 route is the existing ordered Campaign route. The 1-1 to 1-3 spine
is the opening conflict; 1-4 to 1-12 is the authored continuation.

| Stage | Approved beat | Handoff / continuity result |
|---|---|---|
| 1-1 — Border Patrol Encounter | The Sovereign enters the Volcanic Ridge; the Orc Scout Patrol bars passage under Gorn's decree. | Clear the mountain path and establish the border conflict. |
| 1-2 — Volcanic Ridge | Wyvern Tamer Kaelen defends the approach with wyverns. | Break the ridge defence and force the advance toward the citadel. |
| 1-3 — Stronghold Citadel | High Warlord Gorn confronts the Sovereign at the citadel gates. | Gorn falls; Olympus notices the wound. This is the Chapter 1 finale permit point in current progression. |
| 1-4 — Ashen Foothills | Rusk reports that Gorn's soldiers are searching ruins for a signal stone. | The stone is warm and bears an Olympus seal. |
| 1-5 — Sundered Bridge | Thaleia warns that Olympus has registered Gorn's defeat. | The wound is widening beneath the old bridge; raiders are being driven toward it. |
| 1-6 — Whispering Grove | Rusk identifies the raiders as herded rather than land-seeking. | A cracked-halo woman is using Olympus's authority without Thaleia's order. |
| 1-7 — Iron Quarry | Ione's glass shows fires below, above, and within the ranks. | The scouts find an Olympus relay beneath the bridge. |
| 1-8 — Wolfsbane Pass | Thaleia identifies the relay as a gate-key and says the valley, not Gorn, was the true target. | Olympus is divided; one faction wants the victory turned into a beacon. |
| 1-9 — Sunken Aqueduct | The beacon activates and villages see stars in daylight. | Breaking it draws an answer from the mountain: the Crown Below. |
| 1-10 — Obsidian Watchtower | Ione says the Crown Below predates the Olympus throne. | The chamber holds Gorn's war-banner; his last command is still moving armies. |
| 1-11 — Ember Hollow | Gorn's surviving host carries the Crown's broken seal toward the summit. | The valley chooses to stand by its own decision rather than be governed by Olympus. |
| 1-12 — Boiotia's Gate | Gorn's banner flies without Gorn; the Crown Below speaks through the dead. | The banner falls, but the voice remains; Chapter 2 is framed as invasion, not rescue. |

Do not add a new Ch1 stage, rename these locations, or reorder the route in an Arcane asset brief.
The existing 1-1 → 1-2 → 1-3 → Chapter 2 progression remains the gameplay authority.

## 6. Tutorial sequence and dialogue handoffs

The tutorial is an onboarding presentation over the real player route, not an alternate lore
route or offline story world.

1. Fresh/incomplete player reaches the existing Startup/Home entry and chooses the tutorial.
2. Story presents the approved Chapter 1 opening/cinematic treatment.
3. Story hands off to the existing Deck Builder/Campaign route; copy may explain the starter deck
   and first formation, but must not claim a gate upgrade is required for Stage 1-1.
4. Campaign presents the real Stage 1-1 entry. The Campaign/Battle owner controls live combat
   guidance and validation.
5. Battle guidance teaches the existing hand, lane, spell-target, invalid-target, victory, and
   reward-return states through the real production hooks. It must not grant resources, replace
   the deck/enemy, set tutorial-only combat flags, or bypass SaveSystem/reward rules.
6. Victory returns through the existing result/reward and Campaign progression path. Defeat must
   not display victory or progression copy.
7. Skip is a presentation shortcut only. It preserves the same valid destination and does not
   mark a battle victory or grant a reward.
8. Reduced Motion removes movement and delay while preserving readable dialogue, the same
   Continue/Skip ownership, the same handoff, and the same valid route.

Dialogue ownership is singular at each handoff: Story owns authored narrative lines; Campaign
owns stage selection; Deck Builder owns deck confirmation; Battle owns interaction guidance and
result state. No detached narration layer may restate a control instruction after ownership has
moved to the next surface.

## 7. Tavern, World Map, cargo, research, and Vein Relay context

These terms must be treated as context boundaries, not invented systems:

- **Tavern:** no approved Chapter 1 Story source currently defines a Tavern, its proprietor,
  patrons, recruitment, rumors, or social actions. It may appear in a future animation brief only
  as an owner-approved setting placeholder. No Tavern interaction or reward is canon here.
- **World Map:** Phase 1's Campaign map owns geographic progression; the locked UI decision says
  there is no separate persistent world map. Story copy should say Campaign map, route, ridge,
  bridge, valley, or named location as appropriate. Do not imply free travel or a second map.
- **Cargo:** existing canon supports material being carried or melted by Olympus, but no approved
  cargo item, inventory rule, shipment route, capacity, sale, or reward exists in this packet.
  Use “cargo” only as a visual/narrative description until BS approves a mechanic.
- **Research:** Academy/personal research is a metagame design context, not a Chapter 1 story
  reward or combat rule. Story may frame records, seals, or knowledge as investigative stakes;
  it must not promise research speed, battle stats, guild help, or resource output.
- **Vein Relay:** the exact current Story terms are “signal stone,” “Olympus seal,” “Olympus
  relay,” “gate-key,” and “beacon.” “Vein Relay” is not an approved exact term in the inspected
  source. Keep it as a proposed alias pending Story owner approval; do not silently replace
  “Olympus relay” in existing dialogue.

**BS decision register:** any of the above becoming an actionable building, map, inventory,
research, social, transport, or relay feature requires a separately owned BS decision covering
state, costs, rewards, authority, and server contract. This Story packet does not make that
decision.

## 8. Approved terminology and naming

### Source-confirmed terms

Titan-veins; Boiotia; Olympus; divine legions; the Sovereign; Avatar; Lightbringer; Volcanic
Ridge; Orc territory; High Warlord Gorn; Orc Scout Patrol; Wyvern Tamer Kaelen; Stronghold
Citadel; Ashen Foothills; Sundered Bridge; Whispering Grove; Iron Quarry; Wolfsbane Pass; Sunken
Aqueduct; Obsidian Watchtower; Ember Hollow; Boiotia's Gate; Thaleia, the Olympus Envoy; Rusk
Ashrunner; Ione of the Glass Choir; signal stone; Olympus seal; Olympus relay; gate-key; beacon;
the Crown Below; Gorn's war-banner; the Ash Regent; Ashes of Boiotia.

### Gameplay terms that must keep their existing meaning

Andras, Ktini, Pnevmas; Warrior; Knight; Strategist; Perfect; Front lane; Middle lane; Back
lane; Resource; Energy; Formation; Combat; Resolved; Campaign; Deck Builder; Empire; Academy;
Gate. Story copy may explain these terms, but may not redefine their rules or imply an unshipped
effect.

### Not approved for player-facing canon yet

Vaelor (role/title/faction unresolved); Tavern proper names and social claims; “Vein Relay” as an
exact in-world term; new realm names; new guild names; new Titan-vein substances; named cargo;
new magic schools; and any title that replaces Sovereign, Avatar, or Lightbringer.

## 9. Character and faction naming rules

- Preserve exact display names and speaker IDs already in `StoryDatabase.cs`.
- “Sovereign” is the player speaker label in the stage sequences; “Lightbringer” is the existing
  story-chapter identity label. Do not merge or rename them without an owner decision.
- Thaleia, Rusk, and Ione are the recurring Chapter 1 continuation voices with the exact titles
  above. Keep their roles distinct: envoy, frontier scout, and Glass Choir priestess.
- Gorn is an enemy High Warlord who is dead by the continuation; later references to his banner,
  memory, or command must not resurrect him as a live companion.
- Do not use a generic speaker fallback as an authored name. Missing or unsupported speaker data
  remains a runtime/content validation issue and must not be converted into new lore.

## 10. Tone and visual continuity

Use restrained dark-fantasy political tension: ash, heat, exposed stone, distant divine light,
damaged seals, military silhouettes, and uncertain authority. The Arcane emphasis should make
power feel old, dangerous, and contested rather than decorative or whimsical.

Visual and animation briefs should:

- preserve the existing Chapter 1 mountain, ridge, fortress, bridge, ash, and vein imagery;
- distinguish Olympus's ordered divine materials from Boiotia's scarred frontier spaces without
  inventing new heraldry;
- keep the Sovereign's perspective central during onboarding;
- use readable, compact dialogue with safe-area placement and one clear Continue/Skip owner;
- let reduced-motion output use static framing, immediate state changes, and readable holds;
- avoid modern system language, unexplained magical jargon, duplicate portraits, detached callouts,
  or visuals that claim an unavailable mechanic.

Future Higgsfield prompts must identify the source beat, approved speaker/faction, location, and
visual continuity cue from this packet. A generated visual is not authority for story canon.

## 11. Retained, revised, and superseded content

### Retained

- The Olympus-versus-Boiotia premise and Titan-vein conflict.
- The current Chapter 1 stage order, locations, speakers, titles, and authored lines in
  `StoryDatabase.cs` and the CC-accepted continuation document.
- The Broken Throne / Ashes of Boiotia continuity, including Gorn's fall, the Olympus relay,
  the Crown Below, and the transition to Chapter 2's invasion framing.
- Existing tutorial/cinematic ownership, Continue/Skip behavior, Reduced Motion behavior, and
  real Campaign/Battle handoffs.

### Revised for Arcane presentation

- Future copy and visual briefs should foreground Titan-vein mystery, damaged seals, relays,
  beacons, ash, and contested authority as the shared Arcane visual language.
- Future tutorial text should be minimal and control-specific, with story dialogue handing cleanly
  to the actual surface that owns the next action.
- “Arcane” is a thematic alignment label, not a new faction, resource, spell system, or progression
  rule.

### Superseded / prohibited

- Any legacy or proposed setting that replaces Olympus/Boiotia with vanished dragons, a ruined
  Empire, tree-ring memory mythology, or unrelated realm names; the locked register explicitly
  rejects that framing.
- Any generic placeholder dialogue that contradicts the named Chapter 1 beats.
- Any copy that presents Tavern, cargo, a separate World Map, Vein Relay, guild play, trading,
  research bonuses, or a new Vaelor role as already playable without the relevant owner decision.
- Any cinematic, UI copy, or animation that changes costs, rewards, stage order, SaveSystem state,
  combat rules, or server authority.

## 12. Mandatory Chapter 1 Titan-Vein Awakening animation

The following asset is approved for the beta Chapter 1 sequence and is no longer optional in the
canonical first-player presentation:

| Field | Locked value |
|---|---|
| Asset identity | `Chapter1FirstTitanVeinAwakening.mp4` |
| Approved SHA-256 | `B3EEA26EACE78CB76730B06C32AE22973B77D1114BF8CA671FD682D16C07300C` |
| Authoritative packaged/runtime path | `Cinematics/Chapter1/Opening/Chapter1FirstTitanVeinAwakening` |
| Beta status | **Mandatory** for the canonical fresh-player Chapter 1 sequence; not an optional branch. |

The prior `OPTIONAL-ADDON_Chapter1_First_Titan_Vein_Awakening_0d7705e7` name is provenance for
the same verified SHA only. It is not a runtime key, import target, or second video version.

### Exact placement

The canonical presentation order is:

1. Startup Continue enters the fresh-player Chapter 1 Story route.
2. `Chapter1GameplayOpening.mp4` presents the battlefield arrival.
3. When battlefield arrival reaches its terminal/hold state, the Titan-Vein Awakening clip plays
   immediately, before the next authored tutorial dialogue is shown.
4. When the Awakening clip completes, Story presents the next single dialogue block and restores
   the existing Continue/Skip ownership.
5. Continue or Skip performs the existing Story-to-Deck-Builder/Campaign handoff; it does not
   grant progression, complete a battle, or bypass Stage 1-1 rules.

`Chapter1OptionalBridge.mp4` remains the separately approved optional bridge. If its existing
branch is reached, it must not replace or suppress the mandatory Awakening clip; the bridge is
sequenced only at its already-owned branch boundary after the Awakening gate has completed.
Returning players who have already completed the Chapter 1 opening do not auto-replay this
sequence.

### Runtime transition contract

- Load the clip from the authoritative extensionless `Resources` path above; the packaged `.mp4`
  must resolve to that key with the supplied hash.
- Use the existing Story/cinematic owner and one overlay lifecycle. Do not add a second Story
  canvas, detached narration layer, Startup logo binding, or parallel cinematic player.
- The clip is first-frame-ready before its visual layer is exposed, aspect-fitted to the existing
  Story presentation surface, and held until its completion callback is delivered.
- Normal Motion: play the full clip, then transition exactly once to the next dialogue state.
- Reduced Motion: skip movement and delay and show the approved static Awakening state (or its
  first-frame/static equivalent), then complete the same transition exactly once. Reduced Motion
  must not delete the dialogue or change the destination.
- Skip remains presentation-owned: it may end the current cinematic presentation and continue to
  the same next Story handoff, but it must not count the clip as a battle, reward, or progression
  event.
- If the asset is missing or fails validation against the supplied SHA, fail closed to the existing
  readable static Story presentation and record the content/runtime issue. Do not substitute
  invented lore, a different clip, or a silent black layer.

The current Story worktree does not contain the MP4 binary, so this packet records the required
import path, runtime key, supplied provenance hash, and beta placement. Binary import and real
player playback remain an asset/runtime verification step; this documentation change does not
claim that playback has been verified.

## 13. Change-control checklist

Before approving future Arcane Story, UI copy, or cinematic work, verify:

1. The line cites a stage/beat, packet section, or approved cinematic asset entry.
2. The speaker and faction are source-confirmed.
3. The location is one of the approved Chapter 1 locations or has a Story owner decision.
4. No mechanics, reward, economy, progression, or server claim is implied.
5. The handoff names the owning surface and does not duplicate its control copy.
6. Reduced Motion has a static equivalent and Skip reaches the same valid presentation boundary.
7. Any open item is recorded as a BS decision, not resolved by invented lore.
