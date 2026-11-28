using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// One-shot Android APK builder for the Chapter 1 ASAP smoke candidate.
    /// Invoked from batchmode: -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildDevelopmentApk
    /// Release (non-Development) variant: -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildReleaseApk
    /// </summary>
    public static class AndroidReleaseBuild
    {
        private const string PackageName = "com.myriadofdragons";
        private const string OutputRelativePath = "Builds/Android/MyriadOfDragons_Chapter1_Dev.apk";
        private const string ReleaseOutputRelativePath = "Builds/Android/MyriadOfDragons_Release.aab";
        private const string MeasureOutputRelativePath = "Builds/Android/measure/MyriadOfDragons_MEASURE.aab";
        private const string MeasureMarkerRelativePath = "Builds/Android/measure/NOT_FOR_STORE.txt";
        private const string VersionCodeRelativePath = "ProjectSettings/AndroidVersionCode.txt";

        // MT-99: the committed values of the three settings the measure build changes. A killed Unity leaves the measure values behind, so the next measure build puts these back first.
        private const string CommittedProductName = "Myriad of Dragons";
        private const string CommittedBundleVersion = "0.1.0";
        private const bool CommittedShowUnitySplash = true;

        public static void BuildDevelopmentApk()
        {
            BuildEnvironmentGuard.EnsureBetaEnvironment("AndroidReleaseBuild");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, OutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
            PlayerSettings.productName = "Myriad of Dragons";
            PlayerSettings.bundleVersion = "0.1.0";
            int releaseVersionCode = ReadVersionCode(projectRoot);
            PlayerSettings.Android.bundleVersionCode = releaseVersionCode;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;

            // ARM64 is the modern Play / device default; match existing project arch bit if set.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;

            string[] scenes = GetEnabledScenePaths();
            if (scenes.Length == 0)
            {
                Debug.LogError("[AndroidReleaseBuild] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging,
            };

            Debug.Log($"[AndroidReleaseBuild] Building Development APK -> {outputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                AdvanceVersionCode(projectRoot, releaseVersionCode);
                Debug.Log($"[AndroidReleaseBuild] SUCCESS size={summary.totalSize} bytes path={outputPath}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[AndroidReleaseBuild] FAILED result={summary.result} errors={summary.totalErrors}");
            EditorApplication.Exit(1);
        }

        internal static int ReadVersionCode(string projectRoot)
        {
            string path = Path.Combine(projectRoot, VersionCodeRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) return 1;
            int value;
            return int.TryParse(File.ReadAllText(path).Trim(), out value) && value > 0 ? value : 1;
        }

        private static void AdvanceVersionCode(string projectRoot, int builtVersionCode)
        {
            string path = Path.Combine(projectRoot, VersionCodeRelativePath.Replace('/', Path.DirectorySeparatorChar));
            File.WriteAllText(path, (builtVersionCode + 1).ToString() + Environment.NewLine);
            Debug.Log($"[AndroidReleaseBuild] Next Android versionCode={builtVersionCode + 1}");
        }

        /// <summary>
        /// Non-Development counterpart to BuildDevelopmentApk - same package id, ARM64, minSdk 26,
        /// Gradle build system, and enabled-scene list, but with neither BuildOptions.Development
        /// nor BuildOptions.AllowDebugging set, and its own output path (a Dev and a Release APK
        /// must never silently overwrite each other on disk).
        /// </summary>
        public static void BuildReleaseApk()
        {
            ApplyManagedStripping();
            BuildEnvironmentGuard.EnsureBetaEnvironment("AndroidReleaseBuild");
            BuildEnvironmentGuard.EnsureReleaseLinks("AndroidReleaseBuild");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, ReleaseOutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));

            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
            PlayerSettings.productName = "Myriad of Dragons";
            PlayerSettings.bundleVersion = "0.1.0";
            int releaseVersionCode = ReadVersionCode(projectRoot);      // MT-117: not a hardcoded 1; Play rejects an upload whose versionCode was already used
            PlayerSettings.Android.bundleVersionCode = releaseVersionCode;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);      // MT-117: explicit, not the project default
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;

            // ARM64 is the modern Play / device default; match existing project arch bit if set.
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            string signingError = GetUploadSigningConfigurationError();
            if (!string.IsNullOrEmpty(signingError))
            {
                Debug.LogError("[AndroidReleaseBuild] " + signingError);
                EditorApplication.Exit(1);
                return;
            }

            bool originalUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            string originalKeystoreName = PlayerSettings.Android.keystoreName;
            string originalKeystorePass = PlayerSettings.Android.keystorePass;
            string originalKeyaliasName = PlayerSettings.Android.keyaliasName;
            string originalKeyaliasPass = PlayerSettings.Android.keyaliasPass;
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Environment.GetEnvironmentVariable("MYRIAD_KEYSTORE");
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("MYRIAD_KEYSTORE_PASS");
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("MYRIAD_KEY_ALIAS");
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("MYRIAD_KEY_PASS");

            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            bool originalShowUnitySplash = PlayerSettings.SplashScreen.show;
            PlayerSettings.SplashScreen.show = false;

            string[] scenes = GetEnabledScenePaths();
            if (scenes.Length == 0)
            {
                Debug.LogError("[AndroidReleaseBuild] No enabled scenes in Build Settings.");
                EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                // Neither Development nor AllowDebugging - this is the ship candidate, not the
                // smoke-test build BuildDevelopmentApk produces.
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "ENABLE_UNITY_CLOUD_DIAGNOSTICS", "MOD_CLOUD_SAVE" },
            };

            Debug.Log($"[AndroidReleaseBuild] Building Release AAB -> {outputPath}");
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.SplashScreen.show = originalShowUnitySplash;
                PlayerSettings.Android.useCustomKeystore = originalUseCustomKeystore;
                PlayerSettings.Android.keystoreName = originalKeystoreName;
                PlayerSettings.Android.keystorePass = originalKeystorePass;
                PlayerSettings.Android.keyaliasName = originalKeyaliasName;
                PlayerSettings.Android.keyaliasPass = originalKeyaliasPass;
            }
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                AdvanceVersionCode(projectRoot, releaseVersionCode);      // MT-117
                Debug.Log($"[AndroidReleaseBuild] SUCCESS size={summary.totalSize} bytes path={outputPath}");
                EditorApplication.Exit(0);
                return;
            }

            Debug.LogError($"[AndroidReleaseBuild] FAILED result={summary.result} errors={summary.totalErrors}");
            EditorApplication.Exit(1);
        }

        /// <summary>Returns a non-secret diagnostic when the release upload variables are incomplete.</summary>
        public static string GetUploadSigningConfigurationError()
        {
            string[] names = { "MYRIAD_KEYSTORE", "MYRIAD_KEY_ALIAS", "MYRIAD_KEYSTORE_PASS", "MYRIAD_KEY_PASS" };
            foreach (string name in names)
                if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name)))
                    return "Missing required upload signing environment variable: " + name;
            return string.Empty;
        }

        /// <summary>
        /// Release-shaped AAB for size measurement only. This intentionally skips the store-link
        /// gate and writes to a separate measure folder; it is not suitable for distribution.
        /// Invoked with: -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildMeasureAab
        /// </summary>
        public static void BuildMeasureAab()
        {
            ApplyManagedStripping();
            BuildEnvironmentGuard.EnsureBetaEnvironment("AndroidReleaseBuild.Measure");
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string outputPath = Path.Combine(projectRoot, MeasureOutputRelativePath.Replace('/', Path.DirectorySeparatorChar));
            string markerPath = Path.Combine(projectRoot, MeasureMarkerRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllText(markerPath, "NOT FOR STORE\r\nMeasurement-only debug-signed AAB.\r\n");
            if (PlayerSettings.productName.Contains("MEASURE") || PlayerSettings.bundleVersion.EndsWith("-measure"))
            {
                Debug.LogWarning("[AndroidReleaseBuild] A previous measure build left its settings behind; restoring the committed values first.");
                PlayerSettings.productName = CommittedProductName;
                PlayerSettings.bundleVersion = CommittedBundleVersion;
                PlayerSettings.SplashScreen.show = CommittedShowUnitySplash;
            }
            string originalProductName = PlayerSettings.productName;
            string originalBundleVersion = PlayerSettings.bundleVersion;
            bool originalSplashOutside = PlayerSettings.SplashScreen.show;
            int exitCode = 1;
            try
            {
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
                PlayerSettings.productName = "Myriad of Dragons MEASURE";
                PlayerSettings.bundleVersion = "0.1.0-measure";
                PlayerSettings.Android.bundleVersionCode = 1;
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

                EditorUserBuildSettings.buildAppBundle = true;
                EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
                bool originalShowUnitySplash = PlayerSettings.SplashScreen.show;
                PlayerSettings.SplashScreen.show = false;

                string[] scenes = GetEnabledScenePaths();
                if (scenes.Length == 0)
                {
                    Debug.LogError("[AndroidReleaseBuild] No enabled scenes in Build Settings.");
                }
                else
                {
                    var options = new BuildPlayerOptions
                    {
                        scenes = scenes,
                        locationPathName = outputPath,
                        target = BuildTarget.Android,
                        options = BuildOptions.DetailedBuildReport,      // MT-92: without it the report has no packedAssets
                        extraScriptingDefines = new[] { "ENABLE_UNITY_CLOUD_DIAGNOSTICS" },
                    };

                    Debug.Log($"[AndroidReleaseBuild] Building MEASURE AAB (NOT FOR STORE) -> {outputPath}");
                    BuildReport report;
                    try
                    {
                        report = BuildPipeline.BuildPlayer(options);
                    }
                    finally
                    {
                        PlayerSettings.SplashScreen.show = originalShowUnitySplash;
                    }
                    WriteMeasureBuildReport(report, projectRoot);
                    WritePackedAssetsCsv(report, projectRoot);
                    BuildSummary summary = report.summary;
                    if (summary.result == BuildResult.Succeeded)
                    {
                        Debug.Log($"[AndroidReleaseBuild] MEASURE SUCCESS size={summary.totalSize} bytes path={outputPath}");
                        exitCode = 0;
                    }
                    else
                    {
                        Debug.LogError($"[AndroidReleaseBuild] MEASURE FAILED result={summary.result} errors={summary.totalErrors}");
                    }
                }
            }
            finally
            {
                PlayerSettings.productName = originalProductName;
                PlayerSettings.bundleVersion = originalBundleVersion;
                PlayerSettings.SplashScreen.show = originalSplashOutside;
                AssetDatabase.SaveAssets();
                Debug.Log($"[AndroidReleaseBuild] Restored productName={PlayerSettings.productName} bundleVersion={PlayerSettings.bundleVersion}");
            }

            EditorApplication.Exit(exitCode);
        }

        /// <summary>
        /// MT-119: install-ready release-like APK for a phone check. Same textures and settings as the measure build, committed product name and version,
        /// debug-signed (sideload only, NOT FOR STORE), no store-link gate, no version-code advance. Output path comes from the MOD_PHONE_APK environment variable.
        /// Invoked with: -executeMethod MyriadOfDragons.Editor.AndroidReleaseBuild.BuildPhoneCheckApk
        /// </summary>
        public static void BuildPhoneCheckApk()
        {
            ApplyManagedStripping();
            BuildEnvironmentGuard.EnsureBetaEnvironment("AndroidReleaseBuild.PhoneCheck");
            string outputPath = System.Environment.GetEnvironmentVariable("MOD_PHONE_APK");
            if (string.IsNullOrEmpty(outputPath)) { Debug.LogError("[AndroidReleaseBuild] MOD_PHONE_APK is not set."); EditorApplication.Exit(1); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            string originalProductName = PlayerSettings.productName;
            string originalBundleVersion = PlayerSettings.bundleVersion;
            bool originalSplash = PlayerSettings.SplashScreen.show;
            bool originalBundle = EditorUserBuildSettings.buildAppBundle;
            int exitCode = 1;
            try
            {
                PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageName);
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
                PlayerSettings.SplashScreen.show = false;
                string[] scenes = GetEnabledScenePaths();
                if (scenes.Length == 0) Debug.LogError("[AndroidReleaseBuild] No enabled scenes in Build Settings.");
                else
                {
                    var options = new BuildPlayerOptions { scenes = scenes, locationPathName = outputPath, target = BuildTarget.Android, options = BuildOptions.None, extraScriptingDefines = new[] { "ENABLE_UNITY_CLOUD_DIAGNOSTICS" } };
                    Debug.Log($"[AndroidReleaseBuild] Building PHONE-CHECK APK (NOT FOR STORE) -> {outputPath}");
                    BuildReport report = BuildPipeline.BuildPlayer(options);
                    if (report.summary.result == BuildResult.Succeeded) { Debug.Log($"[AndroidReleaseBuild] PHONE SUCCESS size={report.summary.totalSize} bytes path={outputPath}"); exitCode = 0; }
                    else Debug.LogError($"[AndroidReleaseBuild] PHONE FAILED result={report.summary.result} errors={report.summary.totalErrors}");
                }
            }
            finally
            {
                PlayerSettings.productName = originalProductName;
                PlayerSettings.bundleVersion = originalBundleVersion;
                PlayerSettings.SplashScreen.show = originalSplash;
                EditorUserBuildSettings.buildAppBundle = originalBundle;
                AssetDatabase.SaveAssets();
            }
            EditorApplication.Exit(exitCode);
        }

        /// <summary>MT-123: the Android release builds set Managed Stripping explicitly instead of inheriting whatever ProjectSettings holds. Minimal is the closed-test setting; the environment variable MOD_STRIPPING=Low
        /// exists only so a measure build can price the difference, and the committed value is always put back to Minimal afterwards (ProjectSettings is saved with Minimal).</summary>
        public static void ApplyManagedStripping()
        {
            string wanted = System.Environment.GetEnvironmentVariable("MOD_STRIPPING");
            ManagedStrippingLevel level = string.Equals(wanted, "Low", System.StringComparison.OrdinalIgnoreCase) ? ManagedStrippingLevel.Low : ManagedStrippingLevel.Minimal;
            PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, level);
            Debug.Log("[AndroidReleaseBuild] Managed stripping level = " + level);
        }

        private static void WriteMeasureBuildReport(BuildReport report, string projectRoot)
        {
            string reportPath = Path.Combine(projectRoot, "handover", "FR101_BuildReport_2026-10-19.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            var text = new StringBuilder();
            text.AppendLine($"result={report.summary.result}");
            text.AppendLine($"totalSize={report.summary.totalSize}");
            text.AppendLine($"totalErrors={report.summary.totalErrors}");
            text.AppendLine($"totalWarnings={report.summary.totalWarnings}");
            AppendReportCollection(report, "files", text);
            AppendReportCollection(report, "packedAssets", text);
            File.WriteAllText(reportPath, text.ToString());
            Debug.Log($"[AndroidReleaseBuild] Wrote BuildReport -> {reportPath}");
        }

        private static void WritePackedAssetsCsv(BuildReport report, string projectRoot)
        {
            string path = Path.Combine(projectRoot, "artifacts", "packed_assets.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var text = new StringBuilder();
            text.AppendLine("path,type,packedSize");
            foreach (PackedAssets packed in report.packedAssets)
            {
                foreach (PackedAssetInfo info in packed.contents)
                {
                    string source = string.IsNullOrEmpty(info.sourceAssetPath) ? "(" + packed.shortPath + ")" : info.sourceAssetPath;
                    string type = info.type == null ? "(unknown)" : info.type.Name;
                    text.Append('"').Append(source.Replace("\"", "\"\""))
                        .Append("\",\"").Append(type.Replace("\"", "\"\""))
                        .Append("\",").Append(info.packedSize).AppendLine();
                }
            }
            File.WriteAllText(path, text.ToString());
            Debug.Log("[AndroidReleaseBuild] Wrote packed asset CSV -> " + path);
        }

        private static void AppendReportCollection(object report, string propertyName, StringBuilder text)
        {
            PropertyInfo property = report.GetType().GetProperty(propertyName);
            if (property == null)
            {
                text.AppendLine($"[{propertyName}] unavailable");
                return;
            }

            object value;
            try
            {
                value = property.GetValue(report);
            }
            catch (Exception exception)
            {
                text.AppendLine($"[{propertyName}] unavailable: {exception.GetType().Name}: {exception.Message}");
                return;
            }
            if (!(value is IEnumerable items))
            {
                text.AppendLine($"[{propertyName}] unavailable");
                return;
            }

            text.AppendLine($"[{propertyName}]");
            foreach (object item in items)
            {
                Type itemType = item.GetType();
                text.AppendLine($"item={item}");
                foreach (string field in new[] { "path", "size", "role", "id", "shortPath", "packedSize", "overhead", "sourceAssets" })
                {
                    PropertyInfo fieldProperty = itemType.GetProperty(field);
                    if (fieldProperty != null)
                    {
                        try
                        {
                            text.AppendLine($"{field}={fieldProperty.GetValue(item)}");
                        }
                        catch (Exception exception)
                        {
                            text.AppendLine($"{field}=unavailable: {exception.GetType().Name}: {exception.Message}");
                        }
                    }
                }
            }
        }

        private static string[] GetEnabledScenePaths()
        {
            var list = new System.Collections.Generic.List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    list.Add(scene.path);
            }
            return list.ToArray();
        }
    }
}
