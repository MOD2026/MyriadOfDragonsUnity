using System.IO;
using MyriadOfDragons.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.BattleFigureEditor
{
    /// <summary>
    /// CR-449 (plan: docs/SKELETAL_ANIMATION_PLAN_2026-10-24.md section 2): builds the ONE shared Animator Controller of the skeletal battle figures from four clips.
    /// States Idle (default, loops), Attack, Hit, Death; parameters triggers Attack / Hit / Die, float Speed (the battle speed, wired to every state's speed), bool Featured (BS-92: only the featured pair animates; the figure switches the whole Animator off for the rest, so no transition reads it).
    /// Transitions: Idle to Attack on Attack; Attack back to Idle at its end; Hit may NOT interrupt Attack (Attack to Hit waits until the clip is 90 percent played, the trigger stays set), Idle to Hit at once; Hit back to Idle at its end; Any State to Death on Die, the highest priority, no exit.
    /// The Attack clip gets an animation event "Contact" at the strike contact time (0.26 s by default: 0.14 anticipation + 0.12 strike, the same moment the code-driven lunge reaches the target).
    /// Run it from the menu (Myriad of Dragons > Battle figure > Build controller from selected clips) or call <see cref="Build"/>. Nothing here runs at play time.
    /// </summary>
    public static class BattleFigureControllerBuilder
    {
        public const float DefaultContactSeconds = 0.26f, TransitionSeconds = 0.05f, HitInterruptNormalized = 0.9f, EndExitNormalized = 1.0f;
        public const string DefaultOutputPath = "Assets/Resources/BattleFigures/BattleFigure.controller";

        /// <summary>Builds the controller asset at <paramref name="outputPath"/> (replacing one that is there) and returns it.</summary>
        public static AnimatorController Build(AnimationClip idle, AnimationClip attack, AnimationClip hit, AnimationClip death, string outputPath = DefaultOutputPath, float contactSeconds = DefaultContactSeconds)
        {
            if (idle == null || attack == null || hit == null || death == null) throw new System.ArgumentException("BattleFigureControllerBuilder: all four clips (Idle, Attack, Hit, Death) are needed");
            string dir = Path.GetDirectoryName(outputPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) CreateFolders(dir);
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(outputPath) != null) AssetDatabase.DeleteAsset(outputPath);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(outputPath);

            c.AddParameter(BattleFigureAnim.ParamAttack, AnimatorControllerParameterType.Trigger);
            c.AddParameter(BattleFigureAnim.ParamHit, AnimatorControllerParameterType.Trigger);
            c.AddParameter(BattleFigureAnim.ParamDie, AnimatorControllerParameterType.Trigger);
            c.AddParameter(new AnimatorControllerParameter { name = BattleFigureAnim.ParamSpeed, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            c.AddParameter(new AnimatorControllerParameter { name = BattleFigureAnim.ParamFeatured, type = AnimatorControllerParameterType.Bool, defaultBool = false });

            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState sIdle = AddState(sm, BattleFigureAnim.StateIdle, idle, new Vector3(250f, 0f, 0f));
            AnimatorState sAttack = AddState(sm, BattleFigureAnim.StateAttack, attack, new Vector3(520f, -90f, 0f));
            AnimatorState sHit = AddState(sm, BattleFigureAnim.StateHit, hit, new Vector3(520f, 90f, 0f));
            AnimatorState sDeath = AddState(sm, BattleFigureAnim.StateDeath, death, new Vector3(250f, 190f, 0f));
            sm.defaultState = sIdle;
            sAttack.speed = BattleMotion.Data.figure.attackSpeed;      // CR-450: the attack clip plays faster so its contact lands near 0.25 s
            sHit.speed = 1f; sIdle.speed = 1f;
            sDeath.speed = BattleMotion.Data.figure.deathSpeed;      // CR-450: death plays about 2.5x (a little over a second) before the dissolve

            Transition(sIdle, sAttack, BattleFigureAnim.ParamAttack, hasExit: false, exitNormalized: 0f);
            Transition(sAttack, sIdle, null, hasExit: true, exitNormalized: EndExitNormalized);
            Transition(sIdle, sHit, BattleFigureAnim.ParamHit, hasExit: false, exitNormalized: 0f);
            Transition(sAttack, sHit, BattleFigureAnim.ParamHit, hasExit: true, exitNormalized: HitInterruptNormalized);      // a Hit never cuts an Attack off
            Transition(sHit, sIdle, null, hasExit: true, exitNormalized: EndExitNormalized);
            AnimatorStateTransition die = sm.AddAnyStateTransition(sDeath);
            die.AddCondition(AnimatorConditionMode.If, 0f, BattleFigureAnim.ParamDie);
            die.hasExitTime = false; die.duration = TransitionSeconds; die.canTransitionToSelf = false;      // highest priority, never left (no transition out of Death)

            if (!IsImported(attack)) AddContactEvent(attack, contactSeconds * BattleMotion.Data.figure.attackSpeed);      // clip time = real contact time x the state speed      // a clip inside an FBX is read-only: the import postprocessor puts the event on the importer instead
            EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            return c;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 position)
        {
            AnimatorState s = sm.AddState(name, position);
            s.motion = clip; s.speedParameterActive = true; s.speedParameter = BattleFigureAnim.ParamSpeed;      // the battle speed drives the clips
            return s;
        }

        private static void Transition(AnimatorState from, AnimatorState to, string trigger, bool hasExit, float exitNormalized)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            if (trigger != null) t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            t.hasExitTime = hasExit; t.exitTime = exitNormalized; t.duration = TransitionSeconds; t.hasFixedDuration = true;
        }

        /// <summary>Adds (or moves) the "Contact" animation event on an EDITABLE clip asset. A clip inside an imported FBX is read-only: for those the postprocessor sets the event on the model importer instead.</summary>
        public static void AddContactEvent(AnimationClip clip, float contactSeconds)
        {
            var events = new System.Collections.Generic.List<AnimationEvent>(AnimationUtility.GetAnimationEvents(clip));
            events.RemoveAll(e => e.functionName == BattleFigureAnim.ContactEventName);
            events.Add(new AnimationEvent { functionName = BattleFigureAnim.ContactEventName, time = Mathf.Min(contactSeconds, Mathf.Max(0.01f, clip.length)) });
            AnimationUtility.SetAnimationEvents(clip, events.ToArray());
            EditorUtility.SetDirty(clip);
        }

        private static bool IsImported(AnimationClip clip)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            return !string.IsNullOrEmpty(path) && (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || (clip.hideFlags & HideFlags.NotEditable) != 0);
        }

        private static void CreateFolders(string dir)
        {
            string[] parts = dir.Split('/'); string cur = parts[0];
            for (int i = 1; i < parts.Length; i++) { string next = cur + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]); cur = next; }
        }

        /// <summary>Menu: select the four clips (or the four FBX files that hold them) in the Project window, named Idle / Attack / Hit / Death, and build the controller.</summary>
        [MenuItem("Myriad of Dragons/Battle figure/Build controller from selected clips")]
        public static void BuildFromSelection()
        {
            AnimationClip idle = null, attack = null, hit = null, death = null;
            foreach (Object o in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(o);
                foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(sub is AnimationClip clip) || clip.name.StartsWith("__preview__")) continue;
                    string role = BattleFigureAnim.RoleOf(clip.name) ?? BattleFigureAnim.RoleOf(path);
                    if (role == BattleFigureAnim.StateIdle) idle = clip; else if (role == BattleFigureAnim.StateAttack) attack = clip; else if (role == BattleFigureAnim.StateHit) hit = clip; else if (role == BattleFigureAnim.StateDeath) death = clip;
                }
            }
            if (idle == null || attack == null || hit == null || death == null) { EditorUtility.DisplayDialog("Battle figure controller", "Select the four clips (or the four FBX files) named Idle, Attack, Hit and Death.", "OK"); return; }
            AnimatorController c = Build(idle, attack, hit, death);
            Selection.activeObject = c;
            Debug.Log("[BattleFigure] controller built at " + DefaultOutputPath);
        }
    }
}
