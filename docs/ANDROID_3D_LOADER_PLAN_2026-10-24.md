# CR-440 step (a): the 3D Home on Android from baked assets: PLAN (no implementation yet)

Status: plan for CC13. Step (b), the implementation and two frames during a camera move, does not start until CC13 approves CU-131's numbers (triangles, texture MB, AAB size). Everything below was read from the current code; nothing was run for this plan.

## 1. How the 3D Home gets its models today (the seam)

- `EmpireWorldPilot.LoadPilotModels()` (`Assets/Scripts/UI/EmpireWorldPilot.cs`, ~line 430) returns the model templates. In a player it reads `PilotModelRuntime.Models()`, i.e. the delegate `PilotModelRuntime.Provider` (`Assets/Scripts/UI/PilotModelRuntime.cs`). Nothing else decides where the models come from.
- Only the Windows-only assembly `MyriadOfDragons.Showcase` sets that delegate (`PilotRuntimeLoader`, glTFast, reads `<exe>\Pilot3D`). On Android no provider exists, `PilotModelRuntime.Ready` is false, `LiveCastleStudio` returns null, and the Home stays the sprite Home.
- The live castle (`LiveCastleStudio`, World Map and Home) and the diorama props use the same `PilotModelRuntime.Models()` list and look models up by NAME (`EmpireWorldPilot.PickCastle` / `PickModel`: `Castle_S1_hero` ... `Castle_tencent_v31_hero`, `Barracks_tencent_v31_multiview_hero`, `Gate_tencent_v31_multiview_hero`, and the props `Well`, `WagonCrates`, `MarketStall`, `TrainingDummy`, `BannerPole`, `TreeAutumn`, `TreeDead`, `pine_1`, `rock_1`..`rock_3`; the list is `PilotRuntimeLoader.Wanted`).

So the whole job is: provide the same list of inactive template GameObjects from baked assets, behind the same delegate. The camera, sway, diorama, tier logic and the no-fake-parallax change do not move.

## 2. Design

New file `Assets/Scripts/UI/BakedHomeModels.cs` (Runtime assembly, all platforms):
- `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`: if `DeviceTiers.Current` is Mid or High and `PilotModelRuntime.Provider` is still null (the Windows dev loader, when it finds a `Pilot3D` folder, registers first and wins), load `Resources.LoadAll<GameObject>("Baked3D")` ONCE, parent the instances' templates under one inactive holder (same pattern as `PilotRuntimeLoader`), and register `PilotModelRuntime.Provider`.
- Low tier: do not load anything (no memory spent), the Home stays the sprite Home as today.
- The Windows path stays exactly as is (`PilotRuntimeLoader` and its `Pilot3D` folder). A Windows build with a `Pilot3D` folder keeps using glTFast; a Windows build without it, or Android, uses the baked prefabs.
- Names: the baked prefabs must keep the names in `PilotRuntimeLoader.Wanted` (the lookup is by name). If CU-131 names them differently, the mapping is one small table in `BakedHomeModels`, not a change in the Home code.
- A test (EditMode): given a set of named prefabs the provider returns them, Low tier returns nothing and loads nothing, an existing provider is not overwritten, and every name in `Wanted` that is missing from `Resources/Baked3D` is reported by one helper (so a missing prop is a visible test failure and not a silently empty Home).

## 3. Files I will change in step (b)

| File | Change |
|---|---|
| `Assets/Scripts/UI/BakedHomeModels.cs` (new) | the loader described above |
| `Assets/Scripts/UI/PilotModelRuntime.cs` | doc comment only (a second provider now exists); behaviour unchanged |
| `Assets/Scripts/UI/EmpireWorldPilot.cs` | none expected. Only if the baked materials need a different texture lookup (section 4, material) |
| `Assets/Tests/Editor/BakedHomeModelsTests.cs` (new) | the tests above |
| `Assets/Resources/Baked3D/` | CU-131's prefabs (CU imports; I do not ingest) |
| `docs/PERF_BUDGET_2026-10-22.md` | the Android numbers once measured |

NOT changed: `PilotRuntimeLoader` (Windows dev path), the `MyriadOfDragons.Showcase` asmdef (it stays Windows-only, so glTFast never enters the Android build), the diorama, the camera and the kill switches.

## 4. Risks

1. **IL2CPP stripping.** The loader uses `Resources.LoadAll<GameObject>` (assets in Resources are always kept), a plain `Func<GameObject[]>` delegate (no reflection) and `Shader.Find` for shaders that sit under `Resources/Shaders`, which are included automatically. The risks that remain are the SHADERS of the baked materials: a prefab imported from GLB usually references the glTFast shader graph (`glTF/PbrMetallicRoughness`), which a player build strips unless it is in Always Included Shaders or referenced by a kept asset. CU-131 must bake to a shader that is in the build (the game's own `MyriadOfDragons/PilotBuilding` or Standard) or add the glTFast shaders to the list. This is the first thing to verify on a device.
2. **glTFast no longer needed on Android.** Correct: nothing in the Runtime assembly references glTFast (only `MyriadOfDragons.Showcase`, Windows and Editor). Confirm in the AAB build log that the glTFast and KTX assemblies are not in the Android build (size and stripping).
3. **Materials and textures.** `EmpireWorldPilot.ModelMaterial` copies the FIRST non-null texture of the source material (`FirstTexture` takes the first property that has one) plus its texture transform. A baked material that carries a normal map or emission before its base-colour texture could make it pick the wrong texture. Bake with the base colour in `_MainTex`, or I change `FirstTexture` to prefer `_MainTex` / `_BaseMap` / `baseColorTexture`.
4. **Mesh readability.** `TriangleCount` uses `Mesh.GetIndexCount` (works with Read/Write off), so Read/Write can stay off in the import. The impostor tool and any CPU read of the vertices would need it; I found none for the Home models.
5. **KTX2 / texture format.** AN-14 hit a black-texture problem from a required KTX2 extension in the GLB. Baked Unity textures are imported (ASTC on Android), so this does not apply to prefabs; it does apply if anyone ships GLBs.
6. **AAB size.** 179.7 of 200 MB is used. The diorama textures already add 7.5 MB (six PNGs, `Assets/Resources/Diorama`, before ASTC compression). Baked3D must fit in the remaining headroom together with CU-131's figure budget: CC13 to give the number. Load cost: loading all templates at launch spends memory on every Mid/High phone even if the player never opens the Home; if CU-131's numbers say that matters, load on first Home open instead of at launch.
7. **Memory and frame time.** Not measured on any phone. The existing standing limits (Mid 250k triangles per building, Low keeps sprites) come from `EmpireWorldPilot.TriangleBudget`, a code limit and not a measurement. I will report frame time on a device only if one is available, and say plainly when the numbers are from the PC.
8. **Load order.** The delegate must be set before the first Home build. `AfterSceneLoad` runs before the landing screen, same as the Windows loader, so there is time; a test covers "provider set before `Ready` is read".

## 5. What step (b) delivers

- The loader, the tests, and a Development Android build proof is CU's job; I deliver the code and two 1920x1080 frames taken DURING a camera move (a Windows player run forced to use the baked path, since I cannot capture from a phone). The frames come from the diorama with the same sway and orbit as today; no flat layer slides.
- I will say plainly which layers are still 2D (the HUD canvas and the level tags).

## 6. Needed from CC13 / CU before step (b)

1. CU-131's numbers: prefab names, triangle counts per model, texture MB, resulting AAB size.
2. Which shader the baked materials use.
3. Load at launch or on first Home open (section 4, risk 6).

## 7. CR-443: step (b) code written in the cr-440 worktree (NOT compiled, NOT run)

- `Assets/Scripts/UI/BakedHomeModels.cs` registers `PilotModelRuntime.Provider` from `Resources/Baked3D` on Mid and High (Low loads nothing; an existing provider, the Windows `Pilot3D` loader, is never overwritten; if nothing is found no provider is registered and the sprite Home stays).
- Names: baked `Castle_S1..S3`, `Barracks_T1/T2`, `Gate_T1/T2`, `Well`, `WagonCrates`, `TreeAutumn`, `TreeDead` are instantiated under an inactive holder and renamed to what the Home looks up (`Castle_S<n>_hero`, `Barracks_T<n>_tencent_hero`, `Gate_T<n>_tencent_hero`, props unchanged); "tencent" / `Castle_S<n>_hero` makes `IsCleanModel` true.
- Shader: every renderer gets a new material on `MyriadOfDragons/PilotBuilding` (a shader under `Resources/Shaders`, in every build) carrying the baked base texture, tiling and offset. The glTFast shader is never relied on.
- Known gaps: the Home picks a Barracks or Gate by triangle budget, not by building tier, so T1 and T2 are both candidates with the same name prefix and the heavier one wins; selecting by tier is not done. Castle stages 4 and 5 are not in the baked list, so those stages show a sprite castle until CU delivers them.
- Tests: `Assets/Tests/Editor/BakedHomeModelsTests.cs` (6 tests). Unity was not run for this change (no Library in cr-440); FR runs the class when it ports.
