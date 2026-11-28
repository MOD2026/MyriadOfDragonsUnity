# Android asset-delivery plan — 2026-10-19

## Scope and evidence

This is a read-only delivery plan; it does not refactor the runtime loader or change Android publishing settings.

The measurement BuildReport captured on 2026-10-19 reported:

- Result: `Succeeded`
- Reported total size: `1,529,427,213` bytes (`1,458.58 MiB`)
- Reported errors/warnings: `2` / `66` (the generated AAB is measurement-only and must not be distributed)
- Report file: `handover/FR101_BuildReport_2026-10-19.txt`

The folder sizes below are source-file sizes under `Assets/Resources`. They are useful for ranking candidates, but are not a substitute for the final compressed AAB/PAD size measurement.

## Recommended pack candidates

| Candidate | Source folder | Files | Source size | Delivery recommendation | Why it is a good candidate |
|---|---|---:|---:|---|---|
| Standee figures | `Assets/Resources/UI/Standees/Figures3D` | 202 | 66.09 MiB | On-demand by feature; keep only the small launch set install-time | Largest single visual group. Social, Guild, ranking and other screens load figures only when those screens are opened. |
| Story backdrops | `Assets/Resources/UI/StoryBackdrops` | 58 | 63.08 MiB | Install-time Chapter 1/tutorial; on-demand packs for Chapters 2–10 | Backdrops are naturally chapter-scoped and are loaded by chapter/sequence rather than globally. |
| Empire terrain | `Assets/Resources/UI/Empire/Terrain` | 2 | 47.00 MiB | Install-time if Empire Home is part of first-session flow; otherwise fast-follow/on-demand | Large terrain textures are needed by the Empire scene but do not need to be in every first-session path. |
| Cinematics | `Assets/Resources/Cinematics` | 27 | 18.07 MiB | Install-time Chapter 1 opening; on-demand Victory and later chapters | Video payload is large and episodic. The opening is needed for the first-session review; later videos should not inflate the base module. |
| Other UI backdrops | `Assets/Resources/UI/Backdrops` | 43 | 5.36 MiB | Bundle with their owning feature pack | Smaller saving, but low-risk grouping with feature-specific screens. |

### Story backdrop split by chapter

| Pack | Source size |
|---|---:|
| Chapter 1 (`Chapter1_*`, `UX37_CH1_*`) | 8.36 MiB |
| Chapter 2 | 2.59 MiB |
| Chapter 3 | 6.50 MiB |
| Chapter 4 | 6.94 MiB |
| Chapter 5 | 6.82 MiB |
| Chapter 6 | 6.64 MiB |
| Chapter 7 | 6.07 MiB |
| Chapter 8 | 6.92 MiB |
| Chapter 9 | 5.81 MiB |
| Chapter 10 | 6.33 MiB |

The recommended first install keeps Chapter 1 and the minimum tutorial assets. Chapters 2–10 can be delivered as separate labeled groups when the corresponding chapter is unlocked.

## Runtime load sites and refactor cost

`Resources.Load` assets cannot simply be placed into an Addressables/PAD asset pack and continue to work unchanged. Each load site needs an addressable key/label and an asynchronous load path (or a controlled compatibility adapter).

| Candidate | Current production load sites | Refactor implication |
|---|---|---|
| Story/chapter backdrops | `Assets/Scripts/Story/StoryBackdropByChapter.cs:48-52` resolves a chapter/sequence path and loads a `Sprite`; `Assets/Scripts/UI/GameBootstrap.cs:8643-8644` loads `UI/Backdrops/Arenas/...` and falls back to `Story/Backgrounds/...`; `Assets/Scripts/UI/RuntimeBackdropLibrary.cs:101,166-174` loads backdrop and reduced-motion variants. | Replace the synchronous resolver with an async addressable handle, retain a fallback/placeholder, and release the handle when the story surface changes. Chapter labels should map to separate groups. |
| Empire terrain | `Assets/Scripts/UI/EmpireBaseMap.cs:411-412,435-439` probes and loads the ground texture; `Assets/Scripts/UI/EmpireLivingSceneView.cs:168,386` resolves and loads the active ground; `Assets/Scripts/UI/WorldMapReviewKit.cs:148` loads the world-map backdrop. | The terrain selector must await the addressable before constructing the scene. Keep the existing path resolver as the key-generation layer, but remove direct `Resources.Load` from the production path. |
| Cinematics | `Assets/Scripts/UI/ChapterCinematicManifest.cs:83-86` calls `Resources.Load<VideoClip>`; `Assets/Scripts/UI/GameBootstrap.cs:1915-1934,1961-1966` defines the Chapter 1 video keys and selects the current opening stage. | Convert the manifest to addressable video keys and await/download the chapter pack before playback. Preserve a clear “not downloaded” state and the existing optional/mandatory distinction. |
| Standees | `Assets/Scripts/UI/StandeeVisual.cs:29` resolves a figure by card ID; `Assets/Scripts/UI/ChatSocialPresenter.cs:285`; `Assets/Scripts/UI/FriendsPresenter.cs:403,415`; `Assets/Scripts/UI/GuildHallManagementPresenter.cs:299,392,480` load standee sprites by feature. | Group figures by feature or rarity label; use async loading with a placeholder so social/guild screens do not block the base scene. |

## Addressables + Android PAD suitability for Unity 6000.5

This is the right long-term path for these categories, subject to a small proof-of-concept first. Unity documents `Addressables for Android` as the package that packs Addressables groups into Android asset packs, and lists the package as compatible with the Unity 6000.0 family. Unity’s Android asset-pack documentation also states that custom packs allow delivery-mode control, while custom packs used with Addressables require the Addressables/PAD integration or an equivalent extension.

Recommended implementation sequence:

1. Add `com.unity.addressables` and `com.unity.addressables.android` versions supported by the project’s Unity 6000.5 package lock.
2. Prove one small group first: `Cinematics/Chapter1/Opening` or Chapter 2 backdrops.
3. Replace one loader behind an interface, with a `Resources.Load` fallback only during migration.
4. Validate clean install, first launch, offline launch after download, chapter unlock, pack-not-installed behavior, and release AAB inspection.
5. Only then migrate the larger Standee and Empire groups.

The main risk is not the pack declaration; it is the synchronous `Resources.Load` contract. The runtime must become asynchronous and must manage dependencies and release handles. Unity-generated asset packs do not provide the same delivery-mode control as custom packs, so the chapter/feature labels should be designed before the first production migration.

## Estimated base-module size

The five primary candidates total approximately **227.06 MiB of source files**:

- Story backdrops: 63.08 MiB
- Empire terrain: 47.00 MiB
- Cinematics: 18.07 MiB
- Standees: 93.55 MiB
- Other UI backdrops: 5.36 MiB

Using the BuildReport total as the baseline, a simple source-byte upper-bound estimate is:

`1,458.58 MiB - 227.06 MiB = approximately 1,231.51 MiB`

This is **not a guaranteed Play download size**. Unity texture/video compression, shared dependencies, native data, and pack overhead can materially change the result. The release estimate must be measured again after the Addressables/PAD proof-of-concept, using the final AAB and bundletool/Play Console size reports.

## References

- Unity Manual — [Addressables for Android](https://docs.unity3d.com/ja/current/Manual/com.unity.addressables.android.html)
- Unity Manual — [Asset packs in Unity](https://docs.unity3d.com/cn/2023.2/Manual/android-asset-packs-in-unity.html)
- Unity Manual — [Set up Play Asset Delivery](https://docs.unity3d.com/cn/2023.2/Manual/android-asset-packs-set-up.html)
