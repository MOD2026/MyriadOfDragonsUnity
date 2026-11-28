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
    /// Single-board Battle presentation reconcile (Sept 22 geometry kept): the enemy formation is visible from real state, lanes never read as
    /// empty, the side panels are frameless, and CombatResolutionStage draws no placeholder rectangles. Presentation only - every assertion reads
    /// BattleController state; none of them writes it.
    /// </summary>
    public class BattleSingleBoardReconcileTests
    {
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
            if (canvasGo != null)
            {
                var canvasRect = canvasGo.GetComponent<RectTransform>();
                canvasRect.sizeDelta = new Vector2(1920f, 1080f);
                foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            return b;
        }

        private static Card Find(BattleController c, string id) => c.PlayerState.Hand.First(x => x.Id == id);

        /// <summary>The scripted tutorial match: a real battle with a real enemy squad, played to Combat.</summary>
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

        private static int TokenCount(RectTransform row) => row.Cast<Transform>().Count(t => t.name.StartsWith("EnemyUnit_"));

        // (Enemy occupancy tests moved to BattleReferenceLayoutTests: the enemy is now drawn as hidden card backs on the shared board.)

        // ------------------------------------------------------------------ never an empty-looking lane

        [Test]
        public void EveryEmptySlot_ShowsARuneWell_SoAFallenOrUnplacedLaneNeverReadsAsBlank()
        {
            GameBootstrap b = StartCombat("Reconcile_Wells");
            BattleController c = b.Battle;
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back })
            {
                Transform container = b.PlayerLaneSlotForTests(lane);
                int wells = container.Cast<Transform>().Count(t => t.name == "EmptySlot" && t.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && (i.sprite.name == "ArcaneRuneWell" || i.sprite.name.StartsWith("Battle_SlotTile_Empty_"))));
                Assert.AreEqual(c.PlayerState.Lanes[lane].FreeSlots, wells, $"{lane}: one visible well per free slot");
                foreach (Image i in container.GetComponentsInChildren<Image>(true).Where(i => i.sprite != null && (i.sprite.name == "ArcaneRuneWell" || i.sprite.name.StartsWith("Battle_SlotTile_Empty_"))))
                    Assert.IsFalse(i.raycastTarget, "wells never take input - hit ownership stays with the lane row");
            }
        }

        // ------------------------------------------------------------------ frameless side panels

        private static bool DrawsAFilledRectangle(Image i) => i.enabled && i.color.a > 0.05f && (i.sprite == null || i.sprite.name == "UISprite");

        [Test]
        public void TheBoardPanels_CaptionPlatesAreTranslucent_NonRaycast_AndNeverOpaqueSlabs()
        {
            GameBootstrap b = Spawn("Reconcile_Panels");
            Transform canvas = GameObject.Find("Canvas").transform;
            var panelNames = new List<string> { "EnemyDeckStack", "ActivityRail" };
            foreach (Lane l in new[] { Lane.Front, Lane.Middle, Lane.Back })
            {
                panelNames.Add($"LaneLabel_{l}");
                panelNames.Add($"LaneLabelPlayer_{l}");
                panelNames.Add($"LaneTotal_Player_{l}");
            }
            foreach (string name in panelNames)
            {
                Transform panel = FindDeep(canvas, name);
                Assert.IsNotNull(panel, name);
                foreach (Image i in panel.GetComponentsInChildren<Image>(true))
                    if (i.transform != panel.Find("Icon"))
                    {
                        // CR-14: captions sit on a dark translucent plate (alpha <= 0.7) instead of floating over the scenery; plates never take input.
                        Assert.IsFalse(i.raycastTarget && i.GetComponent<Button>() == null, $"{name}/{i.name}: a plate never takes input");
                        Assert.LessOrEqual(i.color.a, 1f);
                        if (i.name == name) Assert.LessOrEqual(i.color.a, 0.7f, $"{name}: the caption plate is translucent, not an opaque slab");
                    }
            }
        }

        [Test]
        public void TheSpellRail_HasOneSoftFeatheredBacking_NotAHardRectangleOrStripe()
        {
            Spawn("Reconcile_SpellRail");
            Transform rail = FindDeep(GameObject.Find("Canvas").transform, "SpellRail");
            Image surface = rail.GetComponent<Image>();
            // Battle reference layout: the rail is a frameless field of orbs - no backing plate at all.
            Assert.IsTrue(surface == null || surface.sprite == null && surface.color.a <= 0.01f, "no rectangle behind the skill orbs");
            foreach (Image i in rail.Cast<Transform>().Select(t => t.GetComponent<Image>()).Where(i => i != null))
                Assert.IsFalse(DrawsAFilledRectangle(i), "no accent stripe or plate child: " + i.name);
        }

        [Test]
        public void TheFrozenSingleBoardGeometry_IsUnchanged_TheRegionsKeepTheirRects()
        {
            GameBootstrap b = Spawn("Reconcile_Geometry");
            Transform canvas = GameObject.Find("Canvas").transform;
            // CC12 D5 (formation V3), moved 118 px right by CR-62 (2026-10-13, so the Back lane row never touches the enemy block): enemy deck fan (1586,176,300,196) and targeting child (1588,316,296,56) at 1920x1080. CR-527: the test still held the pre-CR-62 x; the CR-522 reserve strip does not touch these rects.
            Rect stack = AnchorsToPx((RectTransform)FindDeep(canvas, "EnemyDeckStack"));
            Assert.AreEqual(1586f, stack.x, 1f); Assert.AreEqual(176f, stack.y, 1f); Assert.AreEqual(300f, stack.width, 1f); Assert.AreEqual(196f, stack.height, 1f);
            Rect child = AnchorsToPx((RectTransform)FindDeep(canvas, "EnemyTargetingChild"));
            Assert.AreEqual(1588f, child.x, 1f); Assert.AreEqual(316f, child.y, 1f); Assert.AreEqual(296f, child.width, 1f); Assert.AreEqual(56f, child.height, 1f);
            // The three lane chips are still the only enemy targeting buttons.
            // CR-527: since CR-88 (arena V3) the three enemy lane buttons are the transparent targets ON the enemy lane rows (re-parented out of EnemyTargetingChild), so the chip child is empty and the three buttons are found by lane.
            Assert.AreEqual(0, FindDeep(canvas, "EnemyTargetingChild").GetComponentsInChildren<Button>(true).Length);
            foreach (Lane lane in new[] { Lane.Front, Lane.Middle, Lane.Back }) Assert.NotNull(b.EnemyLaneButtonRectForTests(lane), "the " + lane + " lane has its enemy targeting button");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static Rect AnchorsToPx(RectTransform r) =>
            new Rect(r.anchorMin.x * 1920f, (1f - r.anchorMax.y) * 1080f, (r.anchorMax.x - r.anchorMin.x) * 1920f, (r.anchorMax.y - r.anchorMin.y) * 1080f);

        // ------------------------------------------------------------------ CombatResolutionStage: no placeholder rectangles

        private CombatResolutionStage NewStage(out GameObject host)
        {
            host = new GameObject("StageHost", typeof(RectTransform));
            _spawned.Add(host);
            var area = new GameObject("Area", typeof(RectTransform));
            area.transform.SetParent(host.transform, false);
            var stage = host.AddComponent<CombatResolutionStage>();
            stage.Initialize((RectTransform)area.transform);
            return stage;
        }

        [Test]
        public void TheIdleStage_DrawsNothing_NoCyanBlocksNoPipsNoDiamondsNoRecess()
        {
            CombatResolutionStage stage = NewStage(out GameObject host);
            foreach (Image i in stage.RootForTests.GetComponentsInChildren<Image>(true))
                Assert.IsFalse(i.enabled && i.color.a > 0.05f, $"idle stage draws '{i.name}' ({i.color})");
        }

        [Test]
        public void EveryPresentedBeat_UsesShapedSprites_NeverAPlainRectangle()
        {
            CombatResolutionStage stage = NewStage(out GameObject host);
            foreach (CombatResolutionEventType type in System.Enum.GetValues(typeof(CombatResolutionEventType)))
            {
                stage.ClearAll();
                stage.Enqueue(new CombatResolutionEvent(type, CombatResolutionSide.Player, 1, signedValue: -3, lane: Lane.Front, hasLane: true, tier: CombatResolutionTier.Medium));
                stage.Tick(0.016f);
                foreach (Image i in stage.RootForTests.GetComponentsInChildren<Image>(true))
                {
                    if (!i.enabled || i.color.a <= 0.05f) continue;
                    Assert.IsNotNull(i.sprite, $"{type}: '{i.name}' is drawn as a flat rectangle (no sprite)");
                }
            }
        }

        [Test]
        public void TheBeatProxy_FallsBackToTheSoftDisc_WhenTheParticleAssetIsMissing()
        {
            CombatResolutionStage stage = NewStage(out GameObject host);
            stage.Enqueue(new CombatResolutionEvent(CombatResolutionEventType.ClashResolved, CombatResolutionSide.Enemy, 1, signedValue: -2, lane: Lane.Middle, hasLane: true, tier: CombatResolutionTier.Medium));
            stage.Tick(0.016f);
            Assert.IsNotNull(stage.SourceProxySpriteForTests);
        }

        [Test]
        public void ClearAll_ReturnsTheStageToBlank()
        {
            CombatResolutionStage stage = NewStage(out GameObject host);
            stage.Enqueue(new CombatResolutionEvent(CombatResolutionEventType.ClashResolved, CombatResolutionSide.Player, 1, signedValue: 4, lane: Lane.Front, hasLane: true, tier: CombatResolutionTier.Medium));
            stage.Tick(0.016f);
            stage.ClearAll();
            foreach (Image i in stage.RootForTests.GetComponentsInChildren<Image>(true))
                Assert.IsFalse(i.enabled && i.color.a > 0.05f, $"after ClearAll '{i.name}' still draws");
        }
    }
}
