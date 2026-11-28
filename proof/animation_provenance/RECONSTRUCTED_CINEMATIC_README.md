# Myriad of Dragons — reconstructed cinematic proof

Visual/audio proof only; not Unity runtime acceptance.

## Deliverables

- `myriad_of_dragons_reconstructed_cinematic_master.mp4` — 4.05-second, 1920x1080, 16:9 master with original generated audio.
- `myriad_of_dragons_reconstructed_cinematic_dry.mp4` — 4.042-second, 1920x1080, 16:9 silent companion.
- `myriad_of_dragons_opening_keyframe.png` — loose identity/color reference input.

Verified from the MP4 containers: the master has video + audio; the dry companion has video and no audio.

## Exact generation settings

- Model: `seedance_2_5` (Seedance 2.5)
- Mode: `omni_reference`
- Aspect ratio: `16:9`
- Duration: `4` seconds
- Resolution: `1080p`
- Bitrate mode: `high`
- Master: `generate_audio=true`
- Dry companion: `generate_audio=false`
- Preset: none; direct model generation
- Master job: `29c689f8-8e65-48f7-ba2c-bacb9543a5f3`
- Dry job: `46b93b00-2e2f-4b60-9e63-dc4f87d2eb34`
- Input media: `443e0aa5-9a7a-4049-933d-b31a655e894d`
- Seed: server-managed and not exposed by the Higgsfield generation response.

## Exact master prompt

```text
Create an original premium 4-second 1920x1080 16:9 dark-fantasy game trailer cinematic. Treat the supplied Myriad of Dragons artwork only as a loose identity and color reference: do not preserve its composition, do not trace its arrangement, and freely reconstruct a new detailed 3D environment with new geometry.

Shot choreography: 0.0-0.45s begin on a wide atmospheric ruined fortress battlefield under a storm shelf, then execute an aggressive forward camera dive toward the battle line. 0.45-1.5s fly through foreground broken masonry, whipping torn banners, smoke, sparks, ash and magical particles; create strong foreground/midground/background separation, occlusion, perspective change and believable 3D scale. 1.5-2.75s reveal a massive original dragon-like dark-fantasy threat cresting above the fortress, with detailed scales, horn silhouette and heavy wing force; it turns decisively toward camera as an original blue-gold spell detonation strikes the battlement, lighting armor, stone and metal with changing directional highlights. 2.75-3.45s use a rapid whip-pan into a short orbit around the dragon and collapsing gate, with debris, embers, smoke, volumetric light and controlled motion blur; action must remain readable and physically coherent. 3.45-4.0s hard settle on the dragon, ruined gate and battlefield silhouettes in a strong cinematic composition while smoke, embers, cloth and magical glow continue subtle motion.

Premium rendered 3D fantasy game cinematic: rich material response on scales, armor, stone, metal and cloth; layered volumetric atmosphere; dramatic lighting; fast readable action; strong anticipation, impact and recovery. The camera must move through the world with real depth; no slow zoom, no slideshow, no floating 2D layers, no gentle pan, no rubbery/melting geometry, no duplicate limbs/wings, no random shake, no excessive fisheye distortion. Do not add UI, readable text, logos, prices, rewards, or gameplay claims. No franchise characters, music, dialogue, copied shots, or teaser audio.

Generate original synchronized sound design: fast camera whoosh, deep battlefield rumble, original dragon/creature roar and breath, wing force, spell detonation, collapsing stone and metal resonance, low-frequency cinematic impact, debris and sparks, then a restrained atmospheric tail. No copyrighted music or dialogue.
```

The dry companion used the same model, mode, reference, composition brief, aspect ratio, duration, resolution, and bitrate settings, with `generate_audio=false` and an explicit silent-companion instruction.

## Source identity reference

The input was the existing approved Chapter 1 Opening composite built from:

- `Assets/Resources/Cinematics/Chapter1/Opening/OPEN_01_SKY_WEATHER_BG.png`
- `OPEN_02_MOUNTAINS_FAR.png`
- `OPEN_03_FORTRESS_MID.png`
- `OPEN_04_BRIDGE_FOREGROUND.png`
- `OPEN_05_THREAT_FG.png`
- `OPEN_06_ATMOS_LIGHT_FX.png`

No old teaser, copyrighted music, copied dialogue, franchise characters, franchise logos, copied shots, UI, prices, rewards, or gameplay claims were used.
