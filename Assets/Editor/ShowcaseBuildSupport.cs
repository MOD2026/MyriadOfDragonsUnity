using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MyriadOfDragons.Editor
{
    /// <summary>
    /// CR-422: the 3D showcase loads GLB files at RUNTIME with glTFast, whose shader-graph materials must exist in the player. Shaders only a runtime load refers to are not included by Unity, so for a WINDOWS build
    /// the glTFast shaders are added to Graphics Settings "Always Included Shaders" for the duration of BuildPipeline.BuildPlayer and the list is put back afterwards (ProjectSettings stays unchanged). The Android
    /// builds never call this, so nothing is added to the AAB.
    /// </summary>
    public static class ShowcaseBuildSupport
    {
        private static readonly string[] ShaderPaths =
        {
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/Built-In/glTFPbrMetallicRoughness.shader",
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/Built-In/glTFPbrSpecularGlossiness.shader",
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/Built-In/glTFUnlit.shader",
        };

        private sealed class Scope : IDisposable
        {
            private readonly SerializedObject _so; private readonly int _oldSize; private bool _done;
            public Scope(SerializedObject so, int oldSize) { _so = so; _oldSize = oldSize; }
            public void Dispose()
            {
                if (_done) return; _done = true;
                try
                {
                    _so.Update();
                    SerializedProperty arr = _so.FindProperty("m_AlwaysIncludedShaders");
                    if (arr != null) { arr.arraySize = _oldSize; _so.ApplyModifiedPropertiesWithoutUndo(); }
                    AssetDatabase.SaveAssets();
                }
                catch (Exception e) { Debug.LogWarning("[ShowcaseBuildSupport] could not restore Always Included Shaders: " + e.Message); }
            }
        }

        /// <summary>Add the glTFast shaders to the always-included list; dispose the result after the build to restore the list.</summary>
        public static IDisposable IncludeGltfShadersForBuild()
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (all == null || all.Length == 0) { Debug.LogWarning("[ShowcaseBuildSupport] GraphicsSettings.asset not found; glTFast shaders not added"); return new Scope(null, 0) ; }
            var so = new SerializedObject(all[0]);
            SerializedProperty arr = so.FindProperty("m_AlwaysIncludedShaders");
            int oldSize = arr.arraySize; var have = new HashSet<Shader>();
            for (int i = 0; i < oldSize; i++) { var s = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader; if (s != null) have.Add(s); }
            int added = 0;
            foreach (string p in ShaderPaths)
            {
                Shader sh = AssetDatabase.LoadAssetAtPath<Shader>(p);
                if (sh == null) { Debug.LogWarning("[ShowcaseBuildSupport] shader not found: " + p); continue; }
                if (have.Contains(sh)) continue;
                arr.arraySize++; arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; added++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[ShowcaseBuildSupport] added " + added + " glTFast shader(s) to Always Included Shaders for this Windows build");
            return new Scope(so, oldSize);
        }
    }
}
