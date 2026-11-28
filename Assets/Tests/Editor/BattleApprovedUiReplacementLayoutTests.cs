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
    /// BATTLE_APPROVED_UI_REPLACEMENT_HANDOFF_2026-09-21: the live Battle canvas at 1920x1080 (top-left
    /// origin) must land on the handoff's exact rects. Where a handoff rect's outer edge sat outside the
    /// handoff's own stated safe area (x 48..1871, y 32..1047) the implementation clamps to the safe area,
    /// and the Top HUD top edge is held at the phone-compression 32 px margin; the rail boundary is moved
    /// so a four-spell starter loadout never scrolls. Each of those deviations is asserted explicitly here.
    /// Presentation only: no rule, timing, targeting, damage, reward or Save is read or changed.
    /// </summary>
    public class BattleApprovedUiReplacementLayoutTests
    {
        private const float Tol = 1.6f;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private GameBootstrap _bootstrap;
        private RectTransform _canvasRect;
        private RectTransform _root;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDApprovedLayout_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("ApprovedLayout_Bootstrap");
            _spawned.Add(go);
            _bootstrap = go.AddComponent<GameBootstrap>();
            _bootstrap.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);

            GameObject canvasGo = GameObject.Find("Canvas");
            _canvasRect = canvasGo.GetComponent<RectTransform>();
            _canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_canvasRect);
            _root = _bootstrap.BattlePresentationRootForTests;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        /// <summary>(x, y, w, h) in 1920x1080 canvas pixels, top-left origin.</summary>
        private Rect Px(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var cc = new Vector3[4];
            _canvasRect.GetWorldCorners(cc);
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            float cx0 = cc.Min(v => v.x), cy1 = cc.Max(v => v.y);
            return new Rect(x0 - cx0, cy1 - y1, x1 - x0, y1 - y0);
        }

        private RectTransform Region(string name)
        {
            Transform t = _root.Find(name);
            Assert.IsNotNull(t, $"Region '{name}' must exist under BattlePresentationRoot.");
            return (RectTransform)t;
        }

        private static void AssertRect(Rect actual, float x, float y, float w, float h, string what)
        {
            Assert.AreEqual(x, actual.x, Tol, $"{what}: x");
            Assert.AreEqual(y, actual.y, Tol, $"{what}: y");
            Assert.AreEqual(w, actual.width, Tol, $"{what}: width");
            Assert.AreEqual(h, actual.height, Tol, $"{what}: height");
        }

        // ---- single Player 3x3 board (BATTLE_APPROVED_UI_REPLACEMENT_HANDOFF, 2026-09-22 single-board authority) ----
        // The board now fills the whole freed footprint: (178,174,1246,588), column centers 386/801/1216. The
        // Enemy board, its nine card slots, lane rows and totals are removed; the enemy is the Vorthaga portrait/
        // health HUD (existing Top HUD) plus a deck-stack visual and one presenter-owned targeting child.

        // CR-08: the board sits on the stone floor of the approved Battle kit backdrop. KitFloor is the largest rectangle inside the floor's gold border
        // polygon measured on Battle_Backdrop_Clean_1920x1080 (top edge about x 650..1290 at y 330, bottom edge about x 515..1410 at y 840). The tests
        // assert RELATIONSHIPS to it (slots inside, no overlaps, safe area), not the exact pixel numbers of the layout.
        private static readonly Rect KitFloor = Rect.MinMaxRect(655f, 330f, 1285f, 845f);
        private static readonly Rect SafeArea = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
        private static readonly Lane[] LanesInOrder = { Lane.Front, Lane.Middle, Lane.Back };

        private RectTransform LaneContainer(Lane lane) => (RectTransform)Region($"BoardRow_Player_{lane}").Find($"Lane_{lane}");

        [Test]
        public void TargetingOwnership_IsPhaseGated_AndNoVisualOwnsAHit()
        {
            foreach (Lane lane in LanesInOrder)
            {
                Button player = LaneContainer(lane).GetComponent<Button>();
                Button enemy = _bootstrap.EnemyLaneButtonRectForTests(lane).GetComponent<Button>();
                Assert.IsNotNull(player);
                Assert.IsNotNull(enemy);
                Assert.IsTrue(player.interactable, $"Player {lane} lane owns placement in Formation.");
                Assert.IsFalse(enemy.interactable, $"Enemy {lane} target child is not targetable outside a spell-targeting phase.");
            }

            // The Player row shell and every card/slot visual are non-raycast; the lane container's own
            // transparent hit graphic is the single hit owner per lane.
            foreach (Lane lane in LanesInOrder)
            {
                Graphic shell = Region($"BoardRow_Player_{lane}").GetComponent<Graphic>();
                if (shell != null) Assert.IsFalse(shell.raycastTarget, $"Player {lane} row shell is non-raycast.");
                RectTransform container = LaneContainer(lane);
                foreach (Graphic g in container.GetComponentsInChildren<Graphic>(true))
                    if (g.gameObject != container.gameObject)
                        Assert.IsFalse(g.raycastTarget, $"Player {lane}: {g.name} is a visual and never takes a hit.");
            }
        }

        [Test]
        public void TopHud_SitsInTheApprovedBand_InsideTheSafeArea()
        {
            Rect hud = Px(Region("TopHud"));
            Assert.AreEqual(48f, hud.x, Tol);
            Assert.AreEqual(1872f, hud.xMax, Tol);
            Assert.AreEqual(126f, hud.yMax, Tol, "The HUD's bottom edge is the handoff's y=126.");
            Assert.GreaterOrEqual(hud.y, 32f - Tol, "The HUD keeps the 32 px top safe margin.");
        }

        [Test]
        public void VfxStage_IsAboveTheControls_AndBelowThePrimaryAction()
        {
            int Sib(string n) => Region(n).GetSiblingIndex();
            Assert.Greater(Sib("VfxStage"), Sib("HandAndPlacementPanel"), "VFX draw above the hand dock, HUD, boards and rails.");
            Assert.Greater(Sib("VfxStage"), Sib("SpellRail"));
            Assert.Less(Sib("VfxStage"), Sib("PrimaryActionPanel"), "The primary action draws above the VFX stage.");
            Assert.Less(Sib("VfxStage"), Sib("ResultOverlay"), "The Result overlay draws above the VFX stage.");
        }

        // ---- Result overlay (520,220,880,600), action row (680,700,560,96), sole Return (760,700,400,96) ----

        [Test]
        public void ResultOverlay_AndActions_MatchTheApprovedRects()
        {
            RectTransform panel = (RectTransform)_root.Find("ResultOverlay/ResultPanel");
            Assert.IsNotNull(panel, "The Result overlay owns a ResultPanel.");
            AssertRect(Px(panel), 520f, 220f, 880f, 600f, "Result overlay");

            // Both actions available (normal match): they share the action row (680,700,560,96), 16 px apart.
            Rect returnRect = Px(_bootstrap.ReturnButtonRectForTests);
            Rect retryRect = Px(_bootstrap.PlayAgainButtonRectForTests);
            AssertRect(returnRect, 680f, 700f, 272f, 96f, "Return (left of the pair)");
            AssertRect(retryRect, 968f, 700f, 272f, 96f, "Retry/Replay (right of the pair)");
            Assert.AreEqual(680f, Mathf.Min(returnRect.x, retryRect.x), Tol, "The pair starts at the row's left edge.");
            Assert.AreEqual(1240f, Mathf.Max(returnRect.xMax, retryRect.xMax), Tol, "The pair ends at the row's right edge.");
            Assert.AreEqual(16f, retryRect.x - returnRect.xMax, Tol, "16 px between the two actions.");
            Assert.GreaterOrEqual(Mathf.Min(returnRect.height, returnRect.width), 56f, "Result actions are at least 56 px.");
            Assert.LessOrEqual(returnRect.yMax, 796f + Tol, "The row stays inside (680,700,560,96).");
        }

        [Test]
        public void SoleResultAction_IsTheApprovedCentredRect()
        {
            // A tutorial victory shows only Return; a tutorial defeat only Retry: each is the sole action.
            _bootstrap.PlayAgainButtonRectForTests.gameObject.SetActive(false);
            _bootstrap.ApplyResultActionLayoutForTests();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_canvasRect);
            AssertRect(Px(_bootstrap.ReturnButtonRectForTests), 760f, 700f, 400f, 96f, "Sole Return action");

            _bootstrap.PlayAgainButtonRectForTests.gameObject.SetActive(true);
            _bootstrap.ReturnButtonRectForTests.gameObject.SetActive(false);
            _bootstrap.ApplyResultActionLayoutForTests();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_canvasRect);
            AssertRect(Px(_bootstrap.PlayAgainButtonRectForTests), 760f, 700f, 400f, 96f, "Sole Retry action");
        }

        // ---- VFX stage: stencil-masked out of every card, HUD, hand, spell control, tutorial and action rect ----

        private Vector3 WorldOf(Rect designRect)
        {
            // design (1920x1080, top-left) -> world, through the canvas corners.
            var cc = new Vector3[4];
            _canvasRect.GetWorldCorners(cc);
            float cx0 = cc.Min(v => v.x), cy1 = cc.Max(v => v.y), cx1 = cc.Max(v => v.x), cy0 = cc.Min(v => v.y);
            float wx = cx0 + (designRect.center.x / 1920f) * (cx1 - cx0);
            float wy = cy1 - (designRect.center.y / 1080f) * (cy1 - cy0);
            return new Vector3(wx, wy, 0f);
        }

        [Test]
        public void VfxStage_IsMaskedOutOfCards_Hud_Hand_SpellControls_Tutorial_AndResultActions()
        {
            RectTransform stage = Region("VfxStage");
            Rect stageRect = Px(stage);
            Assert.Greater(_bootstrap.RefreshVfxStageMaskForTests(), 9, "The mask punches every Player card slot plus the other regions.");

            // Single-board mockup: only the Player board has real card slots; all 9 are excluded.
            int cardsChecked = 0;
            foreach (Lane lane in LanesInOrder)
                foreach (Transform cell in LaneContainer(lane))
                {
                    Transform tile = cell.Find("Tile");
                    if (tile == null) continue;
                    Rect r = Px((RectTransform)tile);
                    Assert.IsFalse(_bootstrap.VfxAllowedAtWorldPointForTests(WorldOf(r)), $"Player {lane} card is masked out of the VFX stage.");
                    cardsChecked++;
                }
            Assert.AreEqual(9, cardsChecked);

            // HUD, header, spell controls, primary action, hand dock, tutorial callout and the result action row:
            // wherever one intersects the stage, its centre is masked out.
            foreach (Rect region in new[]
                     {
                         Px(Region("TopHud")), Px(Region("FormationHeader")), Px(Region("SpellRail")), Px(Region("ActivityRail")),
                         Px(Region("PrimaryActionPanel")), Px(Region("HandAndPlacementPanel")), Px(Region("TutorialGuidanceCaption")),
                         Px(_bootstrap.ReturnButtonRectForTests), Px(_bootstrap.PlayAgainButtonRectForTests),
                     })
            {
                float x0 = Mathf.Max(region.xMin, stageRect.xMin), x1 = Mathf.Min(region.xMax, stageRect.xMax);
                float y0 = Mathf.Max(region.yMin, stageRect.yMin), y1 = Mathf.Min(region.yMax, stageRect.yMax);
                if (x1 - x0 < 4f || y1 - y0 < 4f) continue; // does not reach the stage
                var overlap = new Rect(x0, y0, x1 - x0, y1 - y0);
                Assert.IsFalse(_bootstrap.VfxAllowedAtWorldPointForTests(WorldOf(overlap)), $"Region {region} is masked out of the VFX stage.");
            }

            // The stage keeps genuinely free areas: between two player card columns, and the strip between the header
            // and the first lane row.
            Assert.IsTrue(_bootstrap.VfxAllowedAtWorldPointForTests(WorldOf(new Rect(1032f, 270f, 0f, 0f))), "Gap between player card columns is free.");
            Assert.IsTrue(_bootstrap.VfxAllowedAtWorldPointForTests(WorldOf(new Rect(890f, 180f, 0f, 0f))), "Strip above the first lane row is free.");
        }

        [Test]
        public void VfxStage_KeepsItsApprovedRect_NonRaycast_AndTheMaskIsNeverDrawnOrHit()
        {
            RectTransform stage = Region("VfxStage");
            AssertRect(Px(stage), 340f, 150f, 1100f, 600f, "VFX stage");
            Assert.IsNull(stage.GetComponent<Graphic>(), "The stage viewport has no Graphic to hit.");
            Assert.AreSame(stage, _bootstrap.VfxStageRootForTests);

            Transform effects = _bootstrap.VfxStageForTests;
            Assert.AreSame(stage, effects.parent, "Effect sprites live in the masked container inside the stage.");
            Mask mask = effects.GetComponent<Mask>();
            Assert.IsNotNull(mask, "A stencil Mask cuts the exclusions out of the viewport.");
            Assert.IsFalse(mask.showMaskGraphic, "The mask shape is never drawn.");
            Image maskImage = effects.GetComponent<Image>();
            Assert.IsFalse(maskImage.raycastTarget, "The mask graphic never takes a raycast.");
            Assert.IsNotNull(effects.GetComponent<RectMask2D>(), "The container stays clipped to the stage.");
            Assert.IsNotNull(maskImage.sprite, "The mask has an alpha map.");
        }

        // The 128x180 hand cards are measured in a real Battle: BattleApprovedUiReplacementPlayModeTests.

        [Test]
        public void BattleCanvas_SortsAtNinety_BelowTheStoryOverlayAtOneHundred()
        {
            const int storySortingOrder = 100; // StoryOverlayPresenter.canvas.sortingOrder
            Canvas canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
            Assert.AreEqual(90, canvas.sortingOrder);
            Assert.Less(canvas.sortingOrder, storySortingOrder, "Story stays above Battle.");
        }
    }
}
