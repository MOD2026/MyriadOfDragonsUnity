using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-508 (revised): the ONE table of the 18 Battle slot centres (9 per side, canvas px on 1920x1080), plus the rect of the top HUD and of the bottom tray, read from Resources/Config/battle_plate_slots.json.
    /// The file holds one entry per board plate and a <c>use</c> key naming the active one, so swapping the plate changes the JSON and the sprite and nothing in code. Rows run top to bottom, columns left to right; the blue columns run outermost first, the red columns nearest the centre first.
    /// A missing or unreadable file falls back to the measured Battle4DV1 plate (the values this class replaced), so the screen never loses its slots.
    /// </summary>
    public static class BattlePlateSlots
    {
        public const string Resource = "Config/battle_plate_slots";
        public const string LegacyId = "legacy_board4";      // CR-615: a geometry record only (tests, BattleOvals); its board art is gone and nothing draws it

        [Serializable] public sealed class Pt { public float x, y; }
        [Serializable] public sealed class Box { public float x, y, w, h; }
        [Serializable] public sealed class Plate { public string id, sprite; public Pt[] detected; public Pt slotSize; public Pt[] rings; public float[] figureScale; public float feetDrop, boardScale; public Box topHud, tray; public Pt[] blue, red; }
        [Serializable] public sealed class File { public int version; public string use; public Plate[] plates; }

        /// <summary>The active plate as plain vectors and rects.</summary>
        public sealed class Table
        {
            public string Id, Sprite; public Vector2[] Detected; public Vector2 SlotSize; public Rect TopHud, Tray; public Vector2[] Blue, Red;
            /// <summary>CR-1502: the 18 centres exactly as the config file lists them (before <see cref="Blue"/> / <see cref="Red"/> are moved onto the painted rings); the lane plaques stay placed from these.</summary>
            public Vector2[] FileBlue, FileRed;
            /// <summary>CR-508c: the ring (width, height) of each row, top to bottom: the rows nearer the viewer have bigger rings.</summary>
            public Vector2[] Rings = { new Vector2(205f, 100f), new Vector2(215f, 115f), new Vector2(225f, 128f) };
            /// <summary>CR-508c: the figure scale of each row (its ring width over the front ring width): bigger at the bottom.</summary>
            public float[] FigureScale = { 0.767f, 0.867f, 1f };
            /// <summary>CR-508c: the share of the ring height the feet stand below the ring centre (0 = on the centre).</summary>
            public float FeetDrop = 0.12f;
            public bool IsLegacy => Id == LegacyId;
            /// <summary>CR-536: the painted plate is drawn at this scale about the screen centre (the ring data is already scaled by it); 1 = full screen.</summary>
            public float BoardScale = 1f;
            /// <summary>The 18 slots as rects (blue 9 then red 9), centred on their centres, sized by the ring of their row.</summary>
            public Rect SlotRect(bool enemy, int row, int col) { Vector2 c = (enemy ? Red : Blue)[row * 3 + col], s = Rings[Mathf.Clamp(row, 0, 2)]; return new Rect(c.x - s.x * 0.5f, c.y - s.y * 0.5f, s.x, s.y); }
        }

        private static Table _current;
        public static Table Current => _current ?? (_current = Load());
        public static void ResetForTests() { _current = null; }
        /// <summary>Tests only: make the named plate of the shipped file the active one (undo with <see cref="ResetForTests"/>).</summary>
        public static void UseForTests(string id) { TextAsset ta = Resources.Load<TextAsset>(Resource); _current = Parse(ta != null ? ta.text : null, id); }

        private static Table Load()
        {
            TextAsset ta = Resources.Load<TextAsset>(Resource);
            Table t = Parse(ta != null ? ta.text : null);
            // CR-615: no silent fall back to the old board: a plate whose sprite is not in the build is reported here and drawn as MISSING ART by AddFloor
            if (!SpriteLoads(t.Sprite)) Debug.LogError("[ART-MISSING] Plate_Final (" + t.Sprite + ")");
            return t;
        }

        /// <summary>True when the sprite resource named by a plate is in Resources.</summary>
        public static bool SpriteLoads(string sprite) => !string.IsNullOrEmpty(sprite) && Resources.Load<Sprite>(sprite) != null;

        public static Table Parse(string json, string useId = null)
        {
            File f = null;
            if (!string.IsNullOrEmpty(json)) { try { f = JsonUtility.FromJson<File>(json); } catch (Exception) { f = null; } }
            if (f != null && f.plates != null)
            {
                string want = !string.IsNullOrEmpty(useId) ? useId : string.IsNullOrEmpty(f.use) ? LegacyId : f.use;
                foreach (Plate p in f.plates) { Table t = ToTable(p, p != null && p.id == want); if (t != null) return t; }
                foreach (Plate p in f.plates) { Table t = ToTable(p, p != null && p.id == LegacyId); if (t != null) return t; }
            }
            return Fallback();
        }

        private static Table ToTable(Plate p, bool match)
        {
            if (!match || p == null || p.blue == null || p.red == null || p.blue.Length != 9 || p.red.Length != 9 || p.slotSize == null || p.topHud == null || p.tray == null) return null;
            var t = new Table { Id = p.id, Sprite = p.sprite ?? string.Empty, SlotSize = new Vector2(p.slotSize.x, p.slotSize.y), TopHud = new Rect(p.topHud.x, p.topHud.y, p.topHud.w, p.topHud.h), Tray = new Rect(p.tray.x, p.tray.y, p.tray.w, p.tray.h), Blue = new Vector2[9], Red = new Vector2[9] };
            for (int i = 0; i < 9; i++) { t.Blue[i] = new Vector2(p.blue[i].x, p.blue[i].y); t.Red[i] = new Vector2(p.red[i].x, p.red[i].y); }
            if (p.detected != null && p.detected.Length == 18) t.Detected = System.Array.ConvertAll(p.detected, d => new Vector2(d.x, d.y));      // CR-617: ring centres fitted on the PNG itself (tools/measure_plate_final.py), PNG pixels, before the board transform
            if (p.rings != null && p.rings.Length == 3) t.Rings = System.Array.ConvertAll(p.rings, r => new Vector2(r.x, r.y));
            if (p.figureScale != null && p.figureScale.Length == 3) t.FigureScale = (float[])p.figureScale.Clone();
            if (p.boardScale > 0.1f && p.boardScale <= 1.5f) t.BoardScale = p.boardScale;
            t.FileBlue = (Vector2[])t.Blue.Clone(); t.FileRed = (Vector2[])t.Red.Clone();
            if (t.Detected != null && !string.IsNullOrEmpty(t.Sprite))
            {   // CR-1502 (P1502): the figures and tiles stand on the rings PAINTED on the plate: the centres fitted on the plate PNG (Detected), through the plate's board transform. The file's own blue / red centres had been moved by later edits (FR-927, FR-1038) and sat about 50 px off the painted rings (tour 4db5, Formation)
                float k = t.BoardScale;
                for (int i = 0; i < 9; i++)
                {
                    Vector2 b = t.Detected[i], r = t.Detected[9 + i];
                    t.Blue[i] = new Vector2(960f + (b.x - 960f) * k, 540f + (b.y - 540f) * k);
                    t.Red[i] = new Vector2(960f + (r.x - 960f) * k, 540f + (r.y - 540f) * k);
                }
            }
            if (p.rings != null && p.figureScale != null) t.FeetDrop = p.feetDrop;      // a plate that names no rings keeps the measured defaults, feet drop included
            return t;
        }

        /// <summary>The table as the file would hold it (one plate, <c>use</c> = its id): the round trip of the data.</summary>
        public static string ToJson(Table t)
        {
            Pt P(Vector2 v) => new Pt { x = v.x, y = v.y };
            Box B(Rect r) => new Box { x = r.x, y = r.y, w = r.width, h = r.height };
            var plate = new Plate { id = t.Id, sprite = t.Sprite, slotSize = P(t.SlotSize), rings = System.Array.ConvertAll(t.Rings, r => P(r)), figureScale = (float[])t.FigureScale.Clone(), feetDrop = t.FeetDrop, topHud = B(t.TopHud), tray = B(t.Tray), blue = System.Array.ConvertAll(t.Blue, P), red = System.Array.ConvertAll(t.Red, P) };
            return JsonUtility.ToJson(new File { version = 1, use = t.Id, plates = new[] { plate } });
        }

        /// <summary>The board sprite of the active plate, or null when it is not in Resources (CR-615: never another board).</summary>
        public static Sprite BoardSprite() => string.IsNullOrEmpty(Current.Sprite) ? null : Resources.Load<Sprite>(Current.Sprite);

        /// <summary>CR-615: the plate's rect on the 1920x1080 canvas (top-left pixels): the full screen scaled by boardScale about the centre. The Battle arena and the Formation both place the floor with this and read ring centres from the same table (already in these canvas pixels).</summary>
        public static Rect PlateRect() { float k = Current.BoardScale; return new Rect(960f - 960f * k, 540f - 540f * k, 1920f * k, 1080f * k); }

        /// <summary>CR-617: the board transform the plate is drawn with (PNG pixel to canvas pixel): scale boardScale about the screen centre.</summary>
        public static Vector2 PlateToCanvas(Vector2 png) { float k = Current.BoardScale; return new Vector2(960f + (png.x - 960f) * k, 540f + (png.y - 540f) * k); }

        /// <summary>CR-617: "[PLATEFIT] slot=side/r/c detected=(x,y) table=(x,y) d=px" for the 18 rings: the ring centre fitted on the painted PNG (after the board transform) against the table value, then "[PLATEFIT] TOTAL max d=px". The detected values are stored in the config (measured offline on the PNG), so this proves the table against the art, not against itself. Returns the max d (-1 when the plate carries no detected centres).</summary>
        private static readonly System.Collections.Generic.HashSet<string> _plateFitLogged = new System.Collections.Generic.HashSet<string>();
        public static float LogPlateFit()
        {
            Table t = Current; if (t.Detected == null) { if (_plateFitLogged.Add(t.Id + "/none")) Debug.Log("[PLATEFIT] TOTAL no detected centres for " + t.Id); return -1f; }
            bool log = _plateFitLogged.Add(t.Id);      // P2468: ONCE per plate id per process: a measurement run builds the battle UI hundreds of times and wrote a 462 MB log (18 lines with a stack trace each per build); the return value is unchanged
            float max = 0f;
            for (int i = 0; i < 18; i++)
            {
                bool red = i >= 9; int j = i % 9; Vector2 det = PlateToCanvas(t.Detected[i]), tab = (red ? t.Red : t.Blue)[j]; float d = Vector2.Distance(det, tab); if (d > max) max = d;
                if (log) Debug.Log("[PLATEFIT] slot=" + (red ? "red" : "blue") + "/" + (j / 3) + "/" + (j % 3) + " detected=(" + det.x.ToString("0") + "," + det.y.ToString("0") + ") table=(" + tab.x.ToString("0") + "," + tab.y.ToString("0") + ") d=" + d.ToString("0.0"));
            }
            if (log) Debug.Log("[PLATEFIT] TOTAL max d=" + max.ToString("0.0") + " plate=" + t.Id + " ok=" + (max <= 10f));
            return max;
        }

        /// <summary>CR-615: THE one floor for Battle and Formation. Creates "name" (the plate, drawn as is: the PNG carries its own alpha ramp, CR-617 removed the dark overlay) under parent, placed by <paramref name="place"/> (rt, rect in top-left canvas px). When Plate_Final is not in the build it logs [ART-MISSING] Plate_Final and draws a plain dark rect with MISSING ART in red (never the old board).</summary>
        public static UnityEngine.UI.Image AddFloor(Transform parent, string name, Action<RectTransform, Rect> place)
        {
            Rect r = PlateRect(); Sprite s = BoardSprite();
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)); go.transform.SetParent(parent, false); place((RectTransform)go.transform, r);
            UnityEngine.UI.Image im = go.GetComponent<UnityEngine.UI.Image>(); im.raycastTarget = false; im.preserveAspect = false;
            if (s != null)
            {
                im.sprite = s; im.color = Color.white;
                return im;
            }
            Debug.LogError("[ART-MISSING] Plate_Final");
            im.sprite = null; im.color = new Color(0.05f, 0.05f, 0.07f, 1f);
            var tg = new GameObject(name + "_MissingArt", typeof(RectTransform), typeof(UnityEngine.UI.Text)); tg.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            UnityEngine.UI.Text t = tg.GetComponent<UnityEngine.UI.Text>(); t.text = "MISSING ART"; t.font = MyriadOfDragons.UI.BodyFont.Regular(); t.fontSize = 72; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.1f, 0.1f, 1f); t.raycastTarget = false;
            return im;
        }

        /// <summary>CR-536: true when the active plate is a painted full-screen plate (not the legacy board) and its sprite is in Resources: the arena then draws that plate as the floor and skips the code-drawn ownership rings and recess glows (the plate paints its own rings).</summary>
        public static bool PaintedPlateLoaded => !Current.IsLegacy && !string.IsNullOrEmpty(Current.Sprite) && Resources.Load<Sprite>(Current.Sprite) != null;

        /// <summary>The measured Battle4DV1 plate (CR-312 / CR-318): what shipped before the table was data.</summary>
        public static Table Fallback()
        {
            return new Table
            {
                Id = LegacyId, Sprite = string.Empty, FeetDrop = 0.06f,      // CR-610: the rows are the MEASURED hole centres (y 310 / 504 / 721), feet 6 percent of the ring height below them (the bottom row stood 27-30 px off with 0.12 and a centre 7 px high)
                 SlotSize = new Vector2(205f, 115f), TopHud = new Rect(0f, 0f, 1920f, 185f), Tray = new Rect(480f, 850f, 910f, 200f),
                Blue = new[] { new Vector2(332f, 310f), new Vector2(560f, 310f), new Vector2(788f, 310f), new Vector2(296f, 504f), new Vector2(542f, 504f), new Vector2(779f, 504f), new Vector2(270f, 721f), new Vector2(520f, 721f), new Vector2(780f, 721f) },
                Red = new[] { new Vector2(1131f, 310f), new Vector2(1359f, 310f), new Vector2(1590f, 310f), new Vector2(1143f, 504f), new Vector2(1380f, 504f), new Vector2(1625f, 504f), new Vector2(1140f, 721f), new Vector2(1398f, 721f), new Vector2(1658f, 721f) },
            };
        }
    }
}
