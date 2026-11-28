using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-490: the Lady in 3D for the Avatar screen's hero area. One camera and one render texture, released on <see cref="Clear"/>, on disable and on destroy. She stands in a soft light pool (a warm additive glow and a soft contact shadow; no slab, no pedestal),
    /// plays Idle in a loop and Greet once when shown (<see cref="LadyAvatarPlayer"/>). Returns false (the 2D image stays) when the prefab is missing, there is no Animator with both states, or the device is Low tier.
    /// </summary>
    public sealed class LadyAvatarStage : MonoBehaviour
    {
        private static readonly Vector3 StageOrigin = new Vector3(0f, -6500f, 0f);
        private GameObject _stage, _model; private Camera _cam; private RenderTexture _rt; private Animator _anim;
        private readonly System.Collections.Generic.List<Object> _owned = new System.Collections.Generic.List<Object>();      // CR-509: the light-pool textures and materials of this stage, destroyed on Clear
        private LadyAvatarPlayer _player; private RawImage _target; private Image _fallback;
        private readonly AvatarSpinState _spin = new AvatarSpinState(); private float _tapRemaining; private bool _hasAttack;      // QA 2026-11-08: turntable (12 deg/s, drag, resume after 3 s) and a tap action
        /// <summary>CR-590: the Avatar stage's light scale (the key / fill / rim lights of the Lady and of the card avatars): armour detail and the face were washed out at 1.0.</summary>
        public const float AvatarLightScale = 0.62f;
        private const float LadyKeyIntensity = 0.22f;
        private const float LadyAmbientIntensity = 0.38f;
        private const float LadyRimIntensity = 0.03f;
        private int _visFrames;
        private bool _triedSimple;
        private float _animLogUntil, _nextAnimLog, _nextLadyCastAt;
        private int _castCountLogged;
        private bool _ladyCastMissingLogged;
        private bool _ladyColourLogged;
        private float _ladyColourLogAt;
        public bool Showing3D { get; private set; }
        /// <summary>P2338: true once the stage camera has been seen drawing the Lady's body (after the visibility check of the first frames); false while that check is still running.</summary>
        public bool DrawConfirmed => Showing3D && _visFrames < 0;
        /// <summary>P2338: raised once, when the 3D body is confirmed drawn: the 2D hero standing in until then can go.</summary>
        public System.Action OnDrawConfirmed;
        /// <summary>P2338 (tests): confirms the draw the way the check does, since EditMode cannot run the frames.</summary>
        public void ConfirmDrawForTests() { if (Showing3D && _visFrames >= 0) { _visFrames = -1; OnDrawConfirmed?.Invoke(); } }
        /// <summary>CR-593: raised after the stage gave up on the 3D body (the owner of the 2D portrait draws it).</summary>
        public System.Action OnFellBack;
        /// <summary>CR-597: the last body-coverage decision, for the auto-tour's Avatar line.</summary>
        public static string LastBodyCoverage;
        public LadyState State => _player != null ? _player.State : LadyState.Idle;

        public bool Show(RawImage target, Image fallback2D)
        {
            Clear();
            if (DeviceTiers.Current == DeviceTier.Low) return false;
            AvatarLadyConfig cfg = AvatarLadyConfig.Current;
            GameObject prefab = Resources.Load<GameObject>(cfg.prefab);
            if (prefab == null) return false;
            _stage = new GameObject("LadyAvatarStage"); _stage.transform.SetParent(transform, false); _stage.transform.position = StageOrigin;
            _model = Instantiate(prefab, _stage.transform); _model.transform.localPosition = Vector3.zero; _model.transform.localRotation = Quaternion.identity;
            _anim = _model.GetComponentInChildren<Animator>(true);
            if (_anim != null && _anim.runtimeAnimatorController == null)
                _anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Baked3D/Avatar/Lady");
            if (_anim == null || _anim.runtimeAnimatorController == null || !_anim.HasState(0, Animator.StringToHash(cfg.idleClip))) { Clear(); return false; }
            LogMissingCastStateIfNeeded(cfg);
            _anim.applyRootMotion = false; _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; _anim.updateMode = AnimatorUpdateMode.UnscaledTime;      // P2365: like the figure viewer: the idle and the cast do not depend on Time.timeScale
            ApplyLadyBodyMaterial();
            // CR-582: the body is a SkinnedMeshRenderer whose stored bounds are tiny (the staff, a plain mesh, drew alone). Bounds follow the animated pose every frame, and a generous local box covers the first one.
            foreach (SkinnedMeshRenderer body in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                body.updateWhenOffscreen = true; body.enabled = true; body.forceMatrixRecalculationPerRender = true;
                body.localBounds = new Bounds(Vector3.zero, Vector3.one * Mathf.Max(2f, cfg.height * 3f));
                if (body.sharedMesh == null || body.sharedMaterial == null) Debug.LogWarning("[CR-582] Lady body renderer '" + body.name + "' has no " + (body.sharedMesh == null ? "mesh" : "material"));
            }

            int layer = BattleFigureStage.FigureLayer;
            AddPool(_stage.transform, cfg.height, _owned);
            _rt = new RenderTexture(FigureViewer3D.TextureLongSide, FigureViewer3D.TextureLongSide, 24, RenderTextureFormat.ARGB32) { name = "LadyAvatarRT", antiAliasing = FigureViewer3D.AntiAliasing, useMipMap = false, autoGenerateMips = false, filterMode = FilterMode.Bilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };      // sharp: 1024 square, 4x anti-aliasing, no mipmaps
            var camGo = new GameObject("LadyAvatarCamera"); camGo.transform.SetParent(_stage.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.fieldOfView = cfg.fov; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << layer; _cam.targetTexture = _rt; _cam.allowMSAA = true; _cam.allowHDR = false; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 60f; _cam.depth = -65;
            // framed from her real bounds in the idle pose, STAFF INCLUDED (the old fixed framing cut the staff at the left and bottom)
            _anim.Play(cfg.idleClip, 0, 0f); _anim.Update(0f);
            NormalizeModelScale(cfg.height * 1.15f);
            Bounds mb = FigureBounds.Measure(_model, cfg.height);      // real bounds of the skinned body (its stored AABB is tiny: the body was culled and the framing followed the staff alone)
            Vector3 cLocal = _stage.transform.InverseTransformPoint(mb.center), o = _stage.transform.InverseTransformPoint(_model.transform.position);
            Vector3 lo = _stage.transform.InverseTransformPoint(mb.min), hi = _stage.transform.InverseTransformPoint(mb.max);
            float reach = Mathf.Max(Mathf.Max(Mathf.Abs(lo.x - o.x), Mathf.Abs(hi.x - o.x)), Mathf.Max(Mathf.Abs(lo.z - o.z), Mathf.Abs(hi.z - o.z))) * 2f;      // she turns about her own axis: frame the widest reach, camera on that axis
            camGo.transform.localPosition = new Vector3(o.x, cLocal.y, o.z - FigureIdleMath.FrameDistance(new Vector3(reach, mb.size.y, reach), cfg.fov, 1f));
            _hasAttack = _anim.HasState(0, Animator.StringToHash(BattleFigureAnim.StateAttack)); _spin.Reset(); _tapRemaining = 0f;
            _model.transform.localRotation = Quaternion.Euler(0f, FigureIdleMath.FrontYaw, 0f);
            var lightGo = new GameObject("LadyAvatarLight"); lightGo.transform.SetParent(_stage.transform, false);
            Light light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = LadyKeyIntensity; light.shadows = LightShadows.None; light.cullingMask = 1 << layer; light.color = new Color(1f, 0.92f, 0.78f);
            lightGo.transform.rotation = Quaternion.Euler(30f, -25f, 0f);
            AddFillLight(_stage.transform, "LadyAvatarFill", Quaternion.Euler(12f, 150f, 0f), 0.02f, new Color(0.75f, 0.82f, 1f), layer);
            AddFillLight(_stage.transform, "LadyAvatarRim", Quaternion.Euler(-20f, 200f, 0f), LadyRimIntensity, new Color(1f, 0.88f, 0.7f), layer);
            foreach (Transform t in _stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            _player = new LadyAvatarPlayer(cfg); _player.OnScreenOpen(MotionPolicy.ReduceMotion);
            _target = target; _fallback = fallback2D;
            if (_target != null) { _target.raycastTarget = true; EnsureTapForwarder(_target); }
            if (_target != null) { _target.texture = _rt; _target.enabled = true; }
            if (_fallback != null) _fallback.enabled = false;
            Showing3D = true;
            _visFrames = 0; _triedSimple = false; _ladyColourLogged = false; _ladyColourLogAt = Time.unscaledTime + 0.2f;
            _animLogUntil = Time.unscaledTime + 3f; _nextAnimLog = 0f;
            _nextLadyCastAt = Time.unscaledTime + 1f;
            Apply();
            Debug.Log("[AVATAR3D] shown=3d bounds=" + ModelBounds(_model, cfg.height).size.y.ToString("0.0") + " clip=" + _player.CurrentClip);
            return true;
        }

        /// <summary>CR-590: true when any skinned renderer of the Lady is drawn by the stage camera (Renderer.isVisible).</summary>
        /// <summary>CR-601: the world bounds of what a skinned renderer really draws now (a baked copy of the skinned mesh), or false when the bake gives nothing usable.</summary>
        private static bool BakedWorldBounds(SkinnedMeshRenderer smr, out Bounds world)
        {
            world = new Bounds();
            if (smr == null || smr.sharedMesh == null) return false;
            var baked = new Mesh();
            try
            {
                smr.BakeMesh(baked, false);
                if (baked.vertexCount == 0) return false;
                Bounds lb = baked.bounds; Matrix4x4 m = smr.transform.localToWorldMatrix;
                world = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    world.Encapsulate(m.MultiplyPoint3x4(lb.center + new Vector3((i & 1) == 0 ? -lb.extents.x : lb.extents.x, (i & 2) == 0 ? -lb.extents.y : lb.extents.y, (i & 4) == 0 ? -lb.extents.z : lb.extents.z)));
                return !float.IsNaN(world.size.y);
            }
            catch (System.Exception e) { Debug.LogWarning("[CR-601] bake failed: " + e.Message); return false; }
            finally { DestroyImmediate(baked); }
        }

        private static string RigDiag(SkinnedMeshRenderer smr, Bounds baked, bool bakedOk)
        {
            Transform[] bones = smr.bones; float lo = float.MaxValue, hi = 0f; int zero = 0;
            foreach (Transform b in bones) { if (b == null) continue; float s = Mathf.Max(b.lossyScale.x, Mathf.Max(b.lossyScale.y, b.lossyScale.z)); lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s); if (s < 1e-6f) zero++; }
            Animator a = smr.GetComponentInParent<Animator>();
            return "rootBone=" + (smr.rootBone != null ? smr.rootBone.name + " lossyScale=" + smr.rootBone.lossyScale : "NULL") + " bones=" + bones.Length + " boneScale[min..max]=" + lo.ToString("0.#####") + ".." + hi.ToString("0.#####") + " zeroScaleBones=" + zero
                + " mesh.bounds.size=" + (smr.sharedMesh != null ? smr.sharedMesh.bounds.size.ToString() : "n/a") + " renderer.bounds.size=" + smr.bounds.size + " localBounds.size=" + smr.localBounds.size + " transform.lossyScale=" + smr.transform.lossyScale
                + " animator=" + (a != null ? "enabled=" + a.enabled + " controller=" + (a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "NULL") : "none") + " baked.size=" + (bakedOk ? baked.size.ToString() : "bake failed");
        }

        /// <summary>CR-601: the Lady's body is a skinned mesh whose skinned result is about 100 times smaller than the model (the log: view 0.00 x 0.01 while the staff fills 0.57 x 0.80): a cm-to-m scale left in the skeleton, not a shader fault. The rig is logged,
        /// and when the baked body height is far from the stage height the skeleton's root bone is scaled so it matches; if that does not bring it into range it is put back and the stage falls back to the 2D portrait as before.</summary>
        private void NormalizeModelScale(float targetHeight)
        {
            Bounds body = new Bounds(); bool found = false;
            foreach (SkinnedMeshRenderer smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || KindOf(smr.name) != "body") continue;
                if (!BakedWorldBounds(smr, out Bounds b) || b.size.y <= 1e-5f) continue;
                if (!found) { body = b; found = true; } else body.Encapsulate(b);
            }
            if (!found) { Debug.LogWarning("[AVATAR3D] rigged Lady has no measurable body bounds"); return; }
            float ratio = targetHeight / body.size.y;
            _model.transform.localScale *= ratio;
            _anim.Update(0f);
            Debug.Log("[AVATAR3D] model-root scale=" + ratio.ToString("0.###") + " body-before=" + body.size.y.ToString("0.###") + " body-target=" + targetHeight.ToString("0.0"));
        }

        /// <summary>CR-599: what a renderer of the Lady is (by name): the staff and other props never count as the body.</summary>
        public static string KindOf(string rendererName)
        {
            string n = (rendererName ?? string.Empty).ToLowerInvariant();
            foreach (string w in new[] { "staff", "weapon", "wand", "orb", "fx", "ring" }) if (n.Contains(w)) return "weapon";
            if (n.Contains("hair")) return "hair";
            if (n.Contains("head") || n.Contains("face")) return "head";
            return "body";
        }

        /// <summary>CR-599: the stage's RenderTexture read back: the fraction of its WIDTH covered by columns that are at least a quarter opaque. A staff is a few columns wide; a figure is dozens. This is what is really drawn
        /// (a renderer's bounds say nothing: CR-582 gave the skinned body a huge local box, so it was always "visible" to the culler).</summary>
        private float DrawnWidthFraction(out float opaqueFraction)
        {
            opaqueFraction = 0f;
            if (_rt == null) return 0f;
            RenderTexture prev = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                RenderTexture.active = _rt;
                tex = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
                Color32[] px = tex.GetPixels32();
                int w = _rt.width, h = _rt.height, step = 4, wideCols = 0, cols = 0; long opaque = 0, total = 0;
                for (int x = 0; x < w; x += step)
                {
                    int colOpaque = 0, colTotal = 0;
                    for (int y = 0; y < h; y += step) { colTotal++; if (px[y * w + x].a > 128) colOpaque++; }
                    cols++; opaque += colOpaque; total += colTotal;
                    if (colOpaque >= colTotal * 0.25f) wideCols++;
                }
                opaqueFraction = total > 0 ? (float)opaque / total : 0f;
                return cols > 0 ? (float)wideCols / cols : 0f;
            }
            catch (System.Exception e) { Debug.LogWarning("[CR-599] stage read-back failed: " + e.Message); return -1f; }
            finally { RenderTexture.active = prev; if (tex != null) Destroy(tex); }
        }

        /// <summary>CR-599: every renderer of the Lady is logged (name, kind, type, enabled, layer, material and shader, screen coverage) and the body is decided ONLY from what is drawn in the stage image and from body-kind renderers.</summary>
        private bool BodyVisible()
        {
            if (_model == null || _cam == null) return false;
            var sb = new System.Text.StringBuilder();
            bool bodyRendererOn = false;
            foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                string kind = KindOf(r.name);
                Bounds bb = r.bounds; float x0 = 9f, x1 = -9f, y0 = 9f, y1 = -9f; bool front = true;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 v = _cam.WorldToViewportPoint(c); if (v.z <= 0f) front = false;
                    x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x); y0 = Mathf.Min(y0, v.y); y1 = Mathf.Max(y1, v.y);
                }
                float w = Mathf.Max(0f, Mathf.Min(1f, x1) - Mathf.Max(0f, x0)), h = Mathf.Max(0f, Mathf.Min(1f, y1) - Mathf.Max(0f, y0));
                Material m = r.sharedMaterial;
                string mat = m != null ? m.name : "none", shader = m != null && m.shader != null ? m.shader.name : "none";
                bool supported = m != null && m.shader != null && m.shader.isSupported;
                string tex = m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "no texture";
                string mesh = r is SkinnedMeshRenderer smr ? (smr.sharedMesh != null ? smr.sharedMesh.name + " verts=" + smr.sharedMesh.vertexCount : "NO MESH") : (r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name : "no mesh");
                sb.AppendLine("  [" + kind + "] " + r.name + " " + r.GetType().Name + " enabled=" + r.enabled + " goActive=" + r.gameObject.activeInHierarchy + " layer=" + r.gameObject.layer + " mesh=" + mesh + " material=" + mat + " shader=" + shader + " supported=" + supported + " texture=" + tex + " view=" + w.ToString("0.00") + "x" + h.ToString("0.00") + " inFront=" + front);
                if (kind == "body" && r.enabled && r.gameObject.activeInHierarchy && m != null && supported) bodyRendererOn = true;
            }
            float opaque; float wide = DrawnWidthFraction(out opaque);
            bool drawn = bodyRendererOn && wide >= 0.12f;
            string summary = "stage image: " + (wide * 100f).ToString("0") + "% of the width is covered by figure-wide columns (needs 12%), opaque " + (opaque * 100f).ToString("0.0") + "%; body-kind renderer on=" + bodyRendererOn + "; body drawn=" + drawn;
            LastBodyCoverage = summary;
            LastRendererReport = sb.ToString();
            Debug.Log("[CR-599] Lady stage renderers (camera mask=" + _cam.cullingMask + " near=" + _cam.nearClipPlane + " far=" + _cam.farClipPlane + " pos=" + _cam.transform.position + "):" + System.Environment.NewLine + sb + "[CR-599] " + summary);
            return drawn;
        }

        /// <summary>CR-599: the per-renderer lines of the last body decision (the tour prints them under the Avatar capture).</summary>
        public static string LastRendererReport;

        /// <summary>CR-599: second chance when the body is not drawn: every body-kind renderer gets the simplest shader that exists in the build (the project's own PilotBuilding shader may be missing a skinned variant or clip the mesh), keeping its texture.</summary>
        private bool TrySimpleShader()
        {
            Shader simple = Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            if (simple == null) { Debug.LogWarning("[CR-599] no simple shader is available in this build"); return false; }
            int n = 0;
            foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || KindOf(r.name) != "body") continue;
                Material old = r.sharedMaterial; Texture tex = old != null && old.HasProperty("_MainTex") ? old.GetTexture("_MainTex") : null;
                var mat = new Material(simple) { name = "Lady_simple_" + simple.name.Replace('/', '_') };
                if (tex != null) mat.mainTexture = tex;
                _owned.Add(mat); r.sharedMaterial = mat; n++;
            }
            Debug.Log("[CR-599] the body is not drawn with its own shader: " + n + " body renderer(s) switched to '" + simple.name + "'");
            return n > 0;
        }

        private static Bounds ModelBounds(GameObject model, float fallbackHeight)
        {
            Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(model.transform.position + Vector3.up * fallbackHeight * 0.5f, new Vector3(fallbackHeight * 0.5f, fallbackHeight, fallbackHeight * 0.5f));
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private static void AddFillLight(Transform parent, string name, Quaternion rot, float intensity, Color color, int layer)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.layer = layer; go.transform.rotation = rot;
            Light l = go.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = intensity; l.color = color; l.shadows = LightShadows.None; l.cullingMask = 1 << layer;
        }

        private void ApplyLadyBodyMaterial()
        {
            Material source = Resources.Load<Material>("Baked3D/Avatar/Materials/Lady_body_rigged_mat0");
            Texture texture = Resources.Load<Texture2D>("Baked3D/Avatar/Textures/Lady_body_rigged_tex0");
            Shader shader = Shader.Find("MyriadOfDragons/LadyColourFaithful") ?? (source != null ? source.shader : null) ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Texture");
            int renderers = 0; string materialName = source != null ? source.name : "generated"; string textureName = texture != null ? texture.name : "none"; string shaderName = shader != null ? shader.name : "none";
            foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || KindOf(r.name) != "body") continue;
                Material mat = source != null ? new Material(source) : null;
                if (mat != null) _owned.Add(mat);
                if (mat == null || (texture != null && (!mat.HasProperty("_MainTex") || mat.mainTexture == null)))
                {
                    if (shader == null) continue;
                    mat = source != null ? new Material(source) : new Material(shader);
                    mat.name = "Lady_body_runtime";
                    if (source == null) _owned.Add(mat);
                }
                if (shader != null) mat.shader = shader;
                if (mat.HasProperty("_Ambient")) mat.SetFloat("_Ambient", LadyAmbientIntensity);
                if (mat.HasProperty("_KeyIntensity")) mat.SetFloat("_KeyIntensity", 0.28f);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (texture != null && mat.HasProperty("_MainTex")) mat.mainTexture = texture;
                if (mat.HasProperty("_MainTex")) { mat.mainTextureScale = Vector2.one; mat.mainTextureOffset = Vector2.zero; }
                r.sharedMaterial = mat; renderers++;
            }
            Texture2D t2 = texture as Texture2D;
            Debug.Log("[AVATAR3D] material=" + materialName + " texture=" + textureName + " shader=" + shaderName + " renderers=" + renderers + " uvfix=none mainTex=" + textureName + " size=" + (texture != null ? texture.width + "x" + texture.height : "0x0") + " srgb=" + (t2 != null && t2.isDataSRGB) + " keyIntensity=" + LadyKeyIntensity.ToString("0.##") + " ambient=" + LadyAmbientIntensity.ToString("0.##"));
        }

        private bool LogLadyColour()
        {
            if (_rt == null) return false;
            RenderTexture previous = RenderTexture.active; Texture2D sample = null;
            try
            {
                RenderTexture.active = _rt;
                sample = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
                sample.ReadPixels(new Rect(0f, 0f, _rt.width, _rt.height), 0, 0); sample.Apply(false);
                Color32[] pixels = sample.GetPixels32(); float saturation = 0f, value = 0f; int count = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = pixels[i]; if (c.a < 32) continue;
                    Color.RGBToHSV(c, out _, out float s, out float v); saturation += s; value += v; count++;
                }
                if (count == 0) return false;
                Debug.Log("[LADYCOLOUR] saturation=" + (saturation / count).ToString("0.00") + " value=" + (value / count).ToString("0.00") + " samples=" + count);
                return true;
            }
            finally
            {
                RenderTexture.active = previous;
                if (sample != null) Destroy(sample);
            }
        }

        /// <summary>A warm light pool and a soft contact shadow on the ground at her feet: generated round textures on two flat quads.</summary>
        private static void AddPool(Transform parent, float height, System.Collections.Generic.List<Object> owned)
        {
            const int s = 64; var glow = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var shade = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c, a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.1f, 1f, d));
                glow.SetPixel(x, y, new Color(1f, 0.86f, 0.55f, a * 0.55f)); shade.SetPixel(x, y, new Color(0f, 0f, 0f, a * 0.5f));
            }
            glow.Apply(); shade.Apply();
            var glowMat = new Material(Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default")) { mainTexture = glow };
            var shadeMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard")) { mainTexture = shade };
            owned.Add(glow); owned.Add(shade); owned.Add(glowMat); owned.Add(shadeMat);
            AddQuad(parent, "LightPool", glowMat, height * 1.25f, 0.002f * height);
            AddQuad(parent, "ContactShadow", shadeMat, height * 0.55f, 0.004f * height);
        }

        private static void AddQuad(Transform parent, string name, Material mat, float diameter, float lift)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name; TransientUiDestroy.Now(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false); q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localPosition = new Vector3(0f, lift, 0f); q.transform.localScale = new Vector3(diameter, diameter, 1f);
            Renderer r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        private void Update()
        {
            if (!Showing3D || _player == null) return;
            // CR-590: the Lady's body is a SkinnedMeshRenderer; if after 12 frames none of them is visible to her camera (only the staff draws), the 3D stage is dropped and her 2D avatar art stays on screen instead
            if (_visFrames >= 0 && ++_visFrames == 12)
            {
                if (BodyVisible()) { _visFrames = -1; OnDrawConfirmed?.Invoke(); }
                else if (!_triedSimple && TrySimpleShader()) { _triedSimple = true; _visFrames = 0; }      // CR-599: one more look 12 frames after the simple shader
                else
                {
                    _visFrames = -1;
                    Debug.LogWarning("[CR-599] the Lady's body is not drawn by the stage camera: showing her 2D avatar portrait instead");
                    System.Action fell = OnFellBack; Clear(); fell?.Invoke(); return;
                }
            }
            _player.Tick(Time.unscaledDeltaTime);
            AvatarLadyConfig currentCfg = AvatarLadyConfig.Current;
            if (!MotionPolicy.ReduceMotion && _player.State == LadyState.Idle && Time.unscaledTime >= _nextLadyCastAt && HasCastState(currentCfg))
                _player.RequestCast(Time.unscaledTime);
            if (_player.State == LadyState.Cast && !HasCastState(currentCfg)) _player.OnScreenOpen(MotionPolicy.ReduceMotion);
            if (_player.State == LadyState.Cast && _castCountLogged < _player.CastCount)
            {
                _castCountLogged = _player.CastCount; _nextLadyCastAt = Time.unscaledTime + UnityEngine.Random.Range(8f, 10f); SpawnCastFlash();
                Debug.Log("[LADYCAST] event=cast count=" + _player.CastCount);
                Debug.Log("[AVATAR3D] cast=" + _player.CastCount + " clip=" + AvatarLadyConfig.Current.castClip + " t=" + _anim.GetCurrentAnimatorStateInfo(0).normalizedTime.ToString("0.###"));
            }
            if (_anim != null && Time.unscaledTime >= _nextAnimLog && Time.unscaledTime <= _animLogUntil)
            {
                AnimatorStateInfo state = _anim.GetCurrentAnimatorStateInfo(0);
                Debug.Log("[AVATAR3D] clip=" + (_player != null ? _player.CurrentClip : state.shortNameHash.ToString()) + " t=" + state.normalizedTime.ToString("0.###"));
                _nextAnimLog = Time.unscaledTime + 1f;
            }
            if (!_ladyColourLogged && Time.unscaledTime >= _ladyColourLogAt && LogLadyColour()) _ladyColourLogged = true;
            _spin.Tick(Time.unscaledDeltaTime, MotionPolicy.ReduceMotion);
            if (_model != null) _model.transform.localRotation = Quaternion.Euler(0f, FigureIdleMath.FrontYaw + _spin.Yaw, 0f);
            if (_tapRemaining > 0f) { _tapRemaining -= Time.unscaledDeltaTime; if (_tapRemaining <= 0f && _anim != null) _anim.CrossFadeInFixedTime(_player.CurrentClip, 0.15f); }
            Apply();
        }

        private void Apply()
        {
            if (_anim == null) return;
            string clip = _player.TakeClip();
            if (clip != null && _anim.HasState(0, Animator.StringToHash(clip))) _anim.Play(clip, 0, 0f);
            _anim.speed = _player.Frozen ? 0f : 1f;
            if (_player.Frozen) _anim.Update(0f);
        }

        public bool OnTap(float now)
        {
            if (_player == null) return false;
            AvatarLadyConfig cfg = AvatarLadyConfig.Current;
            if (!HasCastState(cfg)) return false;
            if (_anim != null && !MotionPolicy.ReduceMotion && _tapRemaining <= 0f)
            { _anim.speed = 1f; bool started = _player.RequestCast(now); _tapRemaining = FigureIdleMath.TapActionSeconds; return started; }
            return _player.OnTap(now);
        }

        private bool HasCastState(AvatarLadyConfig cfg)
        {
            bool present = _anim != null && _anim.HasState(0, Animator.StringToHash(cfg.castClip));
            if (!present) LogMissingCastStateIfNeeded(cfg);
            return present;
        }

        private void LogMissingCastStateIfNeeded(AvatarLadyConfig cfg)
        {
            if (_ladyCastMissingLogged) return;
            if (_anim == null || !_anim.HasState(0, Animator.StringToHash(cfg.castClip)))
            {
                _ladyCastMissingLogged = true;
                Debug.LogWarning("[LADYCAST] missing");
            }
        }

        private void SpawnCastFlash()
        {
            if (_stage == null) return;
            GameObject fx = new GameObject("LadyCastFlash"); fx.transform.SetParent(_stage.transform, false); fx.transform.localPosition = new Vector3(0f, 0.72f, 0f); fx.layer = BattleFigureStage.FigureLayer;
            SpriteRenderer ring = fx.AddComponent<SpriteRenderer>(); Sprite[] frames = SpriteStrip.Load("Magic_Circle"); ring.sprite = frames != null && frames.Length > 0 ? frames[0] : null; ring.color = new Color(1f, 0.72f, 0.22f, 0.92f); ring.sortingOrder = 40;
            fx.transform.localScale = Vector3.one * 1.8f;
            Light l = fx.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.55f, 0.25f, 1f); l.intensity = 2.2f; l.range = 1.4f; l.cullingMask = 1 << BattleFigureStage.FigureLayer;
            TransientUiDestroy.Now(fx, 0.6f);
        }
        internal void BeginDrag() { _spin.BeginDrag(); }
        internal void Drag(float dx) { _spin.Drag(dx); if (_model != null) _model.transform.localRotation = Quaternion.Euler(0f, FigureIdleMath.FrontYaw + _spin.Yaw, 0f); }
        internal void EndDrag() { _spin.EndDrag(); }

        private void EnsureTapForwarder(RawImage target)
        {
            LadyTapForwarder f = target.GetComponent<LadyTapForwarder>() ?? target.gameObject.AddComponent<LadyTapForwarder>();
            f.Stage = this;
        }

        public void Clear()
        {
            Showing3D = false;
            if (_target != null) { _target.texture = null; _target.enabled = false; _target.raycastTarget = false; }
            if (_fallback != null) _fallback.enabled = true;
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); _rt = null; }
            if (_stage != null) { TransientUiDestroy.Now(_stage); _stage = null; }
            foreach (Object o in _owned) if (o != null) TransientUiDestroy.Now(o);
            _owned.Clear();
            _model = null; _cam = null; _anim = null; _player = null; _hasAttack = false; _tapRemaining = 0f; _ladyCastMissingLogged = false; _ladyColourLogged = false; _target = null; _fallback = null;
        }

        private void OnDisable() { Clear(); }
        private void OnDestroy() { Clear(); }

        private sealed class LadyTapForwarder : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public LadyAvatarStage Stage;
            public void OnPointerClick(PointerEventData eventData) { if (Stage != null) Stage.OnTap(Time.unscaledTime); }
            public void OnBeginDrag(PointerEventData e) { if (Stage != null) Stage.BeginDrag(); }
            public void OnDrag(PointerEventData e) { if (Stage != null) Stage.Drag(e.delta.x); }
            public void OnEndDrag(PointerEventData e) { if (Stage != null) Stage.EndDrag(); }
        }
    }

    /// <summary>
    /// CR-490: fills the Avatar screen's hero area. Add it to the object that holds the 2D figure <c>Image</c> (the fallback) and call <c>ShowLook(look)</c> whenever the look changes. The Lady is shown by <see cref="LadyAvatarStage"/>; the card avatars
    /// (Spartan, Corrupt, any owned card) by <see cref="FigureViewer3D"/> with the card's baked prefab. It returns false (the 2D image stays as it was) when no 3D model can be shown. The screen layout is WH's: this only draws a square render
    /// over the 2D image's rect (its height, centred, feet on the bottom edge).
    /// </summary>
    public sealed class AvatarHeroStage : MonoBehaviour
    {
        public Image Fallback2D;
        private RawImage _raw; private LadyAvatarStage _lady; private FigureViewer3D _viewer;

        /// <summary>CR-509: the name of the render image while the Lady is the look.</summary>
        public const string LadyRawName = "Avatar3DLady";
        public RawImage Raw => _raw;
        /// <summary>True while a 3D hero (the Lady or a card's turntable) is drawn: the render image is on and has its texture. The 2D hero art must then NOT be drawn.</summary>
        public bool Showing3D => _raw != null && _raw.enabled && _raw.texture != null;
        /// <summary>P2338: whether the 3D hero is confirmed drawn: always for a card's turntable, and for the Lady once her stage camera has been seen drawing her body.</summary>
        public bool DrawConfirmed => Showing3D && (!_ladyLook || (_lady != null && _lady.DrawConfirmed));
        /// <summary>P2338: raised when the Lady's draw is confirmed.</summary>
        public System.Action OnDrawConfirmed;
        public void ConfirmDrawForTests() { if (_lady != null) _lady.ConfirmDrawForTests(); }
        private bool _ladyLook;

        public bool ShowLook(AvatarAppearance.Look look)
        {
            if (look == null || Fallback2D == null) return false;
            _ladyLook = look.Kind == AvatarAppearance.Kind.Lady;
            EnsureParts();
            FitRaw();
            HidePortraitFallback();
            bool ok;
            if (look.Kind == AvatarAppearance.Kind.Lady) { _viewer.Clear(); ok = _lady.Show(_raw, Fallback2D); }
            else { _lady.Clear(); _viewer.Target = _raw; _viewer.Fallback2D = Fallback2D; ok = _viewer.Show(look.Id, 0); }      // a card avatar: sharp, framed, idle-animated (rigged idle clip, or a code idle for the static baked meshes), turntable: 12 deg/s, drag to turn, tap to act
            _raw.enabled = ok; _raw.raycastTarget = ok;
            _raw.name = look.Kind == AvatarAppearance.Kind.Lady ? LadyRawName : "HeroRender";
            if (!ok) Debug.Log("[AVATAR3D] shown=2d bounds=0.0 clip=fallback");
            return ok;
        }

        public void Clear()
        {
            HidePortraitFallback();
            if (_lady != null) _lady.Clear();
            if (_viewer != null) _viewer.Clear();
            if (_raw != null) _raw.enabled = false;
        }

        private void EnsureParts()
        {
            if (_raw == null)
            {
                var go = new GameObject("HeroRender", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(Fallback2D.transform.parent, false);
                go.transform.SetSiblingIndex(Fallback2D.transform.GetSiblingIndex() + 1);
                _raw = go.GetComponent<RawImage>(); _raw.raycastTarget = false; _raw.enabled = false;
            }
            if (_lady == null) { _lady = gameObject.GetComponent<LadyAvatarStage>() ?? gameObject.AddComponent<LadyAvatarStage>(); _lady.OnFellBack = ShowPortraitFallback; _lady.OnDrawConfirmed = () => OnDrawConfirmed?.Invoke(); }
            if (_viewer == null) _viewer = gameObject.GetComponent<FigureViewer3D>() ?? gameObject.AddComponent<FigureViewer3D>();
            _viewer.LightScale = LadyAvatarStage.AvatarLightScale;      // CR-590
        }

        /// <summary>The render rect: a square as tall as the 2D figure's rect, centred on it, bottom edges together.</summary>
        private void FitRaw()
        {
            RectTransform src = Fallback2D.rectTransform, dst = _raw.rectTransform;
            dst.anchorMin = src.anchorMin; dst.anchorMax = src.anchorMax; dst.pivot = src.pivot;
            float side = Mathf.Max(1f, src.rect.height);
            dst.anchoredPosition = src.anchoredPosition;
            dst.sizeDelta = new Vector2(side, side) - new Vector2(src.rect.width, src.rect.height) + src.sizeDelta;
        }

        /// <summary>CR-593: the sprite for the 2D portrait the stage shows when the 3D body is not drawn (set by the Avatar screen; else the 2D figure's own sprite, else an approved portrait).</summary>
        public Sprite PortraitSprite;
        private GameObject _portrait;

        /// <summary>CR-593: never an empty stage: a full-rect portrait Image child of the render image, drawn when the Lady's 3D body is not.</summary>
        private void ShowPortraitFallback()
        {
            if (_raw == null) return;
            Sprite sp = PortraitSprite != null ? PortraitSprite : Fallback2D != null && Fallback2D.sprite != null ? Fallback2D.sprite : Resources.Load<Sprite>("UI/Portraits/Sovereign") ?? Resources.Load<Sprite>("UI/Portraits/Paladin");
            Debug.Log("[CR-593] portrait fallback: sprite=" + (sp != null ? sp.name : "none") + " rawRect=" + _raw.rectTransform.rect);
            if (sp == null) return;
            if (_portrait == null)
            {
                _portrait = new GameObject("HeroPortraitFallback", typeof(RectTransform), typeof(Image));
                _portrait.transform.SetParent(_raw.transform, false);
                var rt = (RectTransform)_portrait.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            Image im = _portrait.GetComponent<Image>(); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false; im.color = Color.white;
            _portrait.SetActive(true);
        }

        private void HidePortraitFallback() { if (_portrait != null) _portrait.SetActive(false); }

        private void OnDisable() { Clear(); }
    }
}
