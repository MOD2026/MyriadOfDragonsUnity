# Empire bare-land base map (2026-10-14)

`Assets/Resources/UI/Empire/BareLandBase.png` = UX128b_BareLand_Base_Candidate (TO_REVIEW candidate, installed as asked, not approved art). Size **1672x941 px**, RGB, opaque. Sprite meta: bilinear, no mipmaps, maxTextureSize 2048, alphaIsTransparency off (no alpha), md5 GUID, hand-written (not imported in Unity).

All rectangles below are bounding boxes **measured by eye** on the image in its own pixels (about +-20 px); the plazas are isometric diamonds, so a rectangle over-covers the corners. Verify on the image before binding.

## Fixed spots
| spot | where | rect px | anchor (building base centre) |
|---|---|---|---|
| Castle | top-left stone plaza (centre of its engraved floor) | 405,90 - 810,260 | (610, 175) |
| Gate | the stone bridge on the right, between the two lit towers | 1060,420 - 1672,700 | (1350, 545) |

## Buildable plazas (open dirt and grass)
| id | where | rect px (x0,y0 - x1,y1) |
|---|---|---|
| P1 | far left dirt | 170,320 - 430,410 |
| P2 | left-centre meadow | 510,350 - 780,440 |
| P3 | big central-left clearing | 400,430 - 740,560 |
| P4 | central-lower clearing | 580,560 - 780,700 |
| P5 | lower-middle meadow | 800,470 - 1100,590 |
| P6 | right-top meadow | 940,300 - 1300,420 |
| P7 | top-right plateau | 1010,200 - 1300,300 |
| P8 | right meadow below P6 | 1090,350 - 1440,440 |

Eight plazas for nine non-fixed buildings: two buildings must share a plaza (P3 and P5 are the largest). The right stone plaza (1070,430 - 1420,540) is a paved forecourt of the Gate, not a buildable plaza.
