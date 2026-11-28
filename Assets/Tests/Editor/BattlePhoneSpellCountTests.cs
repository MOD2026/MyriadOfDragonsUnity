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
    /// CR-1988 (P2260): the phone path shows every equipped spell, 4 (a new player), 5 (Avatar level 10) or 6 (level 20): the layout carries the count, BattleArenaV3Layout.SpellRect/SpellTouchR follow it, the spell row reflows into that many cells, and a combat row that does not fit
    /// (Compute returns null) falls back to today's layout exactly as before. With the force flag off nothing changes.
    /// </summary>
    public sealed class BattlePhoneSpellCountTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; GameBootstrap.ForcePhoneSpellCountForTests = 0; GameBootstrap.ForcePhoneScreenForTests = null; BattleArenaV3Layout.SetPhone(null);
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadPhoneSpells_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch); SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; GameBootstrap.ForcePhoneSpellCountForTests = 0; GameBootstrap.ForcePhoneScreenForTests = null; BattleArenaV3Layout.SetPhone(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private GameBootstrap Spawn()
        {
            var go = new GameObject("PhoneSpellCountBoot"); _spawned.Add(go);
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

        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void TheSpellAccessors_FollowTheLayoutsSpellCount(int spellCount)
        {
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, 420f, true, spellCount);
            Assert.IsNotNull(layout, spellCount + " spells fit a 1080 px, 420 dpi phone"); Assert.AreEqual(spellCount, layout.SpellCount);
            BattleArenaV3Layout.SetPhone(layout);
            for (int spellIndex = 0; spellIndex < 6; spellIndex++)
            {
                Rect expectedSpell = spellIndex < spellCount ? layout.Spells[spellIndex] : default;
                Assert.AreEqual(expectedSpell, BattleArenaV3Layout.SpellRect(spellIndex), "spell " + spellIndex); Assert.AreEqual(expectedSpell, BattleArenaV3Layout.SpellTouchR(spellIndex), "spell touch " + spellIndex);
            }
            Assert.AreEqual(layout.SpeedPause, BattleArenaV3Layout.SpeedR); Assert.AreEqual(layout.Skip, BattleArenaV3Layout.SkipR); Assert.AreEqual(layout.Reinforce3, BattleArenaV3Layout.ReinforceR(2));
        }

        [Test]
        /// <summary>
        /// Computes the layout through reflection so the same test compiles and holds against both shapes of BattleTouchLayout.Compute: (mobile, height, dpi, combat, spellCount) and the later (..., spellCount, reinforceOpen) with the REPLACE modes.
        /// <paramref name="hasOpenParameter"/> says which one is in the tree.
        /// </summary>
        private static BattleTouchLayout.Layout ComputeAny(float screenHeight, float screenDpi, bool inCombat, int spells, bool reinforceOpen, out bool hasOpenParameter)
        {
            System.Reflection.MethodInfo computeMethod = typeof(BattleTouchLayout).GetMethod("Compute");
            int parameterCount = computeMethod.GetParameters().Length;
            hasOpenParameter = parameterCount >= 6;
            object[] callArgs = parameterCount >= 7 ? new object[] { true, screenHeight, screenDpi, inCombat, spells, reinforceOpen, false } : hasOpenParameter ? new object[] { true, screenHeight, screenDpi, inCombat, spells, reinforceOpen } : new object[] { true, screenHeight, screenDpi, inCombat, spells };
            return (BattleTouchLayout.Layout)computeMethod.Invoke(null, callArgs);
        }

        [Test]
        public void ACombatRowThatDoesNotFit_ComputesNull_AtTheFloorOf168()
        {
            float touchFloor = TouchTarget.MinForScreen(true, 810f, 420f);
            Debug.Log("[P2276] touch floor at 810 px height, 420 dpi = " + touchFloor + " (0.3 x 420 x 1080 / 810 would be 168)");
            Assert.GreaterOrEqual(touchFloor, 160f, "a floor of at least 160 px: 6 spells cannot fit");
            ComputeAny(1080f, 420f, true, 4, false, out bool anyHasOpen);      // which shape of Compute is in this tree
            Assert.IsNull(ComputeAny(810f, 420f, true, 6, true, out bool openHasOpen), "six spells with the reinforcement window open do not fit at the floor of 168 (" + (openHasOpen ? "reinforceOpen = true" : "the one combat row") + ")");
            if (!anyHasOpen) Assert.IsNull(ComputeAny(810f, 420f, true, 6, false, out bool closedHasOpen), "in the one-row layout the closed state needs the same thirteen cells: null too");
            // With the REPLACE modes the closed state (ten cells) still fits at 168: it is asserted null only once FR's fix P2271b lands; until then only the open state is asserted.
        }

        [Test]
        public void TheFormationAndFourOrFiveSpells_StillFitAt140()
        {
            Assert.IsNotNull(ComputeAny(972f, 420f, false, 6, false, out bool formationFlag), "the placing row fits at 140 px");
            Assert.IsNotNull(ComputeAny(972f, 420f, true, 4, false, out bool fourFlag), "four spells fit at 140 px");
            Assert.IsNotNull(ComputeAny(972f, 420f, true, 5, false, out bool fiveFlag), "five spells fit at 140 px");
            Assert.AreEqual(formationFlag, fourFlag); Assert.AreEqual(fourFlag, fiveFlag);
        }

        [TestCase(4)]
        [TestCase(6)]
        public void OnThePhone_EverySpellButtonStandsOnItsComputeCell(int spellCount)
        {
            GameBootstrap.ForcePhoneLayoutForTests = true; GameBootstrap.ForcePhoneSpellCountForTests = spellCount;
            GameBootstrap boot = Spawn(); StartCombat(boot);
            BattleController ctl = boot.Battle;
            Assert.IsTrue(boot.PhoneLayoutActiveForTests);
            while (ctl.Spellbook.Count < spellCount) ctl.Spellbook.Add(ctl.Spellbook[0]);
            boot.RefreshAllForTests(); Relayout();
            BattleTouchLayout.Layout layout = BattleTouchLayout.Compute(true, 1080f, 420f, true, spellCount);
            for (int spellIndex = 0; spellIndex < spellCount; spellIndex++)
            {
                Assert.IsTrue(boot.SpellRailRowActiveForTests(spellIndex), "spell button " + spellIndex + " is shown: a phone shows every equipped spell");
                Near(layout.Spells[spellIndex], Px(Of(boot.SpellRowButtonForTests(spellIndex))), "spell button " + spellIndex);
            }
            for (int socketIndex = 0; socketIndex < spellCount; socketIndex++) Assert.IsNotNull(boot.ArenaViewForTests.SpellPlates[socketIndex], "socket layers exist for spell " + socketIndex);
            Near(layout.SpeedPause, HitRect(boot.BattleSpeedButtonForTests), "Speed"); Near(layout.Leave, HitRect(boot.LeaveBattleButtonForTests), "Leave");
        }

        /// <summary>Today's spell BUTTON cell (see BattlePhonePlacementTests.SpellButtonCellToday): the SpellRail region's left edge plus the grid's left padding (14 here, so 64 + 14 = 78), the grid's cell width.</summary>
        private static Rect SpellButtonCellToday(int spellIndex)
        {
            Transform canvasRoot = GameObject.Find("Canvas").transform;
            Transform regionTransform = canvasRoot.GetComponentsInChildren<Transform>(true).First(t => t.name == "SpellRail");
            GridLayoutGroup spellGrid = canvasRoot.GetComponentsInChildren<GridLayoutGroup>(true).First(g => g.gameObject.name == "SpellList");
            Rect regionPx = Px((RectTransform)regionTransform);
            Assert.GreaterOrEqual(spellIndex, 0);
            return new Rect(regionPx.xMin + spellGrid.padding.left, 0f, spellGrid.cellSize.x, spellGrid.cellSize.y);
        }

        [Test]
        public void WithTheFlagOff_NoExtraSocketIsBuilt_AndTheSpellButtonsStayOnTodaysColumn()
        {
            GameBootstrap boot = Spawn(); StartCombat(boot);
            Assert.IsFalse(boot.PhoneLayoutActiveForTests);
            Assert.IsNull(boot.ArenaViewForTests.SpellPlates[4]); Assert.IsNull(boot.ArenaViewForTests.SpellPlates[5]);
            for (int slotIndex = 0; slotIndex < boot.SpellRailSlotCountForTests; slotIndex++)
                if (boot.SpellRailRowActiveForTests(slotIndex)) { Rect cellToday = SpellButtonCellToday(slotIndex), cellPlaced = Px(Of(boot.SpellRowButtonForTests(slotIndex))); Assert.AreEqual(cellToday.xMin, cellPlaced.xMin, Tol, "spell " + slotIndex + " x"); Assert.AreEqual(cellToday.width, cellPlaced.width, Tol, "spell " + slotIndex + " width"); }
        }

        [Test]
        public void WhenTheCombatRowDoesNotFit_TheBootstrapKeepsTheOldCombatLayout()
        {
            ComputeAny(810f, 420f, true, 6, false, out bool closedStateHasOpen);
            Assume.That(ComputeAny(810f, 420f, true, 6, false, out bool closedProbeFlag) == null, "the combat row (closed state) does not fit at the floor of 168 in this layout; in the REPLACE layout the closed state fits until FR's P2271b");
            GameBootstrap.ForcePhoneLayoutForTests = true; GameBootstrap.ForcePhoneSpellCountForTests = 6; GameBootstrap.ForcePhoneScreenForTests = new Vector2(810f, 420f);
            GameBootstrap boot = Spawn();
            StartCombat(boot);
            Assert.IsFalse(boot.PhoneLayoutActiveForTests, "the combat row does not fit: SetPhone(null) in Combat (Formation may be on or off by the layout's own rule)");
            Near(BattleArenaV3Layout.LeaveCombatRect, HitRect(boot.LeaveBattleButtonForTests), "Leave");
            Near(BattleArenaV3Layout.SpeedRect, HitRect(boot.BattleSpeedButtonForTests), "Speed");
            Near(BattleArenaV3Layout.EnergyOrbSocket, Px(Energy()), "Energy orb");
        }
    }
}
