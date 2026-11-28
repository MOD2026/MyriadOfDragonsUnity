# RC4 size breakdown

## Build

- HEAD at build start: `0b446479ed7bf446dc971507c2ce824b9cb23d86`
- Build result: `MEASURE SUCCESS`
- AAB: `Builds/Android/measure/MyriadOfDragons_MEASURE.aab`
- AAB bytes: `190,701,711` (190.7 MB decimal)
- Play download maximum: `188.7 MB`
- Play limit: `200 MB`; margin: `11.3 MB under`
- Burst was temporarily disabled for the build and the temporary setting was removed afterward.

## Packed-assets report limitation

`handover/FR101_BuildReport_2026-10-19.txt` was refreshed by the build with `DetailedBuildReport`. Its `packedAssets` reflection output contains shortPath and overhead only; `path`, `size`, `role`, `id`, `packedSize`, and `sourceAssets` were unavailable. Therefore a truthful top-60 packed-asset table cannot be reconstructed from this report. No asset ranking is invented here.

The report recorded `totalErrors=2` and `totalWarnings=101` despite `MEASURE SUCCESS`; these are build-report diagnostics and need separate review.

## Baked3D inventory

The generated runtime set contains 11 prefabs, 11 mesh assets, 11 materials, and 11 PNG textures under `Assets/Resources/Baked3D`. The generated files were committed in the Baked3D asset commit. Per-asset packed sizes and texture formats are **UNAVAILABLE** from the current report because the required packed-asset fields were not emitted.

| Set | Count | Packed mesh size | Texture format/dimensions | Materials/shaders | Evidence |
|---|---:|---|---|---|---|
| Baked3D runtime assets | 11 prefabs / 11 meshes / 11 materials / 11 textures | UNAVAILABLE | PNG source; packed Android format unavailable | 11 generated materials; packed overhead unavailable | `Assets/Resources/Baked3D/`, builder log |

No `.glb` files were found under `Assets/Resources`.

## Growth versus CU-152

CU-152 reference: 184.7 MB Play download. RC4 Play maximum: 188.7 MB. Difference: **+4.0 MB**.

The exact Baked3D contribution cannot be isolated from this report because packed asset sizes were not emitted. A follow-up build-report dumper must access the concrete packed-asset fields or export the Unity BuildReport through a supported serialization path.

