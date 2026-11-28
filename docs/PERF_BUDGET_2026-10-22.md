# Runtime budget: the live 3D Home (CR-421 / CR-3D-HOME-LIVE), measured 2026-10-24

Method: the Windows play build (`C:\Users\zihan\Builds\MyriadPlay_d979d6472`) run with `-autopilot` (a text script next to the exe; `perf NAME SECONDS` samples `Time.unscaledDeltaTime`) at 1920x1080 fullscreen. One machine only: RTX 5060 Laptop GPU, tier **High**. The numbers below are from that machine, so they show the 3D Home holds the display refresh there, NOT how a 3 GB Android phone behaves.

| Screen | frames | avg | p50 | p95 | worst frame |
|---|---|---|---|---|---|
| 3D Home (castle stage hero, Barracks, Gate, terrain, walkers) | 1860 | 6.45 ms (155 fps) | 6.06 | 6.07 | 157 ms |
| World Map with the live castle | 1007 | 7.95 ms (126 fps) | 6.06 | 12.12 | 194 ms |

6.06 ms is this laptop's 165 Hz refresh: the frame time is vsync-bound, so it proves "no GPU stall at 1080p on High", not the real headroom. One earlier sample caught a single 19 s frame while the scene was still starting; later runs show worst frames of 150-200 ms (first-frame hitches), not steady-state cost.

Not measured (no device, no profiler in the player): draw calls, texture memory in MB, managed allocations per frame, anything on Mid or Low, anything on Android. Triangles on screen are counted by `HomePerfStats` (shown in the five-tap overlay).

Standing limits that still apply (code, not measurement): `EmpireWorldPilot.TriangleBudget` Low 60k / Mid 250k / High unlimited per building; Low tier keeps the sprite Home; far buildings (camera distance beyond 60 units) swap to the flat impostor sprite (CR-418); the live World Map castle renders at 30 fps into one 512 px texture only while the map is open, never on Low.

Recommended ceiling for a 3 GB Android phone (a recommendation, to be verified on a device): treat Mid as the maximum for 3D Home there (the 250k per-building budget, the three buildings at about 100k each), keep the live World Map castle off unless a device profile shows frame time under 16 ms with it on.
