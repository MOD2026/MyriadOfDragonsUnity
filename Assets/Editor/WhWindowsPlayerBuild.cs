using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// Player builder for Windows standalone and Android App Bundle (AAB).
    /// Batchmode:
    ///   -executeMethod MyriadOfDragons.Editor.WhWindowsPlayerBuild.BuildWindows64
    ///   -executeMethod MyriadOfDragons.Editor.WhWindowsPlayerBuild.BuildAndroidAab
    /// </summary>
    public static class WhWindowsPlayerBuild
    {
        private const string OutputRelativePath = "Builds/Windows64/MyriadOfDragons.exe";
        private const string DemoOutputRelativePath = "Builds/Windows64Showcase/MyriadOfDragons_ShowcaseDemo.exe";
        private const string AndroidPackageName = "com.myriadofdragons";
        private const string AndroidAabRelativePath = "Builds/Android/MyriadOfDragons_Release.aab";

        public static void BuildWindows64()
        {
            BuildEnvironmentGuard.EnsureBetaEnvironment("WhWindowsPlayerBuild");
            BuildEnvironmentGuard.EnsureReleaseLinks("WhWindowsPlayerBuild");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, OutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var scenes = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[WhWindowsPlayerBuild] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[WhWindowsPlayerBuild] Scenes: " + string.Join(", ", scenes));
            Debug.Log("[WhWindowsPlayerBuild] Building Windows64 -> " + outputPath);
            Debug.Log("[WhWindowsPlayerBuild] Scripting defines: <none> (Android-only MOD_CLOUD_SAVE and ENABLE_UNITY_CLOUD_DIAGNOSTICS are not copied)");

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,      // CC14 2026-11-24: tester build is a RELEASE player (no Development console/overlay over the UI); Player.log is still written
                extraScriptingDefines = System.Array.Empty<string>(),
            };

            BuildReport report;
            using (ShowcaseBuildSupport.IncludeGltfShadersForBuild()) report = BuildPipeline.BuildPlayer(options);      // CR-422: Windows only, restored after the build
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                CopyOptionalChapter1CinematicsToStreamingAssets(outputPath);
                Debug.Log($"[WhWindowsPlayerBuild] SUCCESS size={summary.totalSize} bytes path={outputPath} time={summary.totalTime}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[WhWindowsPlayerBuild] FAILED result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception || msg.type == LogType.Assert)
                        Debug.LogError("[WhWindowsPlayerBuild] " + msg.content);
                    else if (msg.type == LogType.Warning)
                        Debug.LogWarning("[WhWindowsPlayerBuild] " + msg.content);
                }
            }
            EditorApplication.Exit(1);
        }

        /// <summary>Release Windows player for owner review. Keeps the existing beta/development
        /// entry point unchanged while producing a non-development player with no debug console.
        /// </summary>
        public static void BuildWindows64Release()
        {
            BuildEnvironmentGuard.EnsureBetaEnvironment("WhWindowsPlayerBuildRelease");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, OutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var scenes = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[WhWindowsPlayerBuildRelease] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[WhWindowsPlayerBuildRelease] Scenes: " + string.Join(", ", scenes));
            Debug.Log("[WhWindowsPlayerBuildRelease] Building Windows64 release -> " + outputPath);
            Debug.Log("[WhWindowsPlayerBuildRelease] Scripting defines: <none> (Android-only MOD_CLOUD_SAVE and ENABLE_UNITY_CLOUD_DIAGNOSTICS are not copied)");

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = System.Array.Empty<string>(),
            };

            BuildReport report;
            using (ShowcaseBuildSupport.IncludeGltfShadersForBuild()) report = BuildPipeline.BuildPlayer(options);      // CR-422: Windows only, restored after the build
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                CopyOptionalChapter1CinematicsToStreamingAssets(outputPath);
                Debug.Log($"[WhWindowsPlayerBuildRelease] SUCCESS size={summary.totalSize} bytes path={outputPath} time={summary.totalTime}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[WhWindowsPlayerBuildRelease] FAILED result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception || msg.type == LogType.Assert)
                        Debug.LogError("[WhWindowsPlayerBuildRelease] " + msg.content);
                    else if (msg.type == LogType.Warning)
                        Debug.LogWarning("[WhWindowsPlayerBuildRelease] " + msg.content);
                }
            }
            EditorApplication.Exit(1);
        }

        /// <summary>Non-development owner-review player with demo data wiring enabled.
        /// The define is scoped to this build only and does not alter project settings or
        /// the ordinary release/build entry points.</summary>
        public static void BuildWindows64ReleaseDemo()
        {
            BuildEnvironmentGuard.EnsureBetaEnvironment("WhWindowsPlayerBuildReleaseDemo");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, DemoOutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            var scenes = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[WhWindowsPlayerBuildReleaseDemo] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[WhWindowsPlayerBuildReleaseDemo] Scenes: " + string.Join(", ", scenes));
            Debug.Log("[WhWindowsPlayerBuildReleaseDemo] Building Windows64 demo release -> " + outputPath);
            Debug.Log("[WhWindowsPlayerBuildReleaseDemo] Scripting defines: MOD_DEMO_DATA (internal showcase only)");

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "MOD_DEMO_DATA" },
            };

            BuildReport report;
            using (ShowcaseBuildSupport.IncludeGltfShadersForBuild()) report = BuildPipeline.BuildPlayer(options);      // CR-422: Windows only, restored after the build
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                CopyOptionalChapter1CinematicsToStreamingAssets(outputPath);
                Debug.Log($"[WhWindowsPlayerBuildReleaseDemo] SUCCESS size={summary.totalSize} bytes path={outputPath} time={summary.totalTime}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[WhWindowsPlayerBuildReleaseDemo] FAILED result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception || msg.type == LogType.Assert)
                        Debug.LogError("[WhWindowsPlayerBuildReleaseDemo] " + msg.content);
                    else if (msg.type == LogType.Warning)
                        Debug.LogWarning("[WhWindowsPlayerBuildReleaseDemo] " + msg.content);
                }
            }
            EditorApplication.Exit(1);
        }

        /// <summary>CC13 2026-11-08: the build stamp (short commit + build time) the review build shows in a screen corner, so every owner screenshot proves which build it came from.</summary>
        private static void WriteBuildStamp(string outputPath)
        {
            try
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string hash = "unknown";
                var psi = new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short HEAD") { WorkingDirectory = projectRoot, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi)) { hash = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(); }
                string playerData = Path.Combine(Path.GetDirectoryName(outputPath), Path.GetFileNameWithoutExtension(outputPath) + "_Data");
                string dir = Path.Combine(playerData, "StreamingAssets");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "build_stamp.txt"), "BUILD " + hash + "  " + System.DateTime.Now.ToString("MMM dd HH:mm"));
            }
            catch (System.Exception e) { Debug.LogWarning("[WhWindowsPlayerBuild] build stamp not written: " + e.Message); }
        }

        private static void CopyOptionalChapter1CinematicsToStreamingAssets(string outputPath)
        {
            WriteBuildStamp(outputPath);
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            // The clips now live in Assets/StreamingAssets/Cinematics/Chapter1/Opening, which Unity packs into every
            // player (Windows _Data/StreamingAssets, Android APK/AAB). This copy is a safety net only: it skips a
            // file that is already present with the same size, so nothing is duplicated or rewritten.
            string sourceRoot = Path.Combine(projectRoot, "Assets", "StreamingAssets", "Cinematics", "Chapter1", "Opening");
            string playerData = Path.Combine(Path.GetDirectoryName(outputPath), Path.GetFileNameWithoutExtension(outputPath) + "_Data");
            string targetRoot = Path.Combine(playerData, "StreamingAssets", "Cinematics", "Chapter1", "Opening");
            string[] clips =
            {
                "Chapter1GameplayOpening.mp4",
                "Chapter1OptionalBridge.mp4",
                "Chapter1FirstTitanVeinAwakening.mp4",
                "Chapter1FormationHandoff.mp4",
            };
            foreach (string clip in clips)
            {
                string source = Path.Combine(sourceRoot, clip);
                if (!File.Exists(source))
                {
                    Debug.LogWarning("[WhWindowsPlayerBuild] Optional cinematic missing; not copied: " + source);
                    continue;
                }
                Directory.CreateDirectory(targetRoot);
                string target = Path.Combine(targetRoot, clip);
                if (File.Exists(target) && new FileInfo(target).Length == new FileInfo(source).Length) continue;
                File.Copy(source, target, true);
            }

            string logo = Path.Combine(projectRoot, "Assets", "Resources", "Cinematics", "Chapter1", "Opening", "Chapter1LogoEndCard.png");
            if (File.Exists(logo))
            {
                Directory.CreateDirectory(targetRoot);
                File.Copy(logo, Path.Combine(targetRoot, "Chapter1LogoEndCard.png"), true);
            }
        }

        public static void BuildAndroidAab()
        {
            BuildEnvironmentGuard.EnsureBetaEnvironment("WhWindowsPlayerBuild");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, AndroidAabRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, AndroidPackageName);
            PlayerSettings.productName = "Myriad of Dragons";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            var scenes = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    scenes.Add(scene.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[WhWindowsPlayerBuild] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[WhWindowsPlayerBuild] Scenes: " + string.Join(", ", scenes));
            Debug.Log("[WhWindowsPlayerBuild] Building Android AAB -> " + outputPath);

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[WhWindowsPlayerBuild] SUCCESS size={summary.totalSize} bytes path={outputPath} time={summary.totalTime}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[WhWindowsPlayerBuild] FAILED result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings}");
            foreach (BuildStep step in report.steps)
            {
                foreach (BuildStepMessage msg in step.messages)
                {
                    if (msg.type == LogType.Error || msg.type == LogType.Exception || msg.type == LogType.Assert)
                        Debug.LogError("[WhWindowsPlayerBuild] " + msg.content);
                    else if (msg.type == LogType.Warning)
                        Debug.LogWarning("[WhWindowsPlayerBuild] " + msg.content);
                }
            }
            EditorApplication.Exit(1);
        }
    }
}
