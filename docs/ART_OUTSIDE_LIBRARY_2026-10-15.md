# Art outside APPROVED_ART — 2026-10-15

Read-only inventory and conservative disposition. Hash matching is exact SHA-256 against the current `APPROVED_ART` tree. A partial match does not make a folder approved. `ai_generated_asset_dump` was explicitly preserved as UNKNOWN and was not copied.

| Root/folder | Files | Bytes | Exact matches | Classification | Evidence / action |
|---|---:|---:|---:|---|---|
| `Assets/_ArtTriage/ReuseBank/Arenas` | 20 | 1,422,487 | 10 | UNKNOWN | ReuseBank twin proof is incomplete; owner approval required. |
| `Assets/_ArtTriage/ReuseBank/Buttons` | 12 | 1,760,926 | 0 | UNKNOWN | No approved twin found. |
| `Assets/_ArtTriage/ReuseBank/Frames` | 18 | 2,871,262 | 7 | UNKNOWN | Partial twin proof only. |
| `Assets/_ArtTriage/ReuseBank/HUD` | 16 | 663,584 | 6 | UNKNOWN | Partial twin proof only. |
| `Assets/_ArtTriage/ReuseBank/Portraits` | 24 | 1,164,130 | 12 | UNKNOWN | Partial twin proof only. |
| `Assets/_ArtTriage/Quarantine/ai_generated_asset_dump` | 277 | 30,536,191 | 99 | UNKNOWN | Explicitly protected; not classified as approved and not copied. |
| `Assets/_ArtTriage/Quarantine/backdrops` | 4 | 2,819,059 | 1 | UNKNOWN | Quarantine material; owner review required. |
| `APPROVED_ART/ARCHIVE/ORIGINAL_GENERATED_IMAGES` | 468 | 983,520,715 | 49 | REJECTED | Archived generated material; no copy. |
| `APPROVED_ART/ARCHIVE/ORIGINAL_VISUALIZATIONS` | 817 | 256,248,279 | 74 | REJECTED | Archived/superseded visualizations; no copy. |
| `APPROVED_ART/ARCHIVE/REVIEW_CLOSED_2026-10-04` | 46 | 29,359,245 | 0 | REJECTED | Closed review material; no copy. |
| `APPROVED_ART/TO_REVIEW/AE_SOCIAL_CUTS_2026-10-11` | 7 | 87,468,917 | 0 | UNKNOWN | Review material without current owner-approval proof. |
| `APPROVED_ART/TO_REVIEW/AUDIT_CONTACT_SHEETS` | 29 | 23,503,115 | 0 | UNKNOWN | Audit outputs, not runtime approval. |
| `APPROVED_ART/TO_REVIEW/CH1_CLOSING` | 1 | 22,168,343 | 0 | UNKNOWN | Cinematic review item; no current approval proof. |
| `APPROVED_ART/TO_REVIEW/CH2_OPENING_CLIPS` | 1 | 18,152,969 | 1 | UNKNOWN | Matching hash alone is insufficient for approval. |
| `APPROVED_ART/TO_REVIEW/CINEMATICS` | 842 | 396,857,502 | 26 | UNKNOWN | Mixed cinematic review material. |
| `APPROVED_ART/TO_REVIEW/EMPIRE_AMBIENT_V1` | 13 | 6,627,332 | 3 | UNKNOWN | Supersession/approval not proven per file. |
| `APPROVED_ART/TO_REVIEW/EMPIRE_AMBIENT_V2` | 10 | 3,317,951 | 3 | UNKNOWN | Supersession/approval not proven per file. |
| `APPROVED_ART/TO_REVIEW/EMPIRE_AMBIENT_V3` | 7 | 931,261 | 0 | UNKNOWN | No exact approved twin. |
| `APPROVED_ART/TO_REVIEW/UI_KITS` | 233 | 80,318,199 | 132 | UNKNOWN | Mixed boards and kits; requires per-item owner proof. |
| `Documents\Codex`, `Desktop`, `Downloads` media | inventory only | — | — | UNKNOWN | Personal/external media was not copied without item-level approval. |

## Copies performed

No external item met the strict APPROVED classification criteria with complete proof. Therefore zero files were copied into `APPROVED_ART`; no README files were changed.

## Owner review required

All UNKNOWN rows above, especially the five ReuseBank folders and all Documents/Desktop/Downloads media, require owner approval or an exact approved twin before copying. No source, quarantine, archive, review, personal media, or unknown item was moved or deleted.

Tests: NOT RUN (owner order 2026-10-06).
