# Art wiring audit, table C: closed-test screens, CR files (CR-469, 2026-10-25)

Scope: the C rows of `docs/ART_WIRING_AUDIT_2026-10-25.md` in files CR owns that a closed-test player sees: `GameBootstrap.cs`, the Battle HUD files, the Empire / Home presenters, the Avatar presenters. The Story overlay has no C row. Skipped as hidden: Guild, World Map, Chat, Frontier, Mail, Friends (not CR files either).
Method: each line was read in its code at the audit commit (`d329608f3`) and now, the suggested kit pieces were opened (contact sheets of the PNGs), and the captures (`artifacts/ui_sweep_2026-10-24`: battle clash / formation, home) were compared. Nothing was run in Unity.

**Finding in one line:** the audit's "flat colour" heuristic matched variable names (dim, plate, slot, panel, tab, bar...). Of the 51 CR-owned lines almost all are deliberate flat things (dim layers, invisible hit targets, rule lines, scrims, functional masks), art that is already bound with a colour only as the fallback, or hidden legacy layers. Its candidate pieces come from other kits (Settings, Friends, Guild) and do not match the roles. One row fits and is bound.

## GameBootstrap.cs (28 lines; the audit lists 6, the rest found by the same pattern: every flat `CreateImage` / `Image.color` plate on a screen)
| Row | File:line (now) | Suggested / best piece | Fits | Action |
|---|---|---|---|---|
| L4214 dim | GameBootstrap.cs:4214 | none (a 22 percent black wash over the clean backdrop) | no, deliberate dim | SKIPPED |
| L4504 plate | :4504 `GuidancePlate` (the dark bar with a gold hairline above the hand tray in every battle capture) | Tag_Plate_Neutral 378x128, Header_Primary 677x126, Bar_Timeline 477x73 | no: the bar is 880x34 (26:1), every piece is 2.4:1 to 6.5:1 and would be stretched 4 to 10 times | SKIPPED (needs a 9-slice bar from UX) |
| L4679, L4962, L7561, L7806, L3424 slot / hit targets | alpha 0 images that only catch taps | none | no: invisible by design | SKIPPED |
| L5216 Panel (TopHud), L5226/5280/5290 clusters, L6505-6514 hand docks, L7744-7778 rails | `CreateAnchoredPanel(..., Color.clear / panel alpha)` | Battle3DV1 Avatar / Rail pieces | no: legacy layers hidden behind `BattleArenaV3View`, which already draws Avatar_*, Rail_*, HandTray from the Battle3DV1/4DV1 kits (the captures show no flat top panel) | SKIPPED (already art) |
| L6194 slot tint | :6194 | none | no: a red lane-highlight effect tint | SKIPPED |
| L8052, L8134 reinforcement orb | :8052, :8134 | Marker_Reinforcements | no: the "+" orb was dropped (CR-49); the arena view draws the reinforcement rail | SKIPPED (hidden) |
| L8315, L8404, L8898, L9086, L9271, L9877, L9943 dim / blocker layers | tutorial, notice, card detail, result, leave, deck-blocked | none | no: deliberate dim layers (0.38 to 0.8 black); a frame piece would not dim the board | SKIPPED |
| L9877 / L9943 panel behind the leave and deck-blocked text | `CreateRoundedPanel` | Tavern3DV1 Frame_Modal | no change needed: `CreateRoundedPanel` already draws the "popup window frame" art (see its own comment); the audit missed it | SKIPPED (already art) |
| L9149 stats plate | :9149 | Tag_Plate_Neutral | no: a 55 percent black scrim behind stat text on a busy stone frame, deliberate for readability | SKIPPED |
| L9326 baked button row mask | :9326 | none | no: functional mask hiding baked buttons in the result art | SKIPPED |
| L11832 spell tooltip | :11832 | Tutorial_Bubble_Frame 298x196, Callout_Frame 1168x367, Frame_Modal | no: the tooltip is 280x110 (2.5:1); the bubble pieces have a speech tail pointing the wrong way, the modal frame is hollow | SKIPPED |
| L12442 cover patch, L12909 / L12916 start-failure screen | :12442, :12909 | none | no: a functional cover; an error screen a player should never see | SKIPPED |
| L2480-2669 cinematic mattes | black bars | none | no: black bars by design | SKIPPED |
| L6424 / L6445 bar track | `Health_Empty` art with flat fallback | Bar_Progress_Empty | no: already art, the colour is the fallback | SKIPPED |
| L14541-14548, L14791 generic helpers (`CreateImage`, panel background, accent stripe) | helpers for the above | none | no: the helper, not a screen | SKIPPED |

## Battle HUD files
| Row | File:line | Piece | Fits | Action |
|---|---|---|---|---|
| BattleArenaV3View L433 `BoardShade` | :433 | none | no: an edge-shade gradient, deliberate | SKIPPED |
| L459 name plate | :459 | AvatarPlate_Left / Right (Battle4DV1) | already bound; the audit saw the fallback chain | SKIPPED (already art) |
| L488 / L493 timeline covers | :488, :493 | Timeline_Strip_Empty | no: disabled cover discs that hide the painted channel when a state needs it | SKIPPED |
| L550 hand scroll thumb | :550 | none | no: a 95 percent gold thumb in the painted groove, deliberate | SKIPPED |
| L619 tap targets | :619 | none | no: 0.001 alpha hit targets | SKIPPED |
| BattleHud3D L28 hold target | :28 | none | no: alpha 0 | SKIPPED |
| BattleHud3D L42 gauge track | :42 | Gauge_Attack_Sword_Frame 1856x372, Gauge_Overflow_Frame 1435x111, Bar_Progress_Empty | not decidable: `BattleGauge` is not instantiated anywhere (`new BattleGauge(` has no caller), so it is not on a screen | SKIPPED (hidden / unused) |
| BattleHud3D L104 tooltip plate | :104 | Chrome3DV1 Tooltip_Frame | already bound (the flat colour is the fallback) | SKIPPED (already art) |

## Home / Empire presenters
| Row | File:line | Piece | Fits | Action |
|---|---|---|---|---|
| EmpireLivingSceneView `BuildResetButton` plate (audit L1314) | EmpireLivingSceneView.cs:1314 | **Empire3DV1/pieces/Medallion_Empty** 135x133 (round, dark well, gold ring, four gems) | **yes**: the button is a 64x64 round disc with a drawn target glyph; the medallion is the same shape and its well is the same dark colour as the glyph's hole | **BOUND** with a null-safe fallback to the flat disc and its colour (`ResetButtonPlate`) |
| EmpireLivingSceneView L273 / L352 strips | :273, :352 | Frame_SideSheet | no: animated FX strips (fire, waterfall), not plates | SKIPPED |
| EmpireLivingSceneView.Plots L164 state-icon disc, L297 | :164, :297 | Medallion_Empty / Icon_State_* | would fit (a 64 px disc behind an `Icon_State_*` icon) but the code path only runs with `EmpireHomeStyle.LayeredPieces` on, which is OFF (CR-383: no ready bubbles over buildings) | SKIPPED (hidden) |
| EmpireChapterPanel L185 / L197 / L207 | :185, :197, :207 | Button_Cancel_Red, Button_Upgrade_Clear_* | no: a 2 px gold underline rule, and two alpha 0.004 hit targets (GO and history are deliberately text only, CR-383) | SKIPPED |
| EmpireHomeChrome L161 / L364 | :161, :364 | Button_DeleteAccount_* (Settings kit) | no: alpha 0.004 hit targets; the BUILD hammer icon is art already | SKIPPED |
| EmpireHomeChrome L190 gradients | :190 | none | no: top and bottom black 45 percent scrims so the HUD reads over the scene | SKIPPED |
| EmpirePresenter L297 backdrop | :297 | Backdrop pieces | already art (`Zihan_City_NO NAMES`), the colour is the fallback | SKIPPED (already art) |
| EmpirePresenter L1970 scroll hit | :1970 | Tab_Blue_Axes | no: a 0.001 alpha raycast image for the scroll rect | SKIPPED |
| EmpirePresenter L2251 `CostChip` | :2251 | Chip_Timer 222x92, Tag_Plate_Neutral 378x128 | no: a 400x44 chip (9:1); pieces are 2.4:1 and 3:1, would be stretched 4 times | SKIPPED |
| EmpireExpeditionPresenter L86 backdrop | :86 | Backdrop_Palace_Clean | already art with a colour fallback (WH-29 comment) | SKIPPED (already art) |

## Avatar presenters
| Row | File:line | Piece | Fits | Action |
|---|---|---|---|---|
| AvatarPresenter L94 backdrop | :94 | none | already art (`avatar_profile_states_v1`), colour is the fallback | SKIPPED (already art) |
| AvatarPresenter L323 rule, L333 panel | :323, :333 | Panel_Section_* | L323 is a 55 percent gold rule line (deliberate); L333 is a dark 90 percent text row behind stat text; no matching row piece in the Avatar kits (the Settings Row pieces are the wrong role) | SKIPPED |
| AvatarPresenter.SummaryV2 L62 / L87 | :62, :87 | Rail_Row_Normal | L62 is a backdrop with art; L87 deliberately sets `sprite = null` over a `Rail_Row_Normal` piece (someone chose the flat panel) | SKIPPED |

## Result
1 row bound, 50 rows SKIPPED with a reason. The pieces the audit proposed are mostly from kits that do not belong to these screens. The rows where a real piece would help need a different piece, not a binding: a 26:1 caption bar (L4504) and a 9:1 cost chip (EmpirePresenter L2251). Suggested request to UX: a 9-slice caption bar and a 9-slice chip.
Guard tests: `ArtWiringCTableTests` (the plate is the piece when present, null when missing, the shipped piece exists and is roughly square).
