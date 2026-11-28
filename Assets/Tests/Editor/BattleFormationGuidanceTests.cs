using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2271, AD-64 d): on the phone the formation guidance is ONE dynamic line at the caption rect, by state: no card selected "Tap a card, then a lane."; a card selected "Choose a lane for this card."; the formation complete "Formation ready. Battle starting.";
    /// a refused placement "Choose a valid lane." (about two seconds). The short hint element is hidden there; the guided tutorial's own caption has priority; Windows keeps its two elements.
    /// </summary>
    public sealed class BattleFormationGuidanceTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadFormationGuidance_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("FormationGuidanceBoot"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            GameObject canvasGo = GameObject.Find("Canvas");
            canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Relayout();
            b.StartApprovedTutorialBattle(); b.SkipAllCinematicsForTests();
            Relayout();
            return b;
        }

        private static void Relayout()
        {
            GameObject canvasGo = GameObject.Find("Canvas");
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private static void StartCombat(GameBootstrap b)
        {
            BattleController c = b.Battle;
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "warrior")); b.LanePressedForTests(Lane.Front);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "novice_knight")); b.LanePressedForTests(Lane.Middle);
            b.HandCardPressedForTests(c.PlayerState.Hand.First(x => x.Id == "goblin_caster")); b.LanePressedForTests(Lane.Back);
            b.StartBattleForTests();
            Relayout();
        }

        /// <summary>Canvas pixels, top-left origin, y down (the pattern of BattleReferenceLayoutTests).</summary>
        private static Rect Px(RectTransform r)
        {
            var canvas = (RectTransform)GameObject.Find("Canvas").transform;
            var c = new Vector3[4]; r.GetWorldCorners(c);
            Vector2[] p = c.Select(v => (Vector2)canvas.InverseTransformPoint(v)).ToArray();
            Rect cr = canvas.rect;
            return Rect.MinMaxRect(p.Min(v => v.x) - cr.xMin, cr.yMax - p.Max(v => v.y), p.Max(v => v.x) - cr.xMin, cr.yMax - p.Min(v => v.y));
        }


        /// <summary>The touch rect of a phone button: its drawn rect widened by the raycast padding of its target graphic (the art is smaller than the 126 px hit cell, AD-60).</summary>
        private static Rect HitRect(Button hitButton)
        {
            Rect drawn = Px((RectTransform)hitButton.transform); Vector4 pad = hitButton.targetGraphic != null ? hitButton.targetGraphic.raycastPadding : Vector4.zero;
            return Rect.MinMaxRect(drawn.xMin + pad.x, drawn.yMin + pad.y, drawn.xMax - pad.z, drawn.yMax - pad.w);
        }
        private static RectTransform Of(Button b) => (RectTransform)b.transform;
        private static RectTransform Energy() => GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).First(t => t.name == "EnergyHold") as RectTransform;
        private static void Near(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.xMin, actual.xMin, Tol, what + " x"); Assert.AreEqual(expected.yMin, actual.yMin, Tol, what + " y");
            Assert.AreEqual(expected.width, actual.width, Tol, what + " width"); Assert.AreEqual(expected.height, actual.height, Tol, what + " height");
        }

        [Test]
        public void EachState_ReturnsItsKeyAndItsEnglishText()
        {
            BattleFormationGuidanceTestsHelper.Expect(GameBootstrap.FormationGuidanceText(false, false, false), "tutorial.formation_hint", "Tap a card, then a lane.");
            BattleFormationGuidanceTestsHelper.Expect(GameBootstrap.FormationGuidanceText(false, true, false), "battle.ui.guide_choose_lane", "Choose a lane for this card.");
            BattleFormationGuidanceTestsHelper.Expect(GameBootstrap.FormationGuidanceText(true, false, false), "gamebootstrap.formation_ready_battle_starting", "Formation ready. Battle starting.");
            BattleFormationGuidanceTestsHelper.Expect(GameBootstrap.FormationGuidanceText(false, false, true), "battle.ui.guide_invalid_lane", "Choose a valid lane.");
        }

        [Test]
        public void TheOrderOfTheRules_IsInvalidThenReadyThenSelectedThenThePlainHint()
        {
            Assert.AreEqual("battle.ui.guide_invalid_lane", GameBootstrap.FormationGuidanceText(true, true, true).Key, "a refused placement outranks everything");
            Assert.AreEqual("gamebootstrap.formation_ready_battle_starting", GameBootstrap.FormationGuidanceText(true, true, false).Key, "a complete formation outranks a selection");
            Assert.AreEqual("battle.ui.guide_choose_lane", GameBootstrap.FormationGuidanceText(false, true, false).Key);
        }

        [Test]
        public void OnThePhone_DuringTheGuidedTutorial_TheTutorialCaptionKeepsThePriority_AndOnlyOneElementIsActive()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap tutorialBoot = Spawn();
            Assert.IsTrue(tutorialBoot.PhoneLayoutActiveForTests);
            Assert.IsFalse(tutorialBoot.PhoneGuidanceLineOwnsTheCaptionForTests, "a guided step: the tutorial text owns the caption");
            Assert.IsFalse(tutorialBoot.FormationHintActiveForTests, "the short hint is not shown during a guided step");
            StringAssert.StartsWith("Cards cost Resource to play.", tutorialBoot.TutorialGuidanceCaptionTextForTests, "the guided step text, not the merged line");
        }

        [Test]
        public void OnThePhone_ANormalFormation_HasOneLine_ThatFollowsTheState()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap normalBoot = Spawn(); normalBoot.StartNormalMatchForTests(); Relayout();
            Assume.That(!normalBoot.NormalMatchStartBlockedForTests, "a normal match started without a start error");
            normalBoot.RefreshAllForTests(); Relayout();
            Assert.IsTrue(normalBoot.PhoneGuidanceLineOwnsTheCaptionForTests);
            Assert.IsFalse(normalBoot.FormationHintActiveForTests, "the short hint element is hidden on the phone: only ONE caption element");
            Assert.AreEqual("Tap a card, then a lane.", normalBoot.TutorialGuidanceCaptionTextForTests);
            Near(BattleHudPlacing.PhoneCaptionRect, Px(normalBoot.GuidanceCaptionHostForTests), "caption rect");
            normalBoot.HandCardPressedForTests(normalBoot.Battle.PlayerState.Hand[0]); normalBoot.RefreshAllForTests();
            Assert.AreEqual("Choose a lane for this card.", normalBoot.TutorialGuidanceCaptionTextForTests, "a card is selected");
            normalBoot.NotePhoneInvalidPlacementForTests(); normalBoot.RefreshAllForTests();
            Assert.AreEqual("Choose a valid lane.", normalBoot.TutorialGuidanceCaptionTextForTests, "a refused placement");
        }

        [Test]
        public void WithoutAPhoneLayout_TheTwoTodayElementsStay()
        {
            GameBootstrap windowsBoot = Spawn(); windowsBoot.StartNormalMatchForTests(); Relayout();
            Assume.That(!windowsBoot.NormalMatchStartBlockedForTests, "a normal match started without a start error");
            windowsBoot.RefreshAllForTests();
            Assert.IsFalse(windowsBoot.PhoneLayoutActiveForTests); Assert.IsFalse(windowsBoot.PhoneGuidanceLineOwnsTheCaptionForTests);
            Assert.IsTrue(windowsBoot.FormationHintActiveForTests, "the short hint element is still shown on Windows");
            Assert.AreNotEqual("Choose a lane for this card.", windowsBoot.TutorialGuidanceCaptionTextForTests);
        }

        private static string GuidanceState(GameBootstrap boot)      // P2502 diagnostics: what each of the three guidance elements is doing
        {
            RectTransform ov = boot.CampaignGuidanceOverlayRectForTests;
            return "host=" + (boot.GuidanceCaptionHostForTests != null ? boot.GuidanceCaptionHostForTests.gameObject.activeSelf.ToString() : "null") + " text=" + (boot.GuidanceCaptionTextForTests != null ? boot.GuidanceCaptionTextForTests.gameObject.activeSelf + "/'" + boot.GuidanceCaptionTextForTests.text + "'" : "null")
                + " hint=" + boot.FormationHintActiveForTests + " overlay=" + boot.CampaignGuidanceOverlayActiveForTests + (ov != null ? " overlayAnchors=" + ov.anchorMin + ".." + ov.anchorMax + " parent=" + ov.parent.name + " canvas=" + ((RectTransform)GameObject.Find("Canvas").transform).rect : "") + " phase=" + boot.Battle.Phase;
        }

        private static int ActiveGuidanceLines(GameBootstrap boot)
        {
            int lines = 0;
            if (boot.GuidanceCaptionHostForTests != null && boot.GuidanceCaptionHostForTests.gameObject.activeSelf && boot.GuidanceCaptionTextForTests.gameObject.activeSelf && !string.IsNullOrEmpty(boot.GuidanceCaptionTextForTests.text)) lines++;
            if (boot.FormationHintActiveForTests) lines++;
            if (boot.CampaignGuidanceOverlayActiveForTests) lines++;
            return lines;
        }

        private static GameBootstrap StartCampaignFormation(GameBootstrap boot)
        {
            CampaignStageData stage = CampaignMapPresenter.GetStageForTests("1-1");
            boot.SetPendingCampaignStageForNextMatch(stage); boot.StartNormalMatchForTests();
            return boot;
        }

        [Test]
        public void OnThePhone_ACampaignFormation_HasExactlyOneGuidanceLine()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap campaignBoot = StartCampaignFormation(Spawn()); Relayout();
            Assume.That(!campaignBoot.NormalMatchStartBlockedForTests && campaignBoot.CampaignGuidanceActive, "a campaign stage match with live guidance started");
            campaignBoot.RefreshAllForTests(); Relayout();
            Assert.IsTrue(campaignBoot.PhoneGuidanceLineOwnsTheCaptionForTests);
            Assert.IsFalse(campaignBoot.CampaignGuidanceOverlayActiveForTests, "the campaign guidance panel is not a second line on the phone formation");
            Assert.AreEqual(1, ActiveGuidanceLines(campaignBoot), "one line: the merged formation guidance | " + GuidanceState(campaignBoot));
            campaignBoot.HandCardPressedForTests(campaignBoot.Battle.PlayerState.Hand[0]); campaignBoot.NotePhoneInvalidPlacementForTests(); campaignBoot.RefreshAllForTests();
            Assert.AreEqual(1, ActiveGuidanceLines(campaignBoot), "still one line after a refused placement | " + GuidanceState(campaignBoot));
            Assert.AreEqual("Choose a valid lane.", campaignBoot.TutorialGuidanceCaptionTextForTests);
        }

        [Test]
        public void WithoutAPhoneLayout_TheCampaignGuidancePanelIsUnchanged()
        {
            GameBootstrap windowsCampaignBoot = StartCampaignFormation(Spawn()); Relayout();
            Assume.That(!windowsCampaignBoot.NormalMatchStartBlockedForTests && windowsCampaignBoot.CampaignGuidanceActive, "a campaign stage match with live guidance started");
            windowsCampaignBoot.RefreshAllForTests();
            Assert.IsFalse(windowsCampaignBoot.PhoneGuidanceLineOwnsTheCaptionForTests);
            // P2502: P2338 (B5, d895075e9) moved the Windows guidance band to sit directly above the ready bar (ReadyBarRect.y - 36, 32 high); 874 was the earlier place over the hand row
            Near(new Rect(BattleHudPlacing.ReadyBarRect.x, BattleHudPlacing.ReadyBarRect.y - 36f, BattleHudPlacing.ReadyBarRect.width, 32f), Px(windowsCampaignBoot.CampaignGuidanceOverlayRectForTests), "the campaign guidance panel keeps its rect on Windows | " + GuidanceState(windowsCampaignBoot));
        }

        private static GameBootstrap StartCampaignCombat(GameBootstrap boot)
        {
            StartCampaignFormation(boot);
            boot.AutoFormationButtonForTests.onClick.Invoke();
            boot.StartBattleForTests();
            return boot;
        }

        private static GameBootstrap ArmASpell(GameBootstrap boot)
        {
            boot.Battle.SetEnergyForTests(100);
            boot.SpellTappedForTests(0);
            boot.RefreshAllForTests();
            return boot;
        }

        [Test]
        public void OnThePhone_ACampaignCombatWithAnArmedSpell_HasExactlyOneLine_TheAimPrompt_AtTheCaptionRect_AndNoneAfterTheLane()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap aimBoot = StartCampaignCombat(Spawn()); Relayout();
            Assume.That(aimBoot.Battle != null && aimBoot.Battle.Phase == BattlePhase.Combat && aimBoot.CampaignGuidanceActive && aimBoot.Battle.Spellbook.Count > 0, "a campaign combat with a spell started");
            ArmASpell(aimBoot); Relayout();
            Assume.That(aimBoot.CampaignGuidanceSpellTargetingArmed && aimBoot.PhoneSpellAimTextForTests != null, "the spell is armed and the guidance names a lane");
            Assert.IsTrue(aimBoot.PhoneCombatLineOwnsTheCaptionForTests);
            Assert.IsFalse(aimBoot.CampaignGuidanceOverlayActiveForTests, "the campaign panel is not shown in combat on the phone");
            Assert.AreEqual(1, ActiveGuidanceLines(aimBoot), "exactly one guidance line | " + GuidanceState(aimBoot));
            StringAssert.StartsWith("tap the highlighted", aimBoot.TutorialGuidanceCaptionTextForTests); StringAssert.EndsWith("lane to aim the spell.", aimBoot.TutorialGuidanceCaptionTextForTests);
            Near(BattleHudPlacing.PhoneCaptionRect, Px(aimBoot.GuidanceCaptionHostForTests), "the aim prompt stands at the caption rect");
            aimBoot.SpellTargetLanePressedForTests(Lane.Middle); aimBoot.RefreshAllForTests();
            Assert.AreEqual(0, ActiveGuidanceLines(aimBoot), "no guidance line after the lane was chosen");
        }

        [Test]
        public void OnThePhone_ACampaignCombatWithNoArmedSpell_HasNoGuidanceLine()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap quietBoot = StartCampaignCombat(Spawn()); Relayout();
            Assume.That(quietBoot.Battle != null && quietBoot.Battle.Phase == BattlePhase.Combat && quietBoot.CampaignGuidanceActive, "a campaign combat started");
            quietBoot.RefreshAllForTests();
            Assert.AreEqual(0, ActiveGuidanceLines(quietBoot));
        }

        [Test]
        public void OnThePhone_AResolvedCampaignBattle_ShowsNoRewardReadyLine()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap resolvedBoot = StartCampaignCombat(Spawn()); Relayout();
            Assume.That(resolvedBoot.Battle != null && resolvedBoot.Battle.Phase == BattlePhase.Combat && resolvedBoot.CampaignGuidanceActive, "a campaign combat started");
            resolvedBoot.Battle.EnemyState.AvatarHealth = 0; resolvedBoot.Battle.AdvanceCombatTick(); resolvedBoot.RefreshAllForTests();
            Assume.That(resolvedBoot.Battle.Phase == BattlePhase.Resolved, "the match resolved");
            Assert.IsFalse(resolvedBoot.CampaignGuidanceOverlayActiveForTests, "the reward-ready panel is not shown on the phone");
            StringAssert.DoesNotContain("reward ready", resolvedBoot.TutorialGuidanceCaptionTextForTests ?? string.Empty);
        }

        [Test]
        public void OnThePhone_TheCampaignGuidancePanelHasNoPlate_OnWindowsItKeepsItsRectAndItsPlate()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap phonePlateBoot = StartCampaignFormation(Spawn()); Relayout();
            Assume.That(phonePlateBoot.CampaignGuidanceActive, "a campaign stage match with live guidance started");
            phonePlateBoot.RefreshAllForTests();
            Transform phonePlate = phonePlateBoot.CampaignGuidanceOverlayRectForTests.Find("GuidancePlate");
            Assert.IsNotNull(phonePlate, "the plate exists in the build"); Assert.IsFalse(phonePlate.gameObject.activeSelf, "and is not shown on the phone: text only");
        }

        [Test]
        public void WithoutAPhoneLayout_TheCampaignGuidancePanelKeepsItsRectAndItsPlate()
        {
            GameBootstrap windowsPlateBoot = StartCampaignFormation(Spawn()); Relayout();
            Assume.That(windowsPlateBoot.CampaignGuidanceActive, "a campaign stage match with live guidance started");
            windowsPlateBoot.RefreshAllForTests();
            Near(new Rect(BattleHudPlacing.ReadyBarRect.x, BattleHudPlacing.ReadyBarRect.y - 36f, BattleHudPlacing.ReadyBarRect.width, 32f), Px(windowsPlateBoot.CampaignGuidanceOverlayRectForTests), "the panel rect on Windows | " + GuidanceState(windowsPlateBoot));
            Transform windowsPlate = windowsPlateBoot.CampaignGuidanceOverlayRectForTests.Find("GuidancePlate");
            Assert.IsNotNull(windowsPlate, "the plate exists on Windows too");
            Assert.AreEqual(windowsPlateBoot.CampaignGuidanceOverlayActiveForTests, windowsPlate.gameObject.activeSelf, "the plate follows its panel on Windows, as before");
        }
    }

    internal static class BattleFormationGuidanceTestsHelper
    {
        internal static void Expect(GameBootstrap.FormationGuidance actual, string expectedKey, string expectedText)
        {
            Assert.AreEqual(expectedKey, actual.Key); Assert.AreEqual(expectedText, actual.Text);
        }
    }
}
