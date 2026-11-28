using MyriadOfDragons.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-485: a spell as a 3D object made in code: a faceted emissive gem that turns slowly, with one particle system styled by the spell category (damage = ember sparks, heal = green motes, buff = golden rings, control = blue swirl, utility = white sparkle).
    /// The rig only builds and animates; it is shown by a <see cref="SpellOrbView"/> (a camera and a small render texture). Reduced Motion: a still orb and no particles.
    /// </summary>
    public sealed class SpellOrbRig : MonoBehaviour
    {
        public Transform Gem, Dais; public ParticleSystem Particles; public bool Still;
        private float _turnSeconds = 10f; private float _angle;

        public static SpellOrbRig Build(Transform parent, SpellOrbConfig cfg, string categoryId, SpellSchool school, int maxParticles, bool still, bool dais = false)
        {
            SpellOrbConfig.Category cat = cfg.Find(categoryId);
            Color colour = cfg.ColourOf(categoryId, school);
            var go = new GameObject("SpellOrbRig"); go.transform.SetParent(parent, false);
            var rig = go.AddComponent<SpellOrbRig>(); rig._turnSeconds = cfg.orbTurnSeconds; rig.Still = still;

            OrbMesh.Icosahedron(0.5f, out Vector3[] verts, out int[] tris, out Vector3[] normals);
            var mesh = new Mesh { name = "SpellOrbGem", vertices = verts, triangles = tris, normals = normals }; mesh.RecalculateBounds();
            var gem = new GameObject("Gem"); gem.transform.SetParent(go.transform, false);
            gem.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = gem.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse")) { color = Color.Lerp(colour, Color.white, 0.15f) };
            if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", colour * cat.emission); }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.85f);
            mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.Gem = gem.transform;
            if (dais) { rig.Dais = AddDais(go.transform, colour); gem.transform.localPosition = new Vector3(0f, 0.08f, 0f); }      // CR-511: the library orb stands on a stone dais, so it reads as an object, not a sticker

            if (!still && maxParticles > 0) rig.Particles = MakeParticles(go.transform, cat, colour, maxParticles);
            return rig;
        }

        /// <summary>CR-511: a low round stone plinth under the gem (a flattened cylinder, the Standard shader, a faint glow of the spell's colour): no art, one mesh.</summary>
        private static Transform AddDais(Transform parent, Color accent)
        {
            GameObject d = GameObject.CreatePrimitive(PrimitiveType.Cylinder); d.name = "Dais";
            TransientUiDestroy.Now(d.GetComponent<Collider>());
            d.transform.SetParent(parent, false); d.transform.localPosition = new Vector3(0f, -0.68f, 0f); d.transform.localScale = new Vector3(1.15f, 0.07f, 1.15f);
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse")) { color = new Color(0.20f, 0.21f, 0.26f) };
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.45f);
            if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", accent * 0.25f); }
            Renderer r = d.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return d.transform;
        }

        private static ParticleSystem MakeParticles(Transform parent, SpellOrbConfig.Category cat, Color colour, int maxParticles)
        {
            var go = new GameObject("SpellOrbParticles_" + cat.particle); go.transform.SetParent(parent, false); go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.maxParticles = maxParticles;
            main.startLifetime = Mathf.Max(0.2f, cat.life); main.startSpeed = cat.speed; main.startSize = cat.size; main.startColor = colour;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = maxParticles / Mathf.Max(0.2f, cat.life);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = cat.angle; sh.radius = 0.32f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.Lerp(colour, Color.white, 0.5f), 0f), new GradientColorKey(colour, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (cat.particle == "rings" || cat.particle == "motes") { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, cat.particle == "rings" ? 2.2f : 0.8f))); }
            if (cat.particle == "swirl") { var noise = ps.noise; noise.enabled = true; noise.strength = 0.9f; noise.frequency = 1.2f; }
            if (cat.particle == "sparkle") { var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 2.5f; }
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Billboard; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.sharedMaterial = new Material(Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default")) { mainTexture = Dot(cat.particle == "rings") };
            ps.Play(true);
            return ps;
        }

        /// <summary>A soft round dot, or a ring, drawn once in code.</summary>
        private static Texture2D Dot(bool ring)
        {
            const int s = 32; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = ring ? Mathf.Clamp01(1f - Mathf.Abs(d - 0.7f) * 5f) : Mathf.Clamp01(1f - Mathf.SmoothStep(0.35f, 1f, d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(); return tex;
        }

        private void Update()
        {
            if (Gem == null) return;
            if (!Still) _angle = Mathf.Repeat(_angle + 360f / Mathf.Max(1f, _turnSeconds) * Time.unscaledDeltaTime, 360f);
            Gem.localRotation = Quaternion.Euler(18f, _angle, 0f);
        }
    }

    /// <summary>
    /// CR-485: shows one orb in a small RenderTexture (one camera, one texture, nothing else). Used by the Spell Library detail pane (<see cref="SpellOrbPreview"/>) and by the battle cast effect. <see cref="Dispose"/> releases the camera, the texture and the rig,
    /// so nothing stays alive after the page closes or the effect ends.
    /// </summary>
    public sealed class SpellOrbView : MonoBehaviour
    {
        private static int _slot;
        public RawImage Image { get; private set; }
        public SpellOrbRig Rig { get; private set; }
        private RenderTexture _rt; private Camera _cam; private GameObject _stage;
        public static int Alive { get; private set; }
        public float MaxSeconds;      // > 0: the view releases itself after this long even if its owner was stopped (a cast whose coroutine was cancelled)
        private float _born; private bool _disposed;
        private void Update() { if (MaxSeconds > 0f && Time.unscaledTime - _born > MaxSeconds) Dispose(); }

        /// <summary>Builds an orb view as a RawImage child of <paramref name="parent"/>. <paramref name="activeOrbs"/> is how many orbs will be alive together (it divides the particle budget).</summary>
        public static SpellOrbView Create(Transform parent, SpellEffect effect, SpellSchool school, float sizePx, int activeOrbs, bool reduceMotion, bool dais = false)
        {
            SpellOrbConfig cfg = SpellOrbConfig.Current; string cat = SpellOrbConfig.CategoryOf(effect);
            var go = new GameObject("SpellOrbView", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(sizePx, sizePx);
            var v = go.AddComponent<SpellOrbView>(); v.Image = go.GetComponent<RawImage>(); v.Image.raycastTarget = false;

            v._stage = new GameObject("SpellOrbStage"); v._stage.transform.SetParent(go.transform, false);
            v._stage.transform.position = new Vector3(8000f + (_slot++ % 8) * 40f, -7000f, 0f);
            int layer = BattleFigureStage.FigureLayer;
            v.Rig = SpellOrbRig.Build(v._stage.transform, cfg, cat, school, cfg.ParticlesPerOrb(cat, activeOrbs), reduceMotion, dais);
            v.Rig.transform.localPosition = Vector3.zero;

            v._rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "SpellOrbRT" };
            var camGo = new GameObject("SpellOrbCamera"); camGo.transform.SetParent(v._stage.transform, false);
            v._cam = camGo.AddComponent<Camera>();
            v._cam.fieldOfView = 30f; v._cam.clearFlags = CameraClearFlags.SolidColor; v._cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            v._cam.cullingMask = 1 << layer; v._cam.targetTexture = v._rt; v._cam.nearClipPlane = 0.05f; v._cam.farClipPlane = 50f; v._cam.depth = -70;
            camGo.transform.localPosition = dais ? new Vector3(0f, 0.5f, -2.7f) : new Vector3(0f, 0f, -2.4f);
            if (dais) camGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.12f, 0f) - camGo.transform.localPosition);      // CR-511: looks down a little so the dais top shows
            var lightGo = new GameObject("SpellOrbLight"); lightGo.transform.SetParent(v._stage.transform, false);
            Light light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.0f; light.shadows = LightShadows.None; light.cullingMask = 1 << layer;
            lightGo.transform.rotation = Quaternion.Euler(30f, -25f, 0f);
            foreach (Transform t in v._stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            v.Image.texture = v._rt;
            v._born = Time.unscaledTime; Alive++;
            return v;
        }

        private void OnDestroy() { if (!_disposed) { _disposed = true; if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); } Alive = Mathf.Max(0, Alive - 1); } }

        public void Dispose()
        {
            if (this == null || _disposed) return;
            _disposed = true;
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); _rt = null; }
            if (_stage != null) TransientUiDestroy.Now(_stage);
            Alive = Mathf.Max(0, Alive - 1);
            TransientUiDestroy.Now(gameObject);
        }
    }

    /// <summary>
    /// CR-485: the Spell Library detail pane's preview (for WH to attach). Add it to the object that holds the 2D picture, set <see cref="Target"/> (the parent the RawImage is created under, usually the picture's own rect) and
    /// <see cref="Fallback2D"/> (the 2D picture Image), then call <c>Show(spell)</c> (or <c>Show(effect, school)</c>) when the selection changes and <c>Clear()</c> when the page closes.
    /// It is off whenever the object is disabled or destroyed, so the extra camera lives only while the Spell Library is open. Returns false (the 2D picture stays) if nothing can be shown.
    /// </summary>
    public sealed class SpellOrbPreview : MonoBehaviour
    {
        public RectTransform Target; public Image Fallback2D; public float SizePx = 260f;
        public bool Showing3D { get; private set; }
        private SpellOrbView _view;

        public bool Show(AvatarSpell spell) => spell != null && Show(spell.Effect, spell.School);

        public bool Show(SpellEffect effect, SpellSchool school)
        {
            Clear();
            if (Target == null) return false;
            _view = SpellOrbView.Create(Target, effect, school, SizePx, 1, MotionPolicy.ReduceMotion, true);
            if (Fallback2D != null) Fallback2D.enabled = false;
            Showing3D = true; return true;
        }

        public void Clear()
        {
            if (_view != null) _view.Dispose();
            _view = null; Showing3D = false;
            if (Fallback2D != null) Fallback2D.enabled = true;
        }

        private void OnDisable() { Clear(); }
        private void OnDestroy() { if (_view != null) _view.Dispose(); }
    }
}
