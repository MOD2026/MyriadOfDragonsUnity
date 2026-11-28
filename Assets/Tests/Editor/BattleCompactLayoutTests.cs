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
    /// The live Battle root under the frozen compact profiles (1280x720 and 960x540): regions land on the handoff's
    /// screen-pixel rects, all 18 slot centres and card footprints hold, hit ownership is per-slot at 960x540 and
    /// phase-gated everywhere. Presentation only: no rule, timing, damage, reward or Save is read or changed.
    /// </summary>
    public class BattleCompactLayoutTests
    {
        private const float Tol = 1.6f;
        private static readonly Lane[] LanesInOrder = { Lane.Front, Lane.Middle, Lane.Back };
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private GameBootstrap _bootstrap;
        private RectTransform _canvasRect;
        private RectTransform _root;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDCompactLayout_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("CompactLayout_Bootstrap");
            _spawned.Add(go);
            _bootstrap = go.AddComponent<GameBootstrap>();
            _bootstrap.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);

            GameObject canvasGo = GameObject.Find("Canvas");
            _canvasRect = canvasGo.GetComponent<RectTransform>();
            _canvasRect.sizeDelta = new Vector2(1920f, 1080f);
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

        private void Rebuild()
        {
            foreach (RectTransform rt in _canvasRect.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_canvasRect);
        }

        private void Apply(int w, int h)
        {
            _bootstrap.ApplyBattleLayoutProfileForTests(w, h);
            Rebuild();
        }

        /// <summary>Rect in SCREEN px of a w x h screen (canvas design units scaled uniformly), top-left origin.</summary>
        private Rect Screen(RectTransform r, int w)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var cc = new Vector3[4];
            _canvasRect.GetWorldCorners(cc);
            float cx0 = cc.Min(v => v.x), cy1 = cc.Max(v => v.y), cw = cc.Max(v => v.x) - cx0;
            float k = w / cw; // canvas world units -> screen px
            float x0 = c.Min(v => v.x), x1 = c.Max(v => v.x), y0 = c.Min(v => v.y), y1 = c.Max(v => v.y);
            return new Rect((x0 - cx0) * k, (cy1 - y1) * k, (x1 - x0) * k, (y1 - y0) * k);
        }

        private RectTransform Region(string name)
        {
            Transform t = _root.Find(name);
            Assert.IsNotNull(t, $"Region '{name}' must exist.");
            return (RectTransform)t;
        }

        private static void AssertRect(Rect actual, Rect expected, string what)
        {
            Assert.AreEqual(expected.x, actual.x, Tol, $"{what}: x");
            Assert.AreEqual(expected.y, actual.y, Tol, $"{what}: y");
            Assert.AreEqual(expected.width, actual.width, Tol, $"{what}: width");
            Assert.AreEqual(expected.height, actual.height, Tol, $"{what}: height");
        }

        private static readonly (int w, int h, BattleLayoutProfile p)[] Profiles =
        {
            (1280, 720, BattleLayoutProfile.Compact1280), (960, 540, BattleLayoutProfile.Compact960),
        };

        [Test]
        public void Regions_LandOnTheFrozenCompactRects()
        {
            foreach ((int w, int h, BattleLayoutProfile p) in Profiles)
            {
                Apply(w, h);
                Assert.AreEqual(p, _bootstrap.LayoutProfileForTests);
                foreach (string region in new[]
                         {
                             "TopHud", "PlayerHud", "PhaseHud", "EnemyHud", "FormationHeader", "HandAndPlacementPanel", "VfxStage",
                             "LaneLabel_Front", "LaneLabelPlayer_Front", "LaneLabel_Back", "LaneLabelPlayer_Back",
                             // Single-board authority (2026-09-22): no Enemy board/totals region exists any more; the
                             // enemy is the deck-stack visual and its one presenter-owned targeting child.
                             "LaneTotal_Player_Front", "LaneTotal_Player_Back",
                             "LeftActionRail", "EnemyDeckStack", "EnemyTargetingChild",
                             // fd7a750a made the Battle HUD identity-neutral; the old Vorthaga
                             // health region was intentionally removed, while EnemyHud remains
                             // the stable opposing-status anchor asserted above.
                             "ResultOverlay/ResultPanel",
                         })
                {
                    Assert.IsTrue(BattleLayoutProfiles.TryGetRect(p, region, out Rect expected));
                    AssertRect(Screen(Region(region), w), expected, $"{p} {region}");
                }
                // P2533: on the arena board a lane is a COLUMN of three rings; its container is the column's bounding box (the Compact table's pre-arena rows no longer apply): it must hold its three ring tiles.
                foreach (Lane lane in LanesInOrder)
                {
                    Rect row = Screen(Region($"BoardRow_Player_{lane}"), w); float k = w / 1920f;
                    for (int slot = 0; slot < 3; slot++)
                    {
                        Rect tile = BattleFormationV3Layout.Tile(lane, slot);
                        Assert.GreaterOrEqual(tile.center.x * k, row.xMin - 1.5f, $"{p} {lane} slot {slot + 1} is inside its lane column (x)");
                        Assert.LessOrEqual(tile.center.x * k, row.xMax + 1.5f, $"{p} {lane} slot {slot + 1} is inside its lane column (x)");
                        Assert.GreaterOrEqual(tile.center.y * k, row.yMin - 1.5f, $"{p} {lane} slot {slot + 1} is inside its lane column (y)");
                        Assert.LessOrEqual(tile.center.y * k, row.yMax + 1.5f, $"{p} {lane} slot {slot + 1} is inside its lane column (y)");
                    }
                    Assert.Greater(BattleFormationV3Layout.LanePitch(lane), 1f, $"{lane} lane pitch is positive");
                }
                Assert.IsFalse(Region("ActivityRail").gameObject.activeSelf, $"{p} has no combat activity rail.");
                // Single-board authority (2026-09-22): no Enemy board/totals region exists any more.
                Assert.IsNull(GameObject.Find("LaneTotal_Enemy_Front"));
                Assert.IsNull(GameObject.Find("BoardRow_Enemy_Front"));
            }
        }

        [Test]
        public void All9PlayerSlots_KeepTheirFrozenCentres_AndCardFootprints_InEveryProfile()
        {
            foreach ((int w, int h, BattleLayoutProfile p) in Profiles)
            {
                Apply(w, h);
                float scale = w / 1920f;
                int measured = 0;
                for (int lane = 0; lane < 3; lane++)
                {
                    Transform container = _bootstrap.PlayerLaneSlotForTests(LanesInOrder[lane]);
                    var tiles = new List<RectTransform>();
                    foreach (Transform cell in container) { Transform t = cell.Find("Tile"); if (t != null) tiles.Add((RectTransform)t); }
                    Assert.AreEqual(3, tiles.Count, $"{p} Player {LanesInOrder[lane]} shows three slots.");
                    for (int col = 0; col < 3; col++)
                    {
                        Rect arenaTile = BattleFormationV3Layout.Tile(LanesInOrder[lane], col);      // P2533: the unit stands on its ring tile (lane = column, slot = row), the same tile in every profile (the Compact slot centres of the pre-arena board no longer apply)
                        Vector2 expected = arenaTile.center * scale;
                        Rect r = Screen(tiles[col], w);
                        Assert.AreEqual(expected.x, r.center.x, 1.5f, $"{p} Player {LanesInOrder[lane]} slot {col + 1} centre x");
                        Assert.AreEqual(expected.y, r.center.y, 1.5f, $"{p} Player {LanesInOrder[lane]} slot {col + 1} centre y");
                        // 108x152 design units: the handoff's 72x101 (1280) / 56x76 (960, hit clamped to >= 56).
                        Vector2 footprint = BattleFormationV3Layout.LaneCardSize(LanesInOrder[lane]);      // P2533: the lane's own card footprint on the ring tile
                        Assert.AreEqual(footprint.x * scale, r.width, 2.1f, $"{p} card width");
                        Assert.AreEqual(footprint.y * scale, r.height, 2.1f, $"{p} card height");
                        measured++;
                    }

                    // Single-board mockup: the Enemy lane has no card tiles - just its own lane name.
                    Transform enemyContainer = _bootstrap.EnemyLaneSlotForTests(LanesInOrder[lane]);
                    int enemyTiles = 0;
                    foreach (Transform cell in enemyContainer) if (cell.Find("Tile") != null) enemyTiles++;
                    Assert.AreEqual(0, enemyTiles, $"{p} Enemy {LanesInOrder[lane]} has no card tiles.");
                }
                Assert.AreEqual(9, measured, "Exactly 9 Player card slots; the Enemy board is removed.");
            }
        }

        [Test]
        public void Compact960_OnlyIndividualSlotChildrenRaycast_TheLaneRowNever()
        {
            Apply(960, 540);
            _bootstrap.Battle.DealFormationHand(_bootstrap.Battle.PlayerState);
            _bootstrap.RefreshAllForTests();
            Rebuild();

            foreach (Lane lane in LanesInOrder)
            {
                (bool rowP, int slotsP, int onP) = _bootstrap.LaneHitStateForTests(false, lane);
                Assert.IsFalse(rowP, $"Player {lane} lane row never raycasts at 960x540.");
                Assert.AreEqual(3, slotsP, $"Player {lane} has one hit child per slot.");
                Assert.AreEqual(3, onP, $"Player {lane} slots raycast for Formation placement.");

                // Single-board mockup: the Enemy lane has no card slots to subdivide, at any profile - it is
                // always its own hit owner (false here, before anything arms it).
                (bool rowE, int slotsE, int onE) = _bootstrap.LaneHitStateForTests(true, lane);
                Assert.IsFalse(rowE, $"Enemy {lane} lane row never raycasts outside armed targeting.");
                Assert.AreEqual(0, slotsE, $"Enemy {lane} has no per-slot hit children: there are no card slots to subdivide.");
                Assert.AreEqual(0, onE, $"Enemy {lane} slots do not raycast outside armed spell targeting.");
            }

            // Every per-slot hit (Player board only - the Enemy lane has none) is at least 56 screen px in both
            // directions and stays inside its lane row.
            foreach (Lane lane in LanesInOrder)
            {
                Transform container = _bootstrap.PlayerLaneSlotForTests(lane);
                Rect row = Screen((RectTransform)container, 960);
                foreach (Transform cell in container)
                {
                    Rect hit = Screen((RectTransform)cell.Find("SlotHit"), 960);
                    Assert.GreaterOrEqual(hit.width, 56f, "Slot hit width >= 56 px");
                    Assert.GreaterOrEqual(hit.height, 56f - 0.5f, "Slot hit height >= 56 px");
                    Assert.GreaterOrEqual(hit.xMin, row.xMin - 0.5f); Assert.LessOrEqual(hit.xMax, row.xMax + 0.5f);
                    Assert.GreaterOrEqual(hit.yMin, row.yMin - 0.5f); Assert.LessOrEqual(hit.yMax, row.yMax + 0.5f);
                }
            }
        }

        [Test]
        public void EnemyCards_RaycastOnlyWhileASpellIsArmedAgainstTheEnemy_InEveryProfile()
        {
            foreach ((int w, int h) in new[] { (1920, 1080), (1280, 720), (960, 540) })
            {
                _bootstrap.ApplyBattleLayoutProfileForTests(w, h);
                Rebuild();
                bool perSlot = w == 960;

                foreach (Lane lane in LanesInOrder)
                {
                    (bool row, _, int on) = _bootstrap.LaneHitStateForTests(true, lane);
                    Assert.IsFalse(row, $"{w}: enemy {lane} does not raycast before targeting.");
                    Assert.AreEqual(0, on, $"{w}: no enemy slot raycasts before targeting.");
                }

                // Lock a survivable formation, give the Avatar Energy and arm Firestorm (enemy-targeted).
                BattleController controller = _bootstrap.Battle;
                var card = Card.FromData(new CardData { id = "compact_card", name = "Compact Card", art_file = "x.png", element = "Andras", type = "warrior", rarity = 1 });
                var economy = new BattleController.MatchEconomy(resourceCap: 20, turn1Resource: 20, startingAvatarHealth: 100000);
                controller.StartMatch(new List<Card> { card }, new List<Card> { card }, economy, economy);
                controller.DealFormationHand(controller.PlayerState);
                controller.DealFormationHand(controller.EnemyState);
                Assert.IsTrue(controller.TryPlayCard(controller.PlayerState, controller.PlayerState.Hand.First(), Lane.Front));
                Assert.IsTrue(controller.ConfirmFormation());
                controller.SetEnergyForTests(60);
                _bootstrap.RefreshAllForTests();
                Rebuild();

                foreach (Lane lane in LanesInOrder)
                {
                    (bool row, int slots, int on) = _bootstrap.LaneHitStateForTests(true, lane);
                    Assert.IsFalse(row || on > 0, $"{w}: Combat without targeting keeps enemy {lane} non-raycast.");
                }

                _bootstrap.SpellTappedForTests(0);
                Rebuild();
                foreach (Lane lane in LanesInOrder)
                {
                    // Single-board mockup: the Enemy lane has no card slots to subdivide at any profile (unlike the
                    // Player board), so it is always its own hit owner while armed, including at 960x540.
                    (bool row, int slots, int on) = _bootstrap.LaneHitStateForTests(true, lane);
                    Assert.IsTrue(row, $"{w}: the enemy {lane} lane owns the hit while armed.");
                    Assert.AreEqual(0, slots, $"{w}: the enemy {lane} lane has no per-slot hit children.");
                }

                _bootstrap.CancelSpellTargetingForTests();
                foreach (Lane lane in LanesInOrder)
                {
                    (bool row, _, int on) = _bootstrap.LaneHitStateForTests(true, lane);
                    Assert.IsFalse(row || on > 0, $"{w}: cancelling targeting returns enemy {lane} to non-raycast.");
                }
            }
        }

        [Test]
        public void SharedSpellPrimaryRegion_HasOneOwnerAtATime_InCompactProfiles_AndBothInFull()
        {
            Apply(1920, 1080);
            Assert.IsTrue(Region("SpellRail").gameObject.activeSelf && Region("PrimaryActionPanel").gameObject.activeSelf, "Full keeps both panels.");

            foreach ((int w, int h, BattleLayoutProfile p) in Profiles)
            {
                Apply(w, h);
                // Formation: the primary action owns the shared region.
                Assert.AreEqual(BattlePhase.Formation, _bootstrap.Battle.Phase);
                Assert.IsFalse(Region("SpellRail").gameObject.activeSelf, $"{p}: spell rows are hidden in Formation.");
                Assert.IsTrue(Region("PrimaryActionPanel").gameObject.activeSelf, $"{p}: the primary action owns the region in Formation.");
                Assert.AreEqual(Screen(Region("SpellRail"), w), Screen(Region("PrimaryActionPanel"), w), $"{p}: the two owners occupy the same rect.");
            }
        }

        [Test]
        public void LeftActionRail_HoldsResetAndAutoFormation_AtLeast56pxTall_AndFullRestoresThem()
        {
            foreach ((int w, int h, BattleLayoutProfile p) in Profiles)
            {
                Apply(w, h);
                RectTransform rail = Region("LeftActionRail");
                Assert.IsTrue(rail.gameObject.activeSelf);
                // CR-522: assert on the two REAL controls (the bootstrap's own reset and auto-formation buttons), not on whichever button happens to carry the label text (the old filter also caught buttons elsewhere that are rightly not in the rail)
                foreach (Button b in new[] { _bootstrap.ResetLineupButtonForTests, _bootstrap.AutoFormationButtonForTests })
                {
                    Assert.IsNotNull(b, $"{p}: the lineup button exists");
                    Assert.IsTrue(b.transform.IsChildOf(rail), $"{p}: {b.name} lives in the left action rail.");
                    Rect r = Screen((RectTransform)b.transform, w);
                    Assert.GreaterOrEqual(r.height, 56f - 0.5f, $"{p}: {b.name} is at least 56 px tall.");
                    Rect railRect = Screen(rail, w);
                    Assert.GreaterOrEqual(r.yMin, railRect.yMin - 0.5f); Assert.LessOrEqual(r.yMax, railRect.yMax + 0.5f);
                }
            }

            Apply(1920, 1080);
            Assert.IsFalse(Region("LeftActionRail").gameObject.activeSelf);
            Assert.IsTrue(_bootstrap.ResetLineupButtonActiveForTests, "Reset is back in the dock at Full.");
        }

        [Test]
        public void SwitchingBackToFull_RestoresEveryRegionAndTheBoardGeometry()
        {
            var before = new Dictionary<string, Rect>();
            // fd7a750a removed the identity-bearing Vorthaga region. Keep the round-trip geometry
            // assertion on the canonical neutral EnemyHud anchor instead.
            string[] names = { "TopHud", "HandAndPlacementPanel", "SpellRail", "PrimaryActionPanel", "VfxStage", "EnemyDeckStack", "EnemyTargetingChild", "BoardRow_Player_Back", "LaneTotal_Player_Middle", "EnemyHud", "ResultOverlay/ResultPanel" };
            Apply(1920, 1080);
            foreach (string n in names) before[n] = Screen(Region(n), 1920);

            Apply(960, 540);
            Apply(1280, 720);
            Apply(1920, 1080);
            foreach (string n in names) AssertRect(Screen(Region(n), 1920), before[n], $"Full {n} after a round trip");
            Assert.IsTrue(Region("ActivityRail").gameObject.activeSelf);
            Assert.IsFalse(Region("LaneLabelPlayer_Front").gameObject.activeSelf, "The player rail is a compact-only element.");
        }

        [Test]
        public void ResultActions_LandOnTheFrozenCompactRow_BothVisibleAndSoleVisible()
        {
            foreach ((int w, int h, BattleLayoutProfile p) in Profiles)
            {
                Apply(w, h);
                Rect panel = Screen(Region("ResultOverlay/ResultPanel"), w);
                BattleLayoutProfiles.TryGetRect(p, "ResultOverlay/ResultPanel", out Rect expectedPanel);
                AssertRect(panel, expectedPanel, $"{p} Result panel");

                // Both actions visible: the row splits into two, same 16/560 gap ratio the approved Full pair uses.
                _bootstrap.ApplyResultActionLayoutForTests();
                Rect playAgain = Screen(_bootstrap.PlayAgainButtonRectForTests, w);
                Rect returnToCity = Screen(_bootstrap.ReturnButtonRectForTests, w);
                BattleLayoutProfiles.TryGetRect(p, "ResultActions", out Rect actions);
                Assert.AreEqual(actions.y, playAgain.y, Tol, $"{p} Play Again top");
                Assert.AreEqual(actions.y, returnToCity.y, Tol, $"{p} Return top");
                Assert.AreEqual(actions.height, playAgain.height, Tol, $"{p} Play Again height");
                Assert.Less(returnToCity.xMax, playAgain.xMin + 0.5f, $"{p}: Return sits left of Play Again.");
                Assert.GreaterOrEqual(returnToCity.xMin, actions.xMin - Tol, $"{p}: Return stays inside the actions row.");
                Assert.LessOrEqual(playAgain.xMax, actions.xMax + Tol, $"{p}: Play Again stays inside the actions row.");
            }
        }
    }
}
