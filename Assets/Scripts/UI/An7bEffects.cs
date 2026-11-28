using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum An7bBlend { Normal, Additive }

    /// <summary>One AN-7B sprite-sheet clip: 341x192 cells, 6 columns, row-major from the TOP-left, 12 fps (AN10_INTEGRATION_PACKET.md).</summary>
    public sealed class An7bClip
    {
        public readonly string Name; public readonly int Cols, Rows, Frames; public readonly bool Loop; public readonly An7bBlend Blend; public readonly string Root;
        public An7bClip(string name, int rows, int frames, bool loop, An7bBlend blend, string root = null, int cols = 6) { Name = name; Cols = cols; Rows = rows; Frames = frames; Loop = loop; Blend = blend; Root = root ?? An7bEffects.Root; }
        public string Resource => Root + Name + "_sheet";
        public float Seconds => Frames / An7bEffects.Fps;
    }

    /// <summary>
    /// CR-152: the AN-7B effects that are bound, their sheet geometry and the pure rules (frame rectangle, loop / one-shot frame, Reduced Motion still, rarity selection). Pending or deliberately unbound clips are listed so a test can pin them.
    /// </summary>
    public static class An7bEffects
    {
        public const string Root = "UI/Effects/An7b/";
        public const float Fps = 12f, CellW = 341f, CellH = 192f, StillSeconds = 0.6f;

        // loops (38 frames, 6x7)
        public static readonly An7bClip RainLight = new An7bClip("rain_light", 7, 38, true, An7bBlend.Normal);
        public static readonly An7bClip RainHeavy = new An7bClip("rain_heavy", 7, 38, true, An7bBlend.Normal);
        public static readonly An7bClip Snow = new An7bClip("snow", 7, 38, true, An7bBlend.Normal);
        public static readonly An7bClip FallingLeaves = new An7bClip("falling_leaves", 7, 38, true, An7bBlend.Normal);
        public static readonly An7bClip WaterShimmer = new An7bClip("water_shimmer", 7, 38, true, An7bBlend.Additive);
        public static readonly An7bClip GroundFog = new An7bClip("ground_fog", 7, 38, true, An7bBlend.Additive);
        // one-shots (48 frames, 6x8)
        public static readonly An7bClip TapRipple = new An7bClip("tap_ripple", 8, 48, false, An7bBlend.Additive);
        public static readonly An7bClip FoundItem = new An7bClip("found_item", 8, 48, false, An7bBlend.Additive);
        public static readonly An7bClip LevelUpPillar = new An7bClip("levelup_pillar", 8, 48, false, An7bBlend.Additive);
        public static readonly An7bClip RevealRare = new An7bClip("reveal_rare", 8, 48, false, An7bBlend.Additive);
        public static readonly An7bClip RevealLegendary = new An7bClip("reveal_legendary", 8, 48, false, An7bBlend.Additive);
        // CR-177: the AN-17 sheets: one horizontal strip of 12 cells (456x256 at the 256 size), additive, 12 fps (1 s); Reduced Motion shows the middle frame
        public const string An17Root = "UI/Effects/An17/";
        public static readonly An7bClip VictoryConfetti = new An7bClip("victory_confetti", 1, 12, false, An7bBlend.Additive, An17Root, 12);
        public static readonly An7bClip RevealEpic = new An7bClip("reveal_epic", 1, 12, false, An7bBlend.Additive, An17Root, 12);
        public static readonly An7bClip RevealCommon = new An7bClip("reveal_common", 8, 48, false, An7bBlend.Additive);      // CR-177: AN reveal_common for rarity 1-2
        public static readonly An7bClip DefeatAsh = new An7bClip("defeat_ash", 7, 38, true, An7bBlend.Normal);      // CR-229 (3)
        public static readonly An7bClip CrystalGlow = new An7bClip("crystal_glow", 7, 38, true, An7bBlend.Additive);      // CR-229 (5)
        public static readonly An7bClip UpgradeDust = new An7bClip("upgrade_dust", 8, 48, false, An7bBlend.Normal);

        public static readonly An7bClip[] Bound = { RainLight, RainHeavy, Snow, FallingLeaves, WaterShimmer, GroundFog, TapRipple, FoundItem, LevelUpPillar, RevealRare, RevealLegendary, DefeatAsh, CrystalGlow, UpgradeDust, VictoryConfetti, RevealEpic, RevealCommon };
        /// <summary>Delivered but deliberately NOT bound: both are waiting for a redo; reveal_common keeps the existing static ring.</summary>
        public static readonly string[] Pending = { };      // CR-177: both AN-17 sheets are bound now
        public const string KeptStatic = "reveal_common";

        public const float UpgradeDustAlpha = 0.6f;

        /// <summary>The frame to show: a loop wraps on the last frame, a one-shot holds it (and the caller ends it); Reduced Motion is one still frame (the middle one).</summary>
        public static int FrameIndex(An7bClip c, float elapsed, bool reduced)
        {
            if (reduced) return c.Frames / 2;
            int f = Mathf.FloorToInt(Mathf.Max(0f, elapsed) * Fps);
            return c.Loop ? f % c.Frames : Mathf.Min(f, c.Frames - 1);
        }

        public static bool IsFinished(An7bClip c, float elapsed, bool reduced) => !c.Loop && elapsed >= (reduced ? StillSeconds : c.Seconds);

        /// <summary>The cell of a frame inside the sheet texture, Unity sprite space (bottom-left origin); cells are numbered row-major from the top-left.</summary>
        public static Rect FrameRect(An7bClip c, int index, float texW, float texH)
        {
            index = Mathf.Clamp(index, 0, c.Frames - 1);
            int col = index % c.Cols, row = index / c.Cols;
            float w = texW / c.Cols, h = texH / c.Rows;
            return new Rect(col * w, texH - (row + 1) * h, w, h);
        }

        /// <summary>Pack reveal by rarity: rare for 3-4, legendary for 6-7. Common (1-2) keeps the existing static ring; Epic (5) is pending its redo and keeps the existing purple shaft. Null = not an AN-7B reveal.</summary>
        public static An7bClip ForReveal(int rarity) => rarity >= 6 ? RevealLegendary : rarity == 5 ? RevealEpic : rarity >= 3 && rarity <= 4 ? RevealRare : RevealCommon;

        public static An7bClip ByName(string name) { foreach (An7bClip c in Bound) if (c.Name == name) return c; return null; }

        // ---------------------------------------------------------------- the additive material (glows)
        private static Material _additive; private static bool _additiveTried;
        /// <summary>An additive UI material, or null when the shader is not available in this build (the clip then draws normally).</summary>
        public static Material AdditiveMaterial()
        {
            if (_additiveTried) return _additive;
            _additiveTried = true;
            Shader s = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Mobile/Particles/Additive");
            if (s != null) _additive = new Material(s) { name = "An7bAdditive", hideFlags = HideFlags.HideAndDontSave };
            return _additive;
        }

        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();
        public static void ResetForTests() { Cache.Clear(); }

        /// <summary>The clip's frame sprites (cut from the sheet without reading pixels), cached; null when the sheet is missing.</summary>
        public static Sprite[] Frames(An7bClip c)
        {
            if (Cache.TryGetValue(c.Name, out Sprite[] cached) && cached != null && cached.Length > 0 && cached[0] != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>(c.Resource);
            if (tex == null) { Cache[c.Name] = null; return null; }
            var s = new Sprite[c.Frames];
            for (int i = 0; i < s.Length; i++) { s[i] = Sprite.Create(tex, FrameRect(c, i, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect); s[i].name = c.Name + "_f" + i; }
            Cache[c.Name] = s;
            return s;
        }
    }

    /// <summary>
    /// CR-154: the AN-12 build effects (same 341x192 / 6-column sheet format as AN-7B, so the same player runs them) and the pure rules of how they sit on a building's footprint and when they run.
    /// </summary>
    public static class An12Effects
    {
        public const string Root = "UI/Effects/An12/";
        public static readonly An7bClip ScaffoldGlow = new An7bClip("bld_scaffold_glow", 7, 38, true, An7bBlend.Additive, Root);
        public static readonly An7bClip CompletionFlash = new An7bClip("bld_completion_flash", 8, 48, false, An7bBlend.Additive, Root);
        /// <summary>Construction dust is NOT the AN dust clip: it is built from the EXISTING upgrade_dust (looped) and ground_fog sheets.</summary>
        public static readonly An7bClip DustLoop = new An7bClip("upgrade_dust", 8, 48, true, An7bBlend.Normal);
        public static readonly An7bClip FogLoop = An7bEffects.GroundFog;

        public const float GlowScale = 1f, FlashScale = 1.6f, DustScale = 0.35f;
        public const float GlowAlpha = 0.8f, FlashAlpha = 1f, DustAlpha = 0.25f, FogAlpha = 0.3f;
        public const string NotUsed = "bld_construction_dust";

        /// <summary>A clip rect on a footprint: centred on it, <paramref name="scale"/> times the footprint WIDTH, the clip's own 341:192 aspect kept (it bleeds past the footprint's height when the footprint is flatter than the clip).</summary>
        public static Rect ScaledRect(Rect footprint, float scale)
        {
            float w = footprint.width * scale, h = w * An7bEffects.CellH / An7bEffects.CellW;
            return new Rect(footprint.center.x - w * 0.5f, footprint.center.y - h * 0.5f, w, h);
        }

        public enum Change { None, StartConstruction, StopConstruction }
        /// <summary>The construction effects follow the building's under-construction state: they start when it begins, stop when it ends. The completion flash is a separate one-shot played on the complete moment.</summary>
        public static Change Decide(bool wasBuilding, bool isBuilding) => wasBuilding == isBuilding ? Change.None : isBuilding ? Change.StartConstruction : Change.StopConstruction;

        public struct Layer { public An7bClip Clip; public float Scale, Alpha; }
        /// <summary>What runs while a building is under construction, back to front: the scaffold glow at the footprint, then fog and dust at 35 percent of it.</summary>
        public static Layer[] ConstructionLayers() => new[]
        {
            new Layer { Clip = ScaffoldGlow, Scale = GlowScale, Alpha = GlowAlpha },
            new Layer { Clip = FogLoop, Scale = DustScale, Alpha = FogAlpha },
            new Layer { Clip = DustLoop, Scale = DustScale, Alpha = DustAlpha },
        };
    }

    /// <summary>Plays one <see cref="An7bClip"/> on an Image: a loop never ends (until destroyed), a one-shot removes itself. Reduced Motion: one still frame (a one-shot holds it briefly). Never takes input.</summary>
    public sealed class An7bPlayer : MonoBehaviour
    {
        private An7bClip _clip; private Image _image; private Sprite[] _frames; private float _t;
        public An7bClip Clip => _clip;

        /// <summary>A looping clip stretched over an anchored box of its parent (fractions 0..1 of the parent).</summary>
        public static An7bPlayer Loop(Transform parent, An7bClip clip, Vector2 anchorMin, Vector2 anchorMax, float alpha, string name = null)
        {
            An7bPlayer p = Make(parent, clip, alpha, name);
            if (p == null) return null;
            var rt = (RectTransform)p.transform; rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return p;
        }

        /// <summary>A one-shot centred on an anchored position of its parent (parent centre origin, y up), at a pixel size. Null when the sheet is missing.</summary>
        public static An7bPlayer PlayOnce(Transform parent, Vector2 centre, Vector2 size, An7bClip clip, float alpha = 1f)
        {
            An7bPlayer p = Make(parent, clip, alpha, null);
            if (p == null) return null;
            var rt = (RectTransform)p.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = size; rt.anchoredPosition = centre;
            return p;
        }

        private static An7bPlayer Make(Transform parent, An7bClip clip, float alpha, string name)
        {
            if (parent == null || clip == null) return null;
            if (MotionPolicy.ReduceMotion) return null;      // CR-177 step 6: Reduced Motion = no AN effect (never a frozen mid-frame)
            Sprite[] frames = An7bEffects.Frames(clip);
            if (frames == null) return null;
            var go = new GameObject(name ?? "An7b_" + clip.Name, typeof(RectTransform), typeof(Image), typeof(An7bPlayer));
            go.transform.SetParent(parent, false);
            var p = go.GetComponent<An7bPlayer>();
            p._clip = clip; p._frames = frames; p._image = go.GetComponent<Image>();
            p._image.raycastTarget = false; p._alpha = alpha; p._image.color = new Color(1f, 1f, 1f, 0f); p._image.preserveAspect = false;      // WH: invisible until its first Update tick: frame 0 of the reveal sheets is a pale rectangle (the pack-reveal ghost box in a still capture, and a one-frame flash in play)
            if (clip.Blend == An7bBlend.Additive) { Material m = An7bEffects.AdditiveMaterial(); if (m != null) p._image.material = m; }
            p.Show();
            return p;
        }

        private float _alpha = 1f;
        private void Show() { if (_image != null) _image.sprite = _frames[An7bEffects.FrameIndex(_clip, _t, MotionPolicy.ReduceMotion)]; }

        private void Update()
        {
            bool reduced = MotionPolicy.ReduceMotion;
            _t += Time.unscaledDeltaTime;
            if (_image != null && _image.color.a < _alpha) _image.color = new Color(1f, 1f, 1f, _alpha);
            Show();
            if (An7bEffects.IsFinished(_clip, _t, reduced)) Destroy(gameObject);
        }
    }

    /// <summary>
    /// CR-152: the Empire's AN-7B overlay layer: weather (light rain, heavy rain, snow: OFF), falling leaves (OFF) and the two ambient clips that are on by default (water shimmer, ground fog in the bottom third). Each overlay is a looping player
    /// whose active state follows a <see cref="ScreenMotion"/> switch; Reduced Motion shows its still frame.
    /// </summary>
    public sealed class EmpireAn7bOverlays : MonoBehaviour
    {
        public struct Def { public An7bClip Clip; public Vector2 Min, Max; public float Alpha; public Func<bool> On; }
        private readonly List<KeyValuePair<Def, An7bPlayer>> _layers = new List<KeyValuePair<Def, An7bPlayer>>();

        /// <summary>The overlay table: which clip, where, how strong, and the switch that turns it on.</summary>
        public static List<Def> Table() => new List<Def>
        {
            new Def { Clip = An7bEffects.WaterShimmer, Min = Vector2.zero, Max = Vector2.one, Alpha = 0.35f, On = () => ScreenMotion.WaterShimmer },
            new Def { Clip = An7bEffects.GroundFog, Min = new Vector2(0f, 0f), Max = new Vector2(1f, 1f / 3f), Alpha = 0.5f, On = () => ScreenMotion.GroundFog },
            new Def { Clip = An7bEffects.FallingLeaves, Min = Vector2.zero, Max = Vector2.one, Alpha = 0.9f, On = () => ScreenMotion.FallingLeaves },
            new Def { Clip = An7bEffects.Snow, Min = Vector2.zero, Max = Vector2.one, Alpha = 0.9f, On = () => ScreenMotion.Snow },
            new Def { Clip = An7bEffects.RainLight, Min = Vector2.zero, Max = Vector2.one, Alpha = 0.45f, On = () => ScreenMotion.LightRain && !ScreenMotion.HeavyRain },
            new Def { Clip = An7bEffects.RainHeavy, Min = Vector2.zero, Max = Vector2.one, Alpha = 0.6f, On = () => ScreenMotion.HeavyRain },
        };

        public static EmpireAn7bOverlays Add(Transform parent)
        {
            var go = new GameObject("An7bOverlays", typeof(RectTransform), typeof(EmpireAn7bOverlays));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var o = go.GetComponent<EmpireAn7bOverlays>();
            foreach (Def d in Table())
            {
                An7bPlayer p = An7bPlayer.Loop(go.transform, d.Clip, d.Min, d.Max, d.Alpha);
                if (p == null) continue;
                p.gameObject.SetActive(d.On());
                o._layers.Add(new KeyValuePair<Def, An7bPlayer>(d, p));
            }
            return o;
        }

        private void Update()
        {
            foreach (var kv in _layers)
            {
                if (kv.Value == null) continue;
                bool on = kv.Key.On();
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
            }
        }
    }
}
