#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// CR-407: renders the World Map castle impostors from the SAME stage models the Empire 3D scene shows, at the game camera angle (yaw -43, pitch 32), as transparent 512-px-wide PNGs:
    /// Assets/Resources/UI/WorldMap3DV1/buildings/Castle3D_S1..S5.png (the own castle) plus _Grey and _Red by hue shift. Stage models are Assets/Pilot3D_Dev/Castle_S1..S5*.glb; a missing stage uses the stage-5 model (stage 5 is built first for every stage).
    /// Menu: Myriad > Render castle impostors. Batch: -executeMethod MyriadOfDragons.Editor.CastleImpostorTool.RenderAll.
    /// </summary>
    public static class CastleImpostorTool
    {
        public const int Width = 512;
        public const string OutFolder = "Assets/Resources/UI/WorldMap3DV1/buildings";

        /// <summary>Batch entry: render everything, then exit (the project never passes -quit).</summary>
        public static void RenderAllAndExit() { try { RenderAll(); } finally { if (Application.isBatchMode) EditorApplication.Exit(0); } }

        /// <summary>CR-413: orientation probe: the stand-in castle at pitch -90/0/90 and yaw -43/137, one 256 px PNG each into <paramref name="folder"/> (looked at by a person; the winner goes into EmpireWorldPilot.CleanModelPitchDegrees/YawDegrees).</summary>
        public static void ProbeOrientation()
        {
            string folder = "artifacts/castle_probe"; Directory.CreateDirectory(folder);
            GameObject model = FindStageModel(CastleStages.StageCount); if (model == null) { Debug.LogWarning("[CastleImpostor] probe: no model"); return; }
            float p0 = EmpireWorldPilot.CleanModelPitchDegrees, y0 = EmpireWorldPilot.CleanModelYawDegrees;
            try
            {
                foreach (float pitch in new[] { -90f, 0f, 90f }) foreach (float yaw in new[] { -43f, 137f })
                {
                    EmpireWorldPilot.CleanModelPitchDegrees = pitch; EmpireWorldPilot.CleanModelYawDegrees = yaw;
                    Texture2D t = RenderModel(model, 256, out _);
                    WritePng(t.GetPixels32(), t.width, t.height, Path.Combine(folder, "p" + pitch + "_y" + yaw + ".png")); Object.DestroyImmediate(t);
                }
            }
            finally { EmpireWorldPilot.CleanModelPitchDegrees = p0; EmpireWorldPilot.CleanModelYawDegrees = y0; }
            Debug.Log("[CastleImpostor] probe written to " + folder);
        }

        public static void ProbeMaterialAndExit()
        {
            try
            {
                GameObject model = FindStageModel(CastleStages.StageCount);
                foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh; var uv = new List<Vector2>(); mesh.GetUVs(0, uv);
                    float mn = 9e9f, mx = -9e9f; foreach (Vector2 v in uv) { mn = Mathf.Min(mn, Mathf.Min(v.x, v.y)); mx = Mathf.Max(mx, Mathf.Max(v.x, v.y)); }
                    Vector3[] nm = mesh.normals; float nl = 0f; for (int q = 0; q < Mathf.Min(nm.Length, 2000); q++) nl += nm[q].magnitude;
                    Debug.Log("[CastleProbe] normals " + nm.Length + " avg len " + (nm.Length > 0 ? nl / Mathf.Min(nm.Length, 2000) : 0f) + " first " + (nm.Length > 0 ? nm[0].ToString("F3") : "-") + " verts " + mesh.vertexCount + " bounds " + mesh.bounds + " tris " + mesh.triangles.Length / 3 + " tangents " + mesh.tangents.Length);
                    foreach (Material m in r.sharedMaterials)
                    {
                        var sb = new System.Text.StringBuilder("[CastleProbe] " + r.name + " mesh uv " + mn + ".." + mx + " (" + uv.Count + ") shader " + m.shader.name + " | ");
                        foreach (string n in m.GetTexturePropertyNames()) { Texture t = m.GetTexture(n); sb.Append(n + "=" + (t != null ? t.name + " " + t.width + "x" + t.height : "null") + " st=" + m.GetTextureScale(n) + m.GetTextureOffset(n) + "; "); }
                        Debug.Log(sb.ToString());
                        Texture bt = m.GetTexture("baseColorTexture");
                        if (bt != null)
                        {
                            var rt = RenderTexture.GetTemporary(512, 512, 0, RenderTextureFormat.ARGB32); Graphics.Blit(bt, rt);
                            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
                            var t2 = new Texture2D(512, 512, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); t2.Apply();
                            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                            Color32[] px = t2.GetPixels32(); long rr = 0, gg = 0, bb = 0; foreach (Color32 c in px) { rr += c.r; gg += c.g; bb += c.b; }
                            Debug.Log("[CastleProbe] basecolor avg rgb " + rr / px.Length + "," + gg / px.Length + "," + bb / px.Length + " format " + (bt as Texture2D != null ? ((Texture2D)bt).format.ToString() : "?"));
                            Directory.CreateDirectory("artifacts/castle_probe"); File.WriteAllBytes("artifacts/castle_probe/basecolor.png", t2.EncodeToPNG());
                        }
                    }
                }
            }
            finally { if (Application.isBatchMode) EditorApplication.Exit(0); }
        }

        public static int ProbeMode;      // 0 game material, 1 unlit texture without the glTF texture transform, 2 unlit with it (orientation/texture diagnosis)
        public static void ProbeUnlitAndExit()
        {
            try
            {
                GameObject model = FindStageModel(CastleStages.StageCount); Directory.CreateDirectory("artifacts/castle_probe");
                EmpireWorldPilot.CleanModelPitchDegrees = 0f;
                foreach (int mode in new[] { 0, 3, 5 }) foreach (float yaw in new[] { 137f })
                {
                    ProbeMode = mode; EmpireWorldPilot.CleanModelYawDegrees = yaw;
                    Texture2D t = RenderModel(model, 256, out _); WritePng(t.GetPixels32(), t.width, t.height, "artifacts/castle_probe/u" + mode + "_y" + yaw + ".png"); Object.DestroyImmediate(t);
                }
            }
            finally { ProbeMode = 0; if (Application.isBatchMode) EditorApplication.Exit(0); }
        }

        public static void ProbeAndExit() { try { ProbeOrientation(); } finally { if (Application.isBatchMode) EditorApplication.Exit(0); } }

        [MenuItem("Myriad/Render castle impostors")]
        public static void RenderAll()
        {
            Directory.CreateDirectory(OutFolder);
            for (int stage = 1; stage <= CastleStages.StageCount; stage++)
            {
                GameObject m = FindStageModel(stage);
                if (m != null && stage < CastleStages.StageCount && !m.name.StartsWith(CastleStages.ModelPrefix(stage)))
                    Debug.LogWarning("[CastleImpostor] TODO S" + stage + ": no Castle_S" + stage + " model yet, rendering the stand-in '" + m.name + "'. Re-run this tool when S" + stage + " lands (S1-S4 are generated after the Tencent quota reset; S5 is the Tencent castle).");
                RenderStageFiles(stage, OutFolder);
            }
            AssetDatabase.Refresh();
            Debug.Log("[CastleImpostor] rendered " + CastleStages.StageCount + " stages (+ grey and red variants) into " + OutFolder);
        }

        public static GameObject FindStageModel(int stage)
        {
            var found = new List<GameObject>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { EmpireWorldPilot.DevModelFolder }))
            {
                GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                // CR-413: hero files only (the *_lod1 and older/other castle files in the folder are not stage models)
                if (g != null && g.name.StartsWith("Castle") && !HomePerf.IsLodName(g.name) && g.name.ToLowerInvariant().Contains("hero")) found.Add(g);
            }
            return CastleStages.PickModel(found, g => g.name, stage);
        }

        /// <summary>Render one stage and write its own, grey and red PNGs into <paramref name="folder"/>. Returns false when no castle model exists.</summary>
        public static bool RenderStageFiles(int stage, string folder)
        {
            GameObject model = FindStageModel(stage);
            if (model == null) { Debug.LogWarning("[CastleImpostor] no castle model in " + EmpireWorldPilot.DevModelFolder); return false; }
            Texture2D own = RenderModel(model, Width, out _);
            Directory.CreateDirectory(folder);
            WritePng(own.GetPixels32(), own.width, own.height, Path.Combine(folder, CastleStages.ImpostorName(stage, CastleStages.Team.Own) + ".png"));
            WritePng(CastleStages.Recolor(own.GetPixels32(), 0f, CastleStages.GreySaturation), own.width, own.height, Path.Combine(folder, CastleStages.ImpostorName(stage, CastleStages.Team.Grey) + ".png"));
            WritePng(CastleStages.Recolor(own.GetPixels32(), CastleStages.RedHueShift, 1f), own.width, own.height, Path.Combine(folder, CastleStages.ImpostorName(stage, CastleStages.Team.Red) + ".png"));
            Object.DestroyImmediate(own);
            return true;
        }

        private static void WritePng(Color32[] px, int w, int h, string path)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        }

        /// <summary>Render a model at the game camera angle onto a transparent texture <paramref name="width"/> px wide (height follows the model's projected shape). <paramref name="triangles"/> reports the model's triangle count.</summary>
        public static Texture2D RenderModel(GameObject modelAsset, int width, out int triangles)
        {
            triangles = EmpireWorldPilot.TriangleCount(modelAsset);
            var rig = new GameObject("CastleImpostorRig");
            Color oldAmbient = RenderSettings.ambientLight; var oldMode = RenderSettings.ambientMode; bool oldFog = RenderSettings.fog;
            try
            {
                GameObject inst = Object.Instantiate(modelAsset, rig.transform);
                inst.transform.rotation = EmpireWorldPilot.ModelRotation(modelAsset.name);
                bool clean = EmpireWorldPilot.IsCleanModel(modelAsset.name);
                var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer r in renderers)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        Material src = r.sharedMaterials[i];
                        if (ProbeMode == 0) { mats[i] = EmpireWorldPilot.ModelMaterial(src, clean); continue; }
                        var um = new Material(Shader.Find(ProbeMode == 3 ? "Standard" : ProbeMode == 4 ? "Legacy Shaders/Diffuse" : ProbeMode == 5 ? "MyriadOfDragons/PilotBuilding" : "Unlit/Texture")); Texture bt = src.GetTexture("baseColorTexture"); um.mainTexture = bt;
                        if (ProbeMode >= 2) { um.mainTextureScale = src.GetTextureScale("baseColorTexture"); um.mainTextureOffset = src.GetTextureOffset("baseColorTexture"); }
                        mats[i] = um;
                    }
                    r.sharedMaterials = mats;
                }
                Bounds b = renderers[0].bounds; foreach (MeshRenderer r in renderers) b.Encapsulate(r.bounds);
                if (b.size.y > 0.0001f) inst.transform.localScale *= 8f / b.size.y;      // CR-413: the dequantised hero is under a metre tall (node scale 1/16384): lit shaders lose their light at that scale, so the render is at game size (8 units)
                b = renderers[0].bounds; foreach (MeshRenderer r in renderers) b.Encapsulate(r.bounds);
                inst.transform.position -= b.center;      // centred on the origin
                b = renderers[0].bounds; foreach (MeshRenderer r in renderers) b.Encapsulate(r.bounds);

                Quaternion camRot = PilotCameraMath.Rotation;
                Vector3 right = camRot * Vector3.right, up = camRot * Vector3.up;
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float x = Vector3.Dot(c, right), y = Vector3.Dot(c, up);
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
                float w = (maxX - minX) * 1.04f, h = (maxY - minY) * 1.04f;
                int height = Mathf.Max(8, Mathf.RoundToInt(width * h / Mathf.Max(0.001f, w)));
                var camGo = new GameObject("Cam", typeof(Camera)); camGo.transform.SetParent(rig.transform, false);
                Camera cam = camGo.GetComponent<Camera>();
                cam.orthographic = true; cam.orthographicSize = h * 0.5f; cam.aspect = w / h;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 600f; cam.allowMSAA = true;
                Vector3 centre = b.center + right * ((minX + maxX) * 0.5f - Vector3.Dot(b.center, right)) + up * ((minY + maxY) * 0.5f - Vector3.Dot(b.center, up));
                cam.transform.rotation = camRot; cam.transform.position = centre - cam.transform.forward * 300f;
                var sunGo = new GameObject("Sun", typeof(Light)); sunGo.transform.SetParent(rig.transform, false);
                Light sun = sunGo.GetComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, 0.93f, 0.8f); sun.intensity = 1.15f; sun.shadows = LightShadows.None;
                sunGo.transform.rotation = Quaternion.Euler(48f, -60f, 0f);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.65f); RenderSettings.fog = false;

                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                RenderTexture prev = RenderTexture.active;
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
                RenderTexture.active = prev; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
                return tex;
            }
            finally { RenderSettings.ambientLight = oldAmbient; RenderSettings.ambientMode = oldMode; RenderSettings.fog = oldFog; Object.DestroyImmediate(rig); }
        }

        /// <summary>CR-418: the five stage heroes side by side at the game camera (yaw -43, pitch 32, FOV 24), each scaled to its CastleStages width, to artifacts/castle_stages_lineup.png. Batch entry: renders the impostors first.</summary>
        public static void LineupAndExit()
        {
            try { RenderAll(); RenderLineup("artifacts/castle_stages_lineup.png", 1920, 1080); }
            finally { if (Application.isBatchMode) EditorApplication.Exit(0); }
        }

        public static void RenderLineup(string path, int pxW, int pxH)
        {
            var rig = new GameObject("CastleLineupRig");
            Color oldAmbient = RenderSettings.ambientLight; var oldMode = RenderSettings.ambientMode; bool oldFog = RenderSettings.fog;
            try
            {
                Quaternion camRot = PilotCameraMath.Rotation; Vector3 right = camRot * Vector3.right;
                float gap = 2f, total = -gap; for (int s = 1; s <= CastleStages.StageCount; s++) total += CastleStages.WidthOf(s) + gap;
                float x = -total * 0.5f; var report = new System.Text.StringBuilder();
                for (int stage = 1; stage <= CastleStages.StageCount; stage++)
                {
                    GameObject model = FindStageModel(stage); if (model == null) continue;
                    float width = CastleStages.WidthOf(stage);
                    GameObject inst = Object.Instantiate(model, rig.transform);
                    inst.transform.rotation = EmpireWorldPilot.ModelRotation(model.name);
                    bool clean = EmpireWorldPilot.IsCleanModel(model.name);
                    var rs = inst.GetComponentsInChildren<MeshRenderer>(true);
                    foreach (MeshRenderer r in rs)
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = EmpireWorldPilot.ModelMaterial(r.sharedMaterials[i], clean);
                        r.sharedMaterials = mats;
                    }
                    Bounds b = rs[0].bounds; foreach (MeshRenderer r in rs) b.Encapsulate(r.bounds);
                    inst.transform.localScale *= width / Mathf.Max(0.001f, Mathf.Max(b.size.x, b.size.z));
                    b = rs[0].bounds; foreach (MeshRenderer r in rs) b.Encapsulate(r.bounds);
                    inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z) + right * (x + width * 0.5f);
                    b = rs[0].bounds; foreach (MeshRenderer r in rs) b.Encapsulate(r.bounds);
                    report.AppendLine("S" + stage + " " + model.name + " size " + b.size.x.ToString("F1") + " x " + b.size.y.ToString("F1") + " x " + b.size.z.ToString("F1"));
                    x += width + gap;
                }
                var ground = GameObject.CreatePrimitive(PrimitiveType.Quad); ground.transform.SetParent(rig.transform, false);
                ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f); ground.transform.localScale = new Vector3(200f, 200f, 1f); ground.transform.position = new Vector3(0f, -0.02f, 0f);
                var gm = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.36f, 0.45f, 0.26f) }; ground.GetComponent<MeshRenderer>().sharedMaterial = gm;
                var camGo = new GameObject("Cam", typeof(Camera)); camGo.transform.SetParent(rig.transform, false);
                Camera cam = camGo.GetComponent<Camera>(); cam.fieldOfView = PilotCameraMath.Fov; cam.aspect = pxW / (float)pxH;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.62f, 0.74f, 0.88f); cam.nearClipPlane = 1f; cam.farClipPlane = 600f;
                cam.transform.rotation = camRot; cam.transform.position = new Vector3(0f, 4f, 0f) - cam.transform.forward * 72f;
                var sunGo = new GameObject("Sun", typeof(Light)); sunGo.transform.SetParent(rig.transform, false);
                Light sun = sunGo.GetComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, 0.93f, 0.8f); sun.intensity = 1.15f; sun.shadows = LightShadows.None;
                sunGo.transform.rotation = Quaternion.Euler(48f, -60f, 0f);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.65f); RenderSettings.fog = false;
                var rt = new RenderTexture(pxW, pxH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                RenderTexture prev = RenderTexture.active; cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(pxW, pxH, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, pxW, pxH), 0, 0); tex.Apply();
                RenderTexture.active = prev; cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                File.WriteAllText(Path.ChangeExtension(path, ".txt"), report.ToString());
            }
            finally { RenderSettings.ambientLight = oldAmbient; RenderSettings.ambientMode = oldMode; RenderSettings.fog = oldFog; Object.DestroyImmediate(rig); }
        }
    }
}
#endif
