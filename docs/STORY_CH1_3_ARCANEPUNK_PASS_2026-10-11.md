# Chapter 1–3 Arcanepunk Pass — proposal

Copy-only proposal for owner review. It preserves the existing canon names, speakers, outcomes, and mechanics. The proposed lines add only ancient engineered-magic imagery already supported by the tone lock: seals, signal stones, relays, beacons, furnaces, and conduits. No line is runtime-approved until the owner accepts it.

| stage | current line | proposed line | imagery added |
|---|---|---|---|
| Intro | Player: “The border realms are falling into chaos. We must breach the pass.” | Player: “The border realms are falling into chaos. The pass seals are failing; we must breach it.” | Olympus seals; no new rule. |
| Intro | Orc Scout: “Halt! None shall enter the Volcanic Ridge under High Warlord Gorn's decree!” | Orc Scout: “Halt! None shall enter the Volcanic Ridge while Gorn's warning stones still burn!” | Signal stones; keeps Gorn and the existing location. |
| 1-1 pre | Orc Scout: “You dare trespass on Orc territory? Prepare yourself, human!” | Orc Scout: “You dare trespass on Orc territory? The gate-beacon has marked you. Prepare yourself, human!” | Gate-beacon; no new combat effect. |
| 1-1 pre | Player: “Clear the mountain path, vanguard! For the Sovereign!” | Player: “Clear the mountain path, vanguard! The vein conduit is choking the pass. For the Sovereign!” | Vein conduit; setting image only. |
| 1-2 pre | Kaelen: “My wyverns will burn your troops to ash before you reach the citadel!” | Kaelen: “My wyverns will burn your troops to ash before you reach the citadel; the ridge furnaces will light the way.” | Furnace light; no new wyvern rule. |
| 1-2 pre | Player: “Form up shielding rows! We strike down the tamer first!” | Player: “Form up shielding rows! The relay stones are waking; we strike down the tamer first!” | Relay stones; preserves the existing action. |
| 1-3 pre | Gorn: “So you reached my citadel gates... Your journey ends here!” | Gorn: “So you reached my citadel gates... Their old seals answer to my hand. Your journey ends here!” | Gate seals; no new gate mechanic. |
| 1-3 pre | Player: “Yield, Gorn, or face the full strength of our army!” | Player: “Yield, Gorn, or face the full strength of our army beneath the furnace beacons!” | Furnace beacons; no new outcome. |
| 1-1 post | Player: “The mountain path is ours. Push on to the Volcanic Ridge.” | Player: “The mountain path is ours. Its dead relay still points to the Volcanic Ridge. Push on.” | Relay continuity; same destination. |
| 1-2 post | Player: “Then we take the fight to his citadel before he recovers.” | Player: “Then we take the fight to his citadel before he recovers; the conduit is carrying our warning ahead.” | Conduit as image, not a message system. |
| 1-3 post | Gorn: “The citadel... falls. Olympus will notice this wound.” | Gorn: “The citadel... falls. Its broken seals will tell Olympus this wound is open.” | Broken seals; same Olympus implication. |
| 1-3 post | Player: “Let them. Chapter one ends here - but the war for Boiotia has only begun.” | Player: “Let them. Chapter one ends here—but the Boiotian beacons are awake, and the war has only begun.” | Beacons; no progression or reward claim. |

## Boundary notes

- Existing speakers remain: Player, Orc Scout, Kaelen, and Gorn. No Vaelor or other unapproved identity is introduced.
- “Furnace,” “relay,” “beacon,” “seal,” and “conduit” are visual/story language only. They do not describe a new card, resource, meter, route, cost, reward, or unlock.
- The source implementation is `Assets/Scripts/Story/StoryDatabase.cs:72-110`; the current authored beats are unchanged by this document.

## Complete authored-beat coverage

The following matrix covers every authored stage row in `docs/CAMPAIGN_NARRATIVE_CH1_3_2026-08-23.md` and the implemented Chapter 3 rows in `Assets/Scripts/Story/StoryDatabase.cs:461-798`. “Current beat” identifies the exact authored row/sequence; the full current text remains in those authority files. The proposed revision adds one setting image only and does not alter the beat’s decision or outcome.

| stage | current line/beat | proposed line-level addition | imagery added |
|---|---|---|---|
| 1-4 | Rusk: signal stone in ruins; Thaleia: Olympus seal | Keep lines; add “its relay-face is still warm” to the stone reveal. | relay |
| 1-5 | Thaleia: Olympus withdrawal warning; widening wound beneath bridge | Keep lines; add “the bridge conduit hums below the ash.” | conduit |
| 1-6 | Rusk: raiders herded; Thaleia: borrowed Olympus authority | Keep lines; add “the signal stones turn them like a beacon turns a watch.” | signal stones/beacon |
| 1-7 | Ione: three fires; Rusk: relay beneath bridge | Keep lines; add “glass answers glass beneath the bridge.” | glass choir/relay |
| 1-8 | Thaleia: relay is gate-key; Olympus divided | Keep lines; add “the gate-key is a furnace seal, not a weapon.” | furnace seal |
| 1-9 | Rusk: beacon active; Ione: Crown Below answers | Keep lines; add “the beacon’s conduit flashes once, then goes dark.” | beacon/conduit |
| 1-10 | Ione: Crown Below predates throne; Gorn banner in empty chamber | Keep lines; add “the old furnace vents still breathe beneath the banner.” | furnace |
| 1-11 | Thaleia: host carries broken seal; valley decision | Keep lines; add “the seal’s dead relay refuses the summit signal.” | seal/relay |
| 1-12 | Rusk: burning summit; Ione: Crown Below speaks through dead | Keep lines; add “the summit beacon answers without a flame.” | beacon |
| 2-4 | Rusk: invasion crossed ridge; Thaleia: colours without orders | Keep lines; add “the ridge stones carry two incompatible seal marks.” | signal stones/seals |
| 2-5 | Ione: ash is memory in dust; sealed Boiotian road | Keep lines; add “the road’s glass conduit holds the ash in lines.” | conduit/glass |
| 2-6 | Thaleia: road bypasses defence; human voice answers | Keep lines; add “the furnace vents answer from behind the road.” | furnace |
| 2-7 | Rusk: refugees as cover; burned Olympus writ | Keep lines; add “the writ is pinned beneath a cold beacon.” | writ/beacon |
| 2-8 | Thaleia: writ forged; trust cannot survive questions | Keep lines; add “the relay glass shows the seal was copied.” | relay/glass |
| 2-9 | Ione: voice-recording crystal; Ash Regent name | Keep lines; add “the crystal is wired to an abandoned signal stone.” | signal stone/crystal |
| 2-10 | Rusk: Ash Regent is a passed title | Keep lines; add “the title is stamped into the relay housing.” | relay |
| 2-11 | Thaleia: invasion feeds on old wars; banners as proof | Keep lines; add “the burned banners hang beside dead beacons.” | banner/beacon |
| 2-12 | Ione: banners are anchors; ground wakes | Keep lines; add “the anchor-lines run through a buried conduit.” | conduit/anchor |
| 2-13 | Thaleia: ordered to return; chooses Boiotia | Keep lines; add “the return order bears a cracked Olympus seal.” | seal |
| 2-14 | Rusk: garrison opens; empty soldiers under black ash | Keep lines; add “the gate relay still repeats the surrender.” | relay |
| 2-15 | Ione: soldiers are listening; Gorn’s voice says “the wound” | Keep lines; add “the voice travels through the chamber’s glass ribs.” | glass choir |
| 2-16 | Thaleia: Gorn’s memory commands invasion | Keep lines; add “the relics glow where an old conduit was cut.” | conduit |
| 2-17 | Rusk: treaties in archive; Ione finds surviving seal | Keep lines; add “the surviving seal is set into a cold furnace plate.” | seal/furnace |
| 2-18 | Ione: pre-Olympus seal; map to Ashen Gate | Keep lines; add “the map lights one relay line toward the gate.” | relay |
| 2-19 | Thaleia: Ashen Gate passage; Boiotia is being opened | Keep lines; add “the gate-keys align without a hand.” | gate-keys |
| 2-20 | Rusk: last anchor carried to summit | Keep lines; add “the anchor’s conduit points upward through the ash.” | conduit |
| 2-21 | Ione/Thaleia: anchor broken; Olympus will answer | Keep lines; add “the final beacon burns above the road to Olympus.” | beacon |
| 3-1 | Thaleia: burning gates, silent city; Rusk enters | Keep lines; add “the gate seals glow without a keeper.” | seals |
| 3-2 | Rusk: footprints to Hall of Oaths | Keep lines; add “a signal stone marks each empty step.” | signal stones |
| 3-3 | Ione: stones remember exile; false judgement seal | Keep lines; add “the seal’s conduit still carries the verdict.” | seal/conduit |
| 3-4 | Rusk: locked city; servants’ passage | Keep lines; add “the passage relay opens one ancient latch.” | relay |
| 3-5 | Ione: descent toward first throne; empty chamber | Keep lines; add “the throne’s furnace conduit has been cut.” | furnace/conduit |
| 3-6 | Thaleia: crown-bearer’s voice; ashes from Senate | Keep lines; add “the ash rests in a glass choir niche.” | glass choir |
| 3-7 | Rusk: Senate erased; masked soldiers | Keep lines; add “the masks stand beside unlit beacons.” | beacons |
| 3-8 | Ione: masks replace faces; name Eryx | Keep lines; add “the broken mask rings against a relay stone.” | relay |
| 3-9 | Thaleia: Eryx prepares coronation | Keep lines; add “the coronation route is marked by sealed lamps.” | seals/illumination |
| 3-10 | Rusk: bells below; city pulse | Keep lines; add “the bell tower is a glass choir over the vault.” | glass choir |
| 3-11 | Ione: bells wake colossi | Keep lines; add “the bell relay answers from below.” | relay |
| 3-12 | Rusk: colossus walks; lower districts empty | Keep lines; add “the evacuation beacons still burn.” | beacons |
| 3-13 | Thaleia: Eryx splits attention; signal answered | Keep lines; add “the answer comes through a sealed conduit.” | conduit/seal |
| 3-14 | Ione: sealed mirror; crowned child | Keep lines; add “the mirror is held in a bronze relay frame.” | relay |
| 3-15 | Thaleia: heir hostage; upper sanctum | Keep lines; add “the sanctum gate-key is dark in the child’s crown.” | gate-key |
| 3-16 | Rusk: rescue heir or strike tower | Keep lines; add “the tower’s signal stones divide the two routes.” | signal stones |
| 3-17 | Ione: Eryx seeks voluntary kneeling | Keep lines; add “the offer travels through the city’s glass choir.” | glass choir |
| 3-18 | Thaleia: surrender name for life; obedience | Keep lines; add “the surrender seal is pressed into every gate.” | seals |
| 3-19 | Rusk: broadcast offer; refusal reveals location | Keep lines; add “the relay beacon turns toward the refusal.” | relay/beacon |
| 3-20 | Ione: marked enemy; armies march | Keep lines; add “the mark appears on the city’s signal stones.” | signal stones |
| 3-21 | Thaleia: frightened citizens; Eryx opens sky | Keep lines; add “the sky conduit flashes over the armour.” | conduit |
| 3-22 | Rusk: black sun; something enters | Keep lines; add “the opening is framed by a broken gate-key.” | gate-key |
| 3-23 | Ione: Crown Below answers; seal in crown | Keep lines; add “the crown seal feeds a silent relay.” | seal/relay |
| 3-24 | Thaleia: remove crown; heir survives, host found | Keep lines; add “the removed seal leaves a cold conduit mark.” | seal/conduit |
| 3-25 | Rusk: Eryx beneath black sun; Ione: no longer human | Keep lines; add “the glass choir goes silent around him.” | glass choir |
| 3-26 | Ione: Eryx’s bargain; Player challenges | Keep lines; add “the gate-key closes one path and leaves one open.” | gate-key |
| 3-27 | Thaleia: palace chained to black sun | Keep lines; add “the chains run through the palace relay.” | relay |
| 3-28 | Rusk: heir beneath throne; Eryx steps through | Keep lines; add “the throne conduit breaks as the opening takes him.” | conduit |
| 3-29 | Ione: road of dead stars; gate remains open | Keep lines; add “the last beacon marks the road for one breath.” | beacon |
| 3-30 | Thaleia: broken throne; Ione: dead-star road and Chapter Four | Keep lines; add “the closing seal leaves a furnace-coloured trace toward Chapter Four.” | seal/furnace |
