# Home baked 3D models: what happens without them, where they come from, how to place them (CR-456, 2026-10-25)

Read from code and from the files on disk. Nothing was placed, nothing was run in Unity. Sizes are GLB file sizes on disk; the Unity-side sizes are estimates (see section 4).

## 1. What the Home shows in the Android build with no baked model

Short answer: the **2D sprite Home** (the painted bare-land base with the building sprites). No crash, no empty ground.

Code path:
1. `BakedHomeModels.Auto()` (`RuntimeInitializeOnLoadMethod`, AfterSceneLoad) runs `Resources.Load<GameObject>("Baked3D/<name>")` for the 11 names in `BakedNames`. With an empty folder every load returns null, `BuildTemplates` returns null, the loader logs `[BakedHomeModels] no baked models under Resources/Baked3D: the sprite Home stays` and registers **no** provider (`BakedHomeModels.cs`, `Auto`).
2. `PilotModelRuntime.Provider` stays null, so `PilotModelRuntime.Ready` is false (`PilotModelRuntime.cs`).
3. `EmpireHomeStyle.World3DActive(tier)` is `(World3D || PilotModelRuntime.Ready) && tier != Low` (`EmpireHomeStyle.cs`). Both are false, so `EmpirePresenter` (line 138, `if (Application.isPlaying && EmpireHomeStyle.World3DActiveNow) OpenWorld3D();`) does not open the 3D Home.
4. The Home that opens is the existing Empire living scene (`EmpireLivingSceneView`): `Resources/UI/Empire/BareLandBase3D.png` as the ground plus the 2D building sprites from `Resources/UI/Empire/BuildingsV2` and `Buildings3D` (castle, Barracks, Gate, Academy ...). `Config/empire_flags.json` has `baseScene` and `homeIsEmpire` true, so this is the live Home today. The level tags, the chat lines and the HUD are unaffected.
5. Same for `LiveCastleStudio` (World Map and Home castle): `!PilotModelRuntime.Ready` returns null, the 2D castle sprite stays.

So the CU-152 finding means: the Android build ships the 2D Home, as designed for "no models". The 3D Home (diorama, Home 3D look pass CR-455, tags on plates) is simply not reachable there. The Windows dev build is different: it has `<exe>\Pilot3D` GLBs loaded by glTFast (Windows-only assembly), which is why the 3D Home looked fine in every sweep capture.

## 2. Where the baked models are supposed to come from

- **Producer of the GLBs:** AN (the 3D art room): Tencent Hunyuan 3D meshes (`...\UIUX_ART_LIBRARY_CLEAN_2026-10-04\TO_REVIEW\PILOT_3D\TENCENT\*_multiview_500k.glb` sources, 70 MB each) decimated and packed with `GLB_TOOLS\optimize_glb.ps1` (gltfpack). Outputs are in `C:\Users\zihan\.codex\GLB_TOOLS\out\` (the hero and lod1 files, the props) and the mobile variants in `C:\Users\zihan\.codex\GLB_TOOLS\in\mobile_compare_staging_2026-10-24\` (`<name>_25k_1024.glb`, `<name>_50k_1024.glb`).
- **Who bakes them into Unity prefabs:** CU (the dispatch CU-131, "bake and import"). I found **no CU-131 commit and no prefab anywhere** on disk or in git: `Assets/Resources/Baked3D/` exists only as an empty folder in `fr-integration` (the only git history for that path is my own loader commit CR-443). So the bake has not been done; CR-443 wrote the loader against names CU-131 was meant to deliver.
- The mobile 25k and 50k GLBs are **plain JPEG-textured glTF with no required extensions** (checked: `extensionsRequired` empty, `image/jpeg`), so Unity imports them with the glTFast package already in the project (`com.unity.cloud.gltfast 6.14.1`) without the KTX2 trouble AN-14 hit. The `_hero.glb` files in `out\` use KTX2/Basis (`-tc`) and are not suitable.

Triangles and sizes (measure_glb.py, GLB bytes):

| Model | 25k_1024 (tris, MB) | 50k_1024 (tris, MB) | hero (MB) |
|---|---|---|---|
| Castle_S1 | 24,998 / 1.08 | 50,000 / 1.93 | 3.91 (98,452 tris) |
| Castle_S2 | 25k / 1.19 | 50k / 2.05 | 3.98 |
| Castle_S3 | 25k / 1.10 | 50k / 2.04 | 4.08 |
| Barracks_T1 | 25k / 1.09 | 50k / 1.91 | 3.81 |
| Barracks_T2 | 25k / 1.08 | 50k / 1.91 | 3.74 |
| Gate_T1 | 25k / 1.01 | 50k / 1.69 | 3.57 |
| Gate_T2 | 25k / 1.04 | 50k / 1.76 | 3.67 |
| **7 buildings** | **7.59 MB** | **13.29 MB** | 26.76 MB |

Props in `GLB_TOOLS\out\` (one size only, not decimated for mobile): Well 0.92 MB (17,996 tris), WagonCrates 0.98, TreeAutumn 1.58 (42,638 tris), TreeDead 0.65 = **4.13 MB** for the four props in `BakedNames`. The diorama also asks for MarketStall 0.98, TrainingDummy 0.71, BannerPole 0.66 (+2.35 MB) and rocks (`rock_1..3.glb`, not measured); a prop that is not baked is simply not placed.

## 3. What must be placed where (for FR / CU; I placed nothing)

`BakedHomeModels` loads with `Resources.Load<GameObject>("Baked3D/" + name)`, so each model must be a **prefab (or a GLB imported as a GameObject) named exactly**, directly in `Assets/Resources/Baked3D/`:

| Asset to place (name in Assets/Resources/Baked3D/) | Source file (copy, do not move) | Becomes in the Home |
|---|---|---|
| `Castle_S1` | `in\mobile_compare_staging_2026-10-24\Castle_S1_25k_1024.glb` | `Castle_S1_hero` |
| `Castle_S2` | `...\Castle_S2_25k_1024.glb` | `Castle_S2_hero` |
| `Castle_S3` | `...\Castle_S3_25k_1024.glb` | `Castle_S3_hero` |
| `Barracks_T1` | `...\Barracks_T1_25k_1024.glb` | `Barracks_T1_tencent_hero` |
| `Barracks_T2` | `...\Barracks_T2_25k_1024.glb` | `Barracks_T2_tencent_hero` |
| `Gate_T1` | `...\Gate_T1_25k_1024.glb` | `Gate_T1_tencent_hero` |
| `Gate_T2` | `...\Gate_T2_25k_1024.glb` | `Gate_T2_tencent_hero` |
| `Well` | `out\Well.glb` | `Well` |
| `WagonCrates` | `out\WagonCrates.glb` | `WagonCrates` |
| `TreeAutumn` | `out\TreeAutumn.glb` | `TreeAutumn` |
| `TreeDead` | `out\TreeDead.glb` | `TreeDead` |

(`BakedHomeModels.BakedNames` is that list; the right column is `CanonicalName`. Castle stages S4 and S5 exist as 25k files too but the loader does not list them: a stage above S3 falls back to the nearest lower model through the pilot's `PickCastle`. Adding S4 means one more name in `BakedNames` and the cost in the table.)

Steps:
1. Copy the 11 source files above into a **new, empty folder outside Assets**, then import each into `Assets/Resources/Baked3D/` under its target name (glTFast imports a GLB as a prefab-like asset; or save as prefab). Import settings: Read/Write OFF, mesh compression Medium, texture max size 1024, ASTC 6x6 on Android (the project default), no animations, no cameras or lights, generate colliders OFF.
2. Keep the textures in the model's own folder (the loader reads the first texture of each material and rebuilds the material with `MyriadOfDragons/PilotBuilding`, which already lives in `Resources/Shaders`, so the glTFast shader is not needed at runtime).
3. Do NOT put the GLB files themselves in a Resources folder that is not Baked3D, and do not add `Pilot3D` (that is the Windows dev path; it would also ship every GLB in the AAB).
4. Verify with the existing `BakedHomeModelsTests` plus one new check at build time: the Android player log must show `[BakedHomeModels] 11 baked models` (and no `missing:` list), then `EmpireHomeStyle.World3DActiveNow` is true on a Mid or High tier device. A Low tier phone loads nothing by design and keeps the 2D Home.
5. The Android build step that has to be checked: the AAB must not contain glTFast or KTX runtime code from this (Resources assets only; the Showcase assembly stays Windows-only).

## 4. Size against the 15.3 MB left

Estimate per baked asset = the GLB size (a 1024 texture in ASTC 6x6 is about 0.47 MB, 0.63 with mips; 25k triangles of 32-byte vertices plus indices is about 0.6 MB; so about 1.2 MB per 25k building, which matches the GLB sizes within roughly 30 percent). Play download figures are compressed assets; ASTC textures compress little, meshes about half.

| Option | Buildings | Props (4) | Total | Left of 15.3 MB |
|---|---|---|---|---|
| **A. 25k_1024 buildings + the 4 props as they are** | 7.59 | 4.13 | **11.7 MB** | 3.6 MB |
| A + MarketStall, TrainingDummy, BannerPole | 7.59 | 6.48 | 14.1 MB | 1.2 MB |
| B. 50k_1024 buildings + the 4 props | 13.29 | 4.13 | 17.4 MB | over by 2.1 MB |
| C. hero | 26.76 | 4.13 | 30.9 MB | over by 15.6 MB |

**Answer: yes, the 3D Home fits, but only as option A (25k_1024 buildings, 11.7 MB), which leaves about 3.6 MB.** The 50k and hero variants do not fit. Conditions and risks:
- That headroom is shared with everything else that wants it. The skeletal figures cost 8.4 MB for the first barbarian package as measured raw (SKELETON_BUDGET_2026-10-25.md; the plan's shared-clip estimate is about 0.2 MB plus 0.02 to 0.04 MB per body, unmeasured): 3D Home option A plus one raw figure package is 20.1 MB, over the budget. The 3D Home and 3D battle figures cannot both ship raw; decide which one gets the space, or shrink the props.
- TreeAutumn (42,638 tris, 1.58 MB) and the other props are not decimated for mobile; with 64 trees placed (static batching, shared mesh) the per-tree triangles matter more than the file size. Decimating TreeAutumn to about 8k triangles would save about 0.5 MB and a lot of GPU time; that is an AN request, not done here.
- These are estimates. CU should report the real packed size from the build report after the import (compare the build report Resources/Baked3D line).
- Unmeasured on any phone: frame time, memory, draw calls (PERF_BUDGET_2026-10-22.md says so too). Whether the 3D Home at 25k triangles per building looks acceptable is for CC13 to judge from frames.

## 5. Next actions (not mine to do)
- CU/FR: import per section 3 into a worktree, build, read the packed size, report.
- AN: decimated TreeAutumn and the three optional props if option A plus props is wanted.
- CC13: decide 3D Home versus 3D figures for the remaining headroom.

## 6. CR-460: bringing the packed size down (editor builder; nothing run)

**Status of the inputs:** `docs/RC3_SIZE_BREAKDOWN_2026-10-25.md` (CU-155) did not exist in any worktree when I did this, so the numbers below are my estimate, not CU's measurement. Re-check them against that doc before FR ports.

**The cause (read from the glTFast package source, `Library/PackageCache/com.unity.cloud.gltfast`):** the importer never compresses textures (no `CompressTexture`, no TextureImporter for embedded images). A GLB's textures are sub-assets of the GLB and stay RGBA32 with mipmaps: a 1024 px texture is about 5.6 MB uncompressed, eleven of them about 60 MB. An `AssetPostprocessor` cannot reach a sub-asset texture, and the GLB sitting inside `Resources/Baked3D` is itself a Resources root, so those textures ship. This is very likely the Baked3D delta CU-155 found.

**The fix (candidate 1 and 2 in the order): `Assets/Scripts/BattleFigureEditor/Baked3DBuilder.cs` (+ `Baked3DTexturePostprocessor.cs`):**
- Move (do not copy) the 11 GLBs from `Assets/Resources/Baked3D/` to **`Assets/Baked3DSource/`** (outside Resources, so the GLB and its raw textures are not in the build). Keep their `.meta` files with them.
- Menu `Myriad of Dragons > Home > Build Baked3D prefabs` (`Baked3DBuilder.Build`; throws with the list if a source is missing). For each model it writes into `Assets/Resources/Baked3D/`: `Textures/<name>_texN.png` (copied through a RenderTexture, so a non-readable source works), `Materials/<name>_matN.mat` (the Home's own `MyriadOfDragons/PilotBuilding` shader; `BakedHomeModels` replaces materials anyway), `Meshes/<name>_meshN.asset` (Optimize + mesh compression Medium) and **`<name>.prefab`**, so `BakedHomeModels` keeps loading `Resources/Baked3D/<name>` with no code change.
- Texture settings (Android override, also applied by the postprocessor to anything dropped in `Resources/Baked3D/Textures`): buildings (Castle, Barracks, Gate) **ASTC 6x6, max 1024**; props (Well, WagonCrates, trees) **ASTC 8x8, max 512**; not readable; mipmaps ON (the Home camera zooms out; without mips the roofs shimmer; this costs about 33 percent more per texture, it is the one setting CC13 may veto for a smaller build).

**Expected packed total (estimate, 25k_1024 sources):**

| Part | MB |
|---|---|
| 7 building textures, ASTC 6x6, 1024, with mips (0.63 each) | 4.4 |
| 4 prop textures, ASTC 8x8, 512, with mips (about 0.17 each) | 0.7 |
| 7 building meshes, 25k triangles, compression Medium (about 0.5 each) | 3.5 |
| 4 prop meshes (Well 18k, Wagon, TreeAutumn 42.6k, TreeDead; about 0.35 average) | 1.4 |
| Materials, prefabs | under 0.1 |
| **Total** | **about 10 MB** (range 9 to 12) |

That is inside the 12 MB target and gives a Play download about 3 MB below the 197 MB goal if the RC3 base plus this delta matches. If the RC3 doc shows a different base, the total to compare is this one.

**If it is still over (candidate 3 and 4, not applied):** no 50k or hero variants are in `BakedNames` (the sources in this tree are the 25k files). The next step would be to drop Castle_S3 (0.5 MB mesh + 0.63 MB texture, about 1.1 MB), then Barracks_T2 and Gate_T2 (about 1.1 MB each): the cost is that a high-tier player sees the next lower model. TreeAutumn (42.6k triangles) is the single heaviest prop; an AN-decimated copy would save about 0.5 MB.

**Guards (`Baked3DCompressionTests`, relationships):** every texture under `Resources/Baked3D` is ASTC on Android, capped at 1024 and not readable; no GLB stays in `Resources/Baked3D`; no texture there is a GLB sub-asset; the plan is ASTC for both kinds and props are smaller than buildings. **Three of these fail on the current tree on purpose** (raw GLBs are in Resources) until FR moves the GLBs and runs the builder.

**Unverified:** whether `MyriadOfDragons/PilotBuilding` accepts the PNG-based materials without change (the loader rebuilds materials from the first texture exactly as before, so it should); the mesh sizes (estimated from vertex counts); that `Graphics.Blit` of a glTFast texture keeps alpha for the foliage (it should: ARGB32 target). Frames of the Home after the change are for CC13 to judge.
