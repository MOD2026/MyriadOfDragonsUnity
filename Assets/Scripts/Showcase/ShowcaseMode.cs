using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using GLTFast;
using MyriadOfDragons.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Showcase
{
    /// <summary>
    /// CR-422: the 3D showcase, for the owner to LOOK at models, not a gameplay screen. Windows player (and the editor) only: this assembly is not built for Android (MyriadOfDragons.Showcase.asmdef), so nothing
    /// of it, and none of the models, can enter the AAB. Start the player with <c>-showcase</c> (PLAY_3D_SHOWCASE.bat). Every <c>*.glb</c> in <c>&lt;exe folder&gt;\Pilot3D</c> is loaded AT RUNTIME with glTFast and
    /// stood in a ring on a ground disc under a dusk sky; nothing is imported into Assets/Resources or StreamingAssets. A plain scene created in code (no scene files, like EmpireWorldPilot): orbit camera (left drag
    /// rotates, wheel zooms, right drag pans), F frames the selected model, Left/Right select, T cycles the quality tier (Low/Mid/High), a name label per model, a triangle line and a frame-time readout.
    /// Orientation: castles and buildings are Y-up with the front on +Z; the characters are exported lying down and are turned -90 degrees about X (see <see cref="CharacterNames"/>).
    /// The 3D view renders into a RenderTexture shown full screen on a top overlay canvas, so the game's own canvases underneath never show through.
    /// </summary>
    public sealed class ShowcaseMode : MonoBehaviour
    {
        public const string FolderName = "Pilot3D", RootName = "ShowcaseRoot", NoModelsText = "no models found";
        public const float TargetHeight = 6f;
        /// <summary>Files whose name contains one of these are characters: exported lying down, stood up with -90 about X.</summary>
        public static readonly string[] CharacterNames = { "Thaleia", "Kaelen", "Sovereign", "Rusk", "Ione", "Gorn" };

        public static bool IsCharacter(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            foreach (string c in CharacterNames) if (fileName.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>The rotation that stands a model of this file up (characters -90 about X; castles and buildings are already Y-up).</summary>
        public static Quaternion UprightRotation(string fileName) => IsCharacter(fileName) ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;

        /// <summary>The castle stage (1 to 5) a file shows, or 0: Castle_S1..S4_hero are stages 1-4 and the Tencent castle hero is the stage-5 model (the same rule as CastleStages).</summary>
        public static int StageOf(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return 0;
            var m = System.Text.RegularExpressions.Regex.Match(fileName, @"^Castle_S([1-5])_hero", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return int.Parse(m.Groups[1].Value);
            return fileName.StartsWith("Castle_tencent_v31_hero", StringComparison.OrdinalIgnoreCase) ? 5 : 0;
        }

        /// <summary>The castle stages first, in order 1 to 5, then everything else by name.</summary>
        public static string[] OrderFiles(string[] files)
        {
            var list = new List<string>(files);
            list.Sort((a, b) =>
            {
                int sa = StageOf(Path.GetFileNameWithoutExtension(a)), sb = StageOf(Path.GetFileNameWithoutExtension(b));
                if (sa != 0 && sb != 0) return sa.CompareTo(sb);
                if (sa != 0) return -1;
                if (sb != 0) return 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return list.ToArray();
        }

        public static string DefaultFolder() => Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? string.Empty, FolderName);

        private sealed class Entry
        {
            public string Name; public GameObject Root; public int Triangles, Stage; public Bounds Bounds; public Text Label;
        }

        public static ShowcaseMode Instance { get; private set; }

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly List<GameObject> _hiddenRoots = new List<GameObject>();
        private readonly List<Camera> _hiddenCameras = new List<Camera>();
        private string _folder;
        private GameObject _root;
        private Transform _models;
        private Camera _cam;
        private RenderTexture _rt;
        private RawImage _view;
        private Text _hud, _help;
        private Font _font;
        private int _selected = -1, _pending;
        private float _yaw = 35f, _pitch = 22f, _dist = 40f, _msSmooth = 16f, _hudTimer;
        private Vector3 _target = new Vector3(0f, 2.5f, 0f);
        private Vector3 _lastMouse;
        private Color _oldAmbient; private UnityEngine.Rendering.AmbientMode _oldAmbientMode;
        private int _msaa = 2, _rtW, _rtH;
        private bool _hideGame;

        public int ModelCountForTests => _entries.Count;
        public string HudTextForTests => _hud != null ? _hud.text : null;
        public int PendingLoadsForTests => _pending;
        public Camera CameraForTests => _cam;

        /// <summary>Build the showcase for a folder of GLB files (null: the folder next to the exe). <paramref name="hideGame"/> switches the running game off underneath (the player does; the EditMode test does not).</summary>
        public static ShowcaseMode Open(string folder = null, bool hideGame = true)
        {
            Close();
            var go = new GameObject(RootName);
            var s = go.AddComponent<ShowcaseMode>();
            Instance = s; s._root = go; s._folder = string.IsNullOrEmpty(folder) ? DefaultFolder() : folder; s._hideGame = hideGame;
            s.Build();
            return s;
        }

        public static void Close()
        {
            if (Instance == null) return;
            ShowcaseMode s = Instance; Instance = null;
            s.Restore();
            if (s._root != null) DestroyImmediate(s._root);
        }

        private void Restore()
        {
            foreach (GameObject g in _hiddenRoots) if (g != null) g.SetActive(true);
            foreach (Camera c in _hiddenCameras) if (c != null) c.enabled = true;
            _hiddenRoots.Clear(); _hiddenCameras.Clear();
            RenderSettings.ambientLight = _oldAmbient; RenderSettings.ambientMode = _oldAmbientMode;
            DeviceTiers.OverrideForTests(null);
            if (_rt != null) { _rt.Release(); DestroyImmediate(_rt); _rt = null; }
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; Restore(); } }

        // ------------------------------------------------------------------ building the scene
        private void Build()
        {
            try { _font = MyriadOfDragons.UI.BodyFont.Regular(); } catch (Exception) { }
            if (_font == null) { try { _font = Font.CreateDynamicFontFromOSFont("Arial", 16); } catch (Exception) { } }
            _oldAmbient = RenderSettings.ambientLight; _oldAmbientMode = RenderSettings.ambientMode;
            if (_hideGame)
            {
                foreach (Camera c in Camera.allCameras) if (c != null && c.enabled) { c.enabled = false; _hiddenCameras.Add(c); }
                foreach (GameObject g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (g != null && g != _root && g.activeSelf) { g.SetActive(false); _hiddenRoots.Add(g); }
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.50f, 0.48f, 0.60f);

            _models = new GameObject("Models").transform; _models.SetParent(_root.transform, false);
            var camGo = new GameObject("ShowcaseCamera"); camGo.transform.SetParent(_root.transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.fieldOfView = 35f; _cam.nearClipPlane = 0.3f; _cam.farClipPlane = 600f; _cam.allowMSAA = true;
            var lightGo = new GameObject("Sun"); lightGo.transform.SetParent(_root.transform, false);
            Light sun = lightGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, 0.90f, 0.78f); sun.intensity = 1.2f; sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -60f, 0f);

            BuildCanvas();
            ApplyTier(DeviceTiers.Current);

            string[] files = FindFiles(_folder);
            if (files.Length == 0) { _hud.text = NoModelsText + "  (" + _folder + ")"; PlaceGround(10f); ApplyCamera(); return; }
            float radius = Mathf.Max(9f, files.Length * 10f / (2f * Mathf.PI));
            PlaceGround(radius + 9f);
            _dist = radius * 2.3f + 12f;
            _pending = files.Length;
            LoadAll(files, radius);
            ApplyCamera();
        }

        private static string[] FindFiles(string folder)
        {
            try { if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) { string[] f = Directory.GetFiles(folder, "*.glb"); return OrderFiles(f); } }
            catch (Exception e) { Debug.LogWarning("[Showcase] cannot read " + folder + ": " + e.Message); }
            return new string[0];
        }

        private void BuildCanvas()
        {
            var cgo = new GameObject("ShowcaseCanvas"); cgo.transform.SetParent(_root.transform, false);
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
            // dusk gradient behind the 3D view (the SkyDusk texture is used when it is in Resources/UI/Sky)
            var bg = NewRaw(cgo.transform, "Dusk");
            Texture2D sky = Resources.Load<Texture2D>("UI/Sky/SkyDusk_2048x1024");
            if (sky != null) bg.texture = sky;
            else
            {
                var g = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "ShowcaseDuskGradient" };
                for (int y = 0; y < 64; y++) g.SetPixel(0, y, Color.Lerp(new Color(0.06f, 0.05f, 0.11f), new Color(0.36f, 0.22f, 0.30f), Mathf.Pow(1f - y / 63f, 1.6f)));
                g.Apply(); bg.texture = g;
            }
            _view = NewRaw(cgo.transform, "View");
            _help = NewText(cgo.transform, "Help", 16, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -12f), new Vector2(1100f, 28f));
            _help.text = "left-drag orbit   wheel zoom   right-drag pan   F frame   Left/Right select   T quality tier";
            _hud = NewText(cgo.transform, "Hud", 20, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(1700f, 30f));
        }

        private RawImage NewRaw(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var ri = go.GetComponent<RawImage>(); ri.raycastTarget = false; return ri;
        }

        private Text NewText(Transform parent, string name, int size, TextAnchor anchor, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 sz)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = amin; rt.anchorMax = amax; rt.pivot = new Vector2(amin.x, amin.y); rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var t = go.GetComponent<Text>(); t.font = _font; t.fontSize = size; t.alignment = anchor; t.color = new Color(0.95f, 0.92f, 0.82f); t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.8f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        /// <summary>A dark disc on the ground: a triangle fan with vertex colours on the always-included sprite shader.</summary>
        private void PlaceGround(float radius)
        {
            const int seg = 64;
            var verts = new Vector3[seg + 1]; var cols = new Color[seg + 1]; var tris = new int[seg * 3];
            verts[0] = Vector3.zero; cols[0] = new Color(0.20f, 0.21f, 0.19f);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; verts[i + 1] = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius); cols[i + 1] = new Color(0.10f, 0.10f, 0.12f);
                tris[i * 3] = 0; tris[i * 3 + 1] = (i + 1) % seg + 1; tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "ShowcaseGround", vertices = verts, colors = cols, triangles = tris }; mesh.RecalculateBounds();
            var go = new GameObject("Ground"); go.transform.SetParent(_root.transform, false); go.transform.position = new Vector3(0f, -0.02f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Hidden/InternalErrorShader")); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ loading the GLBs at runtime
        private async void LoadAll(string[] files, float radius)
        {
            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i]; string name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    var gltf = new GltfImport();
                    bool ok = await gltf.Load(new Uri(path).AbsoluteUri);
                    if (!ok) { Debug.LogWarning("[Showcase] could not load " + path); continue; }
                    var holder = new GameObject(name); holder.transform.SetParent(_models, false);
                    ok = await gltf.InstantiateMainSceneAsync(holder.transform);
                    if (!ok) { Debug.LogWarning("[Showcase] could not instantiate " + path); DestroyImmediate(holder); continue; }
                    if (_root == null) return;      // closed while loading
                    AddModel(holder, name, i, files.Length, radius);
                }
                catch (Exception e) { Debug.LogWarning("[Showcase] " + name + ": " + e.Message); }
                finally { _pending--; }
            }
            if (_selected < 0 && _entries.Count > 0) Select(0);
            if (_entries.Count == 0 && _hud != null) _hud.text = NoModelsText + "  (" + _folder + ")";
        }

        private void AddModel(GameObject holder, string name, int index, int count, float radius)
        {
            float angle = index * 360f / Mathf.Max(1, count);
            holder.transform.rotation = Quaternion.Euler(0f, angle, 0f) * UprightRotation(name);      // the front (+Z) faces outward
            var renderers = holder.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                if (!(r is MeshRenderer)) continue;
                var mats = r.sharedMaterials; var fresh = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++) fresh[m] = MakeMaterial(mats[m]);
                r.sharedMaterials = fresh; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
            }
            Bounds b = BoundsOf(renderers);
            if (b.size.y > 0.0001f) holder.transform.localScale *= TargetHeight / b.size.y;
            b = BoundsOf(renderers);
            Vector3 dir = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad));
            holder.transform.position += new Vector3(dir.x * radius - b.center.x, -b.min.y, dir.z * radius - b.center.z);
            b = BoundsOf(renderers);
            var label = NewText(_root.transform.Find("ShowcaseCanvas"), "Label_" + name, 18, TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(400f, 26f));
            ((RectTransform)label.transform).pivot = new Vector2(0.5f, 0f);
            int tris = EmpireWorldPilot.TriangleCount(holder), stage = StageOf(name);
            label.text = (stage > 0 ? "Stage " + stage + "\n" : string.Empty) + name + "\n" + tris.ToString("N0") + " tris";
            ((RectTransform)label.transform).sizeDelta = new Vector2(400f, stage > 0 ? 70f : 50f); label.verticalOverflow = VerticalWrapMode.Overflow;
            _entries.Add(new Entry { Name = name, Root = holder, Triangles = tris, Stage = stage, Bounds = b, Label = label });
        }

        /// <summary>The game's building material built from the glTF material's first texture (and its texture transform); a plain light material when the glTF material is missing.</summary>
        internal static Material MakeMaterial(Material src)
        {
            try { if (src != null) return EmpireWorldPilot.ModelMaterial(src, true); } catch (Exception) { }
            var fallback = new Material(Shader.Find("MyriadOfDragons/PilotBuilding") ?? Shader.Find("Sprites/Default")); fallback.color = new Color(0.8f, 0.8f, 0.8f); return fallback;
        }

        private static Bounds BoundsOf(Renderer[] renderers)
        {
            var bb = new Bounds(); bool first = true;
            foreach (Renderer r in renderers) { if (r == null) continue; if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            return bb;
        }

        // ------------------------------------------------------------------ per frame
        private void Update()
        {
            if (_cam == null) return;
            if (Input.GetKeyDown(KeyCode.RightArrow)) Select(_entries.Count == 0 ? -1 : (_selected + 1) % _entries.Count);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Select(_entries.Count == 0 ? -1 : (_selected - 1 + _entries.Count) % _entries.Count);
            if (Input.GetKeyDown(KeyCode.F)) Frame();
            if (Input.GetKeyDown(KeyCode.T)) CycleTier();
            Vector3 mouse = Input.mousePosition; Vector3 d = mouse - _lastMouse; _lastMouse = mouse;
            if (Input.GetMouseButton(0)) { _yaw += d.x * 0.3f; _pitch = Mathf.Clamp(_pitch - d.y * 0.3f, -5f, 85f); }
            if (Input.GetMouseButton(1))
            {
                float k = _dist * 0.0016f; Vector3 right = _cam.transform.right, fwd = Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up).normalized;
                _target -= right * d.x * k + fwd * d.y * k;
            }
            float wheel = Input.mouseScrollDelta.y; if (Mathf.Abs(wheel) > 0.01f) _dist = Mathf.Clamp(_dist * (1f - wheel * 0.1f), 1.5f, 220f);
            ApplyCamera();
            EnsureRenderTexture();
            UpdateLabels();
            _msSmooth = Mathf.Lerp(_msSmooth, Time.unscaledDeltaTime * 1000f, 0.05f);
            _hudTimer -= Time.unscaledDeltaTime; if (_hudTimer <= 0f) { _hudTimer = 0.2f; RefreshHud(); }
        }

        private void ApplyCamera()
        {
            if (_cam == null) return;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            _cam.transform.rotation = rot; _cam.transform.position = _target - rot * Vector3.forward * _dist;
        }

        private void EnsureRenderTexture()
        {
            int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
            if (_rt != null && _rtW == w && _rtH == h && _rt.antiAliasing == _msaa) return;
            if (_rt != null) { _cam.targetTexture = null; _rt.Release(); DestroyImmediate(_rt); }
            _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = _msaa, name = "ShowcaseView" }; _rtW = w; _rtH = h;
            _cam.targetTexture = _rt; _view.texture = _rt;
        }

        private void UpdateLabels()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry e = _entries[i]; if (e.Label == null) continue;
                Vector3 p = _cam.WorldToScreenPoint(new Vector3(e.Bounds.center.x, e.Bounds.max.y + 0.4f, e.Bounds.center.z));
                bool vis = p.z > 0f; e.Label.gameObject.SetActive(vis);
                if (vis) { e.Label.rectTransform.position = new Vector3(p.x, p.y, 0f); e.Label.color = i == _selected ? new Color(1f, 0.85f, 0.35f) : new Color(0.85f, 0.85f, 0.88f); }
            }
        }

        private void Select(int i)
        {
            _selected = i;
            if (i >= 0) Frame();
        }

        /// <summary>F: aim the camera at the selected model (or the whole ring when nothing is selected) from a distance that shows it whole.</summary>
        /// <summary>The autopilot's "select N" command: select (and frame) the Nth model; false when there is none.</summary>
        public bool SelectForAutopilot(int index) { if (index < 0 || index >= _entries.Count) return false; Select(index); return true; }

        public void Frame()
        {
            if (_selected < 0 || _selected >= _entries.Count) return;
            Bounds b = _entries[_selected].Bounds;
            _target = b.center; _dist = Mathf.Clamp(Mathf.Max(b.size.x, b.size.y, b.size.z) * 2.4f, 4f, 120f);
        }

        private void CycleTier()
        {
            DeviceTier t = DeviceTiers.Current;
            ApplyTier(t == DeviceTier.High ? DeviceTier.Mid : t == DeviceTier.Mid ? DeviceTier.Low : DeviceTier.High);
        }

        private void ApplyTier(DeviceTier t)
        {
            DeviceTiers.OverrideForTests(t);
            _msaa = t == DeviceTier.High ? 4 : t == DeviceTier.Mid ? 2 : 1;
            QualitySettings.shadows = t == DeviceTier.Low ? ShadowQuality.Disable : t == DeviceTier.Mid ? ShadowQuality.HardOnly : ShadowQuality.All;
            QualitySettings.pixelLightCount = t == DeviceTier.High ? 4 : 2;
        }

        private void RefreshHud()
        {
            if (_hud == null) return;
            if (_entries.Count == 0) { if (_pending == 0) _hud.text = NoModelsText + "  (" + _folder + ")"; else _hud.text = "loading " + _pending + " ..."; return; }
            Entry e = _selected >= 0 && _selected < _entries.Count ? _entries[_selected] : null;
            var sb = new StringBuilder();
            if (e != null) sb.Append(e.Stage > 0 ? "Stage " + e.Stage + "  " : string.Empty).Append(e.Name).Append("   ").Append(e.Triangles.ToString("N0")).Append(" tris   ");
            sb.Append("tier ").Append(DeviceTiers.Current).Append("   ").Append(_msSmooth.ToString("0.0")).Append(" ms (").Append((1000f / Mathf.Max(0.1f, _msSmooth)).ToString("0")).Append(" fps)");
            if (_pending > 0) sb.Append("   loading ").Append(_pending);
            _hud.text = sb.ToString();
        }
    }

    /// <summary>The <c>-showcase</c> command-line flag (PLAY_3D_SHOWCASE.bat). In the editor and the Windows player only: this assembly does not exist in an Android build.</summary>
    public static class ShowcaseLauncher
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Auto()
        {
            string[] args = Environment.GetCommandLineArgs(); bool on = false; string folder = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-showcase") on = true;
                if (args[i] == "-showcasefolder" && i + 1 < args.Length) folder = args[i + 1];      // review a folder of raw GLBs (the Downloads batches) without copying them into a build
            }
            string sheetOut = null;
            for (int i = 0; i < args.Length; i++) if (args[i] == "-contactsheet" && i + 1 < args.Length) sheetOut = args[i + 1];      // CR-429
            if (sheetOut != null) { ShowcaseContactSheet.Run(sheetOut, folder); return; }
            if (on) ShowcaseMode.Open(folder);
        }
    }
}
