using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    // MT-60 (CR-351): the C# side of the FigureMotion and BuildingAmbience shaders (Assets/Resources/Shaders). The maths mirrors the shader constants and reuses MotionKit's easing and wobble (CR-349, ca921cb4); it is pure and EditMode-testable.
    // Nothing here is attached to a screen: each presenter adds FigureMotionRig / BuildingAmbienceRig itself (docs/FIGURE_MOTION_ATTACH_LIST_2026-10-21.md lists where).

    /// <summary>Pure functions behind the FigureMotion shader (same constants, same curves).</summary>
    public static class FigureMotionMath
    {
        public const float BreathPeriod = 3.2f, BreathScale = 0.012f, BreathBobPx = 3f, CapeStart = 0.7f, CapeAmplitudePx = 4f, RimStrength = 0.18f, ShadowAlpha = 0.35f, PulsePeriod = 1.8f;
        public static readonly Vector2 RimDirection = new Vector2(-1f, 1f).normalized;      // warm light from the upper left (texture y points up)

        /// <summary>Weight of the breathing warp from the feet (0) to the head (1): the head moves most.</summary>
        public static float BreathWeight(float heightFrac) => MotionKit.WobbleWeight(heightFrac);

        /// <summary>Vertical displacement (px) of a vertex at height fraction <paramref name="h"/> on a figure <paramref name="rectHeightPx"/> tall: a 3 px bob plus the 1.2 percent rise, weighted to the head.</summary>
        public static float BreathOffsetPx(float time, float phase, float h, float rectHeightPx, bool reduceMotion)
        {
            if (reduceMotion) return 0f;
            return BreathWeight(h) * (BreathBobPx + rectHeightPx * BreathScale) * MotionKit.Wave(time + phase, BreathPeriod);
        }

        /// <summary>Weight of the cape sway: 0 below 70 percent of the height, rising smoothly to 1 at the top edge (the top 30 percent).</summary>
        public static float CapeWeight(float heightFrac)
        {
            float t = Mathf.Clamp01((heightFrac - CapeStart) / (1f - CapeStart));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Horizontal sway (px) of a vertex at height fraction <paramref name="h"/>.</summary>
        public static float CapeOffsetPx(float time, float phase, float h, bool reduceMotion)
        {
            if (reduceMotion) return 0f;
            float w = CapeWeight(h);
            return Mathf.Sin((time + phase) * 2.1f + h * 3f) * CapeAmplitudePx * w * w;
        }

        /// <summary>MT-64: the displacement (px) of a point at height fraction <paramref name="h"/> (0 feet .. 1 head) on a figure <paramref name="rectHeightPx"/> tall: the cape sway across (top 30 percent) and the breathing rise up (head most).</summary>
        public static Vector2 WarpOffsetPx(float time, float phase, float h, float rectHeightPx, bool reduceMotion)
            => new Vector2(CapeOffsetPx(time, phase, h, reduceMotion), BreathOffsetPx(time, phase, h, rectHeightPx, reduceMotion));

        /// <summary>Strength of the emissive pulse on the bright-pixel mask (0.55 .. 1.0); steady under Reduced Motion.</summary>
        public static float PulseAt(float time, float phase, bool reduceMotion) => reduceMotion ? 0.55f : 0.55f + 0.45f * MotionKit.Wave(time + phase, PulsePeriod);

        /// <summary>The rim light is the one effect Reduced Motion keeps.</summary>
        public static float RimAt(bool reduceMotion) => RimStrength;

        /// <summary>Which of the effects are moving: false for everything but the rim light and the shadow under Reduced Motion.</summary>
        public static bool IsMoving(bool reduceMotion) => !reduceMotion;

        /// <summary>The vertex's coordinates inside its rect: x across 0..1, y from the feet (0) to the head (1). A degenerate rect gives (0, 0).</summary>
        public static Vector2 Local(Vector2 position, Rect rect)
        {
            if (rect.width <= 0f || rect.height <= 0f) return Vector2.zero;
            return new Vector2(Mathf.Clamp01((position.x - rect.xMin) / rect.width), Mathf.Clamp01((position.y - rect.yMin) / rect.height));
        }

        /// <summary>A stable phase (seconds, 0..BreathPeriod) from a figure id, so a row of standees does not breathe in step.</summary>
        public static float PhaseFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0f;
            unchecked { uint h = 2166136261u; foreach (char c in id) h = (h ^ c) * 16777619u; return (h % 1000u) / 1000f * BreathPeriod; }
        }
    }

    // MT-64: the motion is a MESH warp done on the CPU, not in the shader. A Simple Image is one quad, and a vertex shader can only move its four corners (a shear), so the rigs subdivide the quad into a grid and move every vertex by the pure functions below.
    // Nothing depends on uv1 / uv2 reaching the shader or on a shader global for the movement, so it cannot silently produce zeros; the time is MotionKit.CurrentTime (the capture's clock in a filmstrip) and Reduced Motion is read from MotionPolicy directly.
    public static class FigureMeshGrid
    {
        public const int Cells = 8;

        /// <summary>The axis-aligned quad a Simple Image produced: its bounds, its uv bounds and its colour.</summary>
        public struct QuadData { public Vector2 Min, Max, UvMin, UvMax; public Color32 Color; }

        public static bool TryReadQuad(IList<UIVertex> stream, out QuadData q)
        {
            q = default(QuadData);
            if (stream == null || stream.Count != 6) return false;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (UIVertex v in stream) { min = Vector2.Min(min, v.position); max = Vector2.Max(max, v.position); }
            if (max.x - min.x < 1e-4f || max.y - min.y < 1e-4f) return false;
            bool gotMin = false, gotMax = false;
            foreach (UIVertex v in stream)
            {
                if (!gotMin && Mathf.Approximately(v.position.x, min.x) && Mathf.Approximately(v.position.y, min.y)) { q.UvMin = new Vector2(v.uv0.x, v.uv0.y); gotMin = true; }
                if (!gotMax && Mathf.Approximately(v.position.x, max.x) && Mathf.Approximately(v.position.y, max.y)) { q.UvMax = new Vector2(v.uv0.x, v.uv0.y); gotMax = true; }
            }
            if (!gotMin || !gotMax) return false;
            q.Min = min; q.Max = max; q.Color = stream[0].color;
            return true;
        }

        /// <summary>Fills <paramref name="vh"/> with an (nx + 1) x (ny + 1) grid over the quad. <paramref name="offsetAt"/> gives the displacement (px) of the grid point at (u across, v up) in 0..1 of the quad; <paramref name="uv1At"/> / <paramref name="uv2"/> are the optional shader extras.</summary>
        public static void Fill(VertexHelper vh, QuadData q, int nx, int ny, System.Func<float, float, Vector2> offsetAt, System.Func<float, float, Vector4> uv1At, Vector4 uv2)
        {
            vh.Clear();
            for (int iy = 0; iy <= ny; iy++)
                for (int ix = 0; ix <= nx; ix++)
                {
                    float u = ix / (float)nx, v = iy / (float)ny;
                    var vert = UIVertex.simpleVert;
                    Vector2 pos = new Vector2(Mathf.Lerp(q.Min.x, q.Max.x, u), Mathf.Lerp(q.Min.y, q.Max.y, v));
                    Vector2 off = offsetAt != null ? offsetAt(u, v) : Vector2.zero;
                    vert.position = new Vector3(pos.x + off.x, pos.y + off.y, 0f);
                    vert.uv0 = new Vector4(Mathf.Lerp(q.UvMin.x, q.UvMax.x, u), Mathf.Lerp(q.UvMin.y, q.UvMax.y, v), 0f, 0f);
                    vert.uv1 = uv1At != null ? uv1At(u, v) : Vector4.zero;
                    vert.uv2 = uv2;
                    vert.color = q.Color;
                    vh.AddVert(vert);
                }
            for (int iy = 0; iy < ny; iy++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int i0 = iy * (nx + 1) + ix, i1 = i0 + 1, i2 = i0 + nx + 1, i3 = i2 + 1;
                    vh.AddTriangle(i0, i2, i3); vh.AddTriangle(i3, i1, i0);
                }
        }
    }

    /// <summary>Pure functions behind the BuildingAmbience shader and the smoke anchors (same constants).</summary>
    public static class BuildingAmbienceMath
    {
        public const int ModeTorch = 0, ModeWindow = 1, ModeSmoke = 2, ModeBanner = 3;
        public const float SmokePeriod = 8f, BannerAmplitudePx = 4f;
        public const int MaxAnchorsPerKind = 8;

        /// <summary>Torch flicker 0.5 .. 1.0 (two incommensurate sines); a steady 0.78 under Reduced Motion.</summary>
        public static float TorchAt(float time, bool reduceMotion)
        {
            if (reduceMotion) return 0.78f;
            return Mathf.Clamp(0.78f + 0.14f * Mathf.Sin(time * 13f) * Mathf.Sin(time * 7.3f), 0.5f, 1f);
        }

        /// <summary>Window glow 0.6 .. 1.0 on a slow pulse; steady 0.8 under Reduced Motion.</summary>
        public static float WindowAt(float time, bool reduceMotion) => reduceMotion ? 0.8f : 0.8f + 0.2f * Mathf.Sin(time * 0.9f);

        /// <summary>Where a smoke puff is in its life, 0..1 (rises from the anchor, fades at both ends).</summary>
        public static float SmokeProgress(float time, float phase) => Mathf.Repeat((time + phase) / SmokePeriod, 1f);

        public static float SmokeAlpha(float progress) => 0.5f * Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);

        /// <summary>Where a smoke puff is, as a fraction of the building image (x drift, y rise), at progress 0..1: it rises 25 percent of the image and drifts a little sideways.</summary>
        public static Vector2 SmokeOffsetFraction(float progress) { float p = Mathf.Clamp01(progress); return new Vector2(0.03f * Mathf.Sin(p * 6f), 0.25f * p); }

        /// <summary>Banner sway (px) at hang fraction h (0 pole, 1 free edge): the pole is fixed. Same curve as MotionKit.SwayOffset.</summary>
        public static float BannerOffsetPx(float time, float h, bool reduceMotion) => reduceMotion ? 0f : MotionKit.SwayOffset(time, Mathf.Clamp01(h), BannerAmplitudePx);
    }

    /// <summary>The two shared materials (one per effect). Created once from the shaders in Resources/Shaders; null when a shader is missing (the rigs then do nothing, so a figure is never broken by a missing shader).</summary>
    public static class MotionShaderMaterials
    {
        public const string FigureShaderPath = "Shaders/FigureMotion", BuildingShaderPath = "Shaders/BuildingAmbience";
        public const string ReduceMotionGlobal = "_MOD_ReduceMotion";
        private static Material _figure, _building;

        public static Material Figure => _figure != null ? _figure : (_figure = Make(FigureShaderPath, "FigureMotionMaterial"));
        public static Material Building => _building != null ? _building : (_building = Make(BuildingShaderPath, "BuildingAmbienceMaterial"));

        private static Material Make(string path, string name)
        {
            Shader s = Resources.Load<Shader>(path);
            if (s == null) { Debug.LogWarning("[Motion] " + name + ": shader Resources/" + path + " not found; the effect is off."); return null; }
            if (!s.isSupported) { Debug.LogWarning("[Motion] " + name + ": shader '" + s.name + "' is not supported on this device / mode (isSupported = false); the effect is off."); return null; }
            return new Material(s) { name = name, hideFlags = HideFlags.DontSave };
        }

        public const AdditionalCanvasShaderChannels RequiredChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;

        /// <summary>MT-63: the rigs write their per-vertex data (local coordinates, phase, mode) into uv1 and uv2, and the canvas only delivers those to the shader when its additional channels include them. Every canvas above the graphic gets the flags (the nested one that batches it and the root), and the graphic is rebuilt when a flag changed.
        /// Without this the shader read zeros: no head weight, no cape weight, every ambience quad a torch, so nothing moved.</summary>
        public static bool EnsureChannels(Graphic g)
        {
            if (g == null) return false;
            bool changed = false;
            foreach (Canvas c in g.GetComponentsInParent<Canvas>(true))
            {
                if ((c.additionalShaderChannels & RequiredChannels) == RequiredChannels) continue;
                c.additionalShaderChannels |= RequiredChannels;
                changed = true;
            }
            if (changed) g.SetAllDirty();
            return changed;
        }

        public static bool HasChannels(Graphic g)
        {
            if (g == null) return false;
            Canvas[] canvases = g.GetComponentsInParent<Canvas>(true);
            if (canvases.Length == 0) return false;
            foreach (Canvas c in canvases) if ((c.additionalShaderChannels & RequiredChannels) != RequiredChannels) return false;
            return true;
        }

        /// <summary>MT-66: the product of every CanvasGroup alpha above the graphic (0 = invisible however it is drawn). A screen whose entry fade has not run (the fade ticks in Update, which an EditMode capture never runs) is at 0.</summary>
        public static float EffectiveAlpha(Graphic g)
        {
            float a = 1f;
            if (g == null) return 0f;
            foreach (CanvasGroup cg in g.GetComponentsInParent<CanvasGroup>(true)) { a *= cg.alpha; if (cg.ignoreParentGroups) break; }
            return a;
        }

        /// <summary>MT-66: the graphic's rect in the 1920 x 1080 frame (origin top-left), from its corners relative to the root canvas.</summary>
        public static Rect ScreenRect1080(Graphic g)
        {
            if (g == null || g.canvas == null) return new Rect(0f, 0f, 0f, 0f);
            Canvas root = g.canvas.rootCanvas;
            var rt = (RectTransform)root.transform;
            Rect cr = rt.rect;
            if (cr.width <= 0f || cr.height <= 0f) return new Rect(0f, 0f, 0f, 0f);
            var c = new Vector3[4];
            g.rectTransform.GetWorldCorners(c);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector3 w in c)
            {
                Vector3 l = rt.InverseTransformPoint(w);
                float x = (l.x - cr.xMin) / cr.width * 1920f, y = (cr.yMax - l.y) / cr.height * 1080f;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>MT-67: every other drawn picture that overlaps the figure's rect (at least a fifth of it) and is rendered AFTER it (a later canvas, or later in the same canvas), with its sprite, alpha and rendering order. A baked copy or a glow of the same art on top would hide the moving figure.</summary>
        public static string DescribeCovering(Graphic figure, GameObject root)
        {
            if (figure == null || root == null) return "no figure\n";
            Rect fr = ScreenRect1080(figure);
            float figArea = Mathf.Max(1f, fr.width * fr.height);
            Graphic[] all = root.GetComponentsInChildren<Graphic>(true);
            int figIndex = System.Array.IndexOf(all, figure);
            int figOrder = figure.canvas != null ? figure.canvas.renderOrder : 0;
            var sb = new System.Text.StringBuilder();
            sb.Append("figure ").Append(figure.name).Append(" | renderOrder=").Append(figOrder).Append(" | sortingOrder=").Append(figure.canvas != null ? figure.canvas.sortingOrder : 0).Append(" | frame=").Append(fr.ToString("0")).Append('\n');
            for (int i = 0; i < all.Length; i++)
            {
                Graphic g = all[i];
                if (g == figure || !g.gameObject.activeInHierarchy || !g.enabled || g.canvasRenderer == null || g.canvasRenderer.cull) continue;
                string pic = g is Image im && im.sprite != null ? im.sprite.name : (g is RawImage ri && ri.texture != null ? ri.texture.name : null);
                float alpha = EffectiveAlpha(g) * g.color.a;
                if (alpha < 0.02f) continue;
                int order = g.canvas != null ? g.canvas.renderOrder : 0;
                bool after = order > figOrder || (order == figOrder && i > figIndex);
                if (!after) continue;
                Rect r = ScreenRect1080(g);
                float ox = Mathf.Max(0f, Mathf.Min(r.xMax, fr.xMax) - Mathf.Max(r.xMin, fr.xMin)), oy = Mathf.Max(0f, Mathf.Min(r.yMax, fr.yMax) - Mathf.Max(r.yMin, fr.yMin));
                if (ox * oy < figArea * 0.2f) continue;
                string path = g.name; for (Transform t = g.transform.parent; t != null && t != root.transform.parent; t = t.parent) path = t.name + "/" + path;
                sb.Append("  covers: ").Append(path).Append(" | ").Append(g.GetType().Name).Append(" | sprite=").Append(pic ?? "(none: a flat colour)").Append(" | alpha=").Append(alpha.ToString("0.00"))
                  .Append(" | renderOrder=").Append(order).Append(" | frame=").Append(r.ToString("0")).Append(" | overlap=").Append(Mathf.RoundToInt(ox * oy / figArea * 100f)).Append("% of the figure\n");
            }
            return sb.ToString();
        }

        /// <summary>MT-67: the mesh the canvas renderer holds for a graphic: vertex count, the first four vertices, and the shader it renders with.</summary>
        public static string DescribeMesh(Graphic g)
        {
            if (g == null || g.canvasRenderer == null) return "no graphic";
            Mesh m = g.canvasRenderer.GetMesh();
            var sb = new System.Text.StringBuilder();
            sb.Append("mesh verts=").Append(m != null ? m.vertexCount : -1);
            if (m != null) { Vector3[] v = m.vertices; for (int i = 0; i < 4 && i < v.Length; i++) sb.Append(" v").Append(i).Append("=").Append(v[i].ToString("0.0")); }
            Material rm = g.materialForRendering;
            sb.Append(" | renders with ").Append(rm != null && rm.shader != null ? rm.shader.name : "null");
            return sb.ToString();
        }

        /// <summary>MT-66: the largest drawn pictures on the screen (active, with a sprite or texture, inside the frame), biggest first, so a report shows which Image is actually visible and whether it carries a rig.</summary>
        public static string DescribeVisible(GameObject root, int top = 8)
        {
            var found = new List<KeyValuePair<float, string>>();
            if (root == null) return "no root\n";
            var frame = new Rect(0f, 0f, 1920f, 1080f);
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                string pic = g is Image im && im.sprite != null ? im.sprite.name : (g is RawImage ri && ri.texture != null ? ri.texture.name : null);
                if (pic == null || !g.gameObject.activeInHierarchy || !g.enabled) continue;
                Rect r = ScreenRect1080(g);
                float x0 = Mathf.Max(r.xMin, frame.xMin), x1 = Mathf.Min(r.xMax, frame.xMax), y0 = Mathf.Max(r.yMin, frame.yMin), y1 = Mathf.Min(r.yMax, frame.yMax);
                float area = Mathf.Max(0f, x1 - x0) * Mathf.Max(0f, y1 - y0);
                if (area < 20000f) continue;
                if (r.width >= 1800f && r.height >= 1000f) continue;      // the full-screen backdrop is not a figure
                string path = g.name; for (Transform t = g.transform.parent; t != null && t != root.transform.parent; t = t.parent) path = t.name + "/" + path;
                found.Add(new KeyValuePair<float, string>(area, "visible " + path + " | sprite=" + pic + " | frame=" + Mathf.RoundToInt(r.xMin) + "," + Mathf.RoundToInt(r.yMin) + "-" + Mathf.RoundToInt(r.xMax) + "," + Mathf.RoundToInt(r.yMax)
                    + " | alpha=" + EffectiveAlpha(g).ToString("0.00") + " | rig=" + (g.GetComponent<FigureMotionRig>() != null)));
            }
            found.Sort((a, b) => b.Key.CompareTo(a.Key));
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < found.Count && i < top; i++) sb.Append(found[i].Value).Append('\n');
            return sb.Length == 0 ? "no large picture visible under " + root.name + "\n" : sb.ToString();
        }

        /// <summary>MT-63: one line per effect Graphic under <paramref name="root"/>: path, material, shader name, isSupported, whether the canvases deliver uv1 / uv2.</summary>
        public static string Describe(GameObject root)
        {
            var sb = new System.Text.StringBuilder();
            if (root == null) return "no root";
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                bool figure = g.GetComponent<FigureMotionRig>() != null, quad = g.GetComponent<AmbienceQuadEffect>() != null;
                if (!figure && !quad) continue;
                Material m = g.material;
                Shader sh = m != null ? m.shader : null;
                string path = g.name;
                for (Transform t = g.transform.parent; t != null && t != root.transform.parent; t = t.parent) path = t.name + "/" + path;
                sb.Append(figure ? "figure " : "ambience ").Append(path)
                  .Append(" | material=").Append(m != null ? m.name : "null")
                  .Append(" | shader=").Append(sh != null ? sh.name : "null")
                  .Append(" | supported=").Append(sh != null && sh.isSupported)
                  .Append(" | enabled=").Append(g.isActiveAndEnabled)
                  .Append(" | activeInHierarchy=").Append(g.gameObject.activeInHierarchy)
                  .Append(" | cull=").Append(g.canvasRenderer != null && g.canvasRenderer.cull)
                  .Append(" | alpha=").Append(EffectiveAlpha(g).ToString("0.00"))
                  .Append(" | frame=").Append(ScreenRect1080(g).ToString("0"))
                  .Append(" | channels=").Append(HasChannels(g))
                  .Append(" | rect=").Append(g.rectTransform.rect.size.ToString())
                  .Append(" | sprite=").Append(g is Image im && im.sprite != null ? im.sprite.name : (g is RawImage ri && ri.texture != null ? ri.texture.name : "none"))
                  .Append(figure ? " | " + g.GetComponent<FigureMotionRig>().Diagnostics : string.Empty).Append('\n');
            }
            return sb.Length == 0 ? "no FigureMotionRig / AmbienceQuadEffect under " + root.name + "\n" : sb.ToString();
        }

        /// <summary>Publishes Reduced Motion to the shaders (a global: nothing per material).</summary>
        public static void ApplyGlobals() { Shader.SetGlobalFloat(ReduceMotionGlobal, MotionPolicy.ReduceMotion ? 1f : 0f); }
        public static void SetTimeForTests(float seconds) { Shader.SetGlobalFloat("_MOD_TestTime", Mathf.Max(0f, seconds)); Shader.SetGlobalFloat("_MOD_TestTimeEnabled", 1f); ApplyGlobals(); }
        public static void ClearTimeForTests() { Shader.SetGlobalFloat("_MOD_TestTimeEnabled", 0f); }
    }

    /// <summary>Puts the figure motion on a standee or figure Image: breathing rise weighted to the head, cape sway on the top 30 percent (a subdivided 8 x 8 mesh warped on the CPU, MT-64), plus the FigureMotion shader for the emissive pulse, the warm rim light and the soft grounded shadow.
    /// Reduced Motion keeps the rim light and the shadow only (the mesh stands still). The mesh is rebuilt every frame while it moves, so the warp is always current.</summary>
    [RequireComponent(typeof(Graphic))]
    [DisallowMultipleComponent]
    public sealed class FigureMotionRig : BaseMeshEffect
    {
        [SerializeField] private string figureId;
        private float _phase;
        private bool _hasTestTime;
        private float _testTime;
        private readonly List<UIVertex> _scratch = new List<UIVertex>(16);

        public string FigureId { get => figureId; set { figureId = value; _phase = FigureMotionMath.PhaseFor(value); if (graphic != null) graphic.SetVerticesDirty(); } }

        private bool _rimOnly;
        /// <summary>CR-359: true while the figure must not breathe (a unit in combat): the mesh stands still and the shader keeps only the rim light (it reads a negative rect height).</summary>
        public bool RimOnly { get => _rimOnly; set { if (_rimOnly == value) return; _rimOnly = value; if (graphic != null) graphic.SetVerticesDirty(); } }

        /// <summary>The clock the warp reads: the capture's test time when one was set, else MotionKit's (which is the capture clock in a filmstrip and the real clock in play).</summary>
        public float NowSeconds => _hasTestTime ? _testTime : MotionKit.CurrentTime;

        // MT-65: what the last mesh pass did, so a capture can show whether the warp was applied (vertex count 81 = the grid, 4 / 6 = the plain quad)
        public int ModifyCalls { get; private set; }
        public int LastVertexCount { get; private set; }
        public float LastMaxOffsetPx { get; private set; }
        public float LastTime { get; private set; }
        public bool LastReduce { get; private set; }
        public string LastPath { get; private set; } = "never ran";
        private readonly List<string> _history = new List<string>();
        /// <summary>MT-67: the head offset of every distinct clock value the mesh was built for (the first eight), e.g. "t0.00:7.1px t1.00:11.6px".</summary>
        public string History => string.Join(" ", _history);
        private void Record(float time, float offset)
        {
            if (_history.Count >= 8) return;
            string key = "t" + time.ToString("0.00") + ":";
            foreach (string h in _history) if (h.StartsWith(key)) return;
            _history.Add(key + offset.ToString("0.0") + "px");
        }
        public string Diagnostics => "history=[" + History + "] calls=" + ModifyCalls + " path=" + LastPath + " verts=" + LastVertexCount + " maxOffset=" + LastMaxOffsetPx.ToString("0.0") + "px t=" + LastTime.ToString("0.00") + " reduce=" + LastReduce + " rimOnly=" + _rimOnly;

        /// <summary>A capture sets the clock: the mesh is regenerated at once (not left to the canvas registry), so the next render draws this instant.</summary>
        public void SetTimeForTests(float seconds)
        {
            _hasTestTime = true; _testTime = seconds; MotionShaderMaterials.SetTimeForTests(seconds);
            if (graphic != null) { graphic.SetVerticesDirty(); graphic.Rebuild(CanvasUpdate.PreRender); }
        }
        public void ClearTimeForTests() { _hasTestTime = false; graphic?.SetVerticesDirty(); }

        /// <summary>Attach to an Image with the figure's id (any stable string: the card id).</summary>
        public static FigureMotionRig Attach(Graphic image, string id)
        {
            if (image == null) return null;
            FigureMotionRig rig = image.GetComponent<FigureMotionRig>() ?? image.gameObject.AddComponent<FigureMotionRig>();
            rig.FigureId = id;
            return rig;
        }

        /// <summary>CR-379: how many figure rigs are enabled right now (the debug overlay shows it).</summary>
        public static int ActiveCount { get; private set; }

        protected override void OnEnable()
        {
            base.OnEnable();
            ActiveCount++;
            _phase = FigureMotionMath.PhaseFor(figureId);
            Material m = MotionShaderMaterials.Figure;
            if (graphic != null && m != null) graphic.material = m;
            MotionShaderMaterials.EnsureChannels(graphic);
            MotionShaderMaterials.ApplyGlobals();
        }

        // the Image can be re-parented under another canvas after the rig was added: re-check the channels
        private void OnTransformParentChanged() { if (isActiveAndEnabled) MotionShaderMaterials.EnsureChannels(graphic); }
        private void OnCanvasHierarchyChanged() { if (isActiveAndEnabled) MotionShaderMaterials.EnsureChannels(graphic); }

        protected override void OnDisable()
        {
            ActiveCount = Mathf.Max(0, ActiveCount - 1);
            if (graphic != null) graphic.material = null;
            base.OnDisable();
        }

        private void Update()
        {
            MotionShaderMaterials.ApplyGlobals();
            if (Application.isPlaying && !MotionPolicy.ReduceMotion && !_rimOnly && DeviceTiers.MeshWarpNow && graphic != null) graphic.SetVerticesDirty();      // the warp changes every frame while it moves
        }

        private int _logged;
        private void LogOnce()
        {
            if (_logged >= 3) return;      // t = 0, 1, 2 of a filmstrip
            _logged++;
            Debug.Log("[Motion] FigureMotionRig '" + figureId + "' on " + gameObject.name + ": " + Diagnostics + " rect=" + graphic.rectTransform.rect.size);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic == null) return;
            MotionShaderMaterials.EnsureChannels(graphic);
            MotionShaderMaterials.ApplyGlobals();
            vh.GetUIVertexStream(_scratch);
            Rect rect = graphic.rectTransform.rect;
            float time = NowSeconds;
            bool reduce = MotionPolicy.ReduceMotion || _rimOnly || !DeviceTiers.MeshWarpNow;      // CR-379: a Low-tier device draws the figure still
            float phase = _phase, rectH = Mathf.Max(1f, rect.height);
            ModifyCalls++; LastTime = time; LastReduce = reduce;
            LastMaxOffsetPx = FigureMotionMath.WarpOffsetPx(time, phase, 1f, rectH, reduce).magnitude;
            Record(time, LastMaxOffsetPx);
            if (!FigureMeshGrid.TryReadQuad(_scratch, out FigureMeshGrid.QuadData q))
            {
                // not a plain quad (a sprite mesh with useSpriteMesh, sliced, filled, tiled): warp the vertices it has, by their height in the rect
                for (int i = 0; i < _scratch.Count; i++)
                {
                    UIVertex v = _scratch[i];
                    Vector2 l = FigureMotionMath.Local(v.position, rect);
                    Vector2 o = FigureMotionMath.WarpOffsetPx(time, phase, l.y, rectH, reduce);
                    v.position = new Vector3(v.position.x + o.x, v.position.y + o.y, v.position.z);
                    v.uv1 = new Vector4(l.x, l.y, 0f, 0f); v.uv2 = new Vector4(phase, _rimOnly ? -rectH : rectH, 0f, 0f);
                    _scratch[i] = v;
                }
                vh.Clear(); vh.AddUIVertexTriangleStream(_scratch);
                LastPath = "mesh"; LastVertexCount = _scratch.Count;
                LogOnce();
                return;
            }
            LastPath = "grid"; LastVertexCount = (FigureMeshGrid.Cells + 1) * (FigureMeshGrid.Cells + 1);
            LogOnce();
            FigureMeshGrid.Fill(vh, q, FigureMeshGrid.Cells, FigureMeshGrid.Cells,
                (u, v) => FigureMotionMath.WarpOffsetPx(time, phase, FigureMotionMath.Local(new Vector2(Mathf.Lerp(q.Min.x, q.Max.x, u), Mathf.Lerp(q.Min.y, q.Max.y, v)), rect).y, rectH, reduce),
                (u, v) => { Vector2 l = FigureMotionMath.Local(new Vector2(Mathf.Lerp(q.Min.x, q.Max.x, u), Mathf.Lerp(q.Min.y, q.Max.y, v)), rect); return new Vector4(l.x, l.y, 0f, 0f); },
                new Vector4(phase, _rimOnly ? -rectH : rectH, 0f, 0f));
        }
    }

    // ---------------------------------------------------------------- buildings

    [Serializable] public sealed class AmbienceAnchor { public float x, y, w, h; }

    /// <summary>One building's anchors, as fractions of its image (origin bottom-left): torches, smoke sources, windows and banners.</summary>
    [Serializable]
    public sealed class BuildingAmbienceEntry
    {
        public string id;
        public AmbienceAnchor[] torches = new AmbienceAnchor[0], smoke = new AmbienceAnchor[0], windows = new AmbienceAnchor[0], banners = new AmbienceAnchor[0];
    }

    [Serializable] public sealed class BuildingAmbienceFile { public BuildingAmbienceEntry[] buildings = new BuildingAmbienceEntry[0]; }

    /// <summary>The per-building json (Resources/Config/building_ambience.json). A missing file or building means no ambience; anchors are clamped to the image and capped per kind.</summary>
    public static class BuildingAmbienceData
    {
        public const string Resource = "Config/building_ambience";

        public static BuildingAmbienceFile Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new BuildingAmbienceFile();
            try { BuildingAmbienceFile f = JsonUtility.FromJson<BuildingAmbienceFile>(json) ?? new BuildingAmbienceFile(); Normalise(f); return f; }
            catch (Exception) { return new BuildingAmbienceFile(); }
        }

        private static AmbienceAnchor[] Fix(AmbienceAnchor[] a)
        {
            if (a == null) return new AmbienceAnchor[0];
            var list = new List<AmbienceAnchor>();
            foreach (AmbienceAnchor n in a)
            {
                if (n == null || list.Count >= BuildingAmbienceMath.MaxAnchorsPerKind) continue;
                list.Add(new AmbienceAnchor { x = Mathf.Clamp01(n.x), y = Mathf.Clamp01(n.y), w = Mathf.Clamp(n.w, 0f, 1f), h = Mathf.Clamp(n.h, 0f, 1f) });
            }
            return list.ToArray();
        }

        private static void Normalise(BuildingAmbienceFile f)
        {
            if (f.buildings == null) { f.buildings = new BuildingAmbienceEntry[0]; return; }
            foreach (BuildingAmbienceEntry e in f.buildings)
            {
                if (e == null) continue;
                e.torches = Fix(e.torches); e.smoke = Fix(e.smoke); e.windows = Fix(e.windows); e.banners = Fix(e.banners);
            }
        }

        public static BuildingAmbienceEntry Find(BuildingAmbienceFile f, string id)
        {
            if (f == null || f.buildings == null || string.IsNullOrEmpty(id)) return null;
            foreach (BuildingAmbienceEntry e in f.buildings) if (e != null && string.Equals(e.id, id, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        private static BuildingAmbienceFile _cached;
        public static BuildingAmbienceFile Current { get { if (_cached == null) { TextAsset a = Resources.Load<TextAsset>(Resource); _cached = Parse(a == null ? null : a.text); } return _cached; } }
        public static void SetForTests(BuildingAmbienceFile f) { _cached = f; }
    }

    /// <summary>MT-64: one ambience quad. Its kind and its intensity travel in the vertex colour (r = mode / 3, a = intensity), which always reaches the shader, and the animation is driven on the CPU by <see cref="BuildingAmbienceRig.Tick"/>:
    /// torch and window change their alpha, smoke rises and fades, a banner's mesh is a grid swayed from its pole. Nothing depends on uv channels or shader globals, and Reduced Motion is read from MotionPolicy.</summary>
    public sealed class AmbienceQuadEffect : BaseMeshEffect
    {
        public int mode;
        public float phase, time;
        /// <summary>CR-535: where the quad stands as fractions of the building SPRITE (x, centre y, width, height; origin bottom-left), kept so the rig can re-map it when the sprite is letterboxed inside its image (preserveAspect).</summary>
        public Vector4 rawAnchor;
        private readonly List<UIVertex> _scratch = new List<UIVertex>(8);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || mode != BuildingAmbienceMath.ModeBanner) return;      // only the banner moves its vertices
            vh.GetUIVertexStream(_scratch);
            if (!FigureMeshGrid.TryReadQuad(_scratch, out FigureMeshGrid.QuadData q)) return;
            bool reduce = MotionPolicy.ReduceMotion;
            float t = time + phase;
            FigureMeshGrid.Fill(vh, q, 4, 8, (u, v) => new Vector2(BuildingAmbienceMath.BannerOffsetPx(t, 1f - v, reduce), 0f), null, Vector4.zero);      // v = 1 at the top (the pole), the free edge hangs below
        }
    }

    /// <summary>Puts a building's torches, windows, smoke and banners over its Image from the per-building json, using the one shared BuildingAmbience material (which only draws the shape of each kind). Reduced Motion: a steady glow, smoke and banner stand still.
    /// A building with no entry in the json gets nothing.</summary>
    public sealed class BuildingAmbienceRig : MonoBehaviour
    {
        public string buildingId;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private bool _hasTestTime;
        private float _testTime;

        /// <summary>Builds the effect quads under <paramref name="building"/> (its RectTransform is the building's image rect).</summary>
        public static BuildingAmbienceRig Attach(Image building, string id)
        {
            if (building == null) return null;
            BuildingAmbienceRig rig = building.GetComponent<BuildingAmbienceRig>() ?? building.gameObject.AddComponent<BuildingAmbienceRig>();
            rig.buildingId = id;
            rig.Rebuild(building);
            return rig;
        }

        private Image _building;
        private Vector2 _fitSeen = new Vector2(-1f, -1f);
        private float _sx = 1f, _sy = 1f, _ox, _oy;

        /// <summary>CR-535: the part of the building Image that its sprite really covers. The anchors in building_ambience.json are fractions of the SPRITE; an Image with preserveAspect letterboxes a sprite that is not the image's shape (the Empire building detail draws a square picture in an 840 x 960 box), so the quads (the banners show the sprite's own pixels) stood in the wrong place and read as torn fragments of the building. Scale and offset, in fractions of the image rect, as Unity's own preserve-aspect rule (the sprite sits by the rect pivot).</summary>
        public static void SpriteCover(Image building, out float sx, out float sy, out float ox, out float oy)
        {
            sx = sy = 1f; ox = oy = 0f;
            if (building == null || !building.preserveAspect || building.sprite == null) return;
            Rect rr = building.rectTransform.rect, sr = building.sprite.rect;
            if (rr.width < 1f || rr.height < 1f || sr.width < 1f || sr.height < 1f) return;
            float ra = rr.width / rr.height, sa = sr.width / sr.height;
            if (sa > ra) { sy = ra / sa; oy = (1f - sy) * building.rectTransform.pivot.y; }      // a wider sprite: bars above and below
            else if (sa < ra) { sx = sa / ra; ox = (1f - sx) * building.rectTransform.pivot.x; }      // a taller sprite: bars left and right
        }

        private static void PlaceAnchor(RectTransform rt, Vector4 a, float sx, float sy, float ox, float oy)
        {
            rt.anchorMin = new Vector2(ox + (a.x - a.z * 0.5f) * sx, oy + (a.y - a.w * 0.5f) * sy);
            rt.anchorMax = new Vector2(ox + (a.x + a.z * 0.5f) * sx, oy + (a.y + a.w * 0.5f) * sy);
        }

        private void Refit()
        {
            SpriteCover(_building, out _sx, out _sy, out _ox, out _oy);
            foreach (GameObject g in _spawned)
            {
                if (g == null) continue;
                var fx = g.GetComponent<AmbienceQuadEffect>(); if (fx == null) continue;
                PlaceAnchor((RectTransform)g.transform, fx.rawAnchor, _sx, _sy, _ox, _oy);
            }
        }

        public int Rebuild(Image building)
        {
            _building = building; _fitSeen = new Vector2(-1f, -1f); SpriteCover(building, out _sx, out _sy, out _ox, out _oy);
            foreach (GameObject g in _spawned) if (g != null) { if (Application.isPlaying) Destroy(g); else DestroyImmediate(g); }
            _spawned.Clear();
            BuildingAmbienceEntry e = BuildingAmbienceData.Find(BuildingAmbienceData.Current, buildingId);
            Material m = MotionShaderMaterials.Building;
            if (e == null || m == null || m.shader == null || !m.shader.isSupported || building == null) return 0;      // no supported ambience shader: spawn nothing (an unsupported material draws each quad as a flat rectangle)
            int n = 0;
            foreach (AmbienceAnchor a in e.torches) { Quad(building, "Torch", BuildingAmbienceMath.ModeTorch, a, 0.06f, 0.08f, m, n++); }
            foreach (AmbienceAnchor a in e.windows) { Quad(building, "Window", BuildingAmbienceMath.ModeWindow, a, 0.05f, 0.07f, m, n++); }
            foreach (AmbienceAnchor a in e.smoke) { Quad(building, "Smoke", BuildingAmbienceMath.ModeSmoke, a, 0.12f, 0.3f, m, n++); }
            foreach (AmbienceAnchor a in e.banners) { Quad(building, "Banner", BuildingAmbienceMath.ModeBanner, a, 0.06f, 0.12f, m, n++); }
            MotionShaderMaterials.ApplyGlobals();
            Tick(NowSeconds);
            return n;
        }

        public int SpawnedCountForTests => _spawned.Count;
        public float NowSeconds => _hasTestTime ? _testTime : MotionKit.CurrentTime;
        public void SetTimeForTests(float seconds) { _hasTestTime = true; _testTime = seconds; MotionShaderMaterials.SetTimeForTests(seconds); Tick(seconds); }

        /// <summary>The colour that carries a quad's kind (r) and its intensity (a) to the shader.</summary>
        public static Color Encode(int mode, float intensity) => new Color(mode / 3f, 0f, 0f, Mathf.Clamp01(intensity));
        public static int DecodeMode(Color c) => Mathf.Clamp(Mathf.RoundToInt(c.r * 3f), 0, 3);

        /// <summary>Drives every quad for <paramref name="time"/>: torch and window alpha, the smoke puff's rise and fade, the banner's sway. Pure maths from BuildingAmbienceMath; Reduced Motion gives the steady values.</summary>
        public void Tick(float time)
        {
            bool reduce = MotionPolicy.ReduceMotion;
            foreach (GameObject go in _spawned)
            {
                if (go == null) continue;
                var fx = go.GetComponent<AmbienceQuadEffect>(); var raw = go.GetComponent<RawImage>(); var rt = (RectTransform)go.transform;
                if (fx == null || raw == null) continue;
                float t = time + fx.phase;
                switch (fx.mode)
                {
                    case BuildingAmbienceMath.ModeTorch: raw.color = Encode(fx.mode, BuildingAmbienceMath.TorchAt(t, reduce)); break;
                    case BuildingAmbienceMath.ModeWindow: raw.color = Encode(fx.mode, BuildingAmbienceMath.WindowAt(t, reduce)); break;
                    case BuildingAmbienceMath.ModeSmoke:
                    {
                        float p = reduce ? 0.5f : BuildingAmbienceMath.SmokeProgress(time, fx.phase);
                        raw.color = Encode(fx.mode, BuildingAmbienceMath.SmokeAlpha(p));
                        Rect px = ParentSize(rt);
                        Vector2 drift = BuildingAmbienceMath.SmokeOffsetFraction(p);
                        rt.offsetMin = new Vector2(drift.x * px.width, drift.y * px.height); rt.offsetMax = rt.offsetMin;
                        break;
                    }
                    default: raw.color = Encode(fx.mode, 1f); fx.time = time; raw.SetVerticesDirty(); break;
                }
            }
        }

        private static Rect ParentSize(RectTransform rt) { var parent = rt.parent as RectTransform; return parent != null ? parent.rect : new Rect(0f, 0f, 0f, 0f); }

        private void Quad(Image building, string kind, int mode, AmbienceAnchor a, float defW, float defH, Material m, int index)
        {
            float w = a.w > 0f ? a.w : defW, h = a.h > 0f ? a.h : defH;
            var go = new GameObject(kind + "_" + index, typeof(RectTransform), typeof(RawImage), typeof(AmbienceQuadEffect));
            go.transform.SetParent(building.transform, false);
            var rt = (RectTransform)go.transform;
            // anchors are fractions of the building image, origin bottom-left; a smoke source sits at the bottom of its quad, the others at its centre
            float cy = mode == BuildingAmbienceMath.ModeSmoke ? a.y + h * 0.5f : a.y;
            go.GetComponent<AmbienceQuadEffect>().rawAnchor = new Vector4(a.x, cy, w, h);
            PlaceAnchor(rt, new Vector4(a.x, cy, w, h), _sx, _sy, _ox, _oy);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.raycastTarget = false;
            raw.material = m;
            raw.color = Encode(mode, 1f);
            if (mode == BuildingAmbienceMath.ModeBanner && building.sprite != null)
            {
                Sprite s = building.sprite; Rect r = s.textureRect;
                raw.texture = s.texture;
                float tw = s.texture.width, th = s.texture.height;
                // the banner's own pixels: the same fractions of the sprite's rect
                raw.uvRect = new Rect((r.x + (a.x - w * 0.5f) * r.width) / tw, (r.y + (a.y - h * 0.5f) * r.height) / th, w * r.width / tw, h * r.height / th);
            }
            var fx = go.GetComponent<AmbienceQuadEffect>();
            fx.mode = mode; fx.phase = FigureMotionMath.PhaseFor(buildingId + kind + index);
            _spawned.Add(go);
        }

        private void Update()
        {
            MotionShaderMaterials.ApplyGlobals();
            if (_building != null && _building.preserveAspect)      // CR-535: the image's layout is only known after the first canvas pass (or when the screen is resized): re-map the quads once per size
            {
                Vector2 size = _building.rectTransform.rect.size;
                if (size != _fitSeen) { _fitSeen = size; Refit(); }
            }
            if (Application.isPlaying) Tick(NowSeconds);
        }
    }
}
