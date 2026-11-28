using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Combat;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The approved Battle UI replacement in a real Battle entered from Home: the hand strip's 128x180
    /// cards with 16 px gaps, the clipped non-raycast VFX stage at its approved rect, the primary action
    /// staying tappable while an effect is on screen, and Battle (90) staying under Story (100).
    /// </summary>
    public class BattleApprovedUiReplacementPlayModeTests
    {
        private const float Tol = 1.6f;
        private bool _reduceMotionBefore;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDApprovedUi_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            BattleEntryPlayModeTests.DestroyEverythingBootstrapMade();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && System.IO.Directory.Exists(_scratchSaveDir))
                System.IO.Directory.Delete(_scratchSaveDir, recursive: true);
            typeof(GameBootstrapLoader).GetMethod("Bootstrap", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
        }

        private static IEnumerator EnterBattle(System.Action<GameBootstrap> ready, bool reduceMotion = false)
        {
            BattleEntryPlayModeTests.SaveProfile(reduceMotion);
            yield return BattleEntryPlayModeTests.BootLikeProduction();
            BattleEntryPlayModeTests.RealClick(GameObject.Find("Btn_Continue"), "the Continue button");
            yield return BattleEntryPlayModeTests.WaitUntil(() => Object.FindFirstObjectByType<HomePagePresenter>() != null, 60, "Home to be built");
            HomePagePresenter home = Object.FindFirstObjectByType<HomePagePresenter>();
            yield return null;
            home.OnToBattleClickedForTests();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            yield return BattleEntryPlayModeTests.WaitUntil(() => bootstrap.BattleCanvasVisibleForTests, 60, "Battle to become visible");
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            ready(bootstrap);
        }

        /// <summary>The rect in the canvas's own design units (fixed-size parts such as the 128x180 cards are exact
        /// in any window shape) and as a 0..1 fraction of the canvas (anchored regions scale with the window).</summary>
        private static Rect Design(RectTransform r, out Rect fraction)
        {
            RectTransform canvasRect = (RectTransform)r.GetComponentInParent<Canvas>().rootCanvas.transform;
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var local = c.Select(v => canvasRect.InverseTransformPoint(v)).ToArray();
            Rect cr = canvasRect.rect;
            float x0 = local.Min(v => v.x), x1 = local.Max(v => v.x), y0 = local.Min(v => v.y), y1 = local.Max(v => v.y);
            fraction = new Rect((x0 - cr.xMin) / cr.width, (cr.yMax - y1) / cr.height, (x1 - x0) / cr.width, (y1 - y0) / cr.height);
            return new Rect(x0 - cr.xMin, cr.yMax - y1, x1 - x0, y1 - y0);
        }

        private static void AssertFraction(Rect f, float x, float y, float w, float h, string what)
        {
            // The handoff's 1920x1080 rect as fractions of the canvas; 0.002 = ~2 px at 1080.
            Assert.AreEqual(x / 1920f, f.x, 0.002f, what + " x");
            Assert.AreEqual(y / 1080f, f.y, 0.002f, what + " y");
            Assert.AreEqual(w / 1920f, f.width, 0.002f, what + " width");
            Assert.AreEqual(h / 1080f, f.height, 0.002f, what + " height");
        }

        [UnityTest]
        public IEnumerator LiveBattle_HandStrip_And_VfxStage_MatchTheApprovedRects()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);

            Canvas canvas = bootstrap.CanvasRaycasterForTests.GetComponent<Canvas>();
            Assert.AreEqual(90, canvas.sortingOrder, "Battle sorts at 90...");
            Assert.Less(canvas.sortingOrder, 100, "...below the Story overlay at 100.");

            RectTransform root = bootstrap.BattlePresentationRootForTests;
            // Real fix 2026-09-23 (LiveBattle_HandStrip_And_VfxStage_MatchTheApprovedRects): a large hand
            // (9 cards) at the scaled-down floor needs the HorizontalLayoutGroup to reposition every card
            // from its pre-set sizeDelta - EnterBattle's own Canvas.ForceUpdateCanvases() does not walk
            // nested layout groups the same way ForceRebuildLayoutImmediate does (see ActionWell_...'s and
            // UnequippedSpellRows_...'s own identical rebuild loops in this codebase), so the last card's
            // position could still reflect a stale pre-rebuild layout pass when this test measured it.
            foreach (RectTransform rt in root.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Design((RectTransform)bootstrap.VfxStageRootForTests, out Rect stageFraction);
            AssertFraction(stageFraction, 340f, 150f, 1100f, 600f, "VFX stage");
            Assert.IsNotNull(bootstrap.VfxStageRootForTests.GetComponent<RectMask2D>(), "The stage clips.");
            Assert.IsNull(bootstrap.VfxStageRootForTests.GetComponent<Graphic>(), "The stage viewport takes no raycast.");
            Assert.IsFalse(bootstrap.VfxStageForTests.GetComponent<Image>().raycastTarget, "The mask graphic takes no raycast.");

            Transform row = root.Find("HandAndPlacementPanel/HandRow");
            Assert.IsNotNull(row);
            Rect strip = Design((RectTransform)row, out _);
            int handCount = bootstrap.Battle.PlayerState.Hand.Count;
            Rect dock = Design((RectTransform)root.Find("HandAndPlacementPanel"), out _);
            float expectedStrip = Mathf.Min(GameBootstrap.HandStripWidthFor(handCount), dock.width - 148f - 8f);
            Assert.AreEqual(expectedStrip, strip.width, Tol, "Hand strip width for this hand (capped by the dock in a narrow window)");
            Assert.AreEqual(180f, strip.height, Tol, "Hand strip height");
            Assert.AreEqual(704f, GameBootstrap.HandStripWidthFor(5), 0.01f, "Five cards use the approved 704 px strip.");
            Assert.AreEqual(704f, GameBootstrap.HandStripWidthFor(3), 0.01f);
            Assert.LessOrEqual(strip.xMax, dock.xMax + Tol, "The strip stays inside the hand dock.");

            List<RectTransform> cards = row.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => (RectTransform)t)
                .OrderBy(c => Design(c, out _).x).ToList();
            Assert.GreaterOrEqual(cards.Count, 2, "A starting hand of at least two cards is dealt in Formation.");
            float gap = handCount > 5 ? 4f : 16f;
            // The approved 128x180 frame. Only a window too narrow for the whole hand (the strip is capped by
            // the dock) scales the frame down, never below 0.45 (RefreshHand's own floor, widened 2026-09-23
            // to match CreateCardButton's already-established minimum - a large hand in a narrow dock could
            // need more shrink than 0.6 allowed to still fit inside the strip), and the hand always fits
            // inside the strip.
            bool fitsAtFullSize = handCount * 128f + (handCount - 1) * gap <= strip.width + Tol;
            foreach (RectTransform card in cards)
            {
                // Layout size (rect), not the drawn size: a card's press/selection pop scales it transiently.
                if (fitsAtFullSize) Assert.AreEqual(128f, card.rect.width, Tol, $"{card.name} frame width");
                else Assert.That(card.rect.width, Is.InRange(128f * 0.45f - Tol, 128f + Tol), $"{card.name} scaled frame width");
                Assert.AreEqual(180f, card.rect.height, Tol, $"{card.name} frame height");
            }
            Assert.LessOrEqual(Design(cards[cards.Count - 1], out _).xMax, strip.xMax + 6f, "The hand fits inside the strip (a card press/selection pop may add a few px).");
            // Layout positions (row-local), not drawn corners: a card's press/selection pop scales it transiently.
            float Left(RectTransform c) => c.localPosition.x - c.pivot.x * c.rect.width;
            for (int i = 1; i < cards.Count; i++)
                Assert.AreEqual(gap, Left(cards[i]) - (Left(cards[i - 1]) + cards[i - 1].rect.width), Tol, "Gap between hand cards (16 px up to five cards, 4 px for a larger hand).");
            Assert.AreEqual(0f, Left(cards[0]), Tol, "The first card starts at the strip's left edge.");
        }

        [UnityTest]
        public IEnumerator LiveBattle_SingleBoard_Has9PlayerSlotsAtTheApprovedCentres_WithPhaseGatedTargeting()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);

            Lane[] lanes = { Lane.Front, Lane.Middle, Lane.Back };
            float[] rowTops = { 174f, 342f, 510f };
            int slots = 0;
            for (int l = 0; l < 3; l++)
            {
                Transform container = bootstrap.PlayerLaneSlotForTests(lanes[l]);
                Design((RectTransform)container, out Rect rowFraction);
                // The region is 1246 px wide and the lane row 152 px high (as canvas fractions).
                Assert.AreEqual(152f / 1080f, rowFraction.height, 0.003f, $"Player {lanes[l]} lane row height");
                Assert.AreEqual(rowTops[l] / 1080f, rowFraction.y, 0.003f, $"Player {lanes[l]} lane row top");
                Assert.AreEqual(1246f / 1920f, rowFraction.width, 0.004f, $"Player {lanes[l]} region width");

                var tiles = new List<RectTransform>();
                foreach (Transform cell in container) { Transform t = cell.Find("Tile"); if (t != null) tiles.Add((RectTransform)t); }
                Assert.AreEqual(3, tiles.Count, $"Player {lanes[l]} shows exactly three slots.");
                for (int c = 0; c < 3; c++)
                {
                    Rect f;
                    Rect tileDesign = Design(tiles[c], out f);
                    // The exact 1920x1080 centres are asserted in BattleApprovedUiReplacementLayoutTests. On this window
                    // (any shape) the slots stay in one evenly spaced, centred, non-overlapping row inside the region.
                    Rect rowDesign = Design((RectTransform)container, out _);
                    Assert.GreaterOrEqual(tileDesign.x, rowDesign.x - Tol, $"Player {lanes[l]} slot {c + 1} stays inside its region");
                    Assert.LessOrEqual(tileDesign.xMax, rowDesign.xMax + Tol, $"Player {lanes[l]} slot {c + 1} stays inside its region");
                    if (c == 1) Assert.AreEqual(rowDesign.center.x, tileDesign.center.x, 2.5f, $"Player {lanes[l]} middle slot is the region's centre");
                    // The row's HorizontalLayoutGroup always divides its real rect into 3 equal thirds
                    // (flexibleWidth), on any window - the region's own thirds are the exact placement.
                    float expectedX = rowDesign.x + rowDesign.width * (2 * c + 1) / 6f;
                    Assert.AreEqual(expectedX, tileDesign.center.x, 2.5f, $"Player {lanes[l]} slot {c + 1} centre x");
                    if (c > 0) Assert.Greater(tileDesign.x, Design(tiles[c - 1], out _).xMax - Tol, $"Player {lanes[l]} slots never overlap");
                    Assert.AreEqual((rowTops[l] + 76f) / 1080f, f.center.y, 0.003f, $"Player {lanes[l]} slot {c + 1} centre y");
                    Assert.AreEqual(108f, tiles[c].rect.width, Tol, "card width");
                    Assert.AreEqual(152f, tiles[c].rect.height, Tol, "card height");
                    Assert.IsFalse(tiles[c].GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), "A slot visual never takes a hit.");
                    slots++;
                }

                // Single-board mockup: the Enemy lane has no card tiles - just its own lane name.
                Transform enemyContainer = bootstrap.EnemyLaneSlotForTests(lanes[l]);
                int enemyTiles = 0;
                foreach (Transform cell in enemyContainer) if (cell.Find("Tile") != null) enemyTiles++;
                Assert.AreEqual(0, enemyTiles, $"Enemy {lanes[l]} has no card tiles.");
            }
            Assert.AreEqual(9, slots, "The Player 3x3 board; the Enemy board is removed.");

            // Phase-gated targeting ownership: in Formation the player lanes own placement and the enemy lanes are
            // not targetable at all.
            foreach (Lane lane in lanes)
            {
                Assert.IsTrue(bootstrap.PlayerLaneSlotForTests(lane).GetComponent<Button>().interactable, $"Player {lane} places in Formation.");
                Assert.IsFalse(bootstrap.EnemyLaneSlotForTests(lane).GetComponent<Button>().interactable, $"Enemy {lane} is not targetable in Formation.");
            }

            // Every hit is at least 56 screen px: the lane container is the hit owner, so measure it on this screen.
            RectTransform canvasRect = (RectTransform)bootstrap.CanvasRaycasterForTests.transform;
            float scale = bootstrap.CanvasRaycasterForTests.GetComponent<Canvas>().scaleFactor;
            foreach (Lane lane in lanes)
            {
                RectTransform hit = (RectTransform)bootstrap.PlayerLaneSlotForTests(lane);
                Assert.GreaterOrEqual(hit.rect.height * scale, 56f, "A lane hit is at least 56 px tall on this screen.");
                Assert.GreaterOrEqual(hit.rect.width * scale, 56f, "A lane hit is at least 56 px wide on this screen.");
            }
        }

        [UnityTest]
        public IEnumerator LiveCast_EffectIsMaskedOutOfCards_Hud_Hand_TutorialAndResultActions_AndStaysNonRaycast()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = false;

            bootstrap.PlayCastImpactForTests(AvatarSpell.CreateCatalog()[0], Lane.Front);
            Assert.AreEqual(1, bootstrap.PresentationEffectCountForTests);
            Image effect = bootstrap.PresentationEffectObjectsForTests[0].GetComponent<Image>();
            Assert.IsFalse(effect.raycastTarget, "The effect never takes a hit.");
            Assert.AreSame(bootstrap.VfxStageForTests, effect.transform.parent, "The effect lives in the masked container.");
            Assert.IsNotNull(bootstrap.VfxStageForTests.GetComponent<Mask>(), "A stencil mask excludes the protected rects.");

            // Single-board mockup: only the Player board has real card slots; the result action pair and the
            // primary action are also excluded from the stage.
            int cards = 0;
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
                foreach (Transform cell in bootstrap.PlayerLaneSlotForTests(lane))
                {
                    Transform tile = cell.Find("Tile");
                    if (tile == null) continue;
                    var corners = new Vector3[4];
                    ((RectTransform)tile).GetWorldCorners(corners);
                    Vector3 centre = (corners[0] + corners[2]) * 0.5f;
                    Assert.IsFalse(bootstrap.VfxAllowedAtWorldPointForTests(centre), "A card is masked out of the VFX stage.");
                    cards++;
                }
            Assert.AreEqual(9, cards, "All 9 Player slots are protected.");

            foreach (RectTransform actionRect in new[] { bootstrap.ReturnButtonRectForTests, bootstrap.PlayAgainButtonRectForTests })
            {
                var corners = new Vector3[4];
                actionRect.GetWorldCorners(corners);
                Assert.IsFalse(bootstrap.VfxAllowedAtWorldPointForTests((corners[0] + corners[2]) * 0.5f), "Result actions are masked out of the VFX stage.");
            }
        }

        [UnityTest]
        public IEnumerator Compact960_LiveRaycast_PlayerSlotChildrenHit_EnemyAndLaneRowsDoNot()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            bootstrap.ApplyBattleLayoutProfileForTests(960, 540);
            Assert.AreEqual(BattleLayoutProfile.Compact960, bootstrap.LayoutProfileForTests);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();

            GraphicRaycaster raycaster = bootstrap.CanvasRaycasterForTests;
            EventSystem eventSystem = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
            System.Func<Vector3, List<RaycastResult>> raycastAt = world =>
            {
                var pointer = new PointerEventData(eventSystem) { position = world };
                var hits = new List<RaycastResult>();
                raycaster.Raycast(pointer, hits);
                return hits;
            };

            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
            {
                // Player: the slot's own hit child is what a tap lands on (not the lane row).
                Transform playerCell = bootstrap.PlayerLaneSlotForTests(lane).GetChild(0);
                Transform playerHit = playerCell.Find("SlotHit");
                Assert.IsNotNull(playerHit, "A player slot has its own hit child at 960x540.");
                var corners = new Vector3[4];
                ((RectTransform)playerHit).GetWorldCorners(corners);
                List<RaycastResult> playerHits = raycastAt((corners[0] + corners[2]) * 0.5f);
                Assert.IsTrue(playerHits.Count > 0 && playerHits[0].gameObject == playerHit.gameObject, $"Player {lane}: the tap lands on the slot hit child.");
                Assert.IsFalse(playerHits.Any(h => h.gameObject == bootstrap.PlayerLaneSlotForTests(lane).gameObject), $"Player {lane}: the lane row never takes a hit.");

                // Enemy: single-board mockup - there is no card board, so no card slot to tap. Its own lane chip
                // (the container itself) does not raycast outside armed spell targeting either.
                RectTransform enemyContainer = (RectTransform)bootstrap.EnemyLaneSlotForTests(lane);
                enemyContainer.GetWorldCorners(corners);
                List<RaycastResult> enemyHits = raycastAt((corners[0] + corners[2]) * 0.5f);
                Assert.IsFalse(enemyHits.Any(h => h.gameObject == enemyContainer.gameObject),
                    $"Enemy {lane}: the lane chip does not raycast outside armed spell targeting.");
            }
        }

        [UnityTest]
        public IEnumerator SpellEffectOverTheBoard_NeverBlocksThePrimaryAction()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b);
            MotionPolicy.ReduceMotion = false;
            bootstrap.AutoFormationForTests();
            yield return null;

            // A full-motion effect sits in the stage over the board while the real Start Battle tap lands.
            bootstrap.PlayCastImpactForTests(AvatarSpell.CreateCatalog()[0], Lane.Front);
            Assert.AreEqual(1, bootstrap.PresentationEffectCountForTests);
            Button start = bootstrap.CanvasRaycasterForTests.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b => b.GetComponentInChildren<Text>() != null && b.GetComponentInChildren<Text>().text == bootstrap.PrimaryActionLabelForTests);
            Assert.IsNotNull(start, "Start Battle exists in the action well.");
            BattleEntryPlayModeTests.RealClick(start.gameObject, "the Start Battle button");
            yield return null;
            Assert.AreEqual(BattlePhase.Combat, bootstrap.Battle.Phase, "The tap reached Start Battle through the effect.");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_KeepsTheSameStageAndHandGeometry()
        {
            GameBootstrap bootstrap = null;
            yield return EnterBattle(b => bootstrap = b, reduceMotion: true);
            Assert.IsTrue(MotionPolicy.ReduceMotion, "Setup: the saved setting reaches MotionPolicy.");

            Design((RectTransform)bootstrap.VfxStageRootForTests, out Rect stageFraction);
            AssertFraction(stageFraction, 340f, 150f, 1100f, 600f, "VFX stage (Reduced Motion)");

            bootstrap.PlayCastImpactForTests(AvatarSpell.CreateCatalog()[0], Lane.Front);
            Image effect = bootstrap.PresentationEffectObjectsForTests.Last().GetComponent<Image>();
            Assert.IsTrue(effect.sprite.name.EndsWith("_Static"), "Reduced Motion shows the static companion.");
            Assert.AreSame(bootstrap.VfxStageForTests, effect.transform.parent);
        }
    }
}
