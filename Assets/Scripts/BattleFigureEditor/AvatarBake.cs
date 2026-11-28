using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>
    /// CR-490: bakes the Lady for the Avatar screen into Assets/Resources/Baked3D/Avatar/. Inputs in Assets/Baked3DSource/Avatar/: the body (Lady_body_rigged.fbx when it exists, else lbody_15k_1024.glb), the staff (lstaff_3k_512.glb), and the clips
    /// Lady_idle.fbx and Lady_greet.fbx (Mixamo, 30 fps, in place). Output: Lady.prefab (body texture ASTC 6x6 at 1024, not readable, the pivot at her sole, an Animator with the baked controller, the staff parented to the right-hand bone with the offset from
    /// Resources/Config/avatar_lady.json), Staff.prefab, Lady.controller (states named from the config: Idle loops, Greet plays once), Lady_idle.anim and Lady_greet.anim (copies of the imported clips). Without the clips the prefab is baked without a controller and the
    /// Avatar screen keeps the 2D image. Editor only; nothing runs at play time.
    /// </summary>
    public static class AvatarBake
    {
        public const string SourceFolder = "Assets/Baked3DSource/Avatar/", OutputFolder = "Assets/Resources/Baked3D/Avatar/";
        public const string BodyGlb = "lbody_15k_1024", BodyFbx = "Lady_body_rigged", StaffGlb = "lstaff_3k_512", IdleFbx = "Lady_idle", GreetFbx = "Lady_greet";
        public const string TextureFolder = OutputFolder + "Textures/", MaterialFolder = OutputFolder + "Materials/", MeshFolder = OutputFolder + "Meshes/";

        /// <summary>Which body file to bake: the rigged FBX when it exists, else the static GLB.</summary>
        public static string BodySource(System.Func<string, bool> exists, out string ext)
        {
            if (exists(SourceFolder + BodyFbx + ".fbx")) { ext = ".fbx"; return BodyFbx; }
            ext = ".glb"; return BodyGlb;
        }

        /// <summary>The first real clip of an imported model (Mixamo names it "mixamo.com"; the editor adds "__preview__" clips that are skipped).</summary>
        public static AnimationClip FirstClip(string path)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var c = o as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) return c;
            }
            return null;
        }

        /// <summary>Finds a bone by name anywhere under a root; the Mixamo name is "mixamorig:RightHand".</summary>
        public static Transform FindBone(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        [MenuItem("Myriad of Dragons/Avatar/Bake the Lady")]
        public static void BuildLadyFromMenu() { Build(); }

        /// <summary>For batch mode: <c>Unity.exe -batchmode -projectPath ... -executeMethod MyriadOfDragons.BattleFigureEditor.AvatarBake.BuildLadyBatch</c>. Exits 0 on success, 1 on failure (no -quit needed).</summary>
        public static void BuildLadyBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[AvatarBake] failed: " + ex); EditorApplication.Exit(1); }
        }

        public static void Build()
        {
            AvatarLadyConfig cfg = AvatarLadyConfig.Parse(File.Exists("Assets/Resources/Config/avatar_lady.json") ? File.ReadAllText("Assets/Resources/Config/avatar_lady.json") : null);
            string bodyName = BodySource(File.Exists, out string bodyExt);
            if (!File.Exists(SourceFolder + bodyName + bodyExt)) throw new FileNotFoundException("AvatarBake: the body is missing: " + SourceFolder + bodyName + bodyExt);
            if (!File.Exists(SourceFolder + StaffGlb + ".glb")) throw new FileNotFoundException("AvatarBake: the staff is missing: " + SourceFolder + StaffGlb + ".glb");
            foreach (string dir in new[] { TextureFolder, MaterialFolder, MeshFolder }) Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
            Shader home = Shader.Find(BakedHomeModels.HomeShaderName) ?? Shader.Find("Standard");

            Baked3DBuilder.BuildOne(StaffGlb, home, SourceFolder, OutputFolder, TextureFolder, MaterialFolder, MeshFolder, Baked3DBuilder.Kind.AvatarProp, ".glb", "Staff");
            Baked3DBuilder.BuildOne(bodyName, home, SourceFolder, OutputFolder, TextureFolder, MaterialFolder, MeshFolder, Baked3DBuilder.Kind.Avatar, bodyExt, "Lady");
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();

            AnimationClip idle = null, greet = null;
            if (File.Exists(SourceFolder + IdleFbx + ".fbx")) idle = SaveClip(FirstClip(SourceFolder + IdleFbx + ".fbx"), "Lady_idle", loop: true);
            if (File.Exists(SourceFolder + GreetFbx + ".fbx")) greet = SaveClip(FirstClip(SourceFolder + GreetFbx + ".fbx"), "Lady_greet", loop: false);
            AnimatorController controller = idle != null && greet != null ? BuildController(cfg, idle, greet) : null;

            string path = OutputFolder + "Lady.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                AttachStaff(root, cfg);
                if (controller != null)
                {
                    Animator anim = root.GetComponentInChildren<Animator>(true);
                    if (anim == null) anim = root.AddComponent<Animator>();
                    anim.runtimeAnimatorController = controller; anim.applyRootMotion = false;
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[AvatarBake] Lady baked (" + bodyName + bodyExt + (controller != null ? ", with clips" : ", WITHOUT clips: the Avatar screen keeps the 2D image") + ")");
        }

        private static AnimationClip SaveClip(AnimationClip src, string name, bool loop)
        {
            if (src == null) return null;
            var copy = Object.Instantiate(src); copy.name = name;
            AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(copy); s.loopTime = loop; AnimationUtility.SetAnimationClipSettings(copy, s);
            string p = OutputFolder + name + ".anim"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(copy, p);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
        }

        private static AnimatorController BuildController(AvatarLadyConfig cfg, AnimationClip idle, AnimationClip greet)
        {
            string p = OutputFolder + "Lady.controller"; if (AssetDatabase.LoadAssetAtPath<AnimatorController>(p) != null) AssetDatabase.DeleteAsset(p);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(p);
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState sIdle = sm.AddState(cfg.idleClip, new Vector3(250f, 0f, 0f)); sIdle.motion = idle;
            AnimatorState sGreet = sm.AddState(cfg.greetClip, new Vector3(520f, 0f, 0f)); sGreet.motion = greet;
            sm.defaultState = sIdle;
            AnimatorStateTransition back = sGreet.AddTransition(sIdle); back.hasExitTime = true; back.exitTime = 1f; back.duration = 0.15f;      // after the greet she returns to Idle by herself
            EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            return c;
        }

        /// <summary>Parents the baked staff to the right-hand bone with the config offset. Her own 34 degree forward tilt (in the model) is kept: the euler offset is applied on top of the staff's baked rotation, and 0 leaves it unchanged.</summary>
        private static void AttachStaff(GameObject root, AvatarLadyConfig cfg)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "Staff") { Object.DestroyImmediate(t.gameObject); break; }
            GameObject staffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutputFolder + "Staff.prefab");
            Transform hand = FindBone(root.transform, cfg.handBone);
            if (staffPrefab == null || hand == null) { Debug.LogWarning("[AvatarBake] staff not attached (" + (staffPrefab == null ? "no staff prefab" : "bone " + cfg.handBone + " not found: the static GLB body has no skeleton") + ")"); return; }
            var staff = (GameObject)PrefabUtility.InstantiatePrefab(staffPrefab, hand);
            staff.name = "Staff";
            staff.transform.localPosition = cfg.staffLocalPos; staff.transform.localRotation = Quaternion.Euler(cfg.staffLocalEuler); staff.transform.localScale = Vector3.one * cfg.staffScale;
        }
    }

    /// <summary>CR-490: the FBX import settings of the Lady's files in Assets/Baked3DSource/Avatar/: Humanoid from this model, animation compression Optimal, not readable, no cameras or lights.</summary>
    public sealed class AvatarImportPostprocessor : AssetPostprocessor
    {
        private static bool Mine(string path) => path.Replace('\\', '/').StartsWith(AvatarBake.SourceFolder, System.StringComparison.OrdinalIgnoreCase) && path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (!Mine(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.isReadable = false; importer.importCameras = false; importer.importLights = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.importAnimation = !assetPath.EndsWith(AvatarBake.BodyFbx + ".fbx", System.StringComparison.OrdinalIgnoreCase);
        }

        private void OnPreprocessAnimation()
        {
            if (!Mine(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            bool idle = assetPath.EndsWith(AvatarBake.IdleFbx + ".fbx", System.StringComparison.OrdinalIgnoreCase);
            for (int i = 0; i < clips.Length; i++) { clips[i].loopTime = idle; clips[i].lockRootPositionXZ = true; clips[i].lockRootHeightY = true; clips[i].keepOriginalPositionXZ = true; }      // in place, no root travel
            importer.clipAnimations = clips;
        }
    }
}
