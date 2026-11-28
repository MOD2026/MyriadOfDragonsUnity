# Beta quality bar v1 (owner-approved 2026-10-20; source AD-60; Phase 2 approved)

A screen is "beta-ready" only when it passes every rule below that applies to it. CC13 checks each from captures and a 3-frame filmstrip (t=0, 1, 2 s).

| # | Rule | Technique | Owner room |
|---|---|---|---|
| 1 | At least 3 ambient motion elements per screen | particles, flags, smoke, water (CR-349/351) | CR |
| 2 | Every important tap shows feedback within 0.1 s | scale/glow tween (CR-349) | CR |
| 3 | Screen transitions 0.20-0.25 s, eased | tween/crossfade (CR-349) | CR |
| 4 | No static hero card screen | figure shader breathing + rim light (CR-351) | CR |
| 5 | Empire always has moving elements | smoke, torches, banners, workers | CR |
| 6 | World Map water animates | UV-scroll shader on lakes/river (CR-352) | CR + MT |
| 7 | Clouds/fog drift slowly | cloud-shadow layer, painted fog of war (CR-352) | CR |
| 8 | No text directly on noisy art | shadow/outline or plate window | all |
| 9 | Decorative plates only around controls | chrome diet (WH/CR passes) | WH, CR |
| 10 | Buildings show state | smoke, window light, banners (CR-351) | CR |
| 11 | Card reveals contain motion and light | Phase 2: WH-202 | WH |
| 12 | Foreground/mid/background depth on every scene | parallax, vignette, haze, shadows (CR-349) | CR |

Phase 2 (approved): premium reveal and detail motion for 6-star and 7-star cards, from existing art (premium figure variants, shader, particles, tween). Hand-made or generated animation clips are NOT approved until the owner sees counts and size budget.
Post-beta: rigged/clip animation for the full roster.
