using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-407: the castle's five visual stages by castle level, and where each stage's art lives. ONE castle, two places: the Empire 3D scene shows the stage's model; the World Map shows an impostor sprite
    /// pre-rendered from that same model at the game camera angle (yaw -43, pitch 32), so both show the same castle. Plain rules and data (Resources/Config/castle_stages.json); no Unity objects beyond a TextAsset.
    /// </summary>
    public static class CastleStages
    {
        public const int StageCount = 5;
        public const string ConfigResource = "Config/castle_stages";
        public const string ImpostorFolder = "UI/WorldMap3DV1/buildings/";
        public const string ImpostorPrefix = "Castle3D_S";

        [Serializable] private sealed class Entry { public int stage; public int minLevel; public float width; }
        [Serializable] private sealed class File { public int maxLevel; public Entry[] stages; }

        private static int[] _minLevels;      // index 0..4 = stage 1..5
        private static float[] _widths;

        /// <summary>CR-418: footprint width of each stage in game units, S1 smallest to S5 largest (used when the config has no usable widths).</summary>
        public static readonly float[] DefaultWidths = { 9.0f, 10.5f, 12.3f, 14.3f, 16.5f };

        /// <summary>The world width (game units, the wider of the model's X and Z extents) the castle of a stage is scaled to; from the config "width" fields, rising with the stage.</summary>
        public static float WidthOf(int stage)
        {
            if (_widths == null)
            {
                var w = (float[])DefaultWidths.Clone();
                TextAsset ta = Resources.Load<TextAsset>(ConfigResource);
                try
                {
                    File f = ta != null ? JsonUtility.FromJson<File>(ta.text) : null;
                    if (f != null && f.stages != null && f.stages.Length == StageCount)
                    {
                        var c = new float[StageCount]; bool ok = true;
                        foreach (Entry e in f.stages) { if (e.stage < 1 || e.stage > StageCount || e.width <= 0f) { ok = false; break; } c[e.stage - 1] = e.width; }
                        for (int i = 1; ok && i < StageCount; i++) if (c[i] <= c[i - 1]) ok = false;
                        if (ok) w = c;
                    }
                }
                catch (Exception) { }
                _widths = w;
            }
            return _widths[Mathf.Clamp(stage, 1, StageCount) - 1];
        }

        /// <summary>Equal bands over the level cap: the default when the data file is missing or unusable.</summary>
        public static int[] EqualBands(int maxLevel)
        {
            var mins = new int[StageCount]; int band = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(StageCount, maxLevel) / (float)StageCount));
            for (int i = 0; i < StageCount; i++) mins[i] = 1 + i * band;
            return mins;
        }

        /// <summary>Parse the data file; null when it does not describe five rising stages starting at level 1.</summary>
        public static int[] ParseMinLevels(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                File f = JsonUtility.FromJson<File>(json);
                if (f == null || f.stages == null || f.stages.Length != StageCount) return null;
                var mins = new int[StageCount];
                foreach (Entry e in f.stages) { if (e.stage < 1 || e.stage > StageCount) return null; mins[e.stage - 1] = e.minLevel; }
                if (mins[0] != 1) return null;
                for (int i = 1; i < StageCount; i++) if (mins[i] <= mins[i - 1]) return null;
                return mins;
            }
            catch (Exception) { return null; }
        }

        private static int[] MinLevels()
        {
            if (_minLevels != null) return _minLevels;
            TextAsset ta = Resources.Load<TextAsset>(ConfigResource);
            _minLevels = ParseMinLevels(ta != null ? ta.text : null) ?? EqualBands(PlayerEmpireData.MaxCastleLevel);
            return _minLevels;
        }

        private static readonly Dictionary<string, bool> _impostorExists = new Dictionary<string, bool>();
        public static void ResetForTests() { _minLevels = null; _widths = null; _impostorExists.Clear(); }

        /// <summary>The first level of each stage (stage 1 to 5).</summary>
        public static IReadOnlyList<int> StageStartLevels => MinLevels();

        /// <summary>The stage (1 to 5) of a castle level; levels below 1 count as 1 and levels above the cap as the top stage.</summary>
        public static int StageOf(int level) => StageOf(level, MinLevels());

        public static int StageOf(int level, int[] minLevels)
        {
            int stage = 1;
            for (int i = 0; i < minLevels.Length; i++) if (level >= minLevels[i]) stage = i + 1;
            return Mathf.Clamp(stage, 1, StageCount);
        }

        // ------------------------------------------------------------------ the model of a stage (Empire 3D)
        /// <summary>The name prefix of a stage's own model file: Castle_S1 .. Castle_S5.</summary>
        public static string ModelPrefix(int stage) => "Castle_S" + Mathf.Clamp(stage, 1, StageCount);

        /// <summary>True for a model file that is a stage-5 stand-in: the Tencent castle (it exists before the numbered stage models do).</summary>
        public static bool IsStageFiveStandIn(string modelName) => !string.IsNullOrEmpty(modelName) && modelName.ToLowerInvariant().Contains("tencent");

        /// <summary>Pick the model of a stage from the candidates (names starting with Castle): the stage's own file; else the stage-5 file or stand-in (stage 5 is built first for every stage); else the first candidate.</summary>
        public static T PickModel<T>(IEnumerable<T> candidates, Func<T, string> nameOf, int stage) where T : class
        {
            T own = null, five = null, any = null;
            string prefix = ModelPrefix(stage), five5 = ModelPrefix(StageCount);
            foreach (T c in candidates)
            {
                string n = c != null ? nameOf(c) : null; if (string.IsNullOrEmpty(n) || !n.StartsWith("Castle")) continue;
                if (any == null) any = c;
                if (n.StartsWith(prefix)) own = c;
                if (n.StartsWith(five5) || IsStageFiveStandIn(n)) five = c;
            }
            return own ?? five ?? any;
        }

        // ------------------------------------------------------------------ the World Map impostor sprites
        public enum Team { Own, Grey, Red }

        public static string ImpostorName(int stage, Team team) => ImpostorPrefix + Mathf.Clamp(stage, 1, StageCount) + (team == Team.Grey ? "_Grey" : team == Team.Red ? "_Red" : string.Empty);
        public static string ImpostorPath(int stage, Team team) => ImpostorFolder + ImpostorName(stage, team);

        /// <summary>The impostor piece name (under WorldMap3DV1/buildings) for a castle marker at a level, or null when that impostor has not been generated yet (the map then keeps its existing Castle_*_B sprites).</summary>
        public static string ImpostorPiece(bool friendly, int level)
        {
            string name = ImpostorName(StageOf(level), friendly ? Team.Own : Team.Red);
            if (!_impostorExists.TryGetValue(name, out bool exists)) _impostorExists[name] = exists = Resources.Load<Sprite>(ImpostorFolder + name) != null;
            return exists ? name : null;
        }

        // ------------------------------------------------------------------ team colours by hue shift (pure)
        /// <summary>Hue shift in turns (the own castle's blue roofs to red: about +0.40) and a saturation scale (grey: about 0.15). Alpha is kept.</summary>
        public static Color32[] Recolor(Color32[] pixels, float hueShiftTurns, float saturationScale)
        {
            var o = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (p.a == 0) { o[i] = p; continue; }
                Color.RGBToHSV(new Color32(p.r, p.g, p.b, 255), out float h, out float s, out float v);
                h = Mathf.Repeat(h + hueShiftTurns, 1f); s = Mathf.Clamp01(s * saturationScale);
                Color c = Color.HSVToRGB(h, s, v);
                o[i] = new Color32((byte)Mathf.RoundToInt(c.r * 255f), (byte)Mathf.RoundToInt(c.g * 255f), (byte)Mathf.RoundToInt(c.b * 255f), p.a);
            }
            return o;
        }

        public const float RedHueShift = 0.40f, GreySaturation = 0.15f;
    }
}
