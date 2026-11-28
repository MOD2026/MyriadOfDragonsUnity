# Build diagnosis: Windows64Demo_8dba3f7a (CC12, 2026-10-14)
Evidence: real captures (artifacts/captures_8dba3f7a, /diag) and a measured motion test: 8 frames over 4 s per screen, % of pixels that change between frames (threshold 12/255).

## Motion measured
| Screen | % pixels changing per 0.4 s | Verdict |
|---|---|---|
| Empire | 2.59 (walkers, birds) | only living screen |
| Home | 0.06 | static (dragon strip barely moves) |
| Shop | 0.00 | frozen still |
| Guild | 0.00 | frozen still (blue flames, banners, fountain all static) |
| Story/World map | 0.00 | frozen still (fog, token, pulses missing) |
Reference games animate every screen. We animate one. This is the gap.

## Defects seen (per screen)
- Home: still the old 4-tile layout (CR-99 not built); chat list is flat text; two dragons only.
- Empire: walkers OK; rain/dust/embers not detectable in stills (12% opacity); stray banner beside gate lock; DEBUG chip visible under demo flag.
- Shop: flat white rectangles on tabs/SELECT/BUY (fix 33f9fe85, unbuilt); black price patches on pack cards (MS-93); ghost icon on tab.
- Quests: auto-opens after Continue; quest progress bars are dark empty strips detached from the framed bar; cost chips overlap panel top edge; day cards still ghosted lock art.
- Cards: white flat rectangles at top right (filter chips, row 1 and 2); body text is default font, not Cinzel; evolution box is raw text lines.
- Story map: stage labels are flat black rectangles; HUD title bar is a flat black band with default font.
- Vanguard: tile corners have white square artifacts at top edges; no motion; no limit/info buttons.
- Guild: subtitles clipped by the bottom bar (Embassy Help, Rankings); no motion.

## Root causes
1. NO shared motion layer: each presenter is static; MS-91 (ShineSweep) exists only as a component, applied to Quests only.
2. Flat Image objects with no sprite (hit targets, patches, chips): fixed per screen one by one; no project-wide guard.
3. Default-font Text: Cinzel override not applied on several screens.
4. Home is a static painting; the living scene is a separate screen.
