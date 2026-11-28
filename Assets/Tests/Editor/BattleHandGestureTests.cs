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
    /// CR-1988 (P2264b, BS P2257): the phone hand gestures (a dead zone; scroll from 32 px and 1.25 x, lift from 48 px up and 1.25 x), the unchanged Windows rule, the tutorial's tap cue (a ring, no ghost), the one-time flick tip and the new tutorial hints.
    /// </summary>
    public sealed class BattleHandGestureTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ResetFlickTipForTests();
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadHandGesture_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ResetFlickTipForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("HandGestureBoot"); _spawned.Add(go);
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

        private static RectTransform Of(Button b) => (RectTransform)b.transform;
        private static RectTransform Energy() => GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).First(t => t.name == "EnergyHold") as RectTransform;
        private static void Near(Rect expected, Rect actual, string what)
        {
            Assert.AreEqual(expected.xMin, actual.xMin, Tol, what + " x"); Assert.AreEqual(expected.yMin, actual.yMin, Tol, what + " y");
            Assert.AreEqual(expected.width, actual.width, Tol, what + " width"); Assert.AreEqual(expected.height, actual.height, Tol, what + " height");
        }

        // ---- the plain decision ----

        [Test]
        public void Decide_ScrollStartsAt32Px_NotAt31()
        {
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(31.9f, 0f), "31.9 px sideways: still the dead zone");
            Assert.AreEqual(HandCardDrag.HandGesture.Scroll, HandCardDrag.Decide(32f, 0f)); Assert.AreEqual(HandCardDrag.HandGesture.Scroll, HandCardDrag.Decide(-32f, 0f), "either direction");
        }

        [Test]
        public void Decide_LiftStartsAt48PxUp_NotAt47_AndNeverDownward()
        {
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(0f, -47.9f), "47.9 px up: still the dead zone");
            Assert.AreEqual(HandCardDrag.HandGesture.Lift, HandCardDrag.Decide(0f, -48f));
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(0f, 48f), "a drag DOWN never lifts"); Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(0f, 300f));
        }

        [Test]
        public void Decide_TheRatioOf1Point25_SeparatesTheTwoAndLeavesADeadBandBetween()
        {
            Assert.AreEqual(HandCardDrag.HandGesture.Scroll, HandCardDrag.Decide(50f, -40f), "50 = 1.25 x 40: scroll");
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(49.9f, -40f), "just under 1.25 x: neither");
            Assert.AreEqual(HandCardDrag.HandGesture.Lift, HandCardDrag.Decide(40f, -50f), "50 = 1.25 x 40: lift");
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(40f, -49.9f), "just under 1.25 x: neither");
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(60f, -60f), "a true diagonal: nothing");
            Assert.AreEqual(HandCardDrag.HandGesture.Wait, HandCardDrag.Decide(0f, 0f));
        }

        [Test]
        public void Decide_ScrollAndLiftRespectTheirOwnThresholds_AcrossAGridOfDrags()
        {
            for (float gridX = -120f; gridX <= 120f; gridX += 4f)
                for (float gridY = -120f; gridY <= 120f; gridY += 4f)
                {
                    HandCardDrag.HandGesture gesture = HandCardDrag.Decide(gridX, gridY);
                    if (gesture == HandCardDrag.HandGesture.Scroll) Assert.GreaterOrEqual(Mathf.Abs(gridX), 32f, gridX + "," + gridY);
                    if (gesture == HandCardDrag.HandGesture.Lift) Assert.LessOrEqual(gridY, -48f, gridX + "," + gridY);
                }
        }

        [Test]
        public void ThePointerDelta_IsConvertedToCanvasPixels_ByTheRootCanvasScaleFactor()
        {
            Vector2 halfScale = HandCardDrag.ToCanvasPixels(new Vector2(48f, 24f), 0.5f), doubleScale = HandCardDrag.ToCanvasPixels(new Vector2(48f, 24f), 2f);
            Assert.AreEqual(new Vector2(96f, 48f), halfScale, "a canvas at half scale: the same screen distance is twice the canvas pixels");
            Assert.AreEqual(new Vector2(24f, 12f), doubleScale);
            Assert.AreEqual(new Vector2(48f, 24f), HandCardDrag.ToCanvasPixels(new Vector2(48f, 24f), 0f), "no scale counts as 1");
        }

        [Test]
        public void TheWindowsRule_IsUnchanged_AVerticalFirstDeltaCarries_ASidewaysOneScrolls()
        {
            Assert.IsTrue(HandCardDrag.IsCarryGesture(new Vector2(3f, 10f))); Assert.IsTrue(HandCardDrag.IsCarryGesture(new Vector2(-8f, -8f)));
            Assert.IsFalse(HandCardDrag.IsCarryGesture(new Vector2(10f, 3f)));
        }

        // ---- wired through the bootstrap ----

        private static HandCardDrag FirstCardDrag() => GameObject.Find("Canvas").GetComponentsInChildren<HandCardDrag>(true).First();

        [Test]
        public void OnThePhone_TheHandCardsUseThePhoneGestures()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap phoneBoot = Spawn();
            Assert.IsTrue(phoneBoot.PhoneLayoutActiveForTests);
            Assert.IsTrue(FirstCardDrag().PhoneGestures, "phone cards decide with the dead-zone rule");
        }

        [Test]
        public void WithoutAPhoneLayout_TheHandCardsKeepTodaysRule()
        {
            GameBootstrap windowsBoot = Spawn();
            Assert.IsFalse(windowsBoot.PhoneLayoutActiveForTests); Assert.IsFalse(FirstCardDrag().PhoneGestures);
        }

        // ---- the tutorial tap cue ----

        private static TutorialCueDriver Cue() => GameObject.Find("Canvas").GetComponentsInChildren<TutorialCueDriver>(true).FirstOrDefault();

        [Test]
        public void TheTutorialCue_IsATapRing_NotAGhost_OnTheWindowsPathToo()
        {
            GameBootstrap windowsBoot = Spawn();
            windowsBoot.RefreshAllForTests(); Relayout();
            TutorialCueDriver cueDriver = Cue();
            Assert.IsNotNull(cueDriver, "the cue exists during the guided step"); Assert.IsTrue(cueDriver.RingActiveForTests, "a ring on the card to tap");
            Assert.IsFalse(cueDriver.GhostPresentForTests, "no ghost that drags a card across the board");
            Assert.Greater(cueDriver.RingSizeForTests.x, 40f);
            windowsBoot.HandCardPressedForTests(windowsBoot.Battle.PlayerState.Hand.First(c => c.Id == "warrior"));
            windowsBoot.RefreshAllForTests(); Relayout();
            Assert.IsTrue(Cue().RingActiveForTests, "then a ring on the lane to tap"); Assert.IsFalse(Cue().GhostPresentForTests);
            Text cueHint = Cue().GetComponentsInChildren<Text>(true).First(t => t.name == "TutorialHint");
            Assert.AreEqual("Tap the Warrior, then tap the Front row", cueHint.text);
        }

        // ---- the flick tip, once ----

        [Test]
        public void OnThePhone_TheFlickTipShowsOnceAfterTheFirstPlacement()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap phoneBoot = Spawn();
            Assert.IsFalse(phoneBoot.FlickTipShownForTests, "not before a placement");
            phoneBoot.HandCardPressedForTests(phoneBoot.Battle.PlayerState.Hand.First(c => c.Id == "warrior")); phoneBoot.LanePressedForTests(Lane.Front);
            Assert.IsTrue(phoneBoot.FlickTipShownForTests, "after the first successful placement"); Assert.AreEqual(1, PlayerPrefs.GetInt("MOD_FlickTipShown", 0));
        }

        [Test]
        public void WithoutAPhoneLayout_NoFlickTipIsShown()
        {
            GameBootstrap windowsBoot = Spawn();
            windowsBoot.HandCardPressedForTests(windowsBoot.Battle.PlayerState.Hand.First(c => c.Id == "warrior")); windowsBoot.LanePressedForTests(Lane.Front);
            Assert.IsFalse(windowsBoot.FlickTipShownForTests); Assert.AreEqual(0, PlayerPrefs.GetInt("MOD_FlickTipShown", 0));
        }
    }
}
