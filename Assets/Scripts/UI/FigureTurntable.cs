using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>CR-481b: the turntable rotation as plain functions. A full turn in <see cref="DefaultPeriodSeconds"/>, paused while dragged (and shortly after), still under Reduced Motion.</summary>
    public static class TurntableMath
    {
        public const float DefaultPeriodSeconds = 12f, DefaultResumeSeconds = 1.5f, StillAngle = 25f;

        public static float DegreesPerSecond(float periodSeconds) => 360f / Mathf.Max(0.1f, periodSeconds);

        /// <summary>The next angle in degrees (0..360): unchanged when paused or under Reduced Motion.</summary>
        public static float Advance(float angle, float dt, float periodSeconds, bool paused, bool reduceMotion)
        {
            if (paused || reduceMotion || dt <= 0f) return Normalise(angle);
            return Normalise(angle + DegreesPerSecond(periodSeconds) * dt);
        }

        /// <summary>Paused while the pointer is down, and for <paramref name="resumeSeconds"/> after it was released.</summary>
        public static bool IsPaused(bool dragging, float secondsSinceRelease, float resumeSeconds) => dragging || secondsSinceRelease < resumeSeconds;

        public static float Normalise(float angle) { angle %= 360f; return angle < 0f ? angle + 360f : angle; }

        /// <summary>Camera distance that fits a figure of this height in a view of this vertical field of view, with some air around it.</summary>
        public static float DistanceFor(float modelHeight, float fovDegrees) => Mathf.Max(0.1f, modelHeight * 0.5f / Mathf.Tan(Mathf.Clamp(fovDegrees, 5f, 90f) * 0.5f * Mathf.Deg2Rad) * 1.35f);
    }

    /// <summary>
    /// CR-481b: the live 3D figure of the selected card on a slow turntable, for the Cards screen preview. ONE preview at a time (it owns a small camera, a light and a render texture, all released on <see cref="Clear"/> or destroy).
    /// How to use (WH): add the component to the preview object, set <see cref="Target"/> (a RawImage that fills the preview) and <see cref="Fallback2D"/> (the existing 2D card art Image), then call
    /// <c>Show(cardId, evolutionStep)</c> whenever the selected card changes. It returns true when a baked prefab exists and the 3D figure shows (the 2D image is hidden); false means there is no figure for that card
    /// (or Low tier / the battle_3d_figures flag is off) and the 2D image stays as it was. <see cref="Clear"/> removes the figure and shows the 2D image again. No base or plinth is drawn.
    /// </summary>
    public sealed class FigureTurntable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RawImage Target;           // shows the render texture; assigned by the screen
        public Image Fallback2D;          // the 2D card image, hidden while the 3D figure shows
        public float PeriodSeconds = TurntableMath.DefaultPeriodSeconds, ResumeAfterDragSeconds = TurntableMath.DefaultResumeSeconds, DragDegreesPerPixel = 0.4f;
        public int TextureSize = 512;
        public bool Showing3D { get; private set; }
        public float Angle { get; private set; }

        private static readonly Vector3 StageOrigin = new Vector3(0f, -6000f, 0f);
        private GameObject _stage, _model; private Camera _cam; private RenderTexture _rt;
        private bool _dragging; private float _sinceRelease = 999f;

        /// <summary>Shows the figure of a card; true when the 3D figure is up, false when the 2D image stays.</summary>
        public bool Show(string cardId, int evolutionStep)
        {
            Clear();
            if (!ReleaseFlags3D() || DeviceTiers.Current == DeviceTier.Low) return false;
            string id = FigureModelId.Resolve(cardId, evolutionStep, BattleFigure3D.ModelExists);
            GameObject prefab = id != null ? BattleFigure3D.LoadPrefab(id) : null;
            if (prefab == null) return false;

            _stage = new GameObject("FigureTurntableStage"); _stage.transform.SetParent(transform, false); _stage.transform.position = StageOrigin;
            _model = Instantiate(prefab, _stage.transform); _model.transform.localPosition = Vector3.zero; _model.transform.localRotation = Quaternion.identity;
            SetLayerDeep(_stage, BattleFigureStage.FigureLayer);
            Renderer[] rs = _model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { Clear(); return false; }
            Bounds b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float h = Mathf.Max(0.01f, b.size.y), fov = 24f;

            _rt = new RenderTexture(TextureSize, TextureSize, 24, RenderTextureFormat.ARGB32) { name = "FigureTurntableRT" };
            var camGo = new GameObject("FigureTurntableCamera"); camGo.transform.SetParent(_stage.transform, false); camGo.layer = BattleFigureStage.FigureLayer;
            _cam = camGo.AddComponent<Camera>();
            _cam.fieldOfView = fov; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << BattleFigureStage.FigureLayer; _cam.targetTexture = _rt; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 200f; _cam.depth = -60;
            camGo.transform.localPosition = new Vector3(0f, h * 0.5f, -TurntableMath.DistanceFor(h, fov));
            var lightGo = new GameObject("FigureTurntableLight"); lightGo.transform.SetParent(_stage.transform, false); lightGo.layer = BattleFigureStage.FigureLayer;
            Light light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.05f; light.shadows = LightShadows.None; light.cullingMask = 1 << BattleFigureStage.FigureLayer;
            lightGo.transform.rotation = Quaternion.Euler(28f, -22f, 0f);

            Angle = TurntableMath.StillAngle; _sinceRelease = 999f; _dragging = false;
            ApplyAngle();
            if (Target != null) { Target.texture = _rt; Target.enabled = true; Target.raycastTarget = true; }      // raycastTarget: so the drag reaches this component
            if (Fallback2D != null) Fallback2D.enabled = false;
            Showing3D = true;
            return true;
        }

        /// <summary>Removes the 3D figure and shows the 2D image again.</summary>
        public void Clear()
        {
            Showing3D = false;
            if (Target != null) { Target.texture = null; Target.enabled = false; }
            if (Fallback2D != null) Fallback2D.enabled = true;
            if (_cam != null) _cam.targetTexture = null;
            if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); _rt = null; }
            if (_stage != null) { TransientUiDestroy.Now(_stage); _stage = null; }
            _model = null; _cam = null;
        }

        private void OnDestroy() { Clear(); }

        private void Update()
        {
            if (!Showing3D || _model == null) return;
            _sinceRelease += Time.unscaledDeltaTime;
            bool paused = TurntableMath.IsPaused(_dragging, _sinceRelease, ResumeAfterDragSeconds);
            Angle = TurntableMath.Advance(Angle, Time.unscaledDeltaTime, PeriodSeconds, paused, MotionPolicy.ReduceMotion);
            ApplyAngle();
        }

        private void ApplyAngle() { if (_model != null) _model.transform.localRotation = Quaternion.Euler(0f, Angle, 0f); }

        public void OnBeginDrag(PointerEventData e) { _dragging = true; }
        public void OnDrag(PointerEventData e) { if (!Showing3D) return; Angle = TurntableMath.Normalise(Angle - e.delta.x * DragDegreesPerPixel); ApplyAngle(); }
        public void OnEndDrag(PointerEventData e) { _dragging = false; _sinceRelease = 0f; }

        private static bool ReleaseFlags3D() => MyriadOfDragons.Metagame.ReleaseFlags.Battle3dFiguresEnabled;

        private static void SetLayerDeep(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
