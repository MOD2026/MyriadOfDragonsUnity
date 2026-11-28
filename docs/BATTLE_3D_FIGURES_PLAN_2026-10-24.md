# CR-428: 3D card figures in battle: PLAN (no code yet)

Status: plan for CC13 approval. Source decision: `docs/LOCKED_DECISIONS_REGISTER.md` row 2026-10-24 "3D CARD FIGURES IN BATTLE" (commit 646c67622). That row leaves the phone budget (triangles, units on screen, LOD, impostor fallback) to CR "with a measured frame time before any figure ships". Every number below is a PROPOSAL until measured; nothing here is measured on a phone.

## 1. How Battle V4 draws units today, and where 3D goes in

- Board: 3 lanes x `LaneState.MaxSlots = 3` slots per side = up to 9 units per side, **18 units on screen at once** (not 12). `BattleArenaV3View` has 9 player footprints and 18 recess glows, matching.
- A unit is a flat uGUI `Image` standee (the 2D figure art) on a plinth, placed by `BattleArenaV3Layout` in a perspective trapezoid (back row ~85 % scale, front row 100 %). `FigureMotionRig` adds breathing, cape sway (8x8 CPU-warped mesh) and the FigureMotion shader (rim light, shadow).
- Replacement point: the standee `Image` at each occupied slot. A new `BattleFigure3D` component per slot owns a live model and exposes the same slot rect, so `BattleController`, `LaneBattleResolver` and the combat HUD are untouched (logic stays in plain testable methods; the 3D view only reads state).
- Rendering approach: one dedicated battle figure camera (perspective, matched to the plate trapezoid) renders all live figures into ONE RenderTexture shown by one `RawImage` between the plinths and the combat HUD. One camera and one RT, not 18 cameras; the uGUI board, HUD, damage numbers and drag-and-drop hit areas stay as they are. Figure hit-testing keeps using the slot rects, not the meshes.
- Animation: reuse the existing motion ideas (breathe, sway, attack lunge, hit flinch) as transform-level animation on the model root. No skeletal rig is promised: Hunyuan single-image GLBs are static meshes. This must be stated to the owner: figures will pose and move as whole bodies, not walk or swing a weapon.

## 2. Phone budget (proposal, to be measured)

| Item | Proposal | Why |
|---|---|---|
| Triangles per figure | Mid 4k, High 8k | Home castle budget today is 250k per building on Mid; 18 figures x 8k = 144k, same order |
| Figures live at once | up to 18 (full board) on High; on Mid only the front row of each lane live (up to 6-8), rest impostor | frame-time cap, see below |
| Texture per figure | 512 x 512 base colour (ASTC 6x6 on Android), no separate normal/ORM on Mid; 1024 on High for the premium (step 3) model only | 18 x 512 ASTC 6x6 is ~ 18 x 0.19 MB = 3.5 MB |
| Draw calls | 1 per figure (single material, shared shader) + 1 RT blit | 18 + overhead |
| Lights/shadows | one directional light, no real-time shadows; contact shadow = the existing soft blob | shadows cost more than the meshes |
| Frame time target | Mid >= 30 fps floor, High 60 fps; battle must never drop below Home's measured level | |

What I will measure (and report, avg and 1%-low): frame time with 0, 6, 12, 18 live figures on this PC at High and Mid tiers, then on a real Android device if CU/the owner provides one. Per run: triangles on screen, draw calls (Development build), texture MB, RT memory, and the one-off cost of loading a figure (first-appearance hitch). Until a phone run exists, the numbers are PC-only and I will say so; the Home perf doc already shows the PC is vsync-bound, so I will force uncapped timing for the comparison.

## 3. LOD and fallback

- Low tier, or any figure beyond the per-tier live count: **sprite impostor rendered from the same GLB** (the `CastleImpostorTool` / `LiveCastleStudio` path already does this for castles). Same pose, same lighting, so a figure can swap from impostor to live with no visible pop.
- Mid: front-row figures live, back row impostor. High: all live. Low: all impostor (equivalent to today's look but sourced from the 3D model).
- No model for a card (not generated yet): the existing 2D standee. This is the default until each card is delivered, so the feature can ship card by card.
- A kill switch (a `battle_3d_figures` flag in the release config) reverts to standees.

## 4. Evolution

- Evolution steps 0-2: base model `<card_id>`. Step 3 (final evolution): `<card_id>_premium` model (GROUP D in the register).
- Selection is a pure function `FigureModelId(cardId, evolutionStep)` with a unit test (steps 0,1,2 -> base, 3 -> premium; missing premium falls back to base, then to the 2D standee).
- The 2D `_premium` art stays as the card-face look and Low-tier fallback, as the register says.

## 5. Loading plan and size

- Budget facts: Play download limit 200 MB, currently 179.7 MB, i.e. ~20 MB free for everything. I have not seen a per-figure size yet. A decimated 4k-tri GLB with a 512 texture is roughly 0.3-0.6 MB (KTX2/Basis) by my estimate, which is unverified: **ask CU for the real per-figure budget and a sample**.
- Rough count: base figures for the full card set plus 81 premium models (66 + 15). At 0.5 MB each, 200 figures = ~100 MB, which does not fit in 20 MB.
- Recommendation: do NOT pack all figures in the AAB. Pack only the starter deck and chapter-1 enemies (target <= 8 MB) and deliver the rest as an on-demand/asset-pack download (Play Asset Delivery install-time or fast-follow packs per chapter), or fetch per battle from the server when the deck is chosen. Decision needed from CC13/CU/BE; it also depends on the closed-test server truth (network modules are off in the closed test, so the closed test can only use packed figures).
- Loader: glTFast runtime load (already used for the pilot on Windows). Caveat: today the glTFast assembly is Windows-only so nothing enters the Android AAB. Using it in battle on Android means adding glTFast to the Android build (size and IL2CPP stripping check), or baking figures to Unity prefabs/meshes at import time instead (preferred for packed figures: no runtime GLB parse, smaller load hitch). This is the biggest technical risk.
- Preload the 6-9 figures of the two decks while the battle intro plays; show the standee until the figure is ready.

## 6. Effort and rooms

| Work | Days | Room |
|---|---|---|
| Decimation, texture bake to 512/1024, import settings, size report for N figures | 2-3 (then per batch) | CU (batch tooling exists: `optimize_glb.ps1`) |
| Impostor render per figure (sprite from the GLB, same pose) | 1-2 (reuse castle tool) | GUI, tooling by CR |
| `BattleFigure3D`, figure camera + RT, slot sync, tier/LOD logic, model-id function, flag, fallbacks | 4-5 | CR |
| Android loading path decision (bake to prefabs vs glTFast on Android) + AAB size check | 2 | CR + CU (build) |
| Animation pass (breathe/lunge/flinch/death), hit effects on RT | 2 | CR (owner judges the look) |
| Measurement: PC tiers, Dev build counters, one real phone | 1-2 (phone from CC13/owner) | CR |
| Tests (model-id selection, fallback chain, tier counts, flag off = standees) | 1 | CR |

Total CR ~ 10-13 working days for a first shippable slice (starter deck figures, Mid/High live, Low impostor), plus CU decimation per batch. The rest of the cards follow as models are generated and decimated, with no further code.

## Open questions for CC13

1. Per-figure size budget and the pack-vs-on-demand decision (section 5).
2. Is a real Android phone available for measurement? Without one, the Mid/Low numbers are guesses.
3. The owner must accept "whole-body animation only" (static GLBs, no rig).
4. 18 units on screen, not 12: confirm the proposed Mid cap (front row live only).
