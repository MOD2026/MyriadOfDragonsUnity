using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>CR-529: what a rigged figure costs. Pure measuring functions over a prefab, shared by the build table and the size guards (tests).</summary>
    public struct BattleFigureRigStats
    {
        public string Card; public int Triangles, MaxTexture, Bones; public long PrefabBytes, SourceBytes;

        public static BattleFigureRigStats Measure(string card)
        {
            var s = new BattleFigureRigStats { Card = card };
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BattleFigureRiggedBuilder.PrefabPath(card));
            if (prefab == null) return s;
            foreach (SkinnedMeshRenderer smr in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh != null) s.Triangles += smr.sharedMesh.triangles.Length / 3;
                s.Bones += smr.bones != null ? smr.bones.Length : 0;
            }
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    foreach (string prop in m.GetTexturePropertyNames())
                    {
                        Texture t = m.GetTexture(prop);
                        if (t != null) s.MaxTexture = Mathf.Max(s.MaxTexture, Mathf.Max(t.width, t.height));
                    }
                }
            string full = Path.GetFullPath(BattleFigureRiggedBuilder.PrefabPath(card)); if (File.Exists(full)) s.PrefabBytes = new FileInfo(full).Length;
            string src = Path.GetFullPath(BattleFigureRiggedBuilder.RiggedSourcePath(card)); if (File.Exists(src)) s.SourceBytes = new FileInfo(src).Length;
            return s;
        }
    }

    /// <summary>CR-529: finds the loop point of a long idle: the frame in a window whose pose is closest to frame 0 (summed squared difference of every animated curve), so a 9.9 s Mixamo Breathing Idle can be cut to a 3-4 s loop without a pop.</summary>
    public static class BattleFigureLoopFinder
    {
        public static int BestEndFrame(AnimationClip clip, float fps, float minSeconds, float maxSeconds, out float error)
        {
            error = float.MaxValue;
            if (clip == null || fps <= 0f) return -1;
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            var curves = new List<AnimationCurve>();
            foreach (EditorCurveBinding b in bindings) { AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b); if (c != null && c.length > 0) curves.Add(c); }
            if (curves.Count == 0) return -1;
            int lo = Mathf.Max(1, BattleFigureAnim.FrameAt(minSeconds, fps)), hi = Mathf.Min(BattleFigureAnim.FrameAt(maxSeconds, fps), BattleFigureAnim.FrameAt(clip.length, fps));
            int best = -1;
            for (int f = lo; f <= hi; f++)
            {
                float t = f / fps, sum = 0f;
                foreach (AnimationCurve c in curves) { float d = c.Evaluate(t) - c.Evaluate(0f); sum += d * d; }
                if (sum < error) { error = sum; best = f; }
            }
            return best;
        }
    }

    /// <summary>
    /// CR-529: the drop-in pipeline. Any <c>Assets/BattleFigureSource/&lt;card&gt;_rigged.fbx</c> (a Mixamo skinned FBX, T-pose) is imported by BattleFigureImportPostprocessor (Humanoid, Optimize Game Objects OFF, no root motion) and turned into
    /// <c>Resources/BattleFigures/&lt;card&gt;.prefab</c> with the Animator on the shared BattleFigure.controller and the Humanoid avatar (the right-hand bone is the weapon socket BattleFigure3D attaches at run time). The bake never mutates runtime Config files; facing data is maintained explicitly in source control. Idempotent.
    /// </summary>
    public static class BattleFigureRiggedBuilder
    {
        public static string PrefabPath(string card) => BattleFigurePilotBuilder.PrefabFolder + card + ".prefab";
        public static string RiggedSourcePath(string card) => BattleFigureAnim.SourceFolder + card + BattleFigureAnim.RiggedSuffix + ".fbx";

        /// <summary>The card ids that have a <c>&lt;card&gt;_rigged.fbx</c> in the source folder, sorted.</summary>
        public static List<string> RiggedCards(string projectRoot = null)
        {
            string dir = Path.Combine(projectRoot ?? Directory.GetCurrentDirectory(), BattleFigureAnim.SourceFolder);
            var cards = new List<string>();
            if (!Directory.Exists(dir)) return cards;
            foreach (string f in Directory.GetFiles(dir, "*" + BattleFigureAnim.RiggedSuffix + ".fbx"))
            {
                string id = BattleFigureAnim.CardIdOfRigged(f); if (!string.IsNullOrEmpty(id)) cards.Add(id);
            }
            cards.Sort(System.StringComparer.Ordinal);
            return cards;
        }

        public static string OverridePath(string card) => BattleFigurePilotBuilder.PrefabFolder + card + ".overrideController";
        public static string ClipFile(string card, string role)
        {
            string perFigure = BattleFigureAnim.SourceFolder + card + "/" + card + "_" + role.ToLowerInvariant() + ".fbx";
            if (File.Exists(perFigure)) return perFigure;
            string rootLevel = BattleFigureAnim.SourceFolder + card + "_" + role.ToLowerInvariant() + ".fbx";
            return File.Exists(rootLevel) ? rootLevel : perFigure;
        }

        /// <summary>CR-540: the per-figure clip set. When Assets/BattleFigureSource/&lt;card&gt;/ has &lt;card&gt;_idle / _attack / _hit / _death .fbx, an AnimatorOverrideController over the SHARED controller swaps just those clips (same states, speeds and Contact handling); a role with no file keeps the shared clip. Returns null (no override, the shared controller is used) when the folder has no clip file.</summary>
        public static AnimatorOverrideController BuildOverride(string card, AnimatorController shared)
        {
            var found = new Dictionary<string, AnimationClip>();
            foreach (string role in BattleFigureAnim.StateNames)
            {
                string path = ClipFile(card, role);
                if (!File.Exists(path)) continue;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__") && c.name == role) { found[role] = c; break; }
            }
            if (found.Count == 0) return null;
            var ov = new AnimatorOverrideController(shared);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
                if (pairs[i].Key != null && found.TryGetValue(pairs[i].Key.name, out AnimationClip own)) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, own);
            ov.ApplyOverrides(pairs);
            string outPath = OverridePath(card);
            if (AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(outPath) != null) AssetDatabase.DeleteAsset(outPath);
            AssetDatabase.CreateAsset(ov, outPath);
            return ov;
        }

        /// <summary>CR-540: the batch entry CC13 / CU call (<c>-executeMethod MyriadOfDragons.BattleFigureEditor.BattleFigureRiggedBuilder.BuildRiggedFiguresBatch</c>, no -quit): the same as the menu "Build all rigged figures"; exits 0 / 1.</summary>
        public static void BuildRiggedFiguresBatch() { BuildAllBatch(); }

        [MenuItem("Myriad of Dragons/Battle figure/Build all rigged figures")]
        public static void BuildAllFromMenu() { Debug.Log(BuildAll()); }

        /// <summary>Batch entry (<c>-executeMethod MyriadOfDragons.BattleFigureEditor.BattleFigureRiggedBuilder.BuildAllBatch</c>, no -quit): builds every rigged figure, prints the table, exits 0 / 1.</summary>
        public static void BuildAllBatch()
        {
            try { Debug.Log(BuildAll()); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[BattleFigure] rigged build failed: " + ex); EditorApplication.Exit(1); }
        }

        /// <summary>Imports and builds every <c>&lt;card&gt;_rigged.fbx</c>; returns the table (card, triangles, texture, prefab KB, fbx MB, bones). With no rigged file it says so and builds nothing.</summary>
        public static string BuildAll()
        {
            AssetDatabase.Refresh();
            List<string> cards = RiggedCards();
            var sb = new StringBuilder("[BattleFigure][rigged] " + cards.Count + " rigged file(s) in " + BattleFigureAnim.SourceFolder + "\n");
            if (cards.Count == 0) return sb.Append("nothing to build: drop <card>_rigged.fbx (Mixamo skinned FBX, T-pose) into the folder").ToString();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BattleFigureControllerBuilder.DefaultOutputPath);
            if (controller == null) { BattleFigurePilotBuilder.Build(); controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BattleFigureControllerBuilder.DefaultOutputPath); }
            if (controller == null) throw new System.InvalidOperationException("BattleFigureRiggedBuilder: no shared BattleFigure.controller (the four clip files pirate_{idle,attack,hit,death}.fbx are missing)");

            sb.AppendLine("card | triangles | texture px | prefab KB | fbx MB | bones");
            foreach (string card in cards)
            {
                try
                {
                    BattleFigurePilotBuilder.BuildPrefabAt(card, RiggedSourcePath(card), (RuntimeAnimatorController)BuildOverride(card, controller) ?? controller);      // CR-540: a figure with its own clips gets an override controller; every other figure keeps the shared controller untouched
                }
                catch (System.InvalidOperationException ex) when (ex.Message.Contains("no Humanoid avatar"))
                {
                    Debug.LogWarning("[RIGGED] SKIPPED id=" + card + " reason=no humanoid avatar");
                    continue;
                }
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
                BattleFigureRigStats st = BattleFigureRigStats.Measure(card);
                sb.AppendLine(card + " | " + st.Triangles + " | " + st.MaxTexture + " | " + (st.PrefabBytes / 1024f).ToString("0.0") + " | " + (st.SourceBytes / 1048576f).ToString("0.00") + " | " + st.Bones);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the shared idle: a 3-4 s loop

        [MenuItem("Myriad of Dragons/Battle figure/Find the idle loop point")]
        public static void FindIdleLoopFromMenu() { Debug.Log(FindIdleLoop(write: false)); }

        /// <summary>Batch: finds the idle loop point in the whole pirate idle, writes it to battle_motion.json (<c>figure.idleRangeEnd</c>) and reimports the idle. Run once; exits 0 / 1.</summary>
        public static void FindIdleLoopBatch()
        {
            try { Debug.Log(FindIdleLoop(write: true)); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[BattleFigure] idle loop search failed: " + ex); EditorApplication.Exit(1); }
        }

        public static string FindIdleLoop(bool write)
        {
            const string idlePath = BattleFigureAnim.SourceFolder + "pirate_idle.fbx";
            AnimationClip clip = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(idlePath)) if (o is AnimationClip c && c.name == BattleFigureAnim.StateIdle) clip = c;
            if (clip == null) return "[BattleFigure][idle] no Idle clip in " + idlePath;
            float fps = BattleMotion.Data.figure.fps > 0f ? BattleMotion.Data.figure.fps : 30f;
            int f = BattleFigureLoopFinder.BestEndFrame(clip, fps, 3f, 4f, out float err);
            string msg = "[BattleFigure][idle] clip length " + clip.length.ToString("0.00") + " s; best loop end frame " + f + " = " + (f / fps).ToString("0.000") + " s (pose error " + err.ToString("0.0000") + ")";
            if (write && f > 0)
            {
                const string cfg = "Assets/Resources/Config/battle_motion.json";
                string raw = File.ReadAllText(cfg);
                string updated = Regex.Replace(raw, "\"idleRangeEnd\"\\s*:\\s*[0-9.]+", "\"idleRangeEnd\": " + (f / fps).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
                if (updated != raw) { File.WriteAllText(cfg, updated); AssetDatabase.ImportAsset(cfg); }
                AssetDatabase.ImportAsset(idlePath, ImportAssetOptions.ForceUpdate);
                msg += "; written to battle_motion.json and the idle reimported";
            }
            return msg;
        }

        // ------------------------------------------------------------------ clip sizes

        /// <summary>The four shared clips as imported: seconds, curve count, keyframes, and the runtime memory Unity reports for the clip. Printed by <see cref="ClipSizeReport"/>.</summary>
        public static string ClipSizeReport()
        {
            var sb = new StringBuilder("[BattleFigure][clips] file | clip | seconds | curves | keys | runtime KB\n");
            long total = 0;
            foreach (string file in BattleFigurePilotBuilder.SharedClipFiles)
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(BattleFigureAnim.SourceFolder + file))
                {
                    if (!(o is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
                    int curves = 0, keys = 0;
                    foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(c)) { AnimationCurve cv = AnimationUtility.GetEditorCurve(c, b); curves++; keys += cv != null ? cv.length : 0; }
                    long mem = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(c); total += mem;
                    sb.AppendLine(file + " | " + c.name + " | " + c.length.ToString("0.00") + " | " + curves + " | " + keys + " | " + (mem / 1024f).ToString("0.0"));
                }
            sb.Append("total runtime KB " + (total / 1024f).ToString("0.0"));
            return sb.ToString();
        }

        public static void ClipSizeBatch()
        {
            try { Debug.Log(ClipSizeReport()); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[BattleFigure] clip size report failed: " + ex); EditorApplication.Exit(1); }
        }
    }
}
