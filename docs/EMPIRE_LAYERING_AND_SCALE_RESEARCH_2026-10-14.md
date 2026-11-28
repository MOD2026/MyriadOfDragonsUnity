# Empire layering, scale and tone: research and plan (CC12, 2026-10-14)

Trigger (owner): the Empire is nowhere near the reference video: NPCs walk on one layer and the buildings sit on another, the building-to-NPC ratio is wrong, and the NPCs read cute while the game is for a darker, mature audience.

## What the web research found (general community practice; NO source describes the reference game's own pipeline: UNVERIFIED for that game)
- Layer sorting alone cannot hide a character behind a painted object: sorting layers order whole sprites, not pixels (Unity forums: "Static Level Artwork walking behind things", "need help with 2d depth"; Adventure Creator 2D Sorting guide).
- Standard fixes for a PRE-RENDERED background: (1) FOREGROUND OVERLAY SPRITES: cut the parts that must cover characters (arch pillars, wall tops, canopies) as alpha-blended sprites drawn ABOVE the character layer, characters between background and overlay (Adventure Creator forum thread "layer order problems with isometric view"); (2) invisible occluder geometry that writes depth but no colour (ZWrite on, ColorMask 0) (Unity forum "Using a pre-rendered depth mask?"); (3) a pre-rendered depth map plus a depth-compare shader (the hardest to tune); (4) split tall objects into top and bottom pieces with different sort depth.
- Y-sort characters among themselves by feet position (sort point = pivot at the feet).
- Scale convention: artists use fixed reference figures ("scale men") whose size never changes across building designs (Gamerboom, "Junxue Li" isometric buildings article).
- Rise of Kingdoms advertises an "infinite zoom" from world to city (store listings): detail level changes with zoom. Lords Mobile shows more information the more zoomed in the player is.
Sources: https://discussions.unity.com/t/static-level-artwork-walking-behind-things/16908 , https://forum.unity.com/threads/need-help-with-2d-depth.349993/ , https://adventurecreator.org/forum/discussion/12926/layer-order-problems-with-isometric-view , https://discussions.unity.com/t/using-a-pre-rendered-depth-mask/38517 , https://gamerboom.com/?p=83715 .

## CC12 diagnosis of our Empire
1. LAYERING: the walkers are an overlay above one flat painting, so they can never pass behind a gate pillar, bridge arch, tower or tree. FIX = occluder layer(s) cut from the painting itself (same pixels), drawn above the walkers; plus road segments flagged 'under' (bridge decks, arches) where the walker fades while hidden.
2. SCALE: walkers are drawn about 90-110 px tall; the Gate statues are about 100 px tall: a soldier as tall as a statue breaks the ratio. A person in this scene should be about 30-38 px at 1x (the painted pedestrians in the first UX107 scene were about 25-30 px): about 50-57 px at the 1.5x default. Our figures are about TWICE too big. Making them smaller makes them harder to read, which is why the camera must go DEEPER (2.5x-3x on one district) and the art must then be NATIVE high resolution there.
3. RESOLUTION: our generators top out at 1672x941. A true 3344x1882 scene is only possible by rendering district tiles (2x2 with overlap) and stitching: PILOT one tile first.
4. TONE: the walkers must be realistic-proportioned, armoured or workwear, weathered and darker; no cute proportions. The AN video clips (owner option a) must be briefed for realistic adult proportions and subdued colours.
5. ANIMATION: video-extracted sheets (16-24 frames) rendered at 55 px tall are crisp (downscaled from 192 px).

## Tasks
GUI-71 (cut occluders + 'under' road ranges from the UX109 preview), EMP-6 (CR: occluder layer, y-sort, under-fade, walker scale constant, deeper zoom limits tied to the art), UX-123 (native detail tile pilot: top-left district), AN brief addendum (scale and tone).
