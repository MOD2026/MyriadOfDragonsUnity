# Chapter 1 opening cinematic proof package

Visual/audio proof only; not Unity runtime acceptance or a change to the native `CinematicSequence` contract.

## Deliverables

- `chapter1_opening_cinematic_marketing_master.mp4` — 24.05 seconds, 1920x1080, 16:9, original generated audio.
- `chapter1_opening_cinematic_gameplay_opening.mp4` — 20.05 seconds, 1920x1080, 16:9, original generated audio, ending directly in active formation space.
- `myriad_of_dragons_opening_keyframe.png` — loose identity/color reference.

Container checks confirm both files contain video and audio at the requested resolution and duration range.

## Exact model/settings

- Model: `seedance_2_5` (Seedance 2.5)
- Mode: `omni_reference`
- Reference role: backend-mapped `image_references`
- Aspect ratio: `16:9`
- Resolution: `1080p`
- Bitrate mode: `high`
- Marketing duration: `24` seconds
- Gameplay duration: `20` seconds
- Original audio: enabled for both
- Preset: none; direct model generation
- Marketing job: `5832dcdb-f8aa-4900-8b25-87cdd3c26638`
- Gameplay job: `2a9c8359-6c79-4fca-aa87-8edd5d14f1bf`
- Input media: `443e0aa5-9a7a-4049-933d-b31a655e894d`
- Seed: server-managed and not exposed by the Higgsfield response.

## Shot timing sheet

### Marketing master — 24 seconds

| Time | Beat | Camera/action |
|---|---|---|
| 0–4s | World in danger | Wide threatened empire/border battlefield, immediate aerial dive and lateral travel through smoke, fire, ash, banners and magical light. Titan-vein fissures glow beneath broken ground. |
| 4–9s | Threat reaches stronghold | Continuous travel through masonry, cloth and sparks into the gate; divine-legion pressure breaks a defensive element with weighted stone, dust, light and shockwave response. |
| 9–15s | Player responsibility | Push-through and short orbit reveal of Lightbringer beside Ironclad Sentry; grounded armor, cloak, weapon readiness, eye-line, smoke and reflected embers. |
| 15–20s | The decision | Lightbringer raises command; garrison forms readable ranks; blue-gold command/defensive energy traces across the ground and answers the attack. |
| 20–24s | Gameplay transition | Low camera drive toward active battlefield/formation space; moving banners, smoke, sparks, spell light and rank silhouettes continue into the settle. |

### Gameplay-opening version — 20 seconds

| Time | Beat | Camera/action |
|---|---|---|
| 0–3.5s | World in danger | Wide storm-dark battlefield, aggressive dive/lateral tracking, fissures, smoke, fire, banners and distant troops. |
| 3.5–7.5s | Breach | Travel through foreground debris into the gate; defensive break under prologue-consistent pressure, with stone/dust/light response. |
| 7.5–12.5s | Player responsibility | Dynamic reveal of Lightbringer and Ironclad Sentry, with moving cloth, armor, weapons, smoke and reflected light. |
| 12.5–16.5s | Decision | Command raise, garrison ranks answer, blue-gold defensive/command energy crosses the ground. |
| 16.5–20s | Handoff | Low drive toward active formation space; ends while banners, smoke, sparks and rank silhouettes are still moving. |

## Narrative authority used

The prompts use only the existing prologue “The Broken Throne” and tutorial authority: Artazostre’s death, Kain’s rupture of world order, the open Titan-veins across Boiotia, Olympus counting the vacuum, the ash-border garrison, Lightbringer, Ironclad Sentry, and the instruction to form ranks. No new named character, reward, mechanic, schedule, price, or gameplay claim was added.

Source identity artwork was the existing Chapter 1 Opening composite built from:

- `Assets/Resources/Cinematics/Chapter1/Opening/OPEN_01_SKY_WEATHER_BG.png`
- `OPEN_02_MOUNTAINS_FAR.png`
- `OPEN_03_FORTRESS_MID.png`
- `OPEN_04_BRIDGE_FOREGROUND.png`
- `OPEN_05_THREAT_FG.png`
- `OPEN_06_ATMOS_LIGHT_FX.png`

## Exact prompts

### Marketing master

```text
Create a premium original 24-second 1920x1080 16:9 Chapter 1 opening cinematic for Myriad of Dragons, using the supplied artwork only as a loose visual identity and dark blue-gold color reference. Freely reconstruct and extend a moving 3D world; do not preserve the source composition and do not make a slideshow. Narrative authority is the existing prologue 'The Broken Throne': Artazostre is dead, Kain tore a hole in the order of the world, the Titan-veins run open across Boiotia, Olympus is counting the vacuum, and the border garrison is ash and Ironclad Sentry's soldiers. Lightbringer says: 'Then we find out what your garrison is worth. Form your ranks, Sentry. I will form mine.' Do not show readable dialogue or invented text; express the story visually.

TIMELINE AND CAMERA:
0.0-4.0s — WORLD IN DANGER. Start wide over a storm-dark threatened empire and ruined fortress/border battlefield. Immediately dive forward and laterally through smoke, fire, wind, ash, embers, banners, distant troops and magical light. The Titan-vein fissures glow under broken ground; the atmosphere changes continuously. No static hold.
4.0-9.0s — THREAT REACHES THE STRONGHOLD. Continue the camera through foreground shattered masonry, torn cloth and sparks into the gate and battlement. Show pressure at the border: a defensive element breaks under a forceful original spell strike or shockwave, stone fragments and dust respond with believable weight, fortress lights flare, distant hostile silhouettes press through smoke. The event must be consistent with Olympus/divine-legion pressure, not a new named enemy or new lore.
9.0-15.0s — THE PLAYER'S RESPONSIBILITY. Reveal Lightbringer, the approved Paladin protagonist, grounded on the battlement beside Ironclad Sentry, the approved Orc King garrison commander. Use a dynamic push-through and short orbit/over-shoulder reveal, not a portrait. Animate cloak and armor weight, weapon/staff readiness, eye-line toward the breach, smoke wrapping the silhouettes, embers reflecting on metal, and magical light responding across stone. Preserve believable scale and human weight.
15.0-20.0s — THE DECISION. Lightbringer raises a command and the garrison answers: banners snap, soldiers shift into readable rank silhouettes, a controlled blue-gold command energy traces across the ground, and a defensive spell or formation signal answers the attack. Use anticipation, decisive impact, and recovery; keep the action fast and legible, with camera travel and a compact orbit around the forming line. Do not invent a named mechanic or display gameplay UI.
20.0-24.0s — SEAMLESS GAMEPLAY TRANSITION. Drive the camera low toward the open battlefield/formation space. End on active ground with moving banners, drifting smoke, sparks, spell light and rank silhouettes; the world continues subtle motion and the frame feels ready for the first tutorial battlefield. No still castle hold, no title card, no logos, no UI, no prices, no rewards, no readable invented text.

VISUAL TARGET: premium rendered 3D dark-fantasy game cinematic; detailed stone, metal, armor, cloth, ash, smoke, fire, debris and magical effects; full foreground/midground/background occlusion; fast camera choreography, aggressive tracking, perspective change, volumetric light, controlled motion blur and readable silhouettes. Never hold any static image longer than 0.5 seconds. No slow Ken Burns zoom, no floating 2D layers, no gentle pan, no rubbery/melting geometry, no duplicate limbs, no random shake, no franchise characters, logos, copied shots, or old teaser material.

AUDIO: original synchronized sound design only. Begin with wind and fast camera whoosh; build low environmental rumble, distant battle, banners, ash and stone impacts; add a supported original divine/magical pressure tone and armor/cloth movement; hit the 4-9s breach with a deep shockwave and debris; give Lightbringer's reveal a grounded command swell; rise into a decisive formation/defensive energy impact; finish with a restrained tonal bed, battlefield air and a clean transition tail. No copyrighted music, dialogue, franchise sounds, or copied teaser audio.
```

### Gameplay-opening version

```text
Create an original premium 20-second 1920x1080 16:9 gameplay-opening cinematic for Myriad of Dragons, using the supplied artwork only as a loose identity and dark blue-gold color reference. Freely reconstruct a moving 3D world; do not preserve the source composition and do not make a slideshow. Use only the existing Chapter 1 prologue 'The Broken Throne' authority: Artazostre is dead, Kain tore a hole in the order of the world, the Titan-veins run open across Boiotia, Olympus is counting the vacuum, and the border garrison is ash and Ironclad Sentry's soldiers. The approved Lightbringer/Paladin protagonist answers the breach with Ironclad Sentry. No readable dialogue or invented text.

TIMELINE:
0.0-3.5s: wide storm-dark threatened empire and ruined border battlefield; immediate aggressive aerial dive and lateral tracking through smoke, fire, ash, embers, banners, distant troops and magical light. Titan-vein fissures glow under broken ground; continuous environmental motion.
3.5-7.5s: camera travels through shattered masonry, torn cloth and sparks into the gate; a defensive element breaks under a divine-legion pressure spell or shockwave consistent with the prologue, with physically weighted stone, dust and fortress-light response.
7.5-12.5s: dynamic push-through and short orbit reveal of Lightbringer, the approved Paladin focal subject, beside Ironclad Sentry, the approved Orc King commander. Grounded scale and weight: cloak, armor, weapon/staff readiness, eye-line, smoke and reflected embers all move.
12.5-16.5s: Lightbringer raises a command; the garrison answers into readable rank silhouettes. A controlled blue-gold command/defensive energy traces across the ground and answers the attack. Fast anticipation, impact and recovery; no invented mechanic or UI.
16.5-20.0s: low camera drive directly toward the active battlefield/formation space. End on moving banners, drifting smoke, sparks, spell light and rank silhouettes with the camera still settling forward, cleanly ready for the first playable tutorial battlefield. No title card, castle still, UI, prices, rewards, readable text, logos or gameplay claims.

VISUAL: premium rendered 3D dark-fantasy game cinematic with detailed stone, metal, armor, cloth, smoke, fire, debris and magic; real foreground/midground/background occlusion; fast camera choreography, perspective change, volumetric light, controlled motion blur, readable silhouettes and no static hold longer than 0.5 seconds. No slow Ken Burns movement, slideshow, floating 2D layers, rubbery geometry, duplicate limbs, random camera shake, franchise characters, copied shots, old teaser material, copyrighted music or dialogue.

AUDIO: original synchronized sound design only: wind and camera whoosh, rising low battlefield rumble, distant troops and stone impacts, original divine/magical pressure, armor and cloth, deep breach shockwave, command swell, formation impact and a clean gameplay handoff tail. No copyrighted music, dialogue, franchise audio or copied teaser audio.
```

No old teaser, copyrighted music, copied dialogue, franchise characters, franchise logos, copied shots, UI, prices, rewards, or gameplay claims were used.
