# CREATURE_MOTION_PLAN (P1345)

For FR's procedural motion. These 11 creatures are not humanoid, so no Humanoid Mixamo clip is forced onto them. Times are suggestions in seconds for a ring-fight beat of about 1.5-2 s, root motion driven by the game, and every loop returns to its start pose. Nothing here was tried in the engine.

## Motion plan

| creature | run-out (ring to centre) | attack (2 strikes alternate, loopable) | hit-react | death | idle (combat-ready) |
|---|---|---|---|---|---|
| ancient_dragon | Heavy stomp-walk, body bobs 3 cm, tail swings opposite to the stride, wings half-folded. 1.2 s cycle | A: head lunge forward and bite, neck S-curve snaps out and back (0.5 s out, 0.4 s back). B: wing-buffet, both wings open and down once, tail sweep (0.8 s) | Head jerks back, body recoils 10 cm, wings flare for 0.3 s | Collapses forward onto the chest, neck drops last, wings slump open, tail goes limp (2.5 s, hold) | Slow chest breathing, head sways, tail tip twitches |
| iron_dragon | Same as ancient_dragon but stiffer: no body bob, a metallic jolt on each footfall, wings tight | A: bite lunge, short and hard. B: claw swipe with the front leg, pivot from the shoulder (0.6 s) | Shudder, quick 3-pulse tremble along the body, no recoil | Locks up, drops onto its knees, tips sideways (2 s) | Steam or glow pulse; head tracks the target, wings still |
| dragonling | Fast hop-run with wing flaps for lift, small hops of 15 cm. 0.7 s cycle | A: bite snap, head darts and returns (0.3 s). B: tail whip and hop-back (0.6 s) | Hops back 20 cm, wings flare, squeak-shake | Tumbles over, lands on its back, legs up, wings flop (1.5 s) | Wings flutter, head cocks side to side |
| griffin | Wing-assisted bound: 2-3 flaps then a gallop stride; body lifts 20 cm each flap. 0.9 s cycle | A: beak peck, head strikes down (0.35 s). B: foreleg talon slash, rear up and rake (0.7 s) | Head snaps back, wings spread wide, stagger half-step | Folds a wing, rolls onto its side, feathers settle (2 s) | Wings half-open, head turns, one foreleg paws the ground |
| phoenix | Swoops in: arcs low over the ring to the centre, one big wing beat, trailing fire (1.0 s glide) | A: dive-strike, climbs 40 cm then dives talons-first (0.8 s). B: wing flare with a fire burst, no contact, 0.6 s | Flickers (alpha pulse) and drops 15 cm, wings jerk | Bursts into flame, spirals down, collapses to embers (2 s); ember-rebirth look optional | Hover bob 5 cm at 1 Hz, wings beat slowly, flame flicker |
| sea_serpent | Slither with an S-wave travelling head to tail, 1.4 s per wave; body arc of 60 cm | A: strike, coil back then head shoots forward (0.5 s). B: tail slam, rear body rises and slams down (0.9 s) | Coils tighter, recoil 15 cm, hiss shake | Uncoils, goes limp, head sinks last (2.5 s) | Raised head sways side to side in a slow S |
| giant_worms | Inch-crawl: body segments contract and extend in a wave, 1.6 s per cycle, low to the ground | A: lunge, front third rears up then slams forward (0.8 s). B: burrow-snap, dips and rises with the maw open (0.7 s) | Segments flinch in a ripple from the hit point, recoil 15 cm | Wave of segments slumping, collapses flat (2 s) | Slow undulation, front end swaying |
| fire_worm | As giant_worms but quicker (1.0 s cycle) with a fire trail | A: spit/lunge: rears, mouth glows, fire burst forward (0.9 s). B: lunge and recoil (0.6 s) | Flares and ripples, brief ember burst | Slumps, fire gutters out (2 s) | Smoulder pulse, gentle sway |
| mountain_harpy | Flaps and glides to the centre, 2 beats then a glide, skims 30 cm above ground (0.9 s) | A: talon dive (0.7 s): hover-up 30 cm, drop and rake. B: screech and wing-slash, wings snap forward (0.6 s) | Flutter back 20 cm, feathers fan out | Wings fold, drops, rolls and lies still (1.8 s) | Hover bob, wings beating gently, head tilts |
| abyssal_horror | Creeping lurch: slow heavy steps, body sways, tentacles/limbs trail (1.4 s cycle) | A: tentacle lash from the side, whip and return (0.7 s). B: maw lunge with a pulse (0.6 s) | Body ripples inward, recoils 10 cm, a dark flash | Dissolves: shrinks and sinks 40 cm into the ground, fade (2 s) | Slow pulsing, tendrils drifting |
| centaur | Gallop: 4-beat gait, rider torso leans forward, 0.7 s cycle (the quadruped base is procedural) | A: rear-up and hoof strike (0.8 s). B: spear/weapon thrust from the human torso at gallop-stop (0.5 s) | Rears back and shakes, torso recoils | Front legs fold, collapses onto its side (2 s) | Weight shifts leg to leg, tail swish, torso keeps a ready pose |

## Mixamo candidates (only usable if the rig is humanoid, found by searching names; nothing downloaded)

Mixamo has no dragon, bird, serpent or worm animation. The Creature Pack (19) and Creature NPC Pack (12) cannot be browsed by contents in the web UI; every clip I could find by name in them is a bipedal "Mutant" clip (already owned in clips9: breathing idle, swiping, punch, run, dying; clips4: flexing muscles; clips3: roar). Other possibly relevant results, all for a humanoid skeleton:

| clip (Mixamo name) | could serve | verdict |
|---|---|---|
| Running Crawl: "Running On All Fours" | centaur gallop upper-body/leg base | maybe, only as a reference for a procedural gallop |
| Zombie Crawl / Crawling | giant_worms / fire_worm ground motion | no, wrong anatomy; use the segment wave |
| Mutant Roaring (owned, clip_roar) | ancient_dragon or iron_dragon roar moment | can be a reference only |
| Zombie Scream, Zombie Biting | bite/scream timing reference | reference only |

My recommendation: 0 downloads; FR builds these procedurally from the plan. If you still want a reference set, 2 downloads (Running Crawl, Zombie Scream) is the most I would take.

## Waiting for meshes (kept on my list)
- owl_keeper: owl_keeper and owl_keeper_v2 are rigged but fail Unity's Humanoid avatar (Head bone unweighted). Waiting for a mesh variant with the owl as a separate prop, per RING_FIGHT.md. No ring-fight entry yet.
- archer_dragon: no mesh in `tencent_ready`, not rigged. No ring-fight entry yet.
