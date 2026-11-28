using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Windows review/demo lineup for the unrigged creature motion profiles.</summary>
    internal sealed class ModCreatureShowcaseRunner : MonoBehaviour
    {
        private static readonly string[] CreatureIds =
        {
            "abyssal_horror", "ancient_dragon", "archer_dragon", "centaur", "dragon", "dragonling",
            "fire_worm", "giant_worms", "griffin", "iron_dragon", "mountain_harpy", "phoenix",
            "sea_serpent", "snake_archer"
        };

        private string _outputDirectory;
        private GameObject _model;
        private Camera _camera;
        private Canvas _canvas;
        private Text _label;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Vector3 _baseScale;
        private string _currentId;
        private float _phaseStart;
        private int _phase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool requested = false;
            string output = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-mod-creatures") requested = true;
                if (args[i] == "-mod-creatures-out" && i + 1 < args.Length) output = args[i + 1];
            }
            if (!requested) return;
            GameObject go = new GameObject("ModCreatureShowcaseRunner");
            DontDestroyOnLoad(go);
            ModCreatureShowcaseRunner runner = go.AddComponent<ModCreatureShowcaseRunner>();
            runner._outputDirectory = string.IsNullOrEmpty(output)
                ? Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, "creature_shots")
                : output;
        }

        private IEnumerator Start()
        {
            StartupSoftLandingPresenter landing = null;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                landing = FindAnyObjectByType<StartupSoftLandingPresenter>();
                if (landing != null && StartupSoftLandingPresenter.IsUp) landing.PressContinueForTests();
                if (!StartupSoftLandingPresenter.IsUp) break;
                yield return null;
            }
            Directory.CreateDirectory(_outputDirectory);
            BuildStage();
            for (int i = 0; i < CreatureIds.Length; i++)
            {
                yield return RunCreature(CreatureIds[i], i);
                if (_model != null) Destroy(_model);
                _model = null;
            }
            Application.Quit();
        }

        private void BuildStage()
        {
            foreach (Camera camera in Camera.allCameras)
                if (camera != null) camera.enabled = false;
            GameObject cameraObject = new GameObject("CreatureShowcaseCamera");
            cameraObject.transform.SetParent(transform, false);
            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.035f, 0.045f, 0.075f, 1f);
            _camera.fieldOfView = 28f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 100f;
            cameraObject.transform.position = new Vector3(0f, 1.5f, -8f);
            cameraObject.transform.LookAt(new Vector3(0f, 1.4f, 0f));
            GameObject lightObject = new GameObject("CreatureShowcaseKey");
            lightObject.transform.SetParent(transform, false);
            Light key = lightObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.1f;
            lightObject.transform.rotation = Quaternion.Euler(35f, -35f, 0f);

            GameObject canvasObject = new GameObject("CreatureShowcaseCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 32000;
            GameObject labelObject = new GameObject("CreatureShowcaseLabel", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(canvasObject.transform, false);
            RectTransform labelRect = (RectTransform)labelObject.transform;
            labelRect.anchorMin = new Vector2(0.5f, 0f); labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f); labelRect.anchoredPosition = new Vector2(0f, 40f); labelRect.sizeDelta = new Vector2(1200f, 80f);
            _label = labelObject.GetComponent<Text>();
            _label.font = MyriadOfDragons.UI.BodyFont.Regular();
            _label.fontSize = 28; _label.alignment = TextAnchor.MiddleCenter; _label.color = Color.white;
            _label.horizontalOverflow = HorizontalWrapMode.Overflow; _label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private IEnumerator RunCreature(string id, int index)
        {
            _currentId = id;
            GameObject prefab = Resources.Load<GameObject>("Baked3D/Figures/" + id) ?? Resources.Load<GameObject>("BattleFigures/" + id);
            if (prefab == null)
            {
                Debug.LogWarning("[CREATUREMOTION] id=" + id + " type=missing phase=load");
                yield return new WaitForSecondsRealtime(0.25f);
                yield break;
            }
            _model = Instantiate(prefab);
            _model.name = "CreatureShowcase_" + id;
            Renderer[] renderers = _model.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = BoundsOf(renderers);
            if (bounds.size.y > 0.001f) _model.transform.localScale *= 3.2f / bounds.size.y;
            bounds = BoundsOf(renderers);
            _model.transform.position = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            _basePosition = _model.transform.position;
            _baseRotation = _model.transform.rotation;
            _baseScale = _model.transform.localScale;
            string type = CreatureMotionProfiles.TypeFor(id);
            _label.text = id.ToUpperInvariant() + "\n" + type;
            _phase = -1; _phaseStart = Time.realtimeSinceStartup;
            float end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end)
            {
                float elapsed = Time.realtimeSinceStartup - _phaseStart;
                int phase = Mathf.Clamp(Mathf.FloorToInt(elapsed), 0, 4);
                if (phase != _phase)
                {
                    _phase = phase;
                    string phaseName = phase == 0 ? "idle" : phase == 1 ? "anticipation" : phase == 2 ? "strike" : phase == 3 ? "hit" : "death";
                    Debug.Log("[CREATUREMOTION] id=" + id + " type=" + type + " phase=" + phaseName);
                    if (phase == 2) Capture(id + "_strike");
                }
                ApplyMotion(elapsed, phase);
                yield return null;
            }
        }

        private void ApplyMotion(float elapsed, int phase)
        {
            if (_model == null) return;
            float u = Mathf.Clamp01(elapsed - phase);
            float sway = Mathf.Sin(elapsed * Mathf.PI * 1.4f) * 0.025f;
            _model.transform.position = _basePosition;
            _model.transform.rotation = _baseRotation;
            _model.transform.localScale = _baseScale;
            if (phase == 0) _model.transform.localScale = _baseScale * (1f + 0.018f * Mathf.Sin(elapsed * Mathf.PI * 2f));
            else if (phase == 1) { _model.transform.position += Vector3.back * Mathf.Lerp(0f, 0.25f, u); _model.transform.localScale = _baseScale * (1f - 0.04f * u); }
            else if (phase == 2) { _model.transform.position += Vector3.forward * Mathf.Sin(u * Mathf.PI) * 0.65f + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.16f; _model.transform.localScale = Vector3.Scale(_baseScale, new Vector3(1.04f, 0.96f, 1f)); }
            else if (phase == 3) { _model.transform.rotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI) * 6f); _model.transform.localScale = Vector3.Scale(_baseScale, new Vector3(1.03f, 0.97f, 1f)); }
            else if (phase >= 4) { _model.transform.rotation *= Quaternion.Euler(Mathf.Lerp(0f, 35f, u), 0f, 0f); _model.transform.position += Vector3.down * Mathf.Lerp(0f, 0.35f, u); }
            _model.transform.Rotate(Vector3.up, sway, Space.Self);
        }

        private static Bounds BoundsOf(Renderer[] renderers)
        {
            Bounds result = new Bounds(Vector3.zero, Vector3.zero); bool have = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null) continue;
                if (!have) { result = renderer.bounds; have = true; } else result.Encapsulate(renderer.bounds);
            }
            return result;
        }

        private void Capture(string name)
        {
            try
            {
                string path = Path.Combine(_outputDirectory, name + ".png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("[CREATUREMOTION] screenshot=" + path);
            }
            catch (Exception exception) { Debug.LogWarning("[CREATUREMOTION] screenshot failed id=" + _currentId + " error=" + exception.Message); }
        }
    }
}
