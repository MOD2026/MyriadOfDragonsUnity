# Card-art review library â€” 2026-10-03

Non-destructive organization of 05_CARD_ART_REFERENCE. Originals and protected source roots were not deleted, moved, renamed, or modified. Review copies are provided for UI/UX and FR.

## Counts

- AVATAR_STORY_ART: 2
- BUILDING_ART: 1
- CARD_ART_PORTRAIT_CANDIDATES: 75
- EVENT_BACKGROUNDS: 1
- EVOLUTION_UI: 1
- STAGE_SELECT_ART: 1
- UI_FRAMES: 5
- VFX_REVEAL_ART: 2

## Category routing

- **AVATAR_STORY_ART** â†’ Avatar/Story
- **BACKGROUNDS** â†’ World/Campaign backgrounds
- **BUILDING_ART** â†’ Empire/Guild/Campaign building art
- **CARD_ART_PORTRAIT_CANDIDATES** â†’ Battle/CardArt
- **EVENT_BACKGROUNDS** â†’ Events/Backgrounds
- **EVOLUTION_UI** â†’ Collection/Evolution UI
- **STAGE_SELECT_ART** â†’ Campaign/Stage selection
- **UI_FRAMES** â†’ Shared UI/Card Frames
- **UNCERTAIN** â†’ REVIEW/Uncertain
- **VFX_REVEAL_ART** â†’ Battle/VFX and reveal

## Explicit supplied references

- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied card-art reference.
- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied reveal/VFX reference.
- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied event background.
- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied evolution UI reference.
- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied stage selection reference.
- $(System.Collections.Hashtable.Source) â†’ $(System.Collections.Hashtable.Category); supplied story avatar reference.

## Classification notes

- Portrait candidates are visual candidates only; no code/runtime binding was inferred.
- Five frame-like files were routed to `UI_FRAMES`; one building image to `BUILDING_ART`; one luminous sigil to `VFX_REVEAL_ART`; and one full-body character image to `AVATAR_STORY_ART`.
- No files were deleted or renamed. Existing source folders were not modified.
