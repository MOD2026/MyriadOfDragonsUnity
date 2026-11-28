# Castle close-up FX anchors: plan for S1-S5 (CR-1388, 2026-11-17)

Prepared on paper from the source art, ahead of CU's Castle import (P1377). Coordinates are in the final 1024 x 1024 piece space (origin top-left), assuming the padding CU was told to use: S1-S4 (900 x 900) centred horizontally (x offset 62) and bottom-aligned to the S5 footprint (S5 ground bottom = 972): y offsets S1 +156, S2 +155, S3 +155, S4 +145. Read by eye from a 128 px grid overlay: about +-25 px. When the pieces land, check the real placement and shift all anchors by the actual padding difference.

Types: B = banner (top-centre pivot, x,y = top of the cloth), T = torch (bottom-centre, x,y = flame base). Sizes: banner 110-150, torch 90 (in 1024 space).

| Stage | Keep banner | Gate torches | Wall / tower banners |
|---|---|---|---|
| S1 (L1-6) | B 450,808 (size 90) | T 380,892; T 530,895 | none |
| S2 (L7-12) | B 373,617 (130) | T 298,878; T 453,878 | B 93,833; B 540,828 (90) |
| S3 (L13-18) | B 373,530 (140) | T 315,858; T 483,845 | B 187,770; B 487,753; B 567,742; B 83,767 (90) |
| S4 (L19-24) | B 500,361 (150) | T 574,824; T 724,817 | B 576,750; B 723,728; B 839,733; B 308,800; B 417,800 (100) |
| S5 (L25-30) | B 571,222 (150) | none visible (add after the real piece is seen) | B 493,744; B 760,711; B 154,667; B 860,650 (110) |

No chimney smoke on any stage (no chimney in the art). Cap on High is 10 effects: S3 and S4 stay at 7 and 8 by dropping the smallest wall banners first if needed.

## Problems found in the source art (for CU)
- S2, S3 and S4 (900 x 900) are cropped by their own canvas: the opaque area touches x = 0 and x = 900 (S4 also touches y = 0), and a second tower fragment shows at the right edge of S2/S3 in the overlay. The castle is cut at the left and right; the pieces need to be re-exported with margin before padding, or the cut will show on the 1024 piece.
- Castle_Transparent_1024.png (S5) is semi-transparent in large areas (the walls and ground look ghosted, a dark haze around the keep): alpha is not solid on the building, so on a coloured ground it will look washed out. Check the alpha of the keep and walls.
