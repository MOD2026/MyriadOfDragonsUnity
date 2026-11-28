using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Showcase;
using MyriadOfDragons.UI;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-465: the capture routes are well-formed (every step is a known kind, the battle routes place, then start, then shoot the ticks in order). The player-side execution needs a built player. Written without a Unity run: NOT compiled or run here.</summary>
    public class AutopilotStepsTests
    {
        private static IEnumerable<string[]> Routes() { yield return AutopilotSteps.BattleClashStrong(); yield return AutopilotSteps.BattleVictory(); yield return AutopilotSteps.ShopSingleSigil(); yield return AutopilotSteps.BattleMotion(); yield return AutopilotSteps.HomeMotion(); yield return AutopilotSteps.HomeTapBuilding(); yield return AutopilotSteps.HomeTapBubble(); }

        [Test]
        public void EveryStep_OfEveryRoute_IsAKnownKind()
        {
            foreach (string[] route in Routes())
                foreach (string step in route)
                    Assert.AreNotEqual(AutopilotSteps.Kind.Unknown, AutopilotSteps.Classify(step), "unknown step '" + step + "'");
        }

        [Test]
        public void EveryRoute_StartsWithThePrivacyChoicesDecline_ThenTheLandingContinue_WithoutAHandClick()
        {
            foreach (string[] route in Routes()) { Assert.AreEqual(AutopilotSteps.Kind.Until, AutopilotSteps.Classify(route[0])); StringAssert.Contains("Btn_Decline", route[0]); int dec = route.ToList().FindIndex(s => s.Contains("Btn_Decline")), cont = route.ToList().FindIndex(s => s.Contains("Btn_Continue")); Assert.Less(dec, cont, "consent before the landing CONTINUE"); }
        }

        [Test]
        public void TheClashRoute_PlacesThenStartsThenShootsTheTicksInOrder_With50msFrames()
        {
            List<string> steps = AutopilotSteps.BattleClashStrong().ToList();
            int auto = steps.IndexOf("a:autoformation"), shotPlacing = steps.IndexOf("s:battle_placing"), start = steps.IndexOf("a:start"), firstTick = steps.FindIndex(s => s.StartsWith("tk:"));
            Assert.Greater(auto, 0); Assert.Greater(shotPlacing, auto); Assert.Greater(start, shotPlacing); Assert.Greater(firstTick, start);
            var ticks = steps.Where(s => s.StartsWith("tk:")).ToList();
            Assert.AreEqual(4, ticks.Count, "stage 1-1 with the strongest deck ends after 4 ticks");
            for (int i = 0; i < ticks.Count; i++)
            {
                Assert.IsTrue(AutopilotSteps.ParseTickShot(ticks[i], out string name, out int tick, out int frames));
                Assert.AreEqual("battle_clash_t" + i, name); Assert.AreEqual(i, tick); Assert.AreEqual(i + 1, AutopilotSteps.TicksNeeded(tick)); Assert.Greater(frames, 0);
            }
            Assert.AreEqual(50, 1000 / AutopilotSteps.CaptureFps, "50 ms per captured frame");
            StringAssert.StartsWith("tick:", AutopilotSteps.BattleClashStrongExpect);
        }

        [Test]
        public void TheVictoryRoute_NeedsNoEnemySeam_AndWaitsForTheResultOverlayAfterStart()
        {
            List<string> steps = AutopilotSteps.BattleVictory().ToList();
            int start = steps.IndexOf("a:start"), wait = steps.FindIndex(s => s.StartsWith("u:ResultOverlay")), shot = steps.IndexOf("s:battle_victory");
            Assert.Greater(wait, start); Assert.Greater(shot, wait); Assert.AreEqual(-1, steps.IndexOf("a:weak_enemy"), "the real strongest-deck battle is won without the dev seam");
            Assert.AreEqual("o:ResultOverlay", AutopilotSteps.BattleVictoryExpect);
        }

        [Test]
        public void TheShopRoute_OpensTheCardPacksTab_DoesNotTapThePack_AndExpectsThePityNoteByKey()
        {
            List<string> steps = AutopilotSteps.ShopSingleSigil().ToList();
            Assert.Contains("c:TabPlateV2_1", steps);
            Assert.AreEqual(-1, steps.FindIndex(s => s.StartsWith("x:")), "a tap on the pack opens the odds popup; Single Sigil is selected by default");
            Assert.Greater(steps.IndexOf("s:shop_single_sigil"), steps.IndexOf("c:TabPlateV2_1"));
            Assert.AreEqual("key:" + ShopPresenter.SingleSigilPityNoteKey, AutopilotSteps.ShopSingleSigilExpect, "compared through the string table: the capture profile is Korean");
        }

        [Test]
        public void TheHomeMotionRoute_SavesFourFramesOneSecondApart()
        {
            List<string> steps = AutopilotSteps.HomeMotion().ToList();
            for (int i = 0; i < 4; i++) Assert.Contains("s:home_motion_" + i, steps);
            for (int i = 0; i < 3; i++) Assert.AreEqual("w:1", steps[steps.IndexOf("s:home_motion_" + i) + 1], "one second between frame " + i + " and " + (i + 1));
        }

        [Test]
        public void TheHomeTapRoutes_ShootBeforeAndAfterTheTap()
        {
            List<string> b = AutopilotSteps.HomeTapBuilding().ToList(), u = AutopilotSteps.HomeTapBubble().ToList();
            Assert.Less(b.IndexOf("s:home_tap_building_before"), b.IndexOf("a:home_tap_building")); Assert.Greater(b.Count, b.IndexOf("a:home_tap_building") + 1, "a wait after the tap, then the route's own final frame");
            Assert.Less(u.IndexOf("s:home_tap_bubble_before"), u.IndexOf("a:home_tap_bubble")); Assert.Greater(u.Count, u.IndexOf("a:home_tap_bubble") + 1);
            Assert.AreEqual("none:", AutopilotSteps.HomeRouteExpect);
        }

        [Test]
        public void TheStageLaunch_UsesTheNamesOfTheFlatChapterMap()
        {
            string route = string.Join("|", AutopilotSteps.BattleClashStrong());
            StringAssert.Contains("StageNode_1-1", route); StringAssert.Contains("Btn_Launch", route); StringAssert.Contains("Btn_Back_Rail", route);
            StringAssert.DoesNotContain("BigStage_1", route, "the capture build has no two-level BigStage view");
        }

        [Test]
        public void ABadTickShotStep_DoesNotParse()
        {
            Assert.IsFalse(AutopilotSteps.ParseTickShot("tk:name:x:3", out _, out _, out _));
            Assert.IsFalse(AutopilotSteps.ParseTickShot("tk:name:1", out _, out _, out _));
            Assert.IsFalse(AutopilotSteps.ParseTickShot("w:3", out _, out _, out _));
        }
    }
}
