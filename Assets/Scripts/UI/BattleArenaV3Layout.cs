using MyriadOfDragons.Battle;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-87a: the plain geometry of the BATTLE ARENA V3 screen (1920x1080, safe area (48,32)-(1872,1048)), derived from the approved kit
    /// (APPROVED_ART/SCREENS_PAINTED/BATTLE_ARENA_V3: BattleArena_V3_Placing / _Combat references and KIT_FINAL manifest). All rects are top-left pixel rects on the 1920x1080 canvas.
    /// The look references are 1672x941 paintings scaled by 1.148; slots are PORTRAIT (132x176, 3:4) as D181 asks, not the near-square painted cells.
    /// </summary>
    public static class BattleArenaV3Layout
    {
        public const string ResourceRoot = "UI/BattleArenaV3/";

        // ---- slot grid: 3 rows (Front, Middle, Back) x 3 columns per side, portrait 3:4 ----
        public static readonly Vector2 SlotSize = new Vector2(129f, 129f);
        // CR-179: ONE screen, two states. The 3D Slot_Grid_Blue_3x3 / Slot_Grid_Red_3x3 pieces (Battle3DV1) ARE the grids: every slot is one of the piece's nine transparent cell_r_c rects.
        public const float GridScale = 0.985f;
        public static readonly Rect BlueGridPiece = new Rect(236f, 262f, 599f * GridScale, 583f * GridScale);
        public static readonly Rect RedGridPiece = new Rect(1920f - BlueGridPiece.xMax, BlueGridPiece.y, BlueGridPiece.width, BlueGridPiece.height);
        // cell_r_c of Slot_Grid_Blue_3x3 (plate_text_fields_battle3dv1.json): x0, y0, x1, y1 as fractions of the piece
        private static readonly float[][] BlueCells =
        {
            new[] { 0.1235f, 0.1269f, 0.3422f, 0.3516f }, new[] { 0.389f, 0.1269f, 0.6093f, 0.3516f }, new[] { 0.6561f, 0.1269f, 0.8798f, 0.3516f },
            new[] { 0.1235f, 0.3962f, 0.3422f, 0.6261f }, new[] { 0.3873f, 0.3962f, 0.611f, 0.6261f }, new[] { 0.6561f, 0.3962f, 0.8798f, 0.6261f },
            new[] { 0.1235f, 0.6638f, 0.3422f, 0.8816f }, new[] { 0.389f, 0.6621f, 0.611f, 0.8816f }, new[] { 0.6561f, 0.6621f, 0.8798f, 0.8816f },
        };
        public const float SlotHeight = 129f, SlotWidth = 129f;
        public const float CombatShift = 0f;
        public static float[] RowTops => new[] { PlayerSlot(0, 0).y, PlayerSlot(1, 0).y, PlayerSlot(2, 0).y };
        public static float[] PlayerColX => new[] { PlayerSlot(1, 0).x, PlayerSlot(1, 1).x, PlayerSlot(1, 2).x };
        public static float[] EnemyColX => new[] { EnemySlot(1, 0).x, EnemySlot(1, 1).x, EnemySlot(1, 2).x };

        /// <summary>Both grids and the channel between them (the area the figures fight in).</summary>
        public static readonly Rect BoardRect = new Rect(BlueGridPiece.x, BlueGridPiece.y, RedGridPiece.xMax - BlueGridPiece.x, BlueGridPiece.height);

        /// <summary>The cell of a player tile, in canvas px: row 0 Front, 1 Middle, 2 Back; column 0 outermost.</summary>
        // ---- CR-298: Battle4DV1 board: Board_Plate (1282x584) with the 18 plinth centres of its manifest (fractions of the plate, origin top-left)
        public static readonly Rect Board4 = new Rect(250f, 200f, 1420f, 1420f * 584f / 1282f);
        private static readonly float[][] B4Left = { new[] { 0.1927f, 0.2577f }, new[] { 0.2988f, 0.2577f }, new[] { 0.4056f, 0.2577f }, new[] { 0.1837f, 0.4726f }, new[] { 0.2937f, 0.4726f }, new[] { 0.4041f, 0.4726f }, new[] { 0.1747f, 0.7029f }, new[] { 0.2886f, 0.7021f }, new[] { 0.4009f, 0.7029f } };
        private static readonly float[][] B4Right = { new[] { 0.5936f, 0.2577f }, new[] { 0.6989f, 0.2577f }, new[] { 0.8073f, 0.2568f }, new[] { 0.5971f, 0.4726f }, new[] { 0.7055f, 0.4726f }, new[] { 0.8159f, 0.4726f }, new[] { 0.6006f, 0.7029f }, new[] { 0.7133f, 0.7029f }, new[] { 0.8253f, 0.7029f } };
        public const float B4Slot = 150f;      // CR-303: the UX-254 camera: figures about 150 px at the front row
        // CR-301: the board is seen in PERSPECTIVE: the plate is drawn as a trapezoid (back edge narrower, rows receding), the plinths and standees follow it, back row about 85 %, front row 100 %
        public const float PerspTopY = 350f, PerspBottomY = 950f, PerspTopW = 1260f, PerspBottomW = 1870f;      // CR-303: UX-254: back edge about 66 %, front edge about 97 % of the width
        /// <summary>Canvas point (top-left origin) of a plate fraction (u across, v down) on the perspective board.</summary>
        public static Vector2 Project(float u, float v)
        {
            float w = Mathf.Lerp(PerspTopW, PerspBottomW, v);
            return new Vector2(960f + (u - 0.5f) * w, Mathf.Lerp(PerspTopY, PerspBottomY, v));
        }
        /// <summary>Standee / plinth scale of a plate row fraction: 0.85 at the back row, 1.0 at the front row (rows 0.2577 / 0.7029).</summary>
        public static float DepthScale(float v) => Mathf.Lerp(0.85f, 1f, Mathf.Clamp01((v - 0.2577f) / (0.7029f - 0.2577f)));
        // CR-311: the UX-260 arena floor: the 18 recess centres of its manifest (blue left, red right; blue columns outermost first, red nearest the centre first)
        // CR-312: the slot centres MEASURED from the plate (Battle4DV1_MANIFEST.json slot_centres_blue / slot_centres_red / recess_size_by_row), row-major back to front, pixels on the 1920x1080 plate
        private static Vector2[] BlueC => BattlePlateSlots.Current.Blue;      // CR-508: the 18 slot centres are ONE data table (Config/battle_plate_slots.json); the measured Battle4DV1 plate is its default
        private static Vector2[] RedC => BattlePlateSlots.Current.Red;
        /// <summary>Figure width scale by row: back about 130 px, middle about 145, front about 160 (of the 160 front width).</summary>
        public static float RowScale(int row) => BattlePlateSlots.Current.FigureScale[Mathf.Clamp(row, 0, 2)];      // CR-508c: from the plate table (ring width of the row over the front ring)      // CR-313: figures 115 / 130 / 150 px wide (back / middle / front)
        public static float RowY(int lane) => (PlayerPlinth(lane, 0).center.y + PlayerPlinth(lane, 1).center.y + PlayerPlinth(lane, 2).center.y) / 3f;
        private static Rect B4CellAt(Vector2 c, int row) { float s = B4Slot * RowScale(row); return new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s); }
        /// <summary>CR-1502: the same cell from the centres as the config file lists them (not the painted-ring centres): the lane plaques keep their place.</summary>
        public static Rect FilePlayerPlinth(int lane, int slot) { BattlePlateSlots.Table t = BattlePlateSlots.Current; Vector2[] b = t.FileBlue ?? t.Blue; return B4CellAt(b[BoardMap.SourceIndex(false, (Lane)lane, slot)], slot); }
        /// <summary>P2533: GEOMETRIC cell (row = ring row 0 back .. 2 front, top to bottom; col = ring column 0 .. 2, blue outermost first). Every row-based caller (RowTops, RowY, PlayerRowBand, the drop and glow code) means this; the old body mapped the two arguments through BoardMap as (lane, slot), so PlayerSlot(0, 0).y, (1, 0).y and (2, 0).y were all the SAME y (RowTops equal, the Formation LanePitch negative) and every row test failed.</summary>
        public static Rect PlayerPlinth(int row, int col) => B4CellAt(BlueC[Mathf.Clamp(row, 0, 2) * 3 + Mathf.Clamp(col, 0, 2)], row);
        public static Rect EnemyPlinth(int row, int col) => B4CellAt(RedC[Mathf.Clamp(row, 0, 2) * 3 + Mathf.Clamp(col, 0, 2)], row);
        /// <summary>P2533: the SEMANTIC cell of a unit: lanes are COLUMNS (BoardMap.ColumnFor: the player's Front is the column nearest the centre, the enemy's Front too) and slots are the ROWS.</summary>
        public static Rect PlayerLanePlinth(int lane, int slot) => PlayerPlinth(slot, BoardMap.ColumnFor(false, (Lane)lane));
        public static Rect EnemyLanePlinth(int lane, int slot) => EnemyPlinth(slot, BoardMap.ColumnFor(true, (Lane)lane));
        /// <summary>The painted recess centred on a slot cell (its size follows the row).</summary>
        public static Rect PlinthEllipse(Rect cell)
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current; int row = 0; float best = float.MaxValue;
            for (int r = 0; r < 3; r++) { float d = Mathf.Abs(cell.center.y - t.Blue[r * 3].y); if (d < best) { best = d; row = r; } }      // CR-508c: the nearest table row (the old 430 / 605 cut-offs only fitted the old rows)
            Vector2 ring = t.Rings[row];
            return new Rect(cell.center.x - ring.x * 0.5f, cell.center.y - ring.y * 0.5f, ring.x, ring.y);
        }
        // CR-304: touch zones on the 1920x1080 canvas: UNDO / CONFIRM at least 72 px high, spell touch zones at least 88 px, hand cards at least 56 px, everything else at least 44 px
        public static readonly Rect UndoRect = new Rect(150f, 930f, 88f, 88f), ConfirmRect = new Rect(1510f, 925f, 370f, 110f);      // CR-536: Reset is a small icon at the bottom left (Home, Leave, Reset, Auto-formation in a row at x 40..400); CONFIRM / BATTLE is the big plate at the bottom right
        public const float MinTouchUndoConfirm = 72f, MinTouchSlot = 56f, MinTouchOther = 44f;
        /// <summary>CR-308: the hand TRAY along the bottom: nine HandCard_Frame tiles (246x305 art, drawn 126x156).</summary>
        public const int TrayCount = 9;
        private static readonly float[] RingY = { 0.2033f, 0.4428f, 0.6788f }, RingY1 = { 0.3194f, 0.559f, 0.7949f };
        /// <summary>CR-310: the count ring of reinforcement slot i (manifest count_ring_1..3 of the ReinforceColumn frame).</summary>
        public static Rect RingRect(int i) => new Rect(HandPanel.x + 0.6727f * HandPanel.width, HandPanel.y + RingY[i] * HandPanel.height, 0.2328f * HandPanel.width, (RingY1[i] - RingY[i]) * HandPanel.height);
        public static Rect TrayCell(int i)
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current;
            // FR: the nine tiles follow the nine sockets PAINTED in the tray frame: the frame's left ornament covers the first 5.4 percent of the rect and the right one the last 5.2 percent, so the tiles are spaced evenly in between (they were spread over the whole rect: clipped at the left, overlapping the sockets)
            float inL = t.Tray.width * 0.054f, inR = t.Tray.width * 0.052f, pitch = (t.Tray.width - inL - inR) / TrayCount, w = pitch - 6f, h = w * 156f / 126f;
            return new Rect(t.Tray.x + inL + 3f + i * pitch, t.Tray.y + (t.Tray.height - h) * 0.5f, w, h);
        }
        public static Rect TrayStack => new Rect(BattlePlateSlots.Current.Tray.x, 880f, 109f, 113f);      // CR-508d: the collapsed tray stands where the tray starts (the spell row owns the bottom-left)

        /// <summary>CR-536: a slot tile's bottom edge lies this fraction of the tile height BELOW the ring centre (the tile is the plinth cell raised by 41 / B4Slot of its width; see <see cref="PlayerSlot"/>). A live 3D figure that must stand with its feet ON the ring centre is lifted by this much (plus the plate's feet drop).</summary>
        public const float TileBottomBelowCentre = 0.5f - 41f / B4Slot;

        /// <summary>CR-608: one log line per slot at battle start, "[BATTLEALIGN] slot=blue/r/c ringCentre=(x,y) unitFoot=(x,y) d=px": the semantic lane/slot ring point against the point a figure's feet are pinned to (the same pipeline as BattleFigure.Sync: tile bottom, then the nearest oval's feet point). A slot with d above 2 px is "offSlot". Returns the offSlot count; the TOTAL line carries the table id and whether its plate sprite is in the build.</summary>
        private static readonly System.Collections.Generic.HashSet<string> _alignLogged = new System.Collections.Generic.HashSet<string>();
        public static int LogBattleAlign()
        {
            BattlePlateSlots.Table t = BattlePlateSlots.Current; int off = 0, n = 0;
            bool log = _alignLogged.Add(t.Id);      // P2468: the lines (18 + a total) once per plate id per process; the return value is unchanged
            foreach (bool enemy in new[] { false, true })
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        // The plate arrays are column-major for the semantic board: figures
                        // resolve (lane, slot) through BoardMap, so the alignment diagnostic
                        // must use that same mapping instead of raw row-major indexing.
                        BattleOvals.Oval ringOval = BoardMap.RingFor(enemy, (Lane)r, c);
                        Vector2 ring = ringOval.Centre;
                        Vector2 designedFoot = BattleOvals.FeetPoint(ringOval);
                        Rect tile = enemy ? EnemyLaneSlot(r, c) : PlayerLaneSlot(r, c);      // P2533: r = lane, c = slot
                        float depth = RowScale(r);
                        Vector2 raw = new Vector2(tile.center.x, tile.yMax - tile.height * TileBottomBelowCentre + t.FeetDrop * t.Rings[2].y * depth);      // where Sync puts the feet before pinning
                        Vector2 foot = raw;
                        if (BattleOvals.TryNearest(enemy, raw, out BattleOvals.Oval ov) || BattleOvals.TryNearestRing(enemy, raw, out ov)) foot = BattleOvals.FeetPoint(ov);
                        float plateDelta = Vector2.Distance(ring, (enemy ? EnemyLanePlinth(r, c) : PlayerLanePlinth(r, c)).center); n++; if (plateDelta > 2f) off++;
                        if (log) Debug.Log("[BATTLEALIGN] slot=" + (enemy ? "red" : "blue") + "/" + r + "/" + c
                            + " ovalCentre=(" + ring.x.ToString("0") + "," + ring.y.ToString("0") + ")"
                            + " footTarget=(" + designedFoot.x.ToString("0") + "," + designedFoot.y.ToString("0") + ")"
                            + " plateCentre=(" + ((enemy ? EnemyLanePlinth(r, c) : PlayerLanePlinth(r, c)).center.x).ToString("0") + "," + ((enemy ? EnemyLanePlinth(r, c) : PlayerLanePlinth(r, c)).center.y).ToString("0") + ")"
                            + " dOvalPlate=" + plateDelta.ToString("0")
                            + " footMinusOval=(" + (designedFoot.x - ring.x).ToString("0") + "," + (designedFoot.y - ring.y).ToString("0") + ")");
                    }
            if (log) Debug.Log("[BATTLEALIGN] TOTAL slots=" + n + " offSlot=" + off + " table=" + t.Id + " plateSprite=" + (BattlePlateSlots.SpriteLoads(t.Sprite) ? "loaded" : "missing") + " painted=" + BattlePlateSlots.PaintedPlateLoaded);
            BattlePlateSlots.LogPlateFit();      // CR-617
            return off;
        }

        public static Rect PlayerSlot(int row, int col)
        {
            Rect p = PlayerPlinth(row, col); return new Rect(p.x, p.y - 41f * p.width / B4Slot, p.width, p.height);      // the figure stands with its feet on the plinth centre
        }
        /// <summary>The enemy's mirror of the player's grid about x = 960; column 0 is the one nearest the centre.</summary>
        public static Rect EnemySlot(int row, int col)
        {
            Rect p = EnemyPlinth(row, col); return new Rect(p.x, p.y - 41f * p.width / B4Slot, p.width, p.height);
        }
        /// <summary>P2533: the slot rect (feet on the ring centre) of a unit's lane and slot: what the units, HP-bar markers and UI tiles stand on.</summary>
        public static Rect PlayerLaneSlot(int lane, int slot) => PlayerSlot(slot, BoardMap.ColumnFor(false, (Lane)lane));
        public static Rect EnemyLaneSlot(int lane, int slot) => EnemySlot(slot, BoardMap.ColumnFor(true, (Lane)lane));
        public static float RowCenterY(int row) => PlayerSlot(row, 1).center.y;

        // ---- row ATK (Chip_Attack) / OVF (Chip_Overflow_Red gem) chips between the grids ----
        public const float ChipSize = 38f;
        public static Rect PlayerChipAtk(int row) => new Rect(836f, RowCenterY(row) - 18f, 78f, 36f);
        public static Rect PlayerChipOvf(int row) => new Rect(918f, RowCenterY(row) - 19f, ChipSize, ChipSize);
        public static Rect EnemyChipAtk(int row) { Rect r = PlayerChipAtk(row); return new Rect(1920f - r.xMax, r.y, r.width, r.height); }
        public static Rect EnemyChipOvf(int row) { Rect r = PlayerChipOvf(row); return new Rect(1920f - r.xMax, r.y, r.width, r.height); }

        /// <summary>CR-181: the lane gauges (ATK above, OVF below the row's centre line), 120 px wide, on the player's inner side; the enemy's are the mirror.</summary>
        public static Rect GaugeRect(int row, bool enemy, bool overflow)
        {
            Rect r = new Rect(830f, RowCenterY(row) + (overflow ? 4f : -30f), 124f, 32f);
            return enemy ? new Rect(1920f - r.xMax, r.y, r.width, r.height) : r;
        }

        /// <summary>The lane caption (FRONT +1 ATK ...), one line above the chips of its row, in the channel.</summary>
        /// <summary>CR-182: the footprint rune of a cell: a flat ellipse on the floor at the cell's foot.</summary>
        public static Rect Footprint(Rect cell) => new Rect(cell.center.x - cell.width * 0.42f, cell.yMax - cell.height * 0.3f, cell.width * 0.84f, cell.height * 0.24f);

        public static Rect RowLabel(int row) => new Rect(826f, RowCenterY(row) - 76f, 268f, 38f);

        // ---- stage floor under both sides (BA_StageFloor 1270x360 native; stretched across the grids) ----
        public static readonly Rect StageFloor = new Rect(130f, 214f, 1480f, 712f); // CR-90: the continuous stone platform under BOTH grids

        // ---- avatars: ring (155 px native) + name plate (445x120 / 434x117 native) ----
        // CR-177 E: the Battle3DV1 Avatar_Player (622x267) / Avatar_Enemy (660x268) pieces: ring well, name and HP bar are the piece's measured fractions
        public static readonly Rect PlayerPlate = new Rect(48f, 8f, 480f, 480f * 208f / 573f);      // CR-181 add-on: Battle3DV1 Plate_Name_Player_Blue (473x198)
        public static readonly Rect EnemyPlate = new Rect(1920f - 48f - 450f, 8f, 450f, 450f * 207f / 530f);      // Plate_Name_Enemy_Red (453x198)
        public static readonly Rect PlayerRing = new Rect(48f + 0.215f * 480f - 52f, 8f + 0.44f * 480f * 208f / 573f - 52f, 104f, 104f);      // centred on the piece's ring_well; the portrait fills 64 percent of it
        public static readonly Rect EnemyRing = new Rect(1920f - 48f - 0.215f * 450f - 52f, 8f + 0.44f * 450f * 207f / 530f - 52f, 104f, 104f);

        /// <summary>HP groove inside the plate: manifest rect (LTRB in native plate pixels) scaled to the drawn plate.</summary>
        public static Rect Groove(bool enemy)
        {
            Rect plate = enemy ? EnemyPlate : PlayerPlate;
            float[] f = enemy ? new[] { 0.14f, 0.385f, 0.63f, 0.56f } : new[] { 0.37f, 0.385f, 0.85f, 0.56f };      // hp_bar of the avatar piece
            return new Rect(plate.x + f[0] * plate.width, plate.y + f[1] * plate.height, (f[2] - f[0]) * plate.width, (f[3] - f[1]) * plate.height);
        }

        // ---- 12-orb timeline (BA_Timeline_Bar_Frame_Empty 606x58 native) ----
        public static readonly Rect TimelineBar = new Rect(560f, 10f, 800f, 800f * 125f / 615f);      // CR-177 E: Battle3DV1 Bar_Timeline (477x73)
        public const float OrbSize = 26f;      // CR-620: a thin clash bar under the CLASH label (was 44 px orbs across the top)
        public const float OrbSizeLegacy = 44f;      // CR-536: the thin timeline of v4 / v3 (was 62 px orbs on a 67 px pitch)      // CR-343: the mock's orb size (UX254: twelve 62 px orbs on a 67 px pitch, no frame strip)      // CR-308: 12 orbs inside the strip channel
        public const int OrbCount = 12;
        public static Vector2 OrbCenter(int index)
        {
            float x0 = 780f, x1 = 1140f;      // CR-620: centred under the CLASH label (x 800..1120), y 168
            return new Vector2(Mathf.Lerp(x0, x1, index / (float)(OrbCount - 1)), 168f);
        }

        // ---- spell rail LEFT (BA_SpellRail 92x404 native): 3 sockets at the manifest centres ----
        /// <summary>CR-508d: the spell rail is a HORIZONTAL row at the bottom-left, left of the hand tray (x 24..460, y 860..1040): the energy orb, then four skill sockets. It left the left edge column because the reference plate has its outer blue rings there (x 24 onward).</summary>
        public static readonly Rect SpellRail = new Rect(48f, 284f, 105f, 432f);      // P2524 (owner round 4): the rail grows DOWN with its sockets (96 px), same width: x 48..153 still clears the outer blue ring      // CR-536: x 48..153 clears the transformed outer blue ring while retaining 88 px touch zones
        public const float SpellSocketW = 96f, SpellSocketH = 96f, SpellSocketPitch = 104f, SpellSocketX0 = 56f, SpellSocketY0 = 292f;      // P2524: sockets 96 x 96 (the icon was 56 px in an 80 px socket: too small to read or tap), pitch 104      // CR-508d: the hit area of a skill socket is 88 x 88 (the real button cell of the Full layout)
        public const int SpellSocketCount = 4;
        /// <summary>The energy orb socket baked into the skill column (manifest energy_orb_socket): the shared Energy orb sits here.</summary>
        public static Rect EnergyOrbSocket => new Rect(48f, 156f, 105f, 120f);      // CR-508d: the energy column shares the narrowed rail width
        public static Rect SpellSocketRect(int i) => new Rect(SpellSocketX0, SpellSocketY0 + i * SpellSocketPitch, SpellSocketW, SpellSocketH);
        public const float SpellRailScale = 440f / 404f;
        public static readonly Vector2[] SpellSocketNative = { new Vector2(45.6f, 108.8f), new Vector2(45.6f, 202.8f), new Vector2(45.6f, 296.4f) };
        public const float SpellOrbSize = 72f;
        public static Vector2 SpellSocketCenter(int i) => SpellSocketRect(i).center;
        /// <summary>CR-454: the invisible touch zone of a skill socket: the visual socket stays 80 px, while the touch rect is grown around its centre to at least 88 px.</summary>
        public const float MinTouchSpell = 88f;
        public static Rect SpellTouchRect(int i) { Rect r = SpellSocketRect(i); float w = Mathf.Max(r.width, MinTouchSpell), h = Mathf.Max(r.height, MinTouchSpell); return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h); }

        // ---- the HAND (CR-110, D361 point 11): ONE tall column of LARGE cards on the right (as the approved BattleArena_V3 reference shows the hand as big cards), scrollable, three cards visible at once.
        // No painted rail, no tiny icon strip, no black boxes. The column sits between the enemy grid (right edge 1590) and the safe edge (1872), below the enemy Avatar ring.
        public static readonly Rect HandPanel = new Rect(1769f, 300f, 103f, 540f);      // FR: fits the transformed outer red ring to the 1872 safe edge; the 84 px cards and scroll track still fit
        //      // CR-538: the thin vertical reinforcement strip at the right (Combat v4), inside the safe edge x 1872 and clear of the scaled board; (was CR-313: clear of the plate (x >= 1736), 80 percent of the frame      // CR-307: Battle4DV1 ReinforceColumn_Frame (275x551): three slots, gems, count rings      // CR-177 E: the Battle3DV1 reserve rail (273x771)       // CR-129: ends at 946, clear of the START BATTLE plate (962..1042); it ended at 1044 and covered it
        public static readonly Rect HandRail = HandPanel;                       // the glow at reinforcement ticks and the thumb maths use the same rect
        public const float HandTile = 84f, HandTileH = 104f, HandPitch = 129f;      // CR-310: a HandCard_Frame tile (246x305) in each reinforcement slot
        /// <summary>The scrolling viewport: three cards (pitch 238) fit in 702 px.</summary>
        public static Rect HandViewport => new Rect(HandPanel.x + 0.2873f * HandPanel.width + (0.4f * HandPanel.width - HandTile) * 0.5f, HandPanel.y + 0.1579f * HandPanel.height, HandTile, HandCells * HandPitch);
        public static Rect HandHeader => new Rect(0f, 0f, 0f, 0f);              // the "Hand n" readout is gone (developer text)
        public static Rect HandScrollTrack => new Rect(HandPanel.xMax - 14f, HandPanel.y + 0.1579f * HandPanel.height, 8f, HandCells * HandPitch);
        public static Rect HandUpArrow => new Rect(0f, 0f, 0f, 0f);
        public static Rect HandDownArrow => new Rect(0f, 0f, 0f, 0f);
        /// <summary>Tile i inside the scroll content (top-left origin, one column).</summary>
        public static Rect HandCell(int i) => new Rect(0f, i * HandPitch, HandTile, HandTileH);
        public const int HandCells = 3;       // cards visible at once
        // ---- CR-1988 (P2247, step 1 of the P2209 plan): the PHONE accessor pattern. ----
        // Phone is null on Windows and the editor (BattleTouchLayout.Compute returns null for mobile == false): every accessor below then returns EXACTLY today's value. With a phone layout set (one per phase: formation or combat) each
        // accessor returns the matching BattleTouchLayout rect; a control the set phase layout does not place (for example the hand cells in the combat layout) returns default(Rect), and so does an index past the phone's count.
        // Nothing reads these accessors yet: GameBootstrap and the view are wired in a later chunk.
        public static BattleTouchLayout.Layout Phone { get; private set; }
        public static void SetPhone(BattleTouchLayout.Layout layout) { Phone = layout; }

        /// <summary>Today's placements that live as literals in GameBootstrap (SetButtonCanvasPos calls and the SKIP button anchors), recorded here so the accessors have a value to return; a test pins each to the GameBootstrap source.</summary>
        public static readonly Rect SpeedRect = new Rect(1766f, 940f, 88f, 88f);      // GameBootstrap: SetButtonCanvasPos(_speedButton, 1766f, 940f, 88f, 88f), Combat
        public static readonly Rect SkipRect = new Rect(1768f, 984f, 120f, 64f);      // GameBootstrap: the SKIP button: bottom-right anchor, pivot (1, 0), size 120 x 64, anchoredPosition (-32, 32) on 1920 x 1080
        public static readonly Rect LeaveFormationRect = new Rect(40f, 930f, 88f, 88f), LeaveCombatRect = new Rect(40f, 940f, 96f, 88f);      // GameBootstrap: SetButtonCanvasPos(_leaveBattleButton, ...) in Formation and in Combat
        /// <summary>Today's reinforcement cell i (0..2): the viewport cell of the right-hand column at scroll 0, in canvas pixels.</summary>
        public static Rect ReinforceCell(int i) => new Rect(HandViewport.x + HandCell(i).x, HandViewport.y + HandCell(i).y, HandTile, HandTileH);

        public static Rect EnergyRect => Phone != null ? Phone.Energy : EnergyOrbSocket;
        public static Rect SpellRect(int i) => Phone != null ? PhoneSpell(i) : SpellSocketRect(i);
        public static Rect SpellTouchR(int i) => Phone != null ? PhoneSpell(i) : SpellTouchRect(i);      // a phone spell cell is at least 126 px: it is its own touch zone
        public static Rect HandCellRect(int i) => Phone != null ? PhoneHand(i) : TrayCell(i);
        public static Rect ConfirmR => Phone != null ? Phone.Confirm : ConfirmRect;
        public static Rect UndoR => Phone != null ? Phone.Undo : UndoRect;
        public static Rect SpeedR => Phone != null ? Phone.SpeedPause : SpeedRect;
        public static Rect SkipR => Phone != null ? Phone.Skip : SkipRect;
        public static Rect ReinforceR(int i) => Phone != null ? PhoneReinforce(i) : ReinforceCell(i);
        /// <summary>
        /// CR-1988 (P2285, AD-66 / AD-67): the DONE control of the reinforcement window and the tutorial's CONTINUE. On the phone they are FR's layout cells (<c>Phone.DoneCell</c>, <c>Phone.ContinueCell</c>); DONE exists in the open states only, CONTINUE in the tutorial closed state.
        /// In the placing phase the tutorial CONTINUE is the Confirm cell. On Windows DONE is the AD-66 rect (1746, 921, 126 x 126) and CONTINUE is today's tutorial Continue rect (the overlay's ContinueRect: x 768..1152, y 918..994).
        /// </summary>
        public static readonly Rect WindowsDoneRect = new Rect(1746f, 921f, 126f, 126f);
        public static Rect WindowsContinueRect => new Rect(GuidedTutorial.GuidedTutorialOverlay.ContinueRect.xMin * 1920f, (1f - GuidedTutorial.GuidedTutorialOverlay.ContinueRect.yMax) * 1080f, GuidedTutorial.GuidedTutorialOverlay.ContinueRect.width * 1920f, GuidedTutorial.GuidedTutorialOverlay.ContinueRect.height * 1080f);
        public static Rect DoneR => Phone != null ? Phone.DoneCell : WindowsDoneRect;
        public static Rect ContinueR(bool combat) => Phone != null ? (combat ? Phone.ContinueCell : Phone.Confirm) : WindowsContinueRect;
        public static Rect LeaveR(bool combat) => Phone != null ? Phone.Leave : combat ? LeaveCombatRect : LeaveFormationRect;      // today the Leave button differs by phase
        public static Rect AutoR => Phone != null ? Phone.Auto : BattleHudPlacing.AutoFormationRect;      // the AUTO FORMATION pill of the placing screen

        private static Rect PhoneSpell(int i) => Phone.Spells != null && i >= 0 && i < Phone.Spells.Length ? Phone.Spells[i] : default;      // CR-1988 (P2260): the phone layout carries six spell rects (4 to 6 are placed, the rest are empty)
        private static Rect PhoneHand(int i) => i == 0 ? Phone.Hand1 : i == 1 ? Phone.Hand2 : i == 2 ? Phone.Hand3 : i == 3 ? Phone.Hand4 : i == 4 ? Phone.Hand5 : default;
        private static Rect PhoneReinforce(int i) => i == 0 ? Phone.Reinforce1 : i == 1 ? Phone.Reinforce2 : i == 2 ? Phone.Reinforce3 : default;

        /// <summary>The player row (0 Front, 1 Middle, 2 Back) under a canvas point (top-left px), or -1: the drop target of a dragged hand card. The band spans the whole row of the player's three slots, with a little slack.</summary>
        public static int PlayerRowAt(Vector2 canvasPx)
        {
            for (int r = 0; r < 3; r++)
            {
                Rect band = PlayerRowBand(r);      // CR-521: the same bands the highlight uses (they no longer overlap, so the first match is the only match)
                if (canvasPx.x >= band.xMin - 8f && canvasPx.x <= band.xMax + 8f && canvasPx.y >= band.yMin && canvasPx.y < band.yMax) return r;
            }
            return -1;
        }

        /// <summary>CR-521/522: the band of one player row: it spans the three slots and, vertically, runs from the middle between this row's ring centre and the previous row's to the middle toward the next row's (the outer rows 8 px past their slot and ring). The old band was the slot height + 16, which on the reference plate (rows 116 / 137 px apart, slots about 130 tall) made the bands overlap.</summary>
        public static Rect PlayerRowBand(int row)
        {
            Rect a = PlayerSlot(row, 0), c = PlayerSlot(row, 2), ring = PlinthEllipse(PlayerPlinth(row, 0)), ringLast = PlinthEllipse(PlayerPlinth(row, 2));
            float mid = PlayerPlinth(row, 0).center.y;      // the rows are told apart by their RING centres (the slot cell has head room that reaches into the row above)
            float top = row == 0 ? Mathf.Min(a.y, ring.yMin) - 8f : (PlayerPlinth(row - 1, 0).center.y + mid) * 0.5f;
            float bottom = row == 2 ? Mathf.Max(a.yMax, ring.yMax) + 8f : (mid + PlayerPlinth(row + 1, 0).center.y) * 0.5f;
            return Rect.MinMaxRect(Mathf.Min(a.xMin, ring.xMin) - 22f, top, Mathf.Max(c.xMax, ringLast.xMax) + 22f, bottom);      // the ring can be wider than the slot cell
        }

        /// <summary>Timeline tint per phase of the fight: clashes 1-6, 7-9 (overtime x6, siege) and 10-12 (x8). Subtle: a multiplier of the lit orb colour.</summary>
        public static Color OrbTint(int node)
        {
            if (node >= BattleController.MaxCombatTicks - 2) return new Color(1f, 0.82f, 0.82f);
            if (node >= 7) return new Color(1f, 0.93f, 0.82f);
            return Color.white;
        }
    }
}
