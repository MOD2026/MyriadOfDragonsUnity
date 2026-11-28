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
    /// CR-1988 (P2250, chunk 2a): the phone battle layout is wired to Leave, the Energy orb, the spell cells, Confirm, Undo, Auto-Formation, Speed and Skip, and only there. With no phone layout (Windows, the editor) every control stands at today's static
    /// rect; with GameBootstrap.ForcePhoneLayoutForTests on, each control stands at the matching BattleTouchLayout.Compute(true, 1080, 420, phase) rect. The hand, the reinforcement cells and the tutorial anchors are chunk 2b and are not asserted here.
    /// </summary>
    public sealed class BattlePhonePlacementTests
    {
        private const float Tol = 1.5f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            GameBootstrap.ForcePhoneLayoutForTests = false; BattleArenaV3Layout.SetPhone(null); GameBootstrap.ForcePhoneSpellCountForTests = 4;      // P2317c: these tests pin the 4-cell strip; a level-1 player now has 3 slots, so the count is forced, as BattlePhoneSpellCountTests does
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadPhonePlacement_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_scratch);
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
            var go = new GameObject("PhonePlacementBoot"); _spawned.Add(go);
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

        // ---- no phone layout: today's statics ----

        [Test]
        public void WithoutAPhoneLayout_TheFormationControlsStandAtTodaysStatics()
        {
            GameBootstrap b = Spawn();
            Assert.IsFalse(b.PhoneLayoutActiveForTests); Assert.IsNull(BattleArenaV3Layout.Phone);
            Near(BattleArenaV3Layout.LeaveFormationRect, HitRect(b.LeaveBattleButtonForTests), "Leave");
            Near(BattleArenaV3Layout.UndoRect, Px(Of(b.ResetLineupButtonForTests)), "Undo");
            Near(BattleArenaV3Layout.ConfirmRect, Px(Of(b.PrimaryActionButtonForTests)), "Confirm");
            Near(BattleHudPlacing.AutoFormationRect, Px(Of(b.AutoFormationButtonForTests)), "Auto-Formation");
            Near(BattleArenaV3Layout.EnergyOrbSocket, Px(Energy()), "Energy orb");
        }

        [Test]
        public void WithoutAPhoneLayout_TheCombatControlsStandAtTodaysStatics()
        {
            GameBootstrap b = Spawn(); StartCombat(b);
            Assert.IsFalse(b.PhoneLayoutActiveForTests);
            Near(BattleArenaV3Layout.LeaveCombatRect, HitRect(b.LeaveBattleButtonForTests), "Leave");
            Near(BattleArenaV3Layout.SpeedRect, HitRect(b.BattleSpeedButtonForTests), "Speed");
            Near(BattleArenaV3Layout.EnergyOrbSocket, Px(Energy()), "Energy orb");
            for (int i = 0; i < b.SpellRailSlotCountForTests; i++)
                if (b.SpellRailRowActiveForTests(i)) { Rect cellToday = SpellButtonCellToday(b, i), cellPlaced = Px(Of(b.SpellRowButtonForTests(i))); Assert.AreEqual(cellToday.xMin, cellPlaced.xMin, Tol, "spell " + i + " x"); Assert.AreEqual(cellToday.width, cellPlaced.width, Tol, "spell " + i + " width"); }
        }

        /// <summary>
        /// Today's spell BUTTON cell: the button is a cell of the SpellList grid inside the SpellRail region, so its x is the region's left edge plus the grid's left padding (the grid is built with padding 14 and cell size 72: 64 + 14 = 78 for spell 0 here), its width is the grid cell width,
        /// and each next cell is one cell height plus the grid spacing lower. This is the geometry of the code before chunk 2a (which a flag-off run does not touch), read from the live components; it is NOT the socket art rect (x 64, 80 wide) that the sockets sit on.
        /// </summary>
        private static Rect SpellButtonCellToday(GameBootstrap boot, int spellIndex)
        {
            Transform canvasRoot = GameObject.Find("Canvas").transform;
            Transform regionTransform = canvasRoot.GetComponentsInChildren<Transform>(true).First(t => t.name == "SpellRail");
            GridLayoutGroup spellGrid = canvasRoot.GetComponentsInChildren<GridLayoutGroup>(true).First(g => g.gameObject.name == "SpellList");
            Rect regionPx = Px((RectTransform)regionTransform);
            Assert.IsNotNull(boot);
            return new Rect(regionPx.xMin + spellGrid.padding.left, 0f, spellGrid.cellSize.x, spellGrid.cellSize.y);
        }

        [Test]
        public void WithoutAPhoneLayout_TheSkipButtonStandsAtTheRecordedSkipRect()
        {
            GameBootstrap skipBoot = Spawn(); StartCombat(skipBoot);
            Assert.IsFalse(skipBoot.PhoneLayoutActiveForTests);
            Rect visibleSkip = Px(Of(skipBoot.BattleSkipButtonForTests));
            Near(BattleArenaV3Layout.SkipRect, visibleSkip, "Skip, the DRAWN rect (bottom-right anchor, 120 x 64, offset 32)");
            // The hit rect is the drawn rect widened to the touch floor (TouchTarget.PaddingFor: 88 px minimum, so a 64 px high Skip gains 12 px above and below).
            Vector4 floorPadding = TouchTarget.PaddingFor(visibleSkip.width, visibleSkip.height);
            Near(Rect.MinMaxRect(visibleSkip.xMin + floorPadding.x, visibleSkip.yMin + floorPadding.y, visibleSkip.xMax - floorPadding.z, visibleSkip.yMax - floorPadding.w), HitRect(skipBoot.BattleSkipButtonForTests), "Skip, the hit rect by the floor rule");
        }

        // ---- the force flag: the Compute rects ----

        [Test]
        public void WithThePhoneLayoutForced_TheFormationControlsStandAtTheComputeRects()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap b = Spawn();
            Assert.IsTrue(b.PhoneLayoutActiveForTests);
            BattleTouchLayout.Layout l = BattleTouchLayout.Compute(true, 1080f, 420f, false);
            Near(l.Leave, HitRect(b.LeaveBattleButtonForTests), "Leave");
            Near(l.Undo, Px(Of(b.ResetLineupButtonForTests)), "Undo");
            Near(l.Confirm, Px(Of(b.PrimaryActionButtonForTests)), "Confirm");
            Near(l.Auto, Px(Of(b.AutoFormationButtonForTests)), "Auto-Formation");
            Near(l.Energy, Px(Energy()), "Energy orb");
        }

        [Test]
        public void WithThePhoneLayoutForced_TheCombatControlsStandAtTheComputeRects_AndSkipFollowsThePacerRule()
        {
            GameBootstrap.ForcePhoneLayoutForTests = true;
            GameBootstrap b = Spawn(); StartCombat(b);
            BattleTouchLayout.Layout l = BattleTouchLayout.Compute(true, 1080f, 420f, true);
            Near(l.Leave, HitRect(b.LeaveBattleButtonForTests), "Leave");
            Near(l.SpeedPause, HitRect(b.BattleSpeedButtonForTests), "Speed");
            Near(l.Energy, Px(Energy()), "Energy orb");
            Near(l.Skip, HitRect(b.BattleSkipButtonForTests), "Skip");
            Assert.IsFalse(b.BattleSkipButtonForTests.gameObject.activeSelf, "the guided tutorial finish has no skip (the pacer rule)");
            Rect[] cells = l.Spells;
            for (int i = 0; i < b.SpellRailSlotCountForTests; i++)
                if (b.SpellRailRowActiveForTests(i)) { Assert.Less(i, l.SpellCount, "a phone places only its spell count"); Near(cells[i], Px(Of(b.SpellRowButtonForTests(i))), "spell " + i); }
        }

        // ---- the rules, as plain methods ----

        [Test]
        public void TheDecisionRule_IsAPhoneOnAFullProfile_OrTheForceFlag()
        {
            Assert.IsTrue(GameBootstrap.DecidePhoneLayout(false, 126f, false));
            Assert.IsFalse(GameBootstrap.DecidePhoneLayout(false, 88f, false), "Windows: the touch minimum stays 88");
            Assert.IsFalse(GameBootstrap.DecidePhoneLayout(false, 126f, true), "a compact profile keeps today's layout");
            Assert.IsTrue(GameBootstrap.DecidePhoneLayout(true, 88f, true), "the force flag wins");
        }

        [Test]
        public void TheSkipRule_ShowsOnlyWhenTheStageWasClearedBefore_NeverInAFirstBattle_NeverInTheFirstTutorialRun()
        {
            Assert.IsFalse(GameBootstrap.PhoneSkipShown(true, false, false, false), "a first campaign battle: no skip");
            Assert.IsTrue(GameBootstrap.PhoneSkipShown(true, false, false, true), "a stage cleared before: skip");
            Assert.IsFalse(GameBootstrap.PhoneSkipShown(true, true, false, false), "the first run of the guided tutorial: never");
            Assert.IsTrue(GameBootstrap.PhoneSkipShown(true, true, false, true), "a replay of the completed tutorial may show it");
            Assert.IsFalse(GameBootstrap.PhoneSkipShown(false, false, false, true), "not in the placing phase");
            Assert.IsFalse(GameBootstrap.PhoneSkipShown(true, false, true, true), "not after it was used");
        }
    }
}
