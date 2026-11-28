using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>
    /// CR-3D-HOME-LIVE: the player's castle as LIVE 3D on the World Map. The map is a UI-space sprite map, so the castle is rendered by one small studio camera (the real stage hero model, at the game camera angle, the same
    /// projected fit as the impostor tool) into one RenderTexture that a RawImage shows where the impostor sprite stands; the model sways a few degrees and the sun drifts so it reads as alive. One studio for the whole game,
    /// rendering only while a <see cref="Consumer"/> exists on screen, at 30 fps, never on a Low tier or without runtime models (then the sprite impostor stays). The studio sits far above the world on its own layer
    /// with its own light, so it never lights or draws into the Home or the map scene.
    /// </summary>
    public sealed class LiveCastleStudio : MonoBehaviour
    {
        public const int StudioLayer = 30, TextureWidth = 512;
        public const float FitMargin = 1.10f, ImpostorMargin = 1.04f, FrameSeconds = 1f / 30f, IdleSeconds = 1f;
        private static LiveCastleStudio _i;

        private Camera _cam; private Light _sun; private Transform _studio, _model;
        private RenderTexture _rt; private int _stage = -1, _msaa; private float _lastTouch, _nextRender, _t;
        private Quaternion _baseRot;

        /// <summary>The live castle texture of a stage and its width / height, or null when the live castle is not available (the caller keeps its sprite).</summary>
        public static Texture Acquire(int stage, out float aspect)
        {
            aspect = 0f;
            if (!Application.isPlaying || DeviceTiers.Current == DeviceTier.Low || !PilotModelRuntime.Ready) return null;
            if (_i == null)
            {
                var go = new GameObject("LiveCastleStudio"); DontDestroyOnLoad(go); _i = go.AddComponent<LiveCastleStudio>(); _i.BuildStudio();
            }
            if (!_i.Prepare(stage)) return null;
            _i._lastTouch = Time.unscaledTime; aspect = _i._rt.width / (float)_i._rt.height;
            return _i._rt;
        }

        public static void Touch() { if (_i != null) _i._lastTouch = Time.unscaledTime; }

        /// <summary>Sits on the RawImage that shows the live castle: while it is active the studio keeps rendering.</summary>
        public sealed class Consumer : MonoBehaviour { private void Update() { Touch(); } }

        private void BuildStudio()
        {
            _studio = new GameObject("Studio").transform; _studio.SetParent(transform, false); _studio.position = new Vector3(0f, 4000f, 0f);
            var camGo = new GameObject("Camera"); camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>(); _cam.enabled = false; _cam.orthographic = true; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << StudioLayer; _cam.nearClipPlane = 0.1f; _cam.farClipPlane = 600f; _cam.allowMSAA = true;
            var sunGo = new GameObject("Sun"); sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>(); _sun.type = LightType.Directional; _sun.color = new Color(1f, 0.93f, 0.8f); _sun.intensity = 1.15f; _sun.shadows = LightShadows.None; _sun.cullingMask = 1 << StudioLayer;
        }

        private bool Prepare(int stage)
        {
            int msaa = DeviceTiers.Current == DeviceTier.High ? 4 : 2;
            if (_model != null && _stage == stage && _rt != null && _msaa == msaa) return true;
            if (_model != null) TransientUiDestroy.Now(_model.gameObject);
            if (_rt != null) { _cam.targetTexture = null; _rt.Release(); TransientUiDestroy.Now(_rt); _rt = null; }
            GameObject src = EmpireWorldPilot.PickCastle(PilotModelRuntime.Models(), stage, EmpireWorldPilot.TriangleBudget(DeviceTiers.Current));
            if (src == null) return false;
            GameObject inst = Instantiate(src, _studio); inst.name = "CastleStage" + stage; inst.SetActive(true);
            inst.transform.localPosition = Vector3.zero; inst.transform.rotation = EmpireWorldPilot.ModelRotation(src.name);
            bool clean = EmpireWorldPilot.IsCleanModel(src.name);
            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = StudioLayer;
            foreach (MeshRenderer r in renderers)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = EmpireWorldPilot.ModelMaterial(r.sharedMaterials[i], clean);
                r.sharedMaterials = mats; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            Bounds b = Bound(renderers);
            if (b.size.y > 0.0001f) inst.transform.localScale *= 8f / b.size.y;      // lit shaders need game-size geometry (see the impostor tool)
            b = Bound(renderers); inst.transform.position -= b.center - _studio.position; b = Bound(renderers);
            Quaternion camRot = PilotCameraMath.Rotation; Vector3 right = camRot * Vector3.right, up = camRot * Vector3.up;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float x = Vector3.Dot(c, right), y = Vector3.Dot(c, up); minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            float w = (maxX - minX) * FitMargin, h = (maxY - minY) * FitMargin;
            _cam.orthographicSize = h * 0.5f; _cam.aspect = w / h;
            Vector3 centre = b.center + right * ((minX + maxX) * 0.5f - Vector3.Dot(b.center, right)) + up * ((minY + maxY) * 0.5f - Vector3.Dot(b.center, up));
            _cam.transform.rotation = camRot; _cam.transform.position = centre - _cam.transform.forward * 300f;
            _rt = new RenderTexture(TextureWidth, Mathf.Max(8, Mathf.RoundToInt(TextureWidth * h / w)), 24, RenderTextureFormat.ARGB32) { antiAliasing = msaa, name = "LiveCastle" }; _msaa = msaa;
            _cam.targetTexture = _rt; _model = inst.transform; _baseRot = inst.transform.rotation; _stage = stage; _nextRender = 0f;
            return true;
        }

        private static Bounds Bound(MeshRenderer[] rs)
        {
            var bb = new Bounds(); bool first = true;
            foreach (MeshRenderer r in rs) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            return bb;
        }

        private void LateUpdate()
        {
            if (_cam == null || _model == null || _rt == null) return;
            if (Time.unscaledTime - _lastTouch > IdleSeconds || Time.unscaledTime < _nextRender) return;      // nobody is looking: no render
            _nextRender = Time.unscaledTime + FrameSeconds; _t += FrameSeconds;
            _model.rotation = Quaternion.AngleAxis(Mathf.Sin(_t * 0.45f) * 4f, Vector3.up) * _baseRot;      // a slow sway of the castle
            _sun.transform.rotation = Quaternion.Euler(48f, -60f + Mathf.Sin(_t * 0.2f) * 14f, 0f);      // and a sun that drifts
            _cam.Render();
        }

        private void OnDestroy() { if (_rt != null) { _rt.Release(); TransientUiDestroy.Now(_rt); } if (_i == this) _i = null; }
    }
}
