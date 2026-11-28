#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    public sealed class FigurePackBuildHooks : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => -700;
        private const string SourceRoot = "Assets/Resources/BattleFigures";
        private const string StagingRoot = "Temp/FR433-FigurePackStaging";

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android || !File.Exists("Assets/FigurePack.androidpack/src/main/assets/figures")) return;
            RestoreIfNeeded();
            Directory.CreateDirectory(StagingRoot);
            var moved = new List<string>();
            foreach (string path in Directory.GetFiles(SourceRoot, "*.prefab", SearchOption.TopDirectoryOnly))
            {
                string relative = path.Replace('\\', '/');
                string target = Path.Combine(StagingRoot, Path.GetFileName(relative));
                File.Move(path, target);
                string meta = path + ".meta";
                if (File.Exists(meta)) File.Move(meta, target + ".meta");
                moved.Add(Path.GetFileName(relative));
            }
            File.WriteAllLines(Path.Combine(StagingRoot, "moved.txt"), moved);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[FIGPACK] Android prebuild excluded=" + moved.Count + " Resources prefabs");
        }

        public void OnPostprocessBuild(BuildReport report) { RestoreIfNeeded(); }

        [InitializeOnLoadMethod]
        private static void RecoverAfterEditorRestart() { RestoreIfNeeded(); }

        private static void RestoreIfNeeded()
        {
            string manifest = Path.Combine(StagingRoot, "moved.txt");
            if (!File.Exists(manifest)) return;
            foreach (string name in File.ReadAllLines(manifest))
            {
                string source = Path.Combine(StagingRoot, name);
                string target = Path.Combine(SourceRoot, name);
                if (File.Exists(source))
                {
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(source, target);
                }
                if (File.Exists(source + ".meta"))
                {
                    if (File.Exists(target + ".meta")) File.Delete(target + ".meta");
                    File.Move(source + ".meta", target + ".meta");
                }
            }
            File.Delete(manifest);
            if (Directory.Exists(StagingRoot)) Directory.Delete(StagingRoot, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
#endif
