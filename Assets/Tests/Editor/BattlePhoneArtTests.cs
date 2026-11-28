using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-1988 (P2261, AD-60): (1) the phone formation caption is one line at x 48, y 812, 1824 x 30 with no backing panel and a shadowed text; (2) the visible art of Leave, the Energy orb, Speed, Skip and the spell icons is smaller than its 126 px cell, centred in it, with the hit area
    /// unchanged; (3) an open reinforcement card is 100 x 126 centred in its 126 cell. With the flag off the caption and the buttons stay where they were.
    /// </summary>
    public sealed class BattlePhoneArtTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ForcePhoneSpellCountForTests = 4;      // P2317c: these tests pin the 4-cell strip; a level-1 player now has 3 slots, so the count is forced, as BattlePhoneSpellCountTests does
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadPhoneArt_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ForcePhoneSpellCountForTests = 0;
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("PhoneArtBoot"); _spawned.Add(go);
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

        private static void AssertCentred(Rect cell, Rect drawn, Vector2 size, string what)
        {
            Assert.AreEqual(size.x, drawn.width, Tol, what + " drawn width"); Assert.AreEqual(size.y, drawn.height, Tol, what + " drawn height");
            Assert.AreEqual(cell.center.x, drawn.center.x, Tol, what + " centre x"); Assert.AreEqual(cell.center.y, drawn.center.y, Tol, what + " centre y");
        }

        [Test]
        public void OnThePhone_TheFormationCaptionIsOneShadowedLineAcrossTheSafeWidth_WithNoBackingPanel()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn();
            RectTransform captionHost = boot.GuidanceCaptionHostForTests; Assert.IsNotNull(captionHost);
            Near(new Rect(48f, 812f, 1824f, 30f), Px(captionHost), "caption");
            Assert.AreEqual(1824f, 1872f - 48f); Assert.AreEqual(BattleHudPlacing.PhoneCaptionRect, new Rect(48f, 812f, 1824f, 30f));
            Transform plateTransform = captionHost.Find("GuidancePlate"); Assert.IsNotNull(plateTransform, "the plate exists in the build");
            Assert.IsFalse(plateTransform.gameObject.activeSelf, "no backing panel on the phone");
            Text captionText = boot.GuidanceCaptionTextForTests;
            Assert.IsTrue(captionText.GetComponents<Shadow>().Any(sh => sh.GetType() == typeof(Shadow)), "a plain Shadow on the text");
            Assert.AreEqual(HorizontalWrapMode.Overflow, captionText.horizontalOverflow, "one line, never wrapped");
        }

        [Test]
        public void WithoutAPhoneLayout_TheFormationCaptionKeepsItsPlaceAndItsPlate()
        {
            GameBootstrap boot = Spawn();
            Near(new Rect(200f, 796f, 880f, 36f), Px(boot.GuidanceCaptionHostForTests), "caption");
            Assert.IsFalse(boot.GuidanceCaptionTextForTests.GetComponents<Shadow>().Any(sh => sh.GetType() == typeof(Shadow)), "no phone shadow");
        }

        [Test]
        public void OnThePhone_TheCombatArtIsSmallerThanItsCell_CentredInIt_AndTheHitAreaStaysTheCell()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn(); StartCombat(boot);
            // P2327: Spawn() starts the approved TUTORIAL battle, whose strip (P2273 AD-67, adopted in P2285) has no Speed and no Skip cell, so the layout to compare with is the tutorial one
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, false, true);
            Assert.AreEqual(BattleTouchLayout.Mode.TutorialClosed, layout.Mode);
            Assert.AreEqual(0f, layout.SpeedPause.width, "the guided combat strip has no Speed cell"); Assert.AreEqual(0f, layout.Skip.width, "the guided combat strip has no Skip cell");
            AssertCentred(layout.Leave, Px(Of(boot.LeaveBattleButtonForTests)), new Vector2(112f, 100f), "Leave"); Near(layout.Leave, HitRect(boot.LeaveBattleButtonForTests), "Leave hit area");
            Near(layout.Energy, Px(Energy()), "Energy hit area");
            RectTransform drainRect = (RectTransform)GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).First(t => t.name == "EnergyDrain");
            AssertCentred(layout.Energy, Px(drainRect), new Vector2(104f * 0.84f, 104f * 0.84f), "Energy orb drain (84 percent of the 104 x 106 art)");
            BattleArenaV3View arenaView = boot.ArenaViewForTests;
            Assert.IsNotNull(arenaView.SpellIcons[0]);
            AssertCentred(layout.Spells[0], Px(arenaView.SpellIcons[0].rectTransform), new Vector2(92f, 115f), "spell icon 0");
            AssertCentred(layout.Spells[3], Px(arenaView.SpellIcons[3].rectTransform), new Vector2(92f, 115f), "spell icon 3");
        }

        [Test]
        public void OnThePhone_AnOpenReinforcementCardIs100By126_CentredInItsCell()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap boot = Spawn(); Card cardTemplate = boot.Battle.PlayerState.Hand[0]; StartCombat(boot);
            BattleController controller = boot.Battle;
            int tickGuard = 0;
            while (controller.Phase == BattlePhase.Combat && !controller.IsReinforcementWindowOpen && tickGuard++ < BattleController.MaxCombatTicks) controller.AdvanceCombatTick();
            Assume.That(controller.IsReinforcementWindowOpen && controller.Phase == BattlePhase.Combat, "the tutorial match reached a reinforcement window");
            while (controller.PlayerState.Hand.Count < 2) controller.PlayerState.Hand.Add(cardTemplate);
            boot.RefreshAllForTests(); Relayout();
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, 420f, true, 4, true);      // the open window layout
            Rect[] reinforceCells = { layout.Reinforce1, layout.Reinforce2, layout.Reinforce3 };
            for (int cellIndex = 0; cellIndex < 2; cellIndex++)
            {
                RectTransform phoneCell = boot.ArenaViewForTests.PhoneReinforceCells[cellIndex];
                Transform cardTransform = phoneCell.GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith("Card_"));
                AssertCentred(reinforceCells[cellIndex], Px((RectTransform)cardTransform), new Vector2(100f, 126f), "reinforcement card " + cellIndex);
                Graphic cardHit = cardTransform.GetComponent<Graphic>();
                Assert.AreEqual(126f, Px((RectTransform)cardTransform).width - cardHit.raycastPadding.x - cardHit.raycastPadding.z, Tol, "the hit width stays the 126 px cell");
            }
        }
    }
}
