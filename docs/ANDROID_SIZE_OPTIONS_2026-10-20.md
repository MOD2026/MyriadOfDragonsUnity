# Android size options — 2026-10-20

## Option C — feasibility only

The current client uses `Resources.Load` directly, so moving content out of `Resources` is not a
file-only change. The literal source scan of `Assets/Scripts` found:

| Resource family | Literal `Resources.Load*` references | Finding |
|---|---:|---|
| `StoryBackdrops` | 0 | Story paths are assembled/configured indirectly; the load graph must be traced from `StoryBackdropByChapter` and `BattleArenaV3View`. |
| `UI/Empire` | 13 | Direct Empire loads exist, including base-map, living-scene, FX and building resources. |
| `UI/Effects` | 0 | Effects are loaded through data-driven resource names and shared effect loaders rather than this literal folder string. |
| `CardArt` | 0 | Card art paths are data-driven/indirect rather than literal folder strings. |

### Addressables versus `.androidpack`

Addressables is the practical Unity-side option: content can be grouped into install-time,
fast-follow, or on-demand bundles, with dependency tracking and asynchronous handles. The existing
`Resources.Load` calls must be replaced or isolated behind a loader that requests an Addressables
key and exposes an unavailable/loading state before the content arrives. The player must not fall
back to fabricated art or data.

An Android asset pack (`.androidpack`) is a delivery/container mechanism, not a drop-in replacement
for `Resources.Load`. It requires explicit asset-pack build configuration and a runtime delivery
request/read path. It is suitable for large chapter/Empire payloads only after the client has a
pack-aware loader and a first-run state for “content downloading”.

### First-run behaviour

Before a fast-follow or on-demand pack arrives, the affected screen should open its existing
loading/unavailable state, keep navigation/back ownership active, and show no missing-art
placeholder that looks like live content. Once delivery completes, the loader refreshes from the
authoritative resource and the screen may be reopened/refreshed. Story, Empire, Effects and CardArt
must therefore be migrated behind one asynchronous content-provider seam before removal from
`Resources`.

## Scratch options prepared

The detached scratch worktree `fr112-size-options` contains only an uncommitted editor-rule change:

- Option A: non-hero `Resources/UI` textures at least 1024 px on the long edge use ASTC 8x8;
- Option B: A plus non-hero full-screen/backdrop/StoryBackdrops/Empire terrain paths use ASTC 10x10;
- Hero folders remain on ASTC 6x6.

No Unity run or asset reimport has been started. Therefore A/B bytes and visual crops are **NOT
VERIFIED**.
