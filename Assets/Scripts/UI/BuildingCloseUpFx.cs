using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Empire;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-1283 (P1283 / P1351): the sprite-sheet life of the building close-up (the sheet that opens over a building): banners, torch flames, chimney smoke, forge glow and embers, from the owner's
    /// 12 fps FX sequences already cut into <c>Resources/UI/Empire/Fx/Fx_*.png</c> (with their <c>Fx_*.json</c> sidecars: cell size, columns, fps, pivot). The placements are DATA:
    /// <c>Resources/Config/building_close_fx.json</c>, keyed by building and tier, each anchor in the piece's own 1024 x 1024 space (origin top-left), so they follow the tier art whatever size it is drawn at.
    /// Pure rules (tier key, drawn rect, anchor to local point, frame index, caps) are in <see cref="BuildingCloseUpFxMath"/> and are tested without a scene; the MonoBehaviour only supplies the clock.
    /// Presentation only: off under Reduced Motion and on the Low device tier; at most <see cref="BuildingCloseUpFxMath.MaxEffects"/> effects on High and <see cref="BuildingCloseUpFxMath.MaxEffectsMid"/> on Mid; it stops with its screen (a
    /// MonoBehaviour on an inactive or destroyed screen does not update).
    /// </summary>
    public static class BuildingCloseUpFxMath
    {
        public const string ConfigResource = "Config/building_close_fx", SheetFolder = "UI/Empire/Fx/";
        public const float PieceSpace = 1024f;
        public const int MaxEffects = 10, MaxEffectsMid = 5;

        public enum FxKind { Banner, Torch, Smoke, ForgeGlow, Sparks }

        public static string SheetName(FxKind k)
        {
            switch (k) { case FxKind.Banner: return "Fx_banner"; case FxKind.Torch: return "Fx_torch_flame"; case FxKind.Smoke: return "Fx_chimney_smoke"; case FxKind.ForgeGlow: return "Fx_forge_fire_glow"; default: return "Fx_sparks_embers"; }
        }

        public static bool TryKind(string type, out FxKind k)
        {
            switch ((type ?? string.Empty).ToLowerInvariant())
            {
                case "banner": k = FxKind.Banner; return true;
                case "torch": k = FxKind.Torch; return true;
                case "smoke": k = FxKind.Smoke; return true;
                case "forge": k = FxKind.ForgeGlow; return true;
                case "sparks": k = FxKind.Sparks; return true;
                default: k = FxKind.Torch; return false;
            }
        }

        /// <summary>How many effects this tier may show: High all, Mid about half, Low none; Reduced Motion none.</summary>
        public static int CapFor(DeviceTier tier, bool reduceMotion) => reduceMotion ? 0 : tier == DeviceTier.Low ? 0 : tier == DeviceTier.High ? MaxEffects : MaxEffectsMid;      // CR-1605: Lite uses the Mid cap

        /// <summary>The tier key of a building at a level, read from the SAME code the Empire scene uses so the two always agree: the Castle's stage from <see cref="CastleStages.StageOf"/> (castle_stages.json: 1, 7, 13, 19, 25) when the new tier art is in
        /// ("S1".."S5"); every other building, and the Castle on the legacy art, its tier from <see cref="EmpireBaseMap.TierOf"/> ("T1".."T3"; a building with fewer tiers falls back to the nearest lower one in <see cref="AnchorsFor"/>).</summary>
        public static string TierKey(string kind, int level, bool newArt)
        {
            level = Mathf.Max(1, level);
            if (newArt && kind == "Castle") return "S" + CastleStages.StageOf(level);
            return "T" + EmpireBaseMap.TierOf(level);
        }

        /// <summary>The rect an aspect-kept sprite of spriteW x spriteH occupies inside a box (the box's centre, the larger side fitted): what <c>Image.preserveAspect</c> draws.</summary>
        public static Vector2 DrawnSize(Vector2 box, float spriteW, float spriteH)
        {
            if (spriteW <= 0f || spriteH <= 0f) return box;
            float s = Mathf.Min(box.x / spriteW, box.y / spriteH);
            return new Vector2(spriteW * s, spriteH * s);
        }

        /// <summary>An anchor in piece space (x, y in 0..1024, origin top-left) as a point in a rect of <paramref name="drawn"/> size centred on its parent (y up, as uGUI).</summary>
        public static Vector2 LocalPoint(Vector2 drawn, float x, float y) => new Vector2((x / PieceSpace - 0.5f) * drawn.x, (0.5f - y / PieceSpace) * drawn.y);

        /// <summary>The frame shown at <paramref name="time"/> seconds (a loop, offset by <paramref name="phase"/> seconds so two flames do not beat together).</summary>
        public static int FrameAt(float time, float fps, int frames, float phase)
        {
            if (frames <= 0 || fps <= 0f) return 0;
            int f = Mathf.FloorToInt(Mathf.Max(0f, time + phase) * fps) % frames;
            return f < 0 ? 0 : f;
        }

        /// <summary>Pixel rect of cell <paramref name="index"/> in a sheet (cells in rows from the TOP-left, as the sidecar describes; Unity rects start bottom-left).</summary>
        public static Rect CellRect(int index, int cols, int cellW, int cellH, int sheetH)
        {
            int cx = index % Mathf.Max(1, cols), cy = index / Mathf.Max(1, cols);
            return new Rect(cx * cellW, sheetH - (cy + 1) * cellH, cellW, cellH);
        }

        public static Vector2 PivotOf(string pivot)
        {
            pivot = pivot ?? string.Empty;
            return pivot.StartsWith("top") ? new Vector2(0.5f, 1f) : pivot.StartsWith("bottom") ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f);
        }

        [Serializable] public class Anchor { public string type; public float x, y, size, phase; }
        [Serializable] public class Placement { public string building, tier; public bool placeholder; public Anchor[] fx; }

        [Serializable]
        public class Config
        {
            public string _note;
            public Placement[] placements;

            public Placement Find(string kind, string tier)
            {
                if (placements == null) return null;
                for (int i = 0; i < placements.Length; i++) if (placements[i].building == kind && placements[i].tier == tier) return placements[i];
                return null;
            }
        }

        public static Config Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<Config>(json); } catch (Exception) { return null; }
        }

        private static Config _cfg; private static bool _cfgTried;
        public static Config Load()
        {
            if (_cfgTried && _cfg != null) return _cfg;
            _cfgTried = true;
            TextAsset ta = Resources.Load<TextAsset>(ConfigResource);
            _cfg = ta != null ? Parse(ta.text) : null;
            return _cfg;
        }

        /// <summary>The anchors that would play for a building at a level, capped by the tier; null when the building has none.</summary>
        public static Anchor[] AnchorsFor(Config cfg, string kind, string tierKey, int cap)
        {
            Placement p = cfg != null ? cfg.Find(kind, tierKey) : null;
            for (int t = tierKey.Length > 1 && tierKey[0] == 'T' && int.TryParse(tierKey.Substring(1), out int n) ? n - 1 : 0; p == null && t >= 1; t--) p = cfg.Find(kind, "T" + t);      // a building with fewer tiers (Gate: T1, T2) uses the nearest lower one
            if (p == null || p.fx == null || cap <= 0) return null;
            if (p.fx.Length <= cap) return p.fx;
            var cut = new Anchor[cap]; Array.Copy(p.fx, cut, cap); return cut;
        }
    }

    /// <summary>One FX sheet cut into frame sprites (shared by every effect that uses it) with its sidecar's numbers.</summary>
    public sealed class BuildingFxSheet
    {
        [Serializable] private class Side { public float fps = 12f; public int frames, cols, rows, cellW, cellH; public string pivot; }
        public Sprite[] Frames; public float Fps; public Vector2 Pivot; public float Aspect;      // Aspect = cell width / cell height
        private static readonly Dictionary<string, BuildingFxSheet> Cache = new Dictionary<string, BuildingFxSheet>();

        public static BuildingFxSheet Get(BuildingCloseUpFxMath.FxKind kind)
        {
            string name = BuildingCloseUpFxMath.SheetName(kind);
            if (Cache.TryGetValue(name, out BuildingFxSheet hit) && hit != null && hit.Frames != null && hit.Frames.Length > 0 && hit.Frames[0] != null) return hit;
            TextAsset ja = Resources.Load<TextAsset>(BuildingCloseUpFxMath.SheetFolder + name); Texture2D tex = Resources.Load<Texture2D>(BuildingCloseUpFxMath.SheetFolder + name);
            if (ja == null || tex == null) { Cache[name] = null; return null; }
            Side s; try { s = JsonUtility.FromJson<Side>(ja.text); } catch (Exception) { return null; }
            if (s == null || s.frames <= 0 || s.cellW <= 0 || s.cellH <= 0) return null;
            // CR-1690 (P1688 item 1): the data (cols, frames) can claim more cells than the texture really holds (the tour player logged "(836,768,209,256) from 836x1024"): count the cells the texture has, keep only the frames that fit, and never ask Sprite.Create for a rect outside it
            int colsFit = Mathf.Max(1, tex.width / s.cellW), rowsFit = Mathf.Max(1, tex.height / s.cellH), count = Mathf.Min(s.frames, colsFit * rowsFit);
            var made = new List<Sprite>();
            for (int f = 0; f < count; f++)
            {
                Rect r = BuildingCloseUpFxMath.CellRect(f, colsFit, s.cellW, s.cellH, tex.height);
                if (r.xMin < 0f || r.yMin < 0f || r.xMax > tex.width || r.yMax > tex.height) continue;
                try { made.Add(Sprite.Create(tex, r, BuildingCloseUpFxMath.PivotOf(s.pivot), 100f)); } catch (ArgumentException) { }
            }
            if (made.Count == 0) { Cache[name] = null; return null; }
            var sh = new BuildingFxSheet { Fps = Mathf.Max(1f, s.fps), Pivot = BuildingCloseUpFxMath.PivotOf(s.pivot), Aspect = s.cellW / (float)s.cellH, Frames = made.ToArray() };
            Cache[name] = sh; return sh;
        }
    }

    /// <summary>Plays the effects of one close-up: one clock, one Image per effect, the sprite swapped only when its frame changes.</summary>
    public sealed class BuildingCloseUpFxPlayer : MonoBehaviour
    {
        private struct Fx { public Image Image; public BuildingFxSheet Sheet; public float Phase; public int Last; }
        private readonly List<Fx> _fx = new List<Fx>();
        public int Count => _fx.Count;

        public void Add(Image image, BuildingFxSheet sheet, float phase) { _fx.Add(new Fx { Image = image, Sheet = sheet, Phase = phase, Last = -1 }); }

        private void Update()
        {
            if (!MotionKit.Allowed) return;
            float t = MotionKit.CurrentTime;
            for (int i = 0; i < _fx.Count; i++)
            {
                Fx fx = _fx[i]; if (fx.Image == null) continue;
                int f = BuildingCloseUpFxMath.FrameAt(t, fx.Sheet.Fps, fx.Sheet.Frames.Length, fx.Phase);
                if (f == fx.Last) continue;
                fx.Image.sprite = fx.Sheet.Frames[f]; fx.Last = f; _fx[i] = fx;
            }
        }
    }

    public static class BuildingCloseUpFx
    {
        public const string RootName = "CloseUpFx", NewArtFolder = "UI/Empire/World/Buildings/";

        /// <summary>CR-1369: CU's new tier piece of a building at a level (<c>World/Buildings/&lt;Kind&gt;_T1..T3</c>, the castle <c>Castle_S1..S5</c>), or null. A piece that is not a transparent 1024 x 1024 cut-out is refused (the imported Castle_S5.png is a full Home screenshot, not a piece).</summary>
        public static Sprite NewTierArt(string kind, int level)
        {
            Sprite s = Resources.Load<Sprite>(NewArtFolder + kind + "_" + BuildingCloseUpFxMath.TierKey(kind, level, true));
            return s != null && Mathf.Approximately(s.rect.width, 1024f) && Mathf.Approximately(s.rect.height, 1024f) ? s : null;
        }

        /// <summary>Builds the effects of <paramref name="kind"/> at <paramref name="level"/> as a child of the art Image (so they scale and move with it). Returns the effect count (0 when nothing plays: Reduced Motion, Low tier, no placement, no sheets).
        /// <paramref name="newArt"/> picks the building's own tier bands (the new tier art) over the three legacy keys.</summary>
        public static int Attach(Image art, string kind, int level, bool newArt)
        {
            if (art == null || art.sprite == null) return 0;
            Transform old = art.transform.Find(RootName); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            int cap = BuildingCloseUpFxMath.CapFor(DeviceTiers.Current, MotionPolicy.ReduceMotion);
            BuildingCloseUpFxMath.Config cfg = BuildingCloseUpFxMath.Load();
            BuildingCloseUpFxMath.Anchor[] anchors = BuildingCloseUpFxMath.AnchorsFor(cfg, kind, BuildingCloseUpFxMath.TierKey(kind, level, newArt), cap);
            if (anchors == null || anchors.Length == 0) return 0;
            RectTransform ar = art.rectTransform; Rect sr = art.sprite.rect;
            Vector2 drawn = BuildingCloseUpFxMath.DrawnSize(ar.rect.size.sqrMagnitude > 1f ? ar.rect.size : ar.sizeDelta, sr.width, sr.height);
            var root = new GameObject(RootName, typeof(RectTransform)); root.transform.SetParent(art.transform, false);
            var rr = (RectTransform)root.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0.5f, 0.5f); rr.sizeDelta = drawn; rr.anchoredPosition = Vector2.zero;
            var player = root.AddComponent<BuildingCloseUpFxPlayer>();
            float scale = drawn.y / BuildingCloseUpFxMath.PieceSpace;
            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                if (!BuildingCloseUpFxMath.TryKind(a.type, out BuildingCloseUpFxMath.FxKind k)) continue;
                BuildingFxSheet sheet = BuildingFxSheet.Get(k); if (sheet == null) continue;
                var go = new GameObject("Fx_" + a.type + "_" + i, typeof(RectTransform), typeof(Image)); go.transform.SetParent(root.transform, false);
                var im = go.GetComponent<Image>(); im.raycastTarget = false; im.preserveAspect = true; im.sprite = sheet.Frames[0];
                var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.pivot = sheet.Pivot;
                float h = Mathf.Max(8f, a.size) * scale; r.sizeDelta = new Vector2(h * sheet.Aspect, h);
                r.anchoredPosition = BuildingCloseUpFxMath.LocalPoint(drawn, a.x, a.y) ;
                player.Add(im, sheet, a.phase > 0f ? a.phase : (i * 0.37f));
            }
            return player.Count;
        }
    }
}
