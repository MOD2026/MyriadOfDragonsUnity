using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Showcase
{
    /// <summary>CR-429: <c>-contactsheet &lt;outDir&gt; -showcasefolder &lt;dirA|dirB&gt;</c> renders every GLB found (sub-folders included, folders named _duplicates_* skipped) as two neutral tiles, a front view and a 3/4 view, same orthographic framing for all, and writes
    /// them as PNG tiles plus <c>manifest.tsv</c> (file, hash8, triangles). Windows player/editor only. A python step lays the tiles out as labelled sheets; nothing is renamed or ingested into Assets.</summary>
    public sealed class ShowcaseContactSheet : MonoBehaviour
    {
        public static int Cell = 384;      // -cscell N: the tile size in pixels (the figure is about 0.8 of it tall)
        string _out; List<string> _files = new List<string>();

        public static void Run(string outDir, string folders)
        {
            { string[] ca = Environment.GetCommandLineArgs(); for (int i = 0; i < ca.Length - 1; i++) if (ca[i] == "-cscell") { int v; if (int.TryParse(ca[i + 1], out v) && v >= 64 && v <= 4096) Cell = v; } }
            try { Directory.CreateDirectory(outDir); File.AppendAllText(Path.Combine(outDir, "progress.txt"), "Run called, folders=" + folders + "\n"); } catch (Exception) { }
            var go = new GameObject("ContactSheet"); DontDestroyOnLoad(go);
            var s = go.AddComponent<ShowcaseContactSheet>(); s._out = outDir;
            foreach (string f in (folders ?? string.Empty).Split('|'))
                if (Directory.Exists(f.Trim())) s.Collect(f.Trim());
            s.Say("files found: " + s._files.Count);
            s.Go();
        }

        void Say(string m) { try { File.AppendAllText(Path.Combine(_out, "progress.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + m + "\n"); } catch (Exception) { } }

        void Collect(string dir)
        {
            foreach (string f in Directory.GetFiles(dir, "*.glb")) _files.Add(f);
            foreach (string d in Directory.GetDirectories(dir))
                if (!Path.GetFileName(d).StartsWith("_", StringComparison.OrdinalIgnoreCase)) Collect(d);      // _duplicates_*, _work: skipped
        }

        async void Go()
        {
            Directory.CreateDirectory(_out);
            var manifest = new StringBuilder("index\tfile\thash8\ttriangles\tfolder\n");
            var camGo = new GameObject("CSCam"); camGo.transform.SetParent(transform, false);
            var cam = camGo.AddComponent<Camera>(); cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.46f, 0.47f, 0.49f);
            cam.enabled = false; cam.allowMSAA = false;
            var lightGo = new GameObject("CSLight"); lightGo.transform.SetParent(transform, false);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 0.9f; light.color = Color.white; light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(35f, -25f, 0f);       // fixed, neutral, camera-relative enough for both views (the light never moves between tiles)
            var oldMode = RenderSettings.ambientMode; var oldAmb = RenderSettings.ambientLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.64f);
            var rt = new RenderTexture(Cell, Cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            _files.Sort(StringComparer.OrdinalIgnoreCase);
            int index = 0;
            foreach (string path in _files)
            {
                string stem = Path.GetFileNameWithoutExtension(path); string hash8 = stem.Length >= 8 ? stem.Substring(0, 8) : stem;
                GameObject holder = null; Say("loading " + stem);
                try
                {
                    var gltf = new GltfImport();
                    if (!await gltf.Load(new Uri(path).AbsoluteUri)) { Say("load failed " + stem); continue; }
                    Say("loaded " + stem);
                    holder = new GameObject(stem); holder.transform.SetParent(transform, false);
                    var pivot = new GameObject("pivot"); pivot.transform.SetParent(holder.transform, false);
                    if (!await gltf.InstantiateMainSceneAsync(pivot.transform)) { Debug.LogWarning("[ContactSheet] instantiate failed " + path); continue; }
                    pivot.transform.rotation = Quaternion.Euler(RotX(), 0f, 0f);          // -csrotx DEG (default -90: characters that export lying down, height on Z; the first review showed these files are already upright, so run with -csrotx 0)
                    var renderers = pivot.GetComponentsInChildren<Renderer>(true);
                    foreach (Renderer r in renderers)
                    {
                        if (!(r is MeshRenderer)) continue;
                        var mats = r.sharedMaterials; var fresh = new Material[mats.Length];
                        for (int m = 0; m < mats.Length; m++) fresh[m] = ShowcaseMode.MakeMaterial(mats[m]);
                        r.sharedMaterials = fresh;
                    }
                    int tris = EmpireWorldPilot.TriangleCount(pivot);
                    Bounds b = BoundsOf(renderers);
                    float h = Mathf.Max(0.0001f, b.size.y);
                    pivot.transform.localScale *= 1f / h;                                  // every model 1 unit tall
                    b = BoundsOf(renderers);
                    pivot.transform.position += new Vector3(-b.center.x, -b.center.y, -b.center.z);
                    string idx = index.ToString("D3");
                    Shoot(cam, rt, tex, 0f, 0f, Path.Combine(_out, idx + "_front.png"));
                    Shoot(cam, rt, tex, 40f, 14f, Path.Combine(_out, idx + "_34.png"));
                    manifest.Append(idx).Append('\t').Append(Path.GetFileName(path)).Append('\t').Append(hash8).Append('\t').Append(tris).Append('\t').Append(Path.GetFileName(Path.GetDirectoryName(path))).Append('\n');
                    index++;
                    Debug.Log("[ContactSheet] " + idx + " " + hash8 + " " + tris);
                }
                catch (Exception e) { Say("error " + stem + ": " + e.Message); }
                finally { if (holder != null) Destroy(holder); }
                await Task.Yield();
                Resources.UnloadUnusedAssets();
            }
            File.WriteAllText(Path.Combine(_out, "manifest.tsv"), manifest.ToString());
            File.WriteAllText(Path.Combine(_out, "DONE.txt"), index + " models");
            Debug.Log("[ContactSheet] done " + index + " models -> " + _out);
            RenderSettings.ambientMode = oldMode; RenderSettings.ambientLight = oldAmb;
            Application.Quit();
        }

        static float RotX()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-csrotx") { float v; if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return v; }
            return -90f;
        }

        static void Shoot(Camera cam, RenderTexture rt, Texture2D tex, float yaw, float pitch, string file)
        {
            cam.orthographicSize = 0.62f; cam.nearClipPlane = 0.1f; cam.farClipPlane = 20f;
            // the model faces -Z or +Z depending on the export; the front tile looks from +Z toward the origin (re-aimed after the first review if the sheet shows backs)
            cam.transform.position = Quaternion.Euler(pitch, yaw, 0f) * new Vector3(0f, 0f, 5f);
            cam.transform.LookAt(Vector3.zero);
            cam.targetTexture = rt; cam.Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0); tex.Apply();
            RenderTexture.active = old; cam.targetTexture = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
        }

        static Bounds BoundsOf(Renderer[] renderers)
        {
            var bb = new Bounds(); bool first = true;
            foreach (Renderer r in renderers) { if (r == null) continue; if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            return bb;
        }
    }
}
