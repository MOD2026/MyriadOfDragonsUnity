using System.IO;
using MyriadOfDragons.BattleFigureEditor;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-449 (docs/SKELETAL_ANIMATION_PLAN_2026-10-24.md): the pure mapping from combat events to Animator triggers, the import rules, and the controller the editor script builds (states, parameters, transitions, the Contact event). Written without a Unity run (no Library in
    /// the cr-440 worktree): compile and results are NOT verified here; FR/CU run this class when it is ported.</summary>
    public class BattleFigureAnimTests
    {
        private const string TempDir = "Assets/Tests/Editor/_TmpBattleFigure";

        [TearDown]
        public void TearDown() { if (AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.DeleteAsset(TempDir); }

        // ------------------------------------------------------------------ pure mapping
        [Test]
        public void TheCombatEvents_MapToTheirTriggers()
        {
            Assert.AreEqual("Attack", BattleFigureAnim.TriggerFor(BattleFigureEvent.Attack));
            Assert.AreEqual("Hit", BattleFigureAnim.TriggerFor(BattleFigureEvent.Hit));
            Assert.AreEqual("Die", BattleFigureAnim.TriggerFor(BattleFigureEvent.Die));
        }

        [Test]
        public void OnlyTheFeaturedPair_RunsAnAnimator_AndReducedMotionTurnsItOff()
        {
            Assert.IsTrue(BattleFigureAnim.AnimatorShouldRun(true, false));
            Assert.IsFalse(BattleFigureAnim.AnimatorShouldRun(false, false), "BS-92: everyone else holds a static pose");
            Assert.IsFalse(BattleFigureAnim.AnimatorShouldRun(true, true), "Reduced Motion: no animation");
        }

        [Test]
        public void TheAnimatorSpeed_FollowsTheBattleSpeed_WithinAFloor()
        {
            Assert.AreEqual(1f, BattleFigureAnim.AnimatorSpeed(1f)); Assert.AreEqual(2f, BattleFigureAnim.AnimatorSpeed(2f));
            Assert.AreEqual(0.25f, BattleFigureAnim.AnimatorSpeed(0f)); Assert.AreEqual(4f, BattleFigureAnim.AnimatorSpeed(99f));
        }

        [Test]
        public void TheImportRules_OnlyTouchTheNamedFolder_AndRecogniseTheFourRoles()
        {
            Assert.IsTrue(BattleFigureAnim.IsFigureSourcePath("Assets/BattleFigureSource/undead_pirate.fbx"));
            Assert.IsTrue(BattleFigureAnim.IsFigureSourcePath("Assets\\BattleFigureSource\\Idle.FBX"));
            Assert.IsFalse(BattleFigureAnim.IsFigureSourcePath("Assets/Resources/Pilot3D/Castle.fbx"), "other folders are never touched");
            Assert.IsFalse(BattleFigureAnim.IsFigureSourcePath("Assets/BattleFigureSource/readme.txt"));
            Assert.IsFalse(BattleFigureAnim.IsFigureSourcePath(null));
            Assert.AreEqual("Idle", BattleFigureAnim.RoleOf("Assets/BattleFigureSource/Idle.fbx"));
            Assert.AreEqual("Attack", BattleFigureAnim.RoleOf("undead_pirate_Attack.fbx"));
            Assert.AreEqual("Hit", BattleFigureAnim.RoleOf("Hit_Reaction.fbx"));
            Assert.AreEqual("Death", BattleFigureAnim.RoleOf("Death.fbx"));
            Assert.IsNull(BattleFigureAnim.RoleOf("undead_pirate.fbx"), "the skinned model itself has no role");
            Assert.IsTrue(BattleFigureAnim.LoopsFor("Idle")); Assert.IsFalse(BattleFigureAnim.LoopsFor("Attack")); Assert.IsFalse(BattleFigureAnim.LoopsFor("Death"));
            Assert.AreEqual(0.26f / 1.3f, BattleFigureAnim.ContactNormalized(0.26f, 1.3f), 0.0001f);
            Assert.AreEqual(1f, BattleFigureAnim.ContactNormalized(5f, 1f)); Assert.AreEqual(0f, BattleFigureAnim.ContactNormalized(0.2f, 0f));
        }

        [Test]
        public void TheContactEvent_IsForwardedByTheRelay()
        {
            var g = new GameObject("relay"); var r = g.AddComponent<BattleFigureEvents>(); int seen = 0; r.Contacted += () => seen++;
            try { r.Contact(); r.Contact(); Assert.AreEqual(2, seen); Assert.AreEqual(2, r.ContactCount); } finally { Object.DestroyImmediate(g); }
        }

        [Test]
        public void ABattleFigureCallSite_IsANoOp_ForAUnitWithNoLiveFigure()
        {
            var tile = new GameObject("tile", typeof(RectTransform)).GetComponent<RectTransform>();
            try { Assert.DoesNotThrow(() => { BattleFigure3D.OnAttack(tile); BattleFigure3D.OnHit(tile); BattleFigure3D.OnDie(tile); BattleFigure3D.OnAttack(null); }); }
            finally { Object.DestroyImmediate(tile.gameObject); }
        }

        // ------------------------------------------------------------------ the controller the editor script builds
        private static AnimationClip MakeClip(string name, float seconds)
        {
            var clip = new AnimationClip { name = name };
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, seconds, 1f));
            AssetDatabase.CreateAsset(clip, TempDir + "/" + name + ".anim");
            return clip;
        }

        private AnimatorController BuildTemp()
        {
            if (!AssetDatabase.IsValidFolder(TempDir)) AssetDatabase.CreateFolder("Assets/Tests/Editor", "_TmpBattleFigure");
            AnimationClip idle = MakeClip("Idle", 2f), attack = MakeClip("Attack", 1.3f), hit = MakeClip("Hit", 0.6f), death = MakeClip("Death", 1.4f);
            return BattleFigureControllerBuilder.Build(idle, attack, hit, death, TempDir + "/Test.controller");
        }

        [Test]
        public void TheController_HasTheFourStates_TheFiveParameters_AndIdleAsDefault()
        {
            AnimatorController c = BuildTemp();
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            foreach (string name in BattleFigureAnim.StateNames) Assert.IsTrue(System.Array.Exists(sm.states, s => s.state.name == name), "state " + name);
            Assert.AreEqual("Idle", sm.defaultState.name);
            AnimatorControllerParameter[] ps = c.parameters;
            AnimatorControllerParameter P(string n) => System.Array.Find(ps, x => x.name == n);
            Assert.AreEqual(AnimatorControllerParameterType.Trigger, P("Attack").type); Assert.AreEqual(AnimatorControllerParameterType.Trigger, P("Hit").type); Assert.AreEqual(AnimatorControllerParameterType.Trigger, P("Die").type);
            Assert.AreEqual(AnimatorControllerParameterType.Float, P("Speed").type); Assert.AreEqual(1f, P("Speed").defaultFloat);
            Assert.AreEqual(AnimatorControllerParameterType.Bool, P("Featured").type);
            foreach (ChildAnimatorState s in sm.states) { Assert.IsTrue(s.state.speedParameterActive, s.state.name + " follows the battle speed"); Assert.AreEqual("Speed", s.state.speedParameter); }
        }

        [Test]
        public void TheController_HasTheTransitionsOfThePlan()
        {
            AnimatorController c = BuildTemp();
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            AnimatorState State(string n) => System.Array.Find(sm.states, s => s.state.name == n).state;
            AnimatorStateTransition To(AnimatorState from, string to) => System.Array.Find(from.transitions, t => t.destinationState != null && t.destinationState.name == to);

            AnimatorStateTransition ia = To(State("Idle"), "Attack");
            Assert.IsNotNull(ia); Assert.IsFalse(ia.hasExitTime); Assert.AreEqual("Attack", ia.conditions[0].parameter);
            AnimatorStateTransition ai = To(State("Attack"), "Idle");
            Assert.IsNotNull(ai); Assert.IsTrue(ai.hasExitTime); Assert.AreEqual(0, ai.conditions.Length, "Attack returns to Idle when it ends");
            AnimatorStateTransition ah = To(State("Attack"), "Hit");
            Assert.IsNotNull(ah); Assert.IsTrue(ah.hasExitTime); Assert.AreEqual(0.9f, ah.exitTime, 0.0001f, "a Hit never cuts an Attack off before 90 percent");
            Assert.AreEqual("Hit", ah.conditions[0].parameter);
            AnimatorStateTransition ih = To(State("Idle"), "Hit");
            Assert.IsNotNull(ih); Assert.IsFalse(ih.hasExitTime);
            AnimatorStateTransition hi = To(State("Hit"), "Idle");
            Assert.IsNotNull(hi); Assert.IsTrue(hi.hasExitTime);
            AnimatorStateTransition die = System.Array.Find(sm.anyStateTransitions, t => t.destinationState != null && t.destinationState.name == "Death");
            Assert.IsNotNull(die, "Any State goes to Death"); Assert.AreEqual("Die", die.conditions[0].parameter); Assert.IsFalse(die.hasExitTime); Assert.IsFalse(die.canTransitionToSelf);
            Assert.AreEqual(0, State("Death").transitions.Length, "Death has no way out");
        }

        [Test]
        public void TheAttackClip_CarriesTheContactEvent_AtTheStrikeTime()
        {
            AnimatorController c = BuildTemp();
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            var attackClip = (AnimationClip)System.Array.Find(sm.states, s => s.state.name == "Attack").state.motion;
            AnimationEvent[] events = AnimationUtility.GetAnimationEvents(attackClip);
            Assert.AreEqual(1, events.Length);
            Assert.AreEqual("Contact", events[0].functionName);
            float speed = BattleMotion.Data.figure.attackSpeed;
            float real = events[0].time / speed;      // the event is in clip time; the state plays the clip at attackSpeed
            Assert.GreaterOrEqual(real, 0.20f); Assert.LessOrEqual(real, 0.32f, "the contact lands near the strike time of the lunge (0.26 s), at the configured speed");
        }

        [Test]
        public void TheControllerStates_CarryTheSpeedsOfTheDataFile()
        {
            AnimatorController c = BuildTemp();
            AnimatorState State(string n) => System.Array.Find(c.layers[0].stateMachine.states, s => s.state.name == n).state;
            BattleMotionData.Figure f = BattleMotion.Data.figure;
            Assert.AreEqual(f.attackSpeed, State("Attack").speed, 0.0001f);
            Assert.AreEqual(f.deathSpeed, State("Death").speed, 0.0001f);
            Assert.AreEqual(1f, State("Idle").speed, 0.0001f); Assert.AreEqual(1f, State("Hit").speed, 0.0001f);
            Assert.Greater(f.attackSpeed, 1f); Assert.Greater(f.deathSpeed, 1f);
        }

        // ------------------------------------------------------------------ CR-450: the Mixamo timing (attack 2.40 s with the contact at 0.93 s, death 2.57 s, 30 fps)
        [Test]
        public void TheTrimmedAttack_PutsTheContactNearTheStrikeTime_AtTheConfiguredSpeed()
        {
            BattleMotionData.Figure f = new BattleMotionData().figure;
            int first = BattleFigureAnim.FrameAt(f.attackRangeStart, f.fps), last = BattleFigureAnim.FrameAt(f.attackRangeEnd, f.fps);
            Assert.AreEqual(17, first, "0.55 s at 30 fps is frame 17 (rounded half up)");
            Assert.Less(first / f.fps, f.attackContactSource, "the trim starts before the contact");
            Assert.Greater(last / f.fps, f.attackContactSource, "and ends after it");
            float length = (last - first) / f.fps;
            Assert.Less(length, 2.40f, "the clip is shorter than the source"); Assert.GreaterOrEqual(length, 0.9f);
            float real = BattleFigureAnim.ContactRealSeconds(f.attackContactSource, first, last, f.fps, f.attackSpeed);
            Assert.GreaterOrEqual(real, 0.20f); Assert.LessOrEqual(real, 0.32f, "contact within 0.20 to 0.32 s of the start, at attackSpeed");
            float n = BattleFigureAnim.TrimmedContactNormalized(f.attackContactSource, first, last, f.fps);
            Assert.Greater(n, 0f); Assert.Less(n, 1f, "the event is inside the trimmed clip");
        }

        [Test]
        public void TheContactEventRatio_ComesFromTheTrimmedClip_NotFromTheFullLength()
        {
            BattleMotionData.Figure f = new BattleMotionData().figure;
            int first = 17, last = 47;
            float trimmed = BattleFigureAnim.TrimmedContactNormalized(f.attackContactSource, first, last, f.fps);
            float oldWay = BattleFigureAnim.ContactNormalized(0.26f, 2.40f);
            Assert.Greater(Mathf.Abs(oldWay - trimmed), 0.01f, "the old 0.26 s over the full length would put the event at the wrong frame");
            Assert.AreEqual((f.attackContactSource - first / f.fps) / ((last - first) / f.fps), trimmed, 0.0001f);
            // relationship: a faster state brings the contact earlier, a slower one later
            Assert.Less(BattleFigureAnim.ContactRealSeconds(f.attackContactSource, first, last, f.fps, 2f), BattleFigureAnim.ContactRealSeconds(f.attackContactSource, first, last, f.fps, 1f));
        }

        [Test]
        public void TheDeath_PlaysFasterThanTheSource_ButStillTakesAboutASecond()
        {
            BattleMotionData.Figure f = new BattleMotionData().figure;
            float played = BattleFigureAnim.PlayedSeconds(f.deathSource, f.deathSpeed);
            Assert.Less(played, f.deathSource); Assert.GreaterOrEqual(played, 0.8f); Assert.LessOrEqual(played, 1.3f, "about 1 s before the dissolve");
        }

        [Test]
        public void TheFigureTimings_InTheDataFile_MatchTheMeasuredMixamoNumbers()
        {
            BattleMotionData.Figure f = BattleMotionData.Parse(Resources.Load<TextAsset>(BattleMotion.DataResource).text).figure;
            Assert.AreEqual(30f, f.fps); Assert.AreEqual(0.55f, f.attackRangeStart, 0.0001f); Assert.AreEqual(1.55f, f.attackRangeEnd, 0.0001f);
            Assert.AreEqual(0.93f, f.attackContactSource, 0.0001f); Assert.AreEqual(1.5f, f.attackSpeed, 0.0001f); Assert.AreEqual(2.5f, f.deathSpeed, 0.0001f);
        }

        [Test]
        public void TheBuilder_RefusesMissingClips()
        {
            Assert.Throws<System.ArgumentException>(() => BattleFigureControllerBuilder.Build(null, null, null, null, TempDir + "/x.controller"));
        }
    }
}
