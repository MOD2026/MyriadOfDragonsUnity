# World map territory borders are DECORATIVE (CR-1089 / P1089)

The borders drawn by `WorldMapRealmView.DrawBorders` (own solid gold, allied dashed blue, enemy dotted red) are NOT real territory. The realm data has no territory; it has occupied cells (bases). `WorldMapTerritory` gives each base an invented radius of 2 cells (Chebyshev), the nearest base wins a cell, and a line is drawn where the claimed area ends.

- They must be replaced when the server sends real territory: `WorldMapTerritory.ClassAt` should then read the server's cells, and the radius constant goes.
- The legend words (YOURS, ALLY, ENEMY) describe the line style (whose base the line wraps), not a claim the server made.
- Until then do not present the borders as game rules (no tooltips about ownership, no gameplay effect).
- Switch: the BORDERS row in the layers popup; log `[MAPBORDER]`.
