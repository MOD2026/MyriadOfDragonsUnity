# Android asset pack plan (plan only, nothing implemented)

Written 2026-10-22 by MT after the MT-106 size build. Status: PLAN. No code, no project settings and no folders move until the owner approves.

## 1. Where the size stands

| Build | AAB bytes | Packed assets (build report) |
|---|---:|---:|
| 2026-10-22 00:29, before the texture policy | 393,298,826 | 527.1 MB |
| 01:25, ASTC 8x8 outside the hero folders, Pilot3D out of Resources (CR-402) | 267,674,560 | 314.0 MB |
| 01:52, 1024 px for five full-screen folders (MT-106) | **248,477,339** | **283.3 MB** |

Play's limit is 200 MB for the base module's compressed download. The AAB is about 237 MiB in total and every byte is still in the base module, so the base module is **about 40 to 50 MB over**. This is an estimate from the AAB size. It has not been measured with bundletool, which is not installed (download awaiting the owner's yes: `bundletool-all-1.18.3.jar`, 32,520,401 bytes, from the official google/bundletool release).

Textures are the bulk: 495 MB of the original packed assets, 285.9 MB after the policy. Everything under `Assets/Resources/UI` is 234.9 MB of the 283.3 MB. The rest of the AAB is code, native libraries and the Unity runtime.

## 2. Two ways to get under 200 MB

**A. More texture cuts (no code change).** Already applied: 8x8 outside the hero folders, 1024 px for StoryBackdrops, Battle, Empire states and building shells, CC10, ExpeditionKit. Remaining candidates, with the measured size today (hero folders were excluded on the owner's instruction):

| Folder | Packed MB | Note |
|---|---:|---|
| CardArt | 24.8 | hero art, 6x6, already 1024 px |
| UI/Standees | 24.6 | hero art; the animation sheets are 3240 px wide at 2048 |
| UI/Empire | 20.3 | Fx sheets (2048 px) remain |
| UI/Effects | 13.9 | 21 sprite sheets of 1.2 to 1.3 MB each |
| UI/CardTiles | 8.9 | hero art |
| UI/Portraits | 5.7 | hero art |
| UI/Cards3DV1 | 5.5 | hero art |

Cutting Effects and the Empire Fx sheets to 1024 px would save roughly 10 to 12 MB. That is not enough on its own, which is why section 3 exists.

**B. An install-time asset pack (Play Asset Delivery).** Content in an install-time pack is downloaded with the app and is available at first launch, but it does not count against the 200 MB base module. Install size and download size are unchanged for the player. Limits to confirm at implementation time: each pack has its own size cap and the sum of all packs has a cap far above this project's needs.

## 3. What would move

Choose folders that are large, that are loaded from few call sites, and that are not needed before the first frame:

| Folder | Packed MB | Files that load it (Resources.Load call sites) | First-frame need |
|---|---:|---:|---|
| UI/Effects | 13.9 | 1 | no |
| UI/StoryBackdrops | 7.4 | 2 | no (story screens) |
| Cinematics | 2.5 packed (10 MB on disk; optional videos are already outside Resources in `Assets/CinematicsOptional`, 120 MB) | 3 | no |
| UI/Standees animation sheets | about 18 of the 24.6 | 9 | partly (Home) |
| UI/Empire Fx | about 6 of the 20.3 | 10 | Empire screen |

Moving Effects, StoryBackdrops and Cinematics frees about 24 MB. With the Standees animation sheets about 42 MB. That is the order of the gap, so the base module reaches roughly 195 to 205 MB. The numbers need the bundletool measurement before anyone commits to this route.

## 4. How the content moves

Resources content cannot live in an asset pack. The moved folders leave `Assets/Resources` and become **Addressables** groups delivered by an Android asset pack (Unity 6: Addressables with the Play Asset Delivery build path, or Google's Play Asset Delivery plugin). This must be verified against the Unity 6000.5 package versions before implementation; it is the first task of the work.

1. Add the Addressables package and the Play Asset Delivery integration; create one group per pack (`ui_effects`, `story_backdrops`, `cinematics`).
2. Move the folders out of `Assets/Resources` (the importer postprocessor `CardArtImportSettings` keys on `/Resources/` paths, so its rules must be re-keyed to the new paths or the textures lose the 8x8 and 1024 settings).
3. Replace each `Resources.Load` of a moved path with an Addressables load. The loaders are synchronous today; the new calls are asynchronous, so each of the 6 files needs a loading step or a preload before its screen opens.
4. Keep the editor and EditMode paths working: tests run without a player, so a thin `AssetSource` wrapper must fall back to `AssetDatabase` in the editor.
5. Build settings: `buildAppBundle` stays on; the pack delivery type is install-time.

## 5. Risks

- **Synchronous to asynchronous loading** is the main risk: a missed call site shows a blank sprite on first use. Mitigation: a test that scans `Assets/Scripts` for `Resources.Load` of any moved path.
- **Editor and EditMode parity:** asset packs only exist in a built bundle. Mitigation: the wrapper in step 4 and one player smoke run per release.
- **Importer settings drift:** moving folders silently drops the ASTC and max-size rules. Mitigation: re-key the postprocessor and compare the packed table before and after.
- **Build time and tooling:** the Addressables content build adds a step, and the Bee/il2cpp build already fails now and then on a Windows file-lock ("Access is denied") that goes away on a retry.
- **Play review:** asset packs are standard, but the first upload with packs needs a clean internal-test pass.
- **Unverified:** exact Unity 6000.5 package names and menu paths. Treat section 4 as a plan, not a recipe.

## 6. Test steps

1. Install bundletool and measure `get-size total` on APKs built from the current AAB (the baseline) and the base-module size.
2. After the move: rebuild the measure AAB, run `BuildReportDump`, and confirm the base module is under 200 MB and the pack holds the moved folders.
3. EditMode: the new scan test (no `Resources.Load` of a moved path), the existing UI tests.
4. Player smoke route (`tools/cc13_build_smoke.ps1`) on an Android device build: Home, Empire, Story, Battle with effects, Cinematics.
5. Play internal testing track upload.

## 7. Decision needed

Approve one of: (A) more texture cuts including the Effects and Empire Fx sheets; (B) the install-time asset pack as in sections 3 and 4; (A then B if A is not enough). And approve the bundletool download so the base module is measured, not estimated.
