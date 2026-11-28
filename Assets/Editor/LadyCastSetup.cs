using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>FR-414: idempotently imports the Lady cast clip and wires it into the shipped Lady controller.</summary>
    public static class LadyCastSetup
    {
        private const string SourcePath = "Assets/BattleFigureSource/Lady_cast.fbx";
        private const string ControllerPath = "Assets/Resources/Baked3D/Avatar/Lady.controller";

        public static void Run()
        {
            try
            {
                AssetDatabase.ImportAsset(SourcePath, ImportAssetOptions.ForceUpdate);
                ModelImporter importer = AssetImporter.GetAtPath(SourcePath) as ModelImporter;
                if (importer == null) throw new InvalidOperationException("LadyCastSetup: missing ModelImporter for " + SourcePath);
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importAnimation = true;
                importer.animationType = ModelImporterAnimationType.Human;
                importer.optimizeGameObjects = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();

                AnimationClip clip = null;
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(SourcePath))
                    if (asset is AnimationClip candidate && !candidate.name.StartsWith("__preview__", StringComparison.Ordinal)) { clip = candidate; break; }
                if (clip == null) throw new InvalidOperationException("LadyCastSetup: no animation clip imported from " + SourcePath);

                AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (controller == null) throw new InvalidOperationException("LadyCastSetup: missing " + ControllerPath);
                if (Array.Find(controller.parameters, p => p.name == "CastTrigger") == null)
                    controller.AddParameter("CastTrigger", AnimatorControllerParameterType.Trigger);

                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState idle = FindState(machine, "Idle");
                AnimatorState cast = FindState(machine, "Cast") ?? machine.AddState("Cast", new Vector3(780f, 0f, 0f));
                cast.motion = clip;
                if (idle == null) throw new InvalidOperationException("LadyCastSetup: Lady.controller has no Idle state");
                EnsureIdleToCast(idle, cast);
                EnsureCastToIdle(cast, idle);
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();

                string[] states = Array.ConvertAll(machine.states, s => s.state.name);
                Debug.Log("[LADYCAST] states=" + string.Join(",", states) + " clip=" + clip.name + " len=" + clip.length.ToString("0.###") + "s");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[LADYCAST] setup failed: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static AnimatorState FindState(AnimatorStateMachine machine, string name)
        {
            foreach (ChildAnimatorState child in machine.states) if (child.state != null && child.state.name == name) return child.state;
            return null;
        }

        private static void EnsureIdleToCast(AnimatorState idle, AnimatorState cast)
        {
            foreach (AnimatorStateTransition t in idle.transitions)
                if (t.destinationState == cast && HasIfCondition(t, "CastTrigger")) return;
            AnimatorStateTransition transition = idle.AddTransition(cast);
            transition.hasExitTime = false; transition.duration = 0.15f; transition.AddCondition(AnimatorConditionMode.If, 0f, "CastTrigger");
        }

        private static void EnsureCastToIdle(AnimatorState cast, AnimatorState idle)
        {
            foreach (AnimatorStateTransition t in cast.transitions)
                if (t.destinationState == idle && t.hasExitTime && Mathf.Approximately(t.exitTime, 0.95f)) return;
            AnimatorStateTransition transition = cast.AddTransition(idle);
            transition.hasExitTime = true; transition.exitTime = 0.95f; transition.duration = 0.2f;
        }

        private static bool HasIfCondition(AnimatorStateTransition transition, string parameter)
        {
            foreach (AnimatorCondition condition in transition.conditions)
                if (condition.mode == AnimatorConditionMode.If && condition.parameter == parameter) return true;
            return false;
        }
    }
}
