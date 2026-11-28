using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>The idle motion of a static figure as plain functions (EditMode cannot run Update): a 1 percent breath, a tiny bob and a few degrees of sway.</summary>
    public static class FigureIdleMath
    {
        public const float BreathSeconds = 3.6f, BreathAmount = 0.01f, BobSeconds = 2.8f, BobFractionOfHeight = 0.004f, SwaySeconds = 7f, SwayDegrees = 3f, ViewYaw = 18f, FrameMargin = 1.12f;
        /// <summary>QA 2026-11-08: the baked models face +z, so a camera at -z sees their BACK; every viewer turns the model this much to show the front. The turntable then adds its own angle on top.</summary>
        public const float FrontYaw = 180f;
        public const float AutoRotateDegPerSecond = 12f, AutoRotateResumeSeconds = 3f, TapActionSeconds = 1.4f, CodeTapSeconds = 0.7f;
        private const float Tau = 6.2831853f;

        /// <summary>The scale pop of a static figure's tap action (1 at the ends, peaks mid-way at +6 percent).</summary>
        public static float TapPop(float elapsed, float seconds) => seconds <= 0f ? 1f : 1f + 0.06f * Mathf.Sin(Mathf.Clamp01(elapsed / seconds) * Mathf.PI);

        public static float Breath(float t) => 1f + BreathAmount * Mathf.Sin(t * Tau / BreathSeconds);
        public static float Bob(float t, float modelHeight) => modelHeight * BobFractionOfHeight * Mathf.Sin(t * Tau / BobSeconds + 1.3f);
        public static float Sway(float t) => SwayDegrees * Mathf.Sin(t * Tau / SwaySeconds);

        /// <summary>Camera distance that fits a box of this size (the width and the height, whichever needs more) in a view of this vertical field of view and aspect, with a margin.</summary>
        public static float FrameDistance(Vector3 size, float fovDegrees, float aspect, float margin = FrameMargin)
        {
            float tan = Mathf.Tan(Mathf.Clamp(fovDegrees, 5f, 90f) * 0.5f * Mathf.Deg2Rad);
            float forHeight = size.y * 0.5f / tan, forWidth = size.x * 0.5f / (tan * Mathf.Max(0.1f, aspect));
            return Mathf.Max(0.1f, Mathf.Max(forHeight, forWidth) * margin + size.z * 0.5f);
        }
    }

    /// <summary>
    /// The turntable of an Avatar figure as plain logic: 12 degrees a second when idle, free drag (pauses the spin), resumes 3 s after release, still under Reduced Motion (a drag still turns it).
    /// </summary>
    public sealed class AvatarSpinState
    {
        public float Yaw { get; private set; }
        public bool Dragging { get; private set; }
        public float SinceRelease { get; private set; } = 999f;
        public void Tick(float dt, bool reduceMotion)
        {
            SinceRelease += Mathf.Max(0f, dt);
            Yaw = TurntableMath.Advance(Yaw, dt, 360f / FigureIdleMath.AutoRotateDegPerSecond, TurntableMath.IsPaused(Dragging, SinceRelease, FigureIdleMath.AutoRotateResumeSeconds), reduceMotion);
        }
        public void BeginDrag() { Dragging = true; }
        public void Drag(float deltaX, float degPerPixel = 0.4f) { Yaw = TurntableMath.Normalise(Yaw - deltaX * degPerPixel); }
        public void EndDrag() { Dragging = false; SinceRelease = 0f; }
        public void Reset() { Yaw = 0f; Dragging = false; SinceRelease = 999f; }
    }

    /// <summary>Real bounds of a model, also for skinned meshes: a baked rig can carry a tiny or wrong stored AABB (the Lady's body: 0.005 half-extent), which hid the body from the camera and broke the framing. Skinned meshes are baked once and measured; their culling box is switched to per-frame.</summary>
    public static class FigureBounds
    {
        public static Bounds Measure(GameObject model, float fallbackHeight)
        {
            bool any = false; Bounds b = new Bounds();
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                Bounds rb = r.bounds;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null)
                {
                    smr.updateWhenOffscreen = true;
                    if (smr.sharedMesh != null)
                    {
                        var baked = new Mesh();
                        try
                        {
                            smr.BakeMesh(baked, true);
                            if (baked.vertexCount > 0)
                            {
                                Bounds lb = baked.bounds; Matrix4x4 m = smr.transform.localToWorldMatrix;
                                var wb = new Bounds(m.MultiplyPoint3x4(lb.center), Vector3.zero);
                                for (int i = 0; i < 8; i++)
                                    wb.Encapsulate(m.MultiplyPoint3x4(lb.center + new Vector3((i & 1) == 0 ? -lb.extents.x : lb.extents.x, (i & 2) == 0 ? -lb.extents.y : lb.extents.y, (i & 4) == 0 ? -lb.extents.z : lb.extents.z)));
                                if (wb.size.y > 0.0001f && !float.IsNaN(wb.size.y)) rb = wb;
                            }
                        }
                        catch (System.Exception) { }
                        finally { Object.DestroyImmediate(baked); }
                    }
                }
                if (!any) { b = rb; any = true; } else b.Encapsulate(rb);
            }
            if (!any) return new Bounds(model.transform.position + Vector3.up * fallbackHeight * 0.5f, new Vector3(fallbackHeight * 0.5f, fallbackHeight, fallbackHeight * 0.5f));
            return b;
        }
    }

    /// <summary>
    /// A reusable, sharp, idle-animated 3D figure viewer for a RawImage (the Avatar screen's portal uses it; any screen can adopt it). One viewer shows ONE figure at a time and owns a camera, three lights and a render texture, all released on <see cref="Clear"/> or destroy.
    /// - Sharp: a 1024 x 1024 render texture, 4x anti-aliasing, no mipmaps, a key, a fill and a rim light so the textures show.
    /// - Framed from the figure's real bounds (staff, weapon and all), so nothing is cut off.
    /// - Alive: a rigged humanoid (an Animator whose controller has an Idle state) plays that idle clip; a static baked mesh gets a code idle (1 percent breathing, a tiny bob, a few degrees of sway).
    /// - Turntable (default on): 12 deg/s, drag to turn, resumes 3 s after release; a tap plays Attack (rigged) or a small pop (static).
    /// - Front-facing: the baked models face +z, so the pivot is turned <see cref="FigureIdleMath.FrontYaw"/> degrees to face the camera.
    /// How to use: set <see cref="Target"/> (the RawImage) and optionally <see cref="Fallback2D"/> (hidden while the 3D figure shows), then call <c>Show(cardId, evolutionStep)</c> or <c>ShowPrefab(prefab)</c>.
    /// </summary>
    public sealed class FigureViewer3D : MonoBehaviour
    {
        public enum IdleKind { None, Rigged, Code }

        public RawImage Target;
        public Image Fallback2D;
        public const int TextureLongSide = 1024, AntiAliasing = 4;
        public const float DragDegreesPerPixel = 0.4f;
        public float FieldOfView = 22f;

        public bool Showing3D { get; private set; }
        public IdleKind Idle { get; private set; }
        public RenderTexture RenderTextureForTests => _rt;

        private static readonly Vector3 StageOrigin = new Vector3(0f, -7000f, 0f);
        private GameObject _stage, _pivot, _model; private Camera _cam; private RenderTexture _rt; private Animator _anim;
        private Vector3 _feetLocal; private float _height = 1f, _time;
        private readonly AvatarSpinState _spin = new AvatarSpinState(); private float _tapRemaining, _tapTotal; private bool _tapRigged;
        /// <summary>True: the figure turns slowly by itself (12 deg/s) and the player may drag it round; false: the old gentle sway only.</summary>
        public bool Turntable = true;

        /// <summary>Shows the baked figure of a card (the same models the Cards screen uses). True when the 3D figure is up; false leaves the 2D image as it was.</summary>
        public bool Show(string cardId, int evolutionStep)
        {
            Clear();
            if (!MyriadOfDragons.Metagame.ReleaseFlags.Battle3dFiguresEnabled || DeviceTiers.Current == DeviceTier.Low) return false;
            string id = FigureModelId.Resolve(cardId, evolutionStep, BattleFigure3D.ModelExists);
            // P2365: the Avatar portal shows the BAKED figure (its mesh, UV and texture come from one bake, as on the Cards screen) when there is one; the rigged variant (battle_skeletal) re-skins the baked texture atlas on a re-exported mesh and
            // is the likely source of the tiny garbled render owner saw for the Undead Soldier. The rigged one stays the fallback for a card with no baked figure.
            GameObject baked = id != null ? Resources.Load<GameObject>(BattleFigure3D.BakedRoot + id) : null;
            GameObject prefab = baked != null ? baked : (id != null ? BattleFigure3D.LoadPrefab(id) : null);
            return ShowPrefab(prefab);
        }

        public bool ShowPrefab(GameObject prefab)
        {
            Clear();
            if (prefab == null || Target == null) return false;

            int layer = BattleFigureStage.FigureLayer;
            _stage = new GameObject("FigureViewerStage"); _stage.transform.SetParent(transform, false); _stage.transform.position = StageOrigin;
            _model = Instantiate(prefab, _stage.transform); _model.transform.localPosition = Vector3.zero; _model.transform.localRotation = Quaternion.identity;
            SetLayerDeep(_stage, layer);

            // rigged humanoid: an Animator with an Idle state (the shared battle controller is used when the prefab has none)
            _anim = _model.GetComponentInChildren<Animator>(true);
            Idle = IdleKind.Code;
            if (_anim != null)
            {
                if (_anim.runtimeAnimatorController == null) _anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>(BattleFigureAnim.ControllerResource);
                if (_anim.runtimeAnimatorController != null && _anim.HasState(0, Animator.StringToHash(BattleFigureAnim.StateIdle)))
                {
                    _anim.applyRootMotion = false; _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; _anim.updateMode = AnimatorUpdateMode.UnscaledTime;
                    _anim.Play(BattleFigureAnim.StateIdle, 0, 0f); _anim.Update(0f);
                    _anim.speed = MotionPolicy.ReduceMotion ? 0f : 1f;
                    Idle = IdleKind.Rigged; _tapRigged = _anim.HasState(0, Animator.StringToHash(BattleFigureAnim.StateAttack));
                }
                else _anim = null;
            }

            if (_model.GetComponentsInChildren<Renderer>(true).Length == 0) { Clear(); return false; }
            Bounds b = FigureBounds.Measure(_model, 1.75f);
            _height = Mathf.Max(0.01f, b.size.y);

            // the pivot stands at the feet: breathing scales about the feet and the sway turns about the figure's own axis
            Vector3 feetWorld = new Vector3(b.center.x, b.min.y, b.center.z);
            _feetLocal = _stage.transform.InverseTransformPoint(feetWorld);
            _pivot = new GameObject("FigureViewerPivot"); _pivot.transform.SetParent(_stage.transform, false); _pivot.layer = layer;
            _pivot.transform.localPosition = _feetLocal;
            _model.transform.SetParent(_pivot.transform, true);
            // SetParent with worldPositionStays keeps the model exactly where it stood; its local offset is now -feet

            _rt = new RenderTexture(TextureLongSide, TextureLongSide, 24, RenderTextureFormat.ARGB32)
            { name = "FigureViewerRT", antiAliasing = AntiAliasing, useMipMap = false, autoGenerateMips = false, filterMode = FilterMode.Bilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            var camGo = new GameObject("FigureViewerCamera"); camGo.transform.SetParent(_stage.transform, false); camGo.layer = layer;
            _cam = camGo.AddComponent<Camera>();
            _cam.fieldOfView = FieldOfView; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << layer; _cam.targetTexture = _rt; _cam.allowMSAA = true; _cam.allowHDR = false; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 200f; _cam.depth = -61;
            float reach = Mathf.Max(b.size.x, b.size.z);      // the figure turns about its own axis: frame its widest reach
            float dist = FigureIdleMath.FrameDistance(new Vector3(reach, b.size.y, reach), FieldOfView, 1f);
            Vector3 centerLocal = _stage.transform.InverseTransformPoint(b.center);
            camGo.transform.localPosition = new Vector3(centerLocal.x, centerLocal.y, centerLocal.z - dist);

            AddLight("FigureViewerKey", Quaternion.Euler(32f, -28f, 0f), 1.25f * LightScale, new Color(1f, 0.96f, 0.9f), layer);
            AddLight("FigureViewerFill", Quaternion.Euler(12f, 150f, 0f), 0.55f * LightScale, new Color(0.75f, 0.82f, 1f), layer);
            AddLight("FigureViewerRim", Quaternion.Euler(-20f, 200f, 0f), 0.7f * LightScale, new Color(1f, 0.88f, 0.7f), layer);

            _time = 0f; _spin.Reset(); _tapRemaining = 0f;
            ApplyPose();
            Target.texture = _rt; Target.enabled = true; Target.raycastTarget = true;
            DragRelay relay = Target.GetComponent<DragRelay>() ?? Target.gameObject.AddComponent<DragRelay>(); relay.Viewer = this;
            if (Fallback2D != null) Fallback2D.enabled = false;
            Showing3D = true;
            return true;
        }

        /// <summary>CR-590: scales the three stage lights (1 = the card viewers as they were; the Avatar stage sets a lower value, its Paladin was blown out to white).</summary>
        public float LightScale = 1f;

        private void AddLight(string name, Quaternion rot, float intensity, Color color, int layer)
        {
            var go = new GameObject(name); go.transform.SetParent(_stage.transform, false); go.layer = layer; go.transform.rotation = rot;
            Light l = go.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = intensity; l.color = color; l.shadows = LightShadows.None; l.cullingMask = 1 << layer;
        }

        /// <summary>Removes the 3D figure and shows the 2D image again.</summary>
        public void Clear()
        {
            Showing3D = false; Idle = IdleKind.None; _tapRigged = false; _tapRemaining = 0f;
            if (Target != null)
            {
                Target.texture = null; Target.enabled = false;
                DragRelay relay = Target.GetComponent<DragRelay>(); if (relay != null && relay.Viewer == this) relay.Viewer = null;
            }
            if (Fallback2D != null) Fallback2D.enabled = true;
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); _rt = null; }
            if (_stage != null) { TransientUiDestroy.Now(_stage); _stage = null; }
            _pivot = null; _model = null; _cam = null; _anim = null;
        }

        private void OnDisable() { Clear(); }
        private void OnDestroy() { Clear(); }

        private void Update()
        {
            if (!Showing3D || _pivot == null) return;
            float dt = Time.unscaledDeltaTime;
            _time += dt;
            if (Turntable) _spin.Tick(dt, MotionPolicy.ReduceMotion);
            if (_anim != null) _anim.speed = MotionPolicy.ReduceMotion ? 0f : 1f;
            if (_tapRemaining > 0f)
            {
                _tapRemaining -= dt;
                if (_tapRemaining <= 0f && _anim != null && _tapRigged) _anim.CrossFadeInFixedTime(BattleFigureAnim.StateIdle, 0.15f);      // back to the idle clip
            }
            ApplyPose();
        }

        private void ApplyPose()
        {
            if (_pivot == null) return;
            bool still = MotionPolicy.ReduceMotion;
            bool code = Idle == IdleKind.Code && !still;
            float scale = code ? FigureIdleMath.Breath(_time) : 1f;
            float bob = code ? FigureIdleMath.Bob(_time, _height) : 0f;
            if (_tapRemaining > 0f && !_tapRigged) scale *= FigureIdleMath.TapPop(_tapTotal - _tapRemaining, _tapTotal);      // a static figure answers a tap with a small pop (it has no clips)
            float sway = Turntable || still ? 0f : FigureIdleMath.Sway(_time) * (Idle == IdleKind.Code ? 1f : 0.5f);
            float yaw = FigureIdleMath.FrontYaw + (Turntable ? _spin.Yaw : FigureIdleMath.ViewYaw + sway);
            _pivot.transform.localScale = new Vector3(scale, scale, scale);
            _pivot.transform.localPosition = _feetLocal + new Vector3(0f, bob, 0f);
            _pivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>A tap: a rigged figure plays its Attack clip (a mage's cast) and returns to Idle; a static baked mesh pops. Nothing under Reduced Motion.</summary>
        public void PlayTapAction()
        {
            if (!Showing3D || MotionPolicy.ReduceMotion || _tapRemaining > 0f) return;
            if (_anim != null && _tapRigged) { _anim.speed = 1f; _anim.CrossFadeInFixedTime(BattleFigureAnim.StateAttack, 0.08f); _tapTotal = _tapRemaining = FigureIdleMath.TapActionSeconds; }
            else { _tapTotal = _tapRemaining = FigureIdleMath.CodeTapSeconds; }
        }

        internal void BeginDrag() { if (Turntable) _spin.BeginDrag(); }
        internal void Drag(float deltaX) { if (!Showing3D || !Turntable) return; _spin.Drag(deltaX, DragDegreesPerPixel); ApplyPose(); }
        internal void EndDrag() { if (Turntable) _spin.EndDrag(); }

        private static void SetLayerDeep(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Sits on the RawImage (the object that receives the pointer) and forwards the drag to the viewer.</summary>
        private sealed class DragRelay : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
        {
            public FigureViewer3D Viewer;
            public void OnPointerClick(PointerEventData e) { if (Viewer != null) Viewer.PlayTapAction(); }
            public void OnBeginDrag(PointerEventData e) { if (Viewer != null) Viewer.BeginDrag(); }
            public void OnDrag(PointerEventData e) { if (Viewer != null) Viewer.Drag(e.delta.x); }
            public void OnEndDrag(PointerEventData e) { if (Viewer != null) Viewer.EndDrag(); }
        }
    }
}
