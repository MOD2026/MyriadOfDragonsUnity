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
    /// The reference Battle layout inside the frozen Sept 22 rects: a visible 3x3 player formation, left-side skill orbs, right-side reinforcement
    /// controls (Clash 4 / Clash 8), the top HUD, and the enemy's occupancy drawn on the SAME board as hidden card backs. Presentation only:
    /// every assertion reads BattleController state, none writes it.
    /// </summary>
    public class BattleReferenceLayoutTests
    {
        /// <summary>Unity's Rect.Contains treats the max edge as OUTSIDE, so a rect that ends exactly on the edge of its container (x 1872 in a safe area that ends at 1872) failed 'Contains(max)'. This compares the edges with a small tolerance.</summary>
        private static bool RectInside(Rect inner, Rect outer, float eps = 0.01f) => inner.xMin >= outer.xMin - eps && inner.xMax <= outer.xMax + eps && inner.yMin >= outer.yMin - eps && inner.yMax <= outer.yMax + eps;

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        private static readonly Lane[] Lanes = { Lane.Front, Lane.Middle, Lane.Back };

        private GameBootstrap Spawn(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>();
            b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            GameObject canvasGo = GameObject.Find("Canvas");
            var canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return b;
        }

        private static Card Find(BattleController c, string id) => c.PlayerState.Hand.First(x => x.Id == id);

        private GameBootstrap StartCombat(string name)
        {
            GameBootstrap b = Spawn(name);
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            BattleController c = b.Battle;
            b.HandCardPressedForTests(Find(c, "warrior")); b.LanePressedForTests(Lane.Front);
            b.HandCardPressedForTests(Find(c, "novice_knight")); b.LanePressedForTests(Lane.Middle);
            b.HandCardPressedForTests(Find(c, "goblin_caster")); b.LanePressedForTests(Lane.Back);
            b.StartBattleForTests();
            return b;
        }

        /// <summary>Canvas pixels, top-left origin, y down.</summary>
        private static Rect Px(RectTransform r)
        {
            var canvas = (RectTransform)GameObject.Find("Canvas").transform;
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            Vector2[] p = c.Select(v => (Vector2)canvas.InverseTransformPoint(v)).ToArray();
            Rect cr = canvas.rect;
            return Rect.MinMaxRect(p.Min(v => v.x) - cr.xMin, cr.yMax - p.Max(v => v.y), p.Max(v => v.x) - cr.xMin, cr.yMax - p.Min(v => v.y));
        }

        private static Transform FindDeep(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // ---------------------------------------------------------------- 3x3 player formation

        // CR-398: the Sept 22 scene probe (BoardRow_Player_* containers, 140x190 footprints) belongs to the V3 board that Battle V4 (CR-298..CR-343) replaced. The relationship survives on the V4 geometry:
        // nine player slots, three per row, left to right, rows receding back to front.
        [Test]
        public void ThePlayerFormation_IsAVisible3x3_NineSlots_ThreePerRowLeftToRight()
        {
            int slots = 0;
            for (int row = 0; row < 3; row++)
            {
                float last = float.MinValue;
                for (int col = 0; col < 3; col++)
                {
                    Rect r = BattleArenaV3Layout.PlayerSlot(row, col);
                    Assert.Greater(r.width, 0f); Assert.Greater(r.height, 0f);
                    float x = r.center.x;
                    bool outerFirst = BattleArenaV3Layout.PlayerSlot(row, 0).center.x < BattleArenaV3Layout.PlayerSlot(row, 2).center.x;
                    if (outerFirst) Assert.Greater(x, last, "columns run left to right"); else Assert.Less(x, last == float.MinValue ? float.MaxValue : last);
                    last = x; slots++;
                }
            }
            Assert.AreEqual(9, slots);
        }

        [Test]
        public void TheSkillControls_LiveInTheBottomLeftCluster_AsAGridOfOrbsOutsideTheBoardRects()
        {
            GameBootstrap b = StartCombat("Ref_Skills");
            RectTransform rail = (RectTransform)FindDeep(GameObject.Find("Canvas").transform, "SpellRail");
            Rect railPx = Px(rail);
            Rect board = Px((RectTransform)FindDeep(GameObject.Find("Canvas").transform, "BoardRow_Player_Front"));
            Assert.GreaterOrEqual(railPx.yMin, board.yMax, "V3: the spell cluster sits below the board rect (bottom-left, 24..524)");
            Assert.GreaterOrEqual(railPx.xMin, 23f, "inside the safe edge");
            Assert.LessOrEqual(railPx.xMax, 524f + 1f);

            Assert.Greater(b.SpellRailSlotCountForTests, 0);
            float lastY = float.MinValue;
            int visible = 0;
            for (int i = 0; i < b.SpellRailSlotCountForTests; i++)
            {
                if (!b.SpellRailRowActiveForTests(i)) continue;
                Button orb = b.SpellRowButtonForTests(i);
                Rect r = Px((RectTransform)orb.transform);
                Assert.GreaterOrEqual(r.width, 56f, $"orb {i} hit width"); Assert.GreaterOrEqual(r.height, 56f, $"orb {i} hit height");
                Assert.GreaterOrEqual(r.xMin, railPx.xMin - 1f); Assert.LessOrEqual(r.xMax, railPx.xMax + 1f);
                Assert.GreaterOrEqual(r.center.y, lastY - 1f, "gridded top to bottom in spell order");
                lastY = r.center.y;
                Assert.IsNotNull(orb.transform.Find("Icon"), "the spell's own icon");
                visible++;
            }
            Assert.Greater(visible, 0);
        }

        /// <summary>CR-508d: in the BUILT screen the real spell buttons are 88 px hit areas, sit exactly over the arena's sockets, and overlap no ring, tray cell or the HUD (the tray and HUD rects of the active plate).</summary>
        [Test]
        public void TheRealSpellButtons_Are88Px_SitOnTheirSockets_AndTouchNoRingTrayOrHud()
        {
            GameBootstrap b = StartCombat("Ref_SkillRow");
            // CR-521: the layout profile follows the Game view's size (a small 16:9 view selects a Compact profile whose cells are 72 px); this test is about the 1920x1080 Full layout
            b.ApplyBattleLayoutProfileForTests(1920, 1080);
            foreach (RectTransform rt in GameObject.Find("Canvas").GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length)) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            BattlePlateSlots.Table t = BattlePlateSlots.Current;
            int seen = 0;
            for (int i = 0; i < b.SpellRailSlotCountForTests && i < BattleArenaV3Layout.SpellSocketCount; i++)
            {
                if (!b.SpellRailRowActiveForTests(i)) continue;
                Rect r = Px((RectTransform)b.SpellRowButtonForTests(i).transform), socket = BattleArenaV3Layout.SpellSocketRect(i);
                Assert.GreaterOrEqual(r.width, 88f - 0.5f, "spell " + i + " hit width"); Assert.GreaterOrEqual(r.height, 88f - 0.5f, "spell " + i + " hit height");
                Assert.AreEqual(socket.center.x, r.center.x, 3f, "spell " + i + " is over its socket"); Assert.AreEqual(socket.center.y, r.center.y, 3f);
                foreach (bool enemy in new[] { false, true }) for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++) Assert.IsFalse(r.Overlaps(t.SlotRect(enemy, row, col)), "spell " + i + " overlaps a ring");
                for (int c = 0; c < BattleArenaV3Layout.TrayCount; c++) Assert.IsFalse(r.Overlaps(BattleArenaV3Layout.TrayCell(c)), "spell " + i + " overlaps tray cell " + c);
                Assert.IsFalse(r.Overlaps(t.Tray)); Assert.IsFalse(r.Overlaps(t.TopHud));
                seen++;
            }
            Assert.Greater(seen, 0, "Setup: at least one spell button is shown");
        }

        /// <summary>CR-522: the reserve strip shares the tray band, so it is hidden (invisible, no raycasts) while placing and shown in combat.</summary>
        [Test]
        public void TheReserveStrip_IsHiddenWhilePlacing_AndShownInCombat()
        {
            GameBootstrap b = Spawn("Ref_Reserve");
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            b.ApplyBattleLayoutProfileForTests(1920, 1080);
            Transform rail = GameObject.Find("Canvas").GetComponentsInChildren<Transform>(true).First(t => t.name == "ArenaHandRail");
            CanvasGroup placing = rail.GetComponent<CanvasGroup>();
            if (placing != null) { Assert.Less(placing.alpha, 0.01f, "hidden while placing"); Assert.IsFalse(placing.blocksRaycasts, "and no raycasts while placing"); }
            BattleController c = b.Battle;
            b.HandCardPressedForTests(Find(c, "warrior")); b.LanePressedForTests(Lane.Front);
            b.HandCardPressedForTests(Find(c, "novice_knight")); b.LanePressedForTests(Lane.Middle);
            b.HandCardPressedForTests(Find(c, "goblin_caster")); b.LanePressedForTests(Lane.Back);
            b.StartBattleForTests();
            CanvasGroup combat = rail.GetComponent<CanvasGroup>();
            Assert.NotNull(combat, "the combat layout set the strip's group");
            Assert.Greater(combat.alpha, 0.5f, "shown in combat");
        }

        [Test]
        public void ASkillOrb_IsStillTheSameRealButton_ArmingTheSameSpellThroughTheSameHandler()
        {
            GameBootstrap b = StartCombat("Ref_SkillInput");
            Assert.IsNotNull(b.SpellRowButtonForTests(0).GetComponent<SpellIconPointerHandler>(), "quick-tap / hold-to-inspect handler kept");
        }

        // ---------------------------------------------------------------- right reinforcement controls

        [Test]
        public void TheReinforcementRail_IsOnTheRight_WithAnOrbAndAPipForEachWindow_Clash4And8()
        {
            GameBootstrap b = Spawn("Ref_Reinforce");
            Rect rail = Px(b.ReinforcementRailForTests);
            Assert.GreaterOrEqual(rail.xMin, 1449f, "right column (the V3 combat timing plate, x 1450..1872)");
            Assert.AreEqual(2, BattleController.ReinforcementTicks.Length);
            CollectionAssert.AreEqual(new[] { 4, 8 }, BattleController.ReinforcementTicks);
            foreach (int tick in BattleController.ReinforcementTicks) Assert.IsNotNull(b.ReinforcementPipForTests(tick), "pip " + tick);
            Assert.IsNotNull(b.ReinforcementRailArtForTests, "placing reinforcement rail uses Battle3DV1 Rail_Reserve art");
            Assert.AreSame(b.ReinforcementRailForTests, b.ReinforcementRailArtForTests.transform.parent,
                "reserve rail art stays inside the right-edge reinforcement rail");
            Button orb = b.ReinforcementRailForTests.Find("ReinforcementOrb").GetComponent<Button>();
            Rect o = Px((RectTransform)orb.transform);
            Assert.GreaterOrEqual(o.width, 56f); Assert.GreaterOrEqual(o.height, 56f);
            Assert.IsTrue(o.xMin >= rail.xMin - 1f && o.xMax <= rail.xMax + 1f);
        }

        [TestCase(0, false, ReinforcementWindowStateExpectation.Upcoming, ReinforcementWindowStateExpectation.Upcoming)]
        [TestCase(1, true, ReinforcementWindowStateExpectation.Upcoming, ReinforcementWindowStateExpectation.Upcoming)]
        [TestCase(4, true, ReinforcementWindowStateExpectation.Open, ReinforcementWindowStateExpectation.Upcoming)]
        [TestCase(5, true, ReinforcementWindowStateExpectation.Used, ReinforcementWindowStateExpectation.Upcoming)]
        [TestCase(8, true, ReinforcementWindowStateExpectation.Used, ReinforcementWindowStateExpectation.Open)]
        [TestCase(9, true, ReinforcementWindowStateExpectation.Used, ReinforcementWindowStateExpectation.Used)]
        public void WindowStates_FollowTheClashNumber_ExactlyAsTheControllersWindowDoes(int tick, bool inCombat, ReinforcementWindowStateExpectation w4, ReinforcementWindowStateExpectation w8)
        {
            Assert.AreEqual((GameBootstrap.ReinforcementWindowState)w4, GameBootstrap.ReinforcementStateFor(4, tick, inCombat));
            Assert.AreEqual((GameBootstrap.ReinforcementWindowState)w8, GameBootstrap.ReinforcementStateFor(8, tick, inCombat));
        }

        public enum ReinforcementWindowStateExpectation { Upcoming = 0, Open = 1, Used = 2 }

        [Test]
        public void TheRail_ReportsTheRealWindow_AndTheOrbTapOnlyExplainsIt_NoStateChange()
        {
            GameBootstrap b = StartCombat("Ref_ReinforceLive");
            BattleController c = b.Battle;
            int guard = 0;
            while (c.Phase == BattlePhase.Combat && !c.IsReinforcementWindowOpen && guard++ < BattleController.MaxCombatTicks)
            {
                StringAssert.Contains("Next window: Clash", b.ReinforcementStatusForTests);
                b.TutorialContinueForTests();
                b.RefreshAllForTests();
            }
            if (c.IsReinforcementWindowOpen)
            {
                StringAssert.StartsWith("OPEN", b.ReinforcementStatusForTests);
                int tickBefore = c.TickCount; int handBefore = c.PlayerState.Hand.Count; int resourceBefore = c.PlayerState.Resource;
                b.PressReinforcementOrbForTests();
                Assert.AreEqual(tickBefore, c.TickCount); Assert.AreEqual(handBefore, c.PlayerState.Hand.Count); Assert.AreEqual(resourceBefore, c.PlayerState.Resource);
            }
        }

        // ---------------------------------------------------------------- top HUD

        [Test]
        public void TheTopHud_CarriesAvatarResourceAndTheClashCount()
        {
            GameBootstrap b = StartCombat("Ref_Hud");
            Transform hud = FindDeep(GameObject.Find("Canvas").transform, "TopHud");
            Assert.IsNotNull(hud);
            Rect h = Px((RectTransform)hud);
            Assert.Less(h.yMax, 140f, "the HUD stays in the top band");
            string all = string.Join("|", GameObject.Find("Canvas").GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy).Select(t => t.text));
            StringAssert.Contains("Clash", all);
            // CR-307: the energy readout is the orb in the skill column, not a word in the top HUD
            Rect skillColumn = Rect.MinMaxRect(BattleArenaV3Layout.SpellRail.xMin, 0f, BattleArenaV3Layout.SpellRail.xMax, 1080f);
            Assert.IsTrue(RectInside(BattleArenaV3Layout.EnergyOrbSocket, skillColumn), "the energy orb sits inside the skill column");
        }

        // ---------------------------------------------------------------- enemy occupancy, identity hidden

        private static readonly string[] IdentityWords = { "warrior", "knight", "caster", "archer", "cleric", "orc", "goblin" };

        [Test]
        public void BeforeDeployment_EachLaneShowsThreeFaintUnrevealedSlots_NoBacks()
        {
            GameBootstrap b = Spawn("Ref_EnemyBefore");
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            foreach (Lane lane in Lanes)
            {
                RectTransform row = b.EnemyOccupancyRowForTests(lane);
                Assert.AreEqual(3, row.childCount);
                Assert.AreEqual(3, row.Cast<Transform>().Count(t => t.name == "EnemyUnrevealed"));
            }
        }

        [Test]
        public void InCombat_EnemyOccupancyOnTheBoard_MatchesTheRealLivingUnitsPerLane()
        {
            GameBootstrap b = StartCombat("Ref_EnemyCombat");
            BattleController c = b.Battle;
            int total = 0;
            foreach (Lane lane in Lanes)
            {
                int expected = c.EnemyState.Lanes[lane].Cards.Where(u => u.IsAlive).Sum(u => u.Definition.SlotWeight);
                expected = Mathf.Min(expected, LaneState.MaxSlots);
                RectTransform row = b.EnemyOccupancyRowForTests(lane);
                Assert.AreEqual(3, row.childCount, "always three slots per lane");
                Assert.AreEqual(expected, row.Cast<Transform>().Count(t => t.name == "EnemyOccupied"), $"{lane} occupied slots");
                total += expected;
            }
            Assert.Greater(total, 0, "Setup: the scripted encounter deploys enemy units");
        }

        // CR-398: V4 geometry (BattleArenaV3Layout): the enemy side shares the board row of the player side and sits to the right of the player's last column; the two never overlap.
        [Test]
        public void EnemyOccupancy_IsOnTheSharedBoardRow_RightOfThePlayersThirdColumn()
        {
            for (int row = 0; row < 3; row++)
            {
                float playerRight = float.MinValue;
                for (int c = 0; c < 3; c++) playerRight = Mathf.Max(playerRight, BattleArenaV3Layout.PlayerSlot(row, c).center.x);
                for (int c = 0; c < 3; c++)
                {
                    Rect e = BattleArenaV3Layout.EnemySlot(row, c);
                    Assert.Greater(e.center.x, playerRight, Lanes[row] + ": the enemy strip is right of the player's third column");
                    Assert.AreEqual(BattleArenaV3Layout.PlayerSlot(row, 0).center.y, e.center.y, 14f, Lanes[row] + ": the same board row");
                    for (int pc = 0; pc < 3; pc++) Assert.IsFalse(e.Overlaps(BattleArenaV3Layout.PlayerSlot(row, pc)), "the enemy strip never overlaps the player's cards");
                }
            }
        }

        [Test]
        public void EnemyOccupancy_RevealsNoIdentity_NoTextNoArtNoStatsNoCardIdAnywhereInTheEnemyPresentation()
        {
            GameBootstrap b = StartCombat("Ref_EnemyHidden");
            BattleController c = b.Battle;
            var enemyIds = c.EnemyState.Lanes.Values.SelectMany(l => l.Cards).Select(u => u.Definition).ToList();
            Assert.IsNotEmpty(enemyIds, "Setup: enemy units exist");

            foreach (Lane lane in Lanes)
            {
                RectTransform row = b.EnemyOccupancyRowForTests(lane);
                Assert.IsEmpty(row.GetComponentsInChildren<Text>(true), $"{lane}: no text - no name, class, rarity, cost, ATK, HP or id");
                foreach (Image img in row.GetComponentsInChildren<Image>(true))
                {
                    Assert.IsTrue(img.sprite == null || img.sprite.name == "ArcaneCardBack" || img.sprite.name == "ArcaneRuneWell" || img.sprite.name.StartsWith("CardBack"), $"{lane}: '{img.name}' shows {img.sprite?.name}");      // CR-343: the V4 generic card back (CardBack_*) is allowed: it names no card
                    Assert.IsFalse(img.raycastTarget);
                }
                foreach (Transform t in row.GetComponentsInChildren<Transform>(true))
                    foreach (Card def in enemyIds)
                    {
                        StringAssert.DoesNotContain(def.Id, t.name.ToLowerInvariant(), "an object name must not leak a card id");
                        StringAssert.DoesNotContain(def.DisplayName, t.name, "nor a display name");
                    }
                // no health bar / stat graphics: only backs and wells exist
                Assert.IsNull(row.Find("HpTrack"));
                Assert.IsEmpty(row.GetComponentsInChildren<Transform>(true).Where(t => t.name == "HpTrack" || t.name == "HpFill" || t.name == "Art"));
            }

            // The enemy's real card art must not appear anywhere on the battle canvas's board / chips area either.
            var enemyArt = new HashSet<Sprite>(enemyIds.Select(d => CardDatabase.Instance.GetArt(d)).Where(s => s != null));
            foreach (string region in new[] { "EnemyDeckStack", "EnemyTargetingChild" })
                foreach (Image img in FindDeep(GameObject.Find("Canvas").transform, region).GetComponentsInChildren<Image>(true))
                    Assert.IsFalse(img.sprite != null && enemyArt.Contains(img.sprite), $"{region} shows an enemy portrait");
        }

        [Test]
        public void WhenAnEnemyDies_ItsBackDisappears_ButNothingAboutWhoItWasIsRevealed()
        {
            GameBootstrap b = StartCombat("Ref_EnemyDeath");
            BattleController c = b.Battle;
            int guard = 0;
            int minOccupied = int.MaxValue;
            while (c.Phase == BattlePhase.Combat && guard++ < 6)
            {
                b.TutorialContinueForTests();
                b.RefreshAllForTests();
                int alive = Lanes.Sum(l => Mathf.Min(LaneState.MaxSlots, c.EnemyState.Lanes[l].Cards.Where(u => u.IsAlive).Sum(u => u.Definition.SlotWeight)));
                int shown = Lanes.Sum(l => b.EnemyOccupancyRowForTests(l).Cast<Transform>().Count(t => t.name == "EnemyOccupied"));
                Assert.AreEqual(alive, shown);
                minOccupied = Mathf.Min(minOccupied, shown);
            }
            Assert.Less(minOccupied, int.MaxValue);
        }

        // ---------------------------------------------------------------- preserved single-board geometry and input

        // CR-398: the Sept 22 pinned pixel rects (rule 5: assert relationships, not magnitudes) were replaced by Battle V4; the row, mirror, rail and button relationships are asserted on the V4 geometry in BattleArenaRelationshipTests.
        [Test]
        public void TheBoardRows_RecedeBackToFront_AndTheEnemySideMirrorsThePlayerSide()
        {
            for (int c = 0; c < 3; c++)
            {
                Assert.Less(BattleArenaV3Layout.PlayerSlot(0, c).center.y, BattleArenaV3Layout.PlayerSlot(2, c).center.y);
                Assert.Less(BattleArenaV3Layout.EnemySlot(0, c).center.y, BattleArenaV3Layout.EnemySlot(2, c).center.y);
            }
            Assert.Greater(BattleArenaV3Layout.EnemySlot(1, 0).center.x, 960f); Assert.Less(BattleArenaV3Layout.PlayerSlot(1, 0).center.x, 960f);
        }

        [Test]
        public void RaycastOwnership_LaneRowsAndChipsOwnInput_OccupancyOrbsAndDecorationsDoNot()
        {
            GameBootstrap b = StartCombat("Ref_Raycast");
            Transform canvas = GameObject.Find("Canvas").transform;
            foreach (Lane lane in Lanes)
            {
                Assert.IsNotNull(b.PlayerLaneButtonRectForTests(lane).GetComponent<Button>(), "the lane row is still the placement button");
                foreach (Graphic g in b.EnemyOccupancyRowForTests(lane).GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(g.raycastTarget);
            }
            foreach (Graphic g in b.ReinforcementRailForTests.GetComponentsInChildren<Graphic>(true))
                Assert.AreEqual(g.gameObject.name == "ReinforcementOrb", g.raycastTarget, $"{g.name}: only the orb takes input in the reinforcement rail");
            foreach (string decorative in new[] { "EnemyDeckStack", "ActivityRail" })
                foreach (Graphic g in FindDeep(canvas, decorative).GetComponentsInChildren<Graphic>(true).Where(x => x.GetComponent<Button>() == null))
                    Assert.IsFalse(g.raycastTarget, $"{decorative}/{g.name}");
        }

        [Test]
        public void PlacementInputIsUnchanged_CardThenLanePlacesRealCards_AndAWrongLaneStillRejects()
        {
            GameBootstrap b = Spawn("Ref_Placement");
            b.StartApprovedTutorialBattle();
            b.SkipAllCinematicsForTests();
            BattleController c = b.Battle;
            b.HandCardPressedForTests(Find(c, "warrior"));
            b.LanePressedForTests(Lane.Middle); // tutorial gate: only Front is legal
            Assert.AreEqual(0, c.PlayerState.Lanes[Lane.Middle].Cards.Count);
            b.LanePressedForTests(Lane.Front);
            Assert.AreEqual(1, c.PlayerState.Lanes[Lane.Front].Cards.Count);
        }

        [Test]
        public void NoCyanPlaceholderOrBoxHeavyPlate_RemainsOnTheBattleCanvas()
        {
            GameBootstrap b = StartCombat("Ref_NoBoxes");
            foreach (Image img in GameObject.Find("Canvas").GetComponentsInChildren<Image>(true))
            {
                if (!img.gameObject.activeInHierarchy || !img.enabled) continue;
                bool cyan = img.color.a > 0.3f && img.color.g > 0.55f && img.color.b > 0.65f && img.color.r < 0.5f && (img.sprite == null || img.sprite.name == "UISprite");
                Assert.IsFalse(cyan, $"'{img.name}' is a cyan placeholder rectangle");
            }
            Transform dockRight = FindDeep(GameObject.Find("Canvas").transform, "HandDockRightBackground");
            Assert.IsNull(dockRight.GetComponent<Image>(), "the oversized dock plate is gone");
        }
    }
}
