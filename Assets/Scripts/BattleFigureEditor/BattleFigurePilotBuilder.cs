using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>
    /// CR-453: assembles the skeletal PILOT figures (barbarian, undead_pirate) from the Mixamo files that the owner / FR / CU place under Assets/BattleFigureSource/ (steps: docs/SKELETAL_ANIMATION_PLAN_2026-10-24.md section 11).
    /// One shared controller from the three pirate clips (Idle, Attack, Hit, Death; Humanoid retargeting plays them on both bodies), then per figure a prefab Resources/BattleFigures/&lt;figureId&gt;.prefab = the skinned body + Animator (controller, the body's own avatar) + BattleFigureEvents.
    /// The weapon is NOT baked into the prefab: BattleFigure3D.BindAnimator attaches it at run time through BattleFigureWeapon from Resources/BattleFigures/Weapons/&lt;figureId&gt;, so the offsets stay in Config/battle_motion.json. Nothing here runs at play time. Not compiled or run by CR (no Unity Library in cr-440).
    /// </summary>
    public static class BattleFigurePilotBuilder
    {
        public sealed class FigureSpec
        {
            public string FigureId, BodyFile, WeaponGlb;
            /// <summary>CR-524: an optional figure is skipped (not an error) when its body file is not in the source folder yet.</summary>
            public bool Optional;
            public FigureSpec(string id, string body, string weapon, bool optional = false) { FigureId = id; BodyFile = body; WeaponGlb = weapon; Optional = optional; }
        }

        public const string SourceFolder = BattleFigureAnim.SourceFolder;      // Assets/BattleFigureSource/
        public const string PrefabFolder = "Assets/Resources/BattleFigures/";
        public const string WeaponFolder = "Assets/Resources/BattleFigures/Weapons/";
        /// <summary>The three animation files shared by BOTH figures (Mixamo animation-only FBX from mixamo_2026-10-24); the idle comes from the skinned pirate model file.</summary>
        public static readonly string[] SharedClipFiles = { "pirate_idle.fbx", "pirate_attack.fbx", "pirate_hit.fbx", "pirate_death.fbx" };

        public static readonly FigureSpec[] Figures =
        {
            new FigureSpec("barbarian", "barbarian_body_idle.fbx", "barbarian_weapon.glb", optional: true),
            new FigureSpec("undead_pirate", "pirate_idle.fbx", "undead_pirate_weapon.glb"),
        };

        public static string SourcePath(string file) => SourceFolder + file;
        public static string PrefabPath(string figureId) => PrefabFolder + figureId + ".prefab";
        public static string WeaponPath(string figureId) => WeaponFolder + figureId + ".glb";

        /// <summary>Every file that must exist under Assets/BattleFigureSource/ (and Weapons) before <see cref="Build"/>; returns the missing ones.</summary>
        public static List<string> MissingInputs(System.Func<string, bool> exists)
        {
            var missing = new List<string>();
            foreach (string f in SharedClipFiles) if (!exists(SourcePath(f))) missing.Add(SourcePath(f));
            foreach (FigureSpec s in Figures)
            {
                if (!exists(SourcePath(s.BodyFile))) { if (!s.Optional) missing.Add(SourcePath(s.BodyFile)); }      // CR-524: the weapon file is optional (a figure without one simply carries none)
            }
            return missing;
        }

        /// <summary>Builds the shared controller and both prefabs. Throws (loudly) if an input is missing or a body has no humanoid avatar / no hand bones.</summary>
        public static void Build()
        {
            List<string> missing = MissingInputs(p => File.Exists(p));
            if (missing.Count > 0) throw new FileNotFoundException("BattleFigurePilotBuilder: missing inputs:\n" + string.Join("\n", missing));
            AssetDatabase.Refresh();

            AnimationClip idle = ClipOf("pirate_idle.fbx", BattleFigureAnim.StateIdle), attack = ClipOf("pirate_attack.fbx", BattleFigureAnim.StateAttack),
                hit = ClipOf("pirate_hit.fbx", BattleFigureAnim.StateHit), death = ClipOf("pirate_death.fbx", BattleFigureAnim.StateDeath);
            AnimatorController controller = BattleFigureControllerBuilder.Build(idle, attack, hit, death);

            if (!AssetDatabase.IsValidFolder("Assets/Resources/BattleFigures/Weapons")) AssetDatabase.CreateFolder("Assets/Resources/BattleFigures", "Weapons");
            foreach (FigureSpec s in Figures) { if (s.Optional && !File.Exists(SourcePath(s.BodyFile))) { Debug.Log("[BattleFigure] " + s.FigureId + ": no body file yet, skipped"); continue; } BuildPrefab(s, controller); }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[BattleFigure] pilot prefabs built: " + string.Join(", ", System.Array.ConvertAll(Figures, f => f.FigureId)));
        }

        private static void BuildPrefab(FigureSpec s, AnimatorController controller) => BuildPrefabAt(s.FigureId, SourcePath(s.BodyFile), controller);

        /// <summary>CR-529: one rigged prefab (<c>Resources/BattleFigures/&lt;figureId&gt;.prefab</c>) from a skinned Humanoid FBX; idempotent (the prefab is rewritten from the same inputs). Throws when the body has no Humanoid avatar or no hand bones.</summary>
        public static void BuildPrefabAt(string figureId, string bodyPath, RuntimeAnimatorController controller)
        {
            var s = new FigureSpec(figureId, System.IO.Path.GetFileName(bodyPath), null);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(bodyPath);
            if (model == null) throw new System.InvalidOperationException("BattleFigurePilotBuilder: cannot load " + bodyPath);
            Avatar avatar = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(bodyPath)) if (o is Avatar a && a.isHuman) { avatar = a; break; }
            if (avatar == null) throw new System.InvalidOperationException("BattleFigurePilotBuilder: " + s.BodyFile + " has no Humanoid avatar (check the import settings: Rig = Humanoid, Create From This Model)");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = s.FigureId;
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(instance);
                Animator anim = instance.GetComponentInChildren<Animator>(true) ?? instance.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller; anim.avatar = avatar; anim.applyRootMotion = false;
                if (anim.GetBoneTransform(HumanBodyBones.RightHand) == null || anim.GetBoneTransform(HumanBodyBones.LeftHand) == null)
                    throw new System.InvalidOperationException("BattleFigurePilotBuilder: " + s.FigureId + " exposes no hand bones (weapon socket would be skipped); import with Optimize Game Objects OFF");
                if (anim.GetComponent<BattleFigureEvents>() == null) UnityEditor.ObjectFactory.AddComponent<BattleFigureEvents>(anim.gameObject);
                ApplyBakedFigureMaterial(s.FigureId, instance);
                int missingBeforeSave = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(instance);
                if (missingBeforeSave != 0) throw new System.InvalidOperationException("BattleFigurePilotBuilder: " + s.FigureId + " has " + missingBeforeSave + " missing script component(s) before save");
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath(s.FigureId));
                GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(s.FigureId));
                int missingAfterSave = saved == null ? -1 : GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(saved);
                if (missingAfterSave != 0) throw new System.InvalidOperationException("BattleFigurePilotBuilder: " + s.FigureId + " saved with missingScripts=" + missingAfterSave);
                Debug.Log("[RIGGED] " + s.FigureId + " missingScripts=0");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static void ApplyBakedFigureMaterial(string figureId, GameObject instance)
        {
            string matPath = "Assets/Resources/Baked3D/Figures/Materials/" + figureId + "_mat0.mat";
            string texPath = "Assets/Resources/Baked3D/Figures/Textures/" + figureId + "_tex0.png";
            Material baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            string tposePath = SourceFolder + figureId + "_tpose_tex.png";
            Texture2D tpose = AssetDatabase.LoadAssetAtPath<Texture2D>(tposePath);
            Texture2D texture = tpose != null ? tpose : AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            Material selected = baked;
            if (tpose != null)
            {
                string persistentPath = "Assets/Resources/Baked3D/Figures/Materials/" + figureId + "_tpose.mat";
                selected = AssetDatabase.LoadAssetAtPath<Material>(persistentPath);
                if (selected == null)
                {
                    Shader shader = baked != null ? baked.shader : AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/Shaders/PilotBuilding.shader");
                    if (shader == null) throw new System.InvalidOperationException("BattleFigurePilotBuilder: no build-safe shader for " + figureId + " T-pose material");
                    selected = new Material(shader) { name = figureId + "_tpose" };
                    selected.mainTexture = tpose;
                    AssetDatabase.CreateAsset(selected, persistentPath);
                    AssetDatabase.SaveAssets();
                }
            }
            int renderers = 0;
            foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (selected != null) smr.sharedMaterial = selected;
                renderers++;
            }
            Debug.Log("[RIGGED] " + figureId + " material=" + (selected != null ? selected.name : "missing") + " texture=" + (tpose != null ? "tposeTex" : "baked") + " renderers=" + renderers);
        }

        private static AnimationClip ClipOf(string file, string role)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(SourcePath(file)))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__") && c.name == role) return c;
            throw new System.InvalidOperationException("BattleFigurePilotBuilder: " + file + " has no clip named " + role + " (the import postprocessor names clips by file name; is the file inside " + SourceFolder + "?)");
        }

        [MenuItem("Myriad of Dragons/Battle figure/Build pilot figures (barbarian, undead_pirate)")]
        public static void BuildFromMenu() { Build(); }

        /// <summary>CR-524: batch entry (<c>-executeMethod MyriadOfDragons.BattleFigureEditor.BattleFigurePilotBuilder.BuildBatch</c>, no -quit): imports, builds the controller and the prefabs, prints the import report, exits 0 / 1.</summary>
        public static void BuildBatch()
        {
            try { AssetDatabase.Refresh(); Build(); Report(); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError("[BattleFigure] pilot build failed: " + ex); EditorApplication.Exit(1); }
        }

        /// <summary>What the importer produced, as log lines: is each file Humanoid with a valid avatar, Optimize Game Objects, root motion, the clip lengths, the Contact event and its real time at the Attack state speed.</summary>
        public static void Report()
        {
            foreach (string file in SharedClipFiles)
            {
                string path = SourcePath(file);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) { Debug.Log("[BattleFigure][report] " + file + ": NO ModelImporter"); continue; }
                Avatar av = null; foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Avatar a) av = a;
                Debug.Log("[BattleFigure][report] " + file + ": animationType=" + imp.animationType + " avatarSetup=" + imp.avatarSetup + " optimizeGameObjects=" + imp.optimizeGameObjects + " avatar=" + (av == null ? "none" : "isValid=" + av.isValid + " isHuman=" + av.isHuman));
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(o is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
                    var evs = AnimationUtility.GetAnimationEvents(c);
                    string ev = evs.Length == 0 ? "none" : string.Join(",", System.Array.ConvertAll(evs, e => e.functionName + "@" + e.time.ToString("0.000") + "s"));
                    ModelImporterClipAnimation ca = System.Array.Find(imp.clipAnimations, x => x.name == c.name);
                    string flags = ca == null ? "(no clip settings)" : "loopTime=" + ca.loopTime + " lockRootRotation=" + ca.lockRootRotation + " lockRootHeightY=" + ca.lockRootHeightY + " lockRootPositionXZ=" + ca.lockRootPositionXZ;
                    string contact = "";
                    if (c.name == BattleFigureAnim.StateAttack && evs.Length > 0)
                    {
                        float speed = BattleMotion.Data.figure.attackSpeed;
                        contact = " contactEventClipTime=" + evs[0].time.ToString("0.000") + "s (this is in clip seconds as the importer reports it; at Attack state speed " + speed.ToString("0.00") + " that is " + (evs[0].time / Mathf.Max(0.01f, speed)).ToString("0.000") + " real s)";
                    }
                    Debug.Log("[BattleFigure][report]   clip " + c.name + " length=" + c.length.ToString("0.000") + "s frameRate=" + c.frameRate + " " + flags + " events=" + ev + contact);
                }
            }
            foreach (FigureSpec s in Figures)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(s.FigureId));
                if (prefab == null) { Debug.Log("[BattleFigure][report] prefab " + s.FigureId + ": none"); continue; }
                Animator a = prefab.GetComponentInChildren<Animator>(true);
                var smr = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                int tris = 0; foreach (var r in smr) if (r.sharedMesh != null) tris += r.sharedMesh.triangles.Length / 3;
                Debug.Log("[BattleFigure][report] prefab " + s.FigureId + ": animator=" + (a != null) + " avatarHuman=" + (a != null && a.avatar != null && a.avatar.isHuman) + " applyRootMotion=" + (a != null && a.applyRootMotion) + " controller=" + (a != null && a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "none") + " skinnedMeshes=" + smr.Length + " triangles=" + tris + " rightHand=" + (a != null && a.avatar != null && a.GetBoneTransform(HumanBodyBones.RightHand) != null));
            }
        }
    }
}
