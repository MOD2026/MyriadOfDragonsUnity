using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Bounded presentation scrolling (frozen values: 12 px reference drag threshold, direct bounded drag, no inertia,
    /// immediate hard clamp, Reduced Motion keeps geometry and bounds) and the surface hierarchy that carries it.</summary>
    public class BoundedScrollSurfacesTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _savedReduce = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            _dir = Path.Combine(Path.GetTempPath(), "MoDScroll_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (EventSystem es in Object.FindObjectsOfType<EventSystem>()) if (es != null) Object.DestroyImmediate(es.gameObject);
            MotionPolicy.ReduceMotion = _savedReduce;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        private static float OverlapArea(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        private static void FixCanvas(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
        }

        private static bool IsUnder(Transform t, Transform ancestor) => t == ancestor || t.IsChildOf(ancestor);

        private static void AssertFrozen(ScrollRect s, bool h, bool v, string what)
        {
            Assert.AreEqual(h, s.horizontal, what + " horizontal");
            Assert.AreEqual(v, s.vertical, what + " vertical");
            Assert.AreEqual(ScrollRect.MovementType.Clamped, s.movementType, what + " hard clamp");
            Assert.IsFalse(s.inertia, what + " no inertia");
            Assert.AreEqual(0f, s.elasticity, what + " no elastic overshoot");
        }

        // ---------------------------------------------------------------------------------------------- the shared values

        [Test]
        public void DragThreshold_Is12ReferencePixels_ScaledToTheScreen()
        {
            Assert.AreEqual(12, BoundedScroll.ResolveDragThresholdPx(1920f));
            Assert.AreEqual(6, BoundedScroll.ResolveDragThresholdPx(960f));
            Assert.AreEqual(24, BoundedScroll.ResolveDragThresholdPx(3840f));
            Assert.AreEqual(1, BoundedScroll.ResolveDragThresholdPx(10f), "Never below 1 px.");
        }

        [Test]
        public void ClampOffset_IsAnImmediateHardClamp_AndContentSmallerThanViewportDoesNotMove()
        {
            Assert.AreEqual(0f, BoundedScroll.ClampOffset(40f, 2000f, 1000f), "Cannot drag past the start.");
            Assert.AreEqual(-1000f, BoundedScroll.ClampOffset(-5000f, 2000f, 1000f), "Cannot drag past the end.");
            Assert.AreEqual(-300f, BoundedScroll.ClampOffset(-300f, 2000f, 1000f));
            Assert.AreEqual(0f, BoundedScroll.ClampOffset(-300f, 800f, 1000f), "Content smaller than the viewport: no movement.");
            Assert.AreEqual(0f, BoundedScroll.ClampOffset(-300f, 1000f, 1000f), "Equal sizes: no movement.");
        }

        [Test]
        public void Configure_AppliesTheFrozenValues_AndTheEventSystemGetsTheScaledThreshold()
        {
            var es = new GameObject("ES", typeof(EventSystem)); _spawned.Add(es);
            var go = new GameObject("S", typeof(RectTransform), typeof(ScrollRect)); _spawned.Add(go);
            ScrollRect s = go.GetComponent<ScrollRect>();
            s.inertia = true; s.movementType = ScrollRect.MovementType.Elastic; s.elasticity = 0.5f;
            BoundedScroll.Configure(s, horizontal: false, vertical: true);
            AssertFrozen(s, false, true, "Configure");
            Assert.NotNull(go.GetComponent<BoundedScrollDragThreshold>());
            BoundedScroll.ApplyThreshold(es.GetComponent<EventSystem>(), 1920f);
            Assert.AreEqual(12, es.GetComponent<EventSystem>().pixelDragThreshold, "12 reference px at the 1920 reference width.");
            BoundedScroll.ApplyThreshold(es.GetComponent<EventSystem>(), 960f);
            Assert.AreEqual(6, es.GetComponent<EventSystem>().pixelDragThreshold, "Scaled with the screen.");
        }

        [Test]
        public void CanScroll_IsFalseWhenContentFitsTheViewport()
        {
            var root = new GameObject("R", typeof(RectTransform), typeof(ScrollRect)); _spawned.Add(root);
            var vp = new GameObject("V", typeof(RectTransform)); vp.transform.SetParent(root.transform, false);
            var ct = new GameObject("C", typeof(RectTransform)); ct.transform.SetParent(vp.transform, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(500, 500);
            ((RectTransform)vp.transform).sizeDelta = new Vector2(500, 500);
            ((RectTransform)ct.transform).sizeDelta = new Vector2(400, 300);
            ScrollRect s = root.GetComponent<ScrollRect>(); s.viewport = (RectTransform)vp.transform; s.content = (RectTransform)ct.transform;
            Assert.IsFalse(BoundedScroll.CanScroll(s, true));
            Assert.IsFalse(BoundedScroll.CanScroll(s, false));
            ((RectTransform)ct.transform).sizeDelta = new Vector2(900, 300);
            Assert.IsTrue(BoundedScroll.CanScroll(s, true));
            Assert.IsFalse(BoundedScroll.CanScroll(s, false));
        }

        // ---------------------------------------------------------------------------------------------- Collection

        [Test]
        public void Collection_GridIsVerticallyBounded_AndTheChipsAndButtonsStayFixed()
        {
            var go = new GameObject("CollScrollHost"); _spawned.Add(go);
            go.AddComponent<CollectionPresenter>().Initialize(null, () => { });
            GameObject canvas = GameObject.Find("CollectionCanvas");
            FixCanvas(canvas);
            Transform c = canvas.transform;

            ScrollRect grid = c.Find("GridPanel/CollectionScroll").GetComponent<ScrollRect>();
            AssertFrozen(grid, false, true, "Collection grid");
            Assert.IsNull(c.GetComponentsInChildren<ScrollRect>(true).FirstOrDefault(s => s != grid), "the grid is the screen's one scroll surface: the class filter is a chip, not a second strip");

            foreach (string fixedName in new[] { "BackButton", "OpenDeckBuilderButton", "ChipFilter", "ChipSearch", "ChipSort", "Btn_Evolve", "Btn_Burn" })
            {
                Transform t = c.GetComponentsInChildren<Transform>(true).First(x => x.name == fixedName);
                Assert.IsFalse(IsUnder(t, grid.content), fixedName + " is outside the card-grid content.");
            }
            Assert.IsFalse(BoundedScroll.CanScroll(grid, true), "Never horizontal.");
        }

        // ---------------------------------------------------------------------------------------------- Deck Builder

        [Test]
        public void DeckBuilder_HasTwoSeparateVerticalBoundedLists_AndFixedHeaderStatsStatusRail()
        {
            var go = new GameObject("DeckScrollHost"); _spawned.Add(go);
            go.AddComponent<DeckBuilderPresenter>().Initialize(null, null, () => { });
            GameObject canvas = GameObject.Find("DeckBuilderCanvas");
            FixCanvas(canvas);
            Transform c = canvas.transform;

            ScrollRect cards = c.Find("CollectionPanel/CollectionScroll").GetComponent<ScrollRect>();
            ScrollRect deck = c.Find("DeckPanel/DeckScroll").GetComponent<ScrollRect>();
            AssertFrozen(cards, false, true, "CollectionScroll");
            AssertFrozen(deck, false, true, "DeckScroll");
            Assert.AreNotSame(cards.content, deck.content);
            Assert.IsFalse(IsUnder(deck.transform, cards.transform) || IsUnder(cards.transform, deck.transform));

            foreach (string fixedName in new[] { "HeaderBar", "ActionRail", "Btn_Back_Rail", "Btn_Recommended", "Btn_Confirm" })
            {
                Transform t = c.GetComponentsInChildren<Transform>(true).First(x => x.name == fixedName);
                Assert.IsFalse(IsUnder(t, cards.content) || IsUnder(t, deck.content), fixedName + " is fixed (outside both scrolling contents).");
            }
            // Actionable controls on the fixed rail do not overlap either list.
            Rect rail = WorldRect((RectTransform)c.Find("ActionRail"));
            Assert.AreEqual(0f, OverlapArea(rail, WorldRect((RectTransform)cards.transform)), 0.5f);
            Assert.AreEqual(0f, OverlapArea(rail, WorldRect((RectTransform)deck.transform)), 0.5f);
        }

        // ---------------------------------------------------------------------------------------------- Empire

        private Transform OpenEmpire()
        {
            var go = new GameObject("EmpireScrollHost"); _spawned.Add(go);
            var p = go.AddComponent<EmpirePresenter>();
            p.Initialize(onBackToHome: null);
            FixCanvas(p.CanvasObjectForTests);
            return p.CanvasObjectForTests.transform;
        }

        [Test]
        public void Empire_InnerWorldScrollOwnsTheTerrain_BothAxes_OuterRootScrollIsNotAnInputSurface()
        {
            Transform c = OpenEmpire();
            ScrollRect world = c.Find("EmpireConstructionRoot/EmpireWorldViewport/EmpireWorldScroll").GetComponent<ScrollRect>();
            AssertFrozen(world, true, true, "EmpireWorldScroll");
            Assert.IsTrue(BoundedScroll.CanScroll(world, true), "Terrain is wider than the viewport.");
            Assert.IsTrue(BoundedScroll.CanScroll(world, false), "Terrain is taller than the viewport: Castle/Tree/Storage are reachable.");

            ScrollRect outer = c.GetComponent<ScrollRect>();
            Assert.NotNull(outer);
            Assert.IsFalse(outer.enabled, "The canvas-root ScrollRect is not an input surface.");
        }

        [Test]
        public void Empire_MarkersAreChildrenOfWorldContent_AtTheirScaledWorldPositions_AllInsideTheScrollableTerrain()
        {
            Transform c = OpenEmpire();
            RectTransform content = (RectTransform)c.Find("EmpireConstructionRoot/EmpireWorldViewport/EmpireWorldScroll/Viewport/WorldContent");
            Assert.NotNull(content);
            var markers = content.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("WorldMarker_")).ToList();
            Assert.AreEqual(10, markers.Count, "One marker per building.");
            foreach (Button m in markers)
            {
                Assert.AreSame(content, m.transform.parent, m.name + " is a direct child of WorldContent.");
                Vector2 p = ((RectTransform)m.transform).anchoredPosition;
                Assert.GreaterOrEqual(p.x, 0f); Assert.LessOrEqual(p.x, content.rect.width, m.name + " inside the terrain (x).");
                Assert.LessOrEqual(p.y, 0f); Assert.GreaterOrEqual(p.y, -content.rect.height, m.name + " inside the terrain (y).");
                Rect r = ((RectTransform)m.transform).rect;
                Assert.GreaterOrEqual(r.width, 56f); Assert.GreaterOrEqual(r.height, 56f);
            }
            // Approved terrain placement sheet: the Castle tap area spans its plate (2549..2931) and runs from 99 px above its medallion centre
            // (549) to the plate bottom (704): centre (2740, 577) in native terrain pixels (scale 1).
            RectTransform castle = (RectTransform)markers.First(b => b.name == "WorldMarker_Castle").transform;
            Assert.AreEqual(2740f, castle.anchoredPosition.x, 0.01f);
            Assert.AreEqual(-577f, castle.anchoredPosition.y, 0.01f);
        }

        [Test]
        public void Empire_TerrainViewport_DoesNotOverlapAnyOtherActionableRegion()
        {
            // The terrain window spans the whole working area, so "no overlap" is by draw order: it is the FIRST child of the root (every
            // row, chip and button inside the root draws and takes taps above it) and the root, left nav and header are drawn after it.
            Transform c = OpenEmpire();
            Transform root = c.Find("EmpireConstructionRoot");
            Transform viewport = root.Find("EmpireWorldViewport");
            Assert.AreEqual(0, viewport.GetSiblingIndex(), "The terrain viewport is under every other control in the root.");
            foreach (string name in new[] { "ZoomControl", "CollectConstructionButton" })
                Assert.Greater(root.Find(name).GetSiblingIndex(), 0, name + " draws above the terrain.");
            Assert.IsNull(c.Find("EmpireLeftNav"), "D43: the invisible left nav is gone.");
            // The header is built before the root, so it is checked by geometry: no header button overlaps the terrain window.
            Rect window = WorldRect((RectTransform)viewport);
            foreach (Button b in c.Find("EmpireHeader").GetComponentsInChildren<Button>(true))
                Assert.AreEqual(0f, OverlapArea(window, WorldRect((RectTransform)b.transform)), 1f, b.name + " does not sit under the terrain window.");
        }

        [Test]
        public void Empire_DetailOverlayIsASeparateFixedCanvas_NotPartOfTheTerrain()
        {
            var go = new GameObject("EmpireDetailHost"); _spawned.Add(go);
            var p = go.AddComponent<EmpirePresenter>();
            p.Initialize(onBackToHome: null);
            p.OpenBuildingDetailForTests(EmpireBuildingKind.Castle);
            GameObject detail = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName);
            Assert.NotNull(detail);
            Assert.IsFalse(IsUnder(detail.transform, p.CanvasObjectForTests.transform), "The overlay is not a child of the scrolling Empire canvas.");
            Assert.IsNull(detail.GetComponentInChildren<ScrollRect>(true), "The overlay has no scroll of its own.");
        }

        [Test]
        public void Empire_ReducedMotion_KeepsTheSameGeometryAndBounds()
        {
            MotionPolicy.ReduceMotion = false;
            Transform a = OpenEmpire();
            Rect va = WorldRect((RectTransform)a.Find("EmpireConstructionRoot/EmpireWorldViewport"));
            Vector2 ca = ((RectTransform)a.Find("EmpireConstructionRoot/EmpireWorldViewport/EmpireWorldScroll/Viewport/WorldContent")).rect.size;
            foreach (GameObject g in _spawned.ToArray()) { Object.DestroyImmediate(g); }
            _spawned.Clear();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            SaveSystem.CurrentProfile.settingsReduceMotionEnabled = true;
            Transform b = OpenEmpire();
            Rect vb = WorldRect((RectTransform)b.Find("EmpireConstructionRoot/EmpireWorldViewport"));
            ScrollRect world = b.Find("EmpireConstructionRoot/EmpireWorldViewport/EmpireWorldScroll").GetComponent<ScrollRect>();
            Assert.AreEqual(va.size.x, vb.size.x, 0.5f); Assert.AreEqual(va.size.y, vb.size.y, 0.5f);
            Assert.AreEqual(ca, world.content.rect.size);
            AssertFrozen(world, true, true, "Reduced Motion terrain");
        }

        // ---------------------------------------------------------------------------------------------- Campaign

        private Transform OpenCampaign(params string[] unlocked)
        {
            var profile = new PlayerProfile { unlockedStageIds = new List<string>(unlocked) };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            var go = new GameObject("CampaignScrollHost"); _spawned.Add(go);
            go.AddComponent<CampaignMapPresenter>().Initialize(onBackToHome: null, onLaunchBattle: null);
            GameObject canvas = GameObject.Find("CampaignMapCanvas");
            FixCanvas(canvas);
            return canvas.transform;
        }

        [Test]
        public void Campaign_AnchoredModeIsStatic_AndNodesSitAtTheirMeasuredAnchors()
        {
            Transform c = OpenCampaign("1-1");
            ScrollRect scroll = c.Find("StageScrollView").GetComponent<ScrollRect>();
            AssertFrozen(scroll, false, false, "Campaign anchored map");
            Transform node = c.Find("StageScrollView/Viewport/StageNodesContent/StageNode_1-1");
            Assert.NotNull(node);
            Vector2 a = CampaignMapPresenter.MeasuredNodeAnchorsPx[0];
            Vector2 p = ((RectTransform)node).anchoredPosition;
            Assert.AreEqual(a.x, p.x, 0.5f);
            Assert.AreEqual(-(a.y - CampaignMapPresenter.MapRegionTopPx), p.y, 0.5f);
        }

        [Test]
        public void Campaign_RowModeIsHorizontallyBounded_AndTheMapNoLongerOverlapsTheHeader()
        {
            Transform c = OpenCampaign("1-1", "1-2", "1-3", "1-4", "1-5", "1-6", "1-7", "1-8");
            ScrollRect scroll = c.Find("StageScrollView").GetComponent<ScrollRect>();
            AssertFrozen(scroll, true, false, "Campaign row mode");
            Assert.IsTrue(BoundedScroll.CanScroll(scroll, true), "The row is wider than the viewport.");
            Assert.IsFalse(BoundedScroll.CanScroll(scroll, false));

            Rect header = WorldRect((RectTransform)c.Find("CampaignHeader"));
            Rect map = WorldRect((RectTransform)c.Find("StageScrollView"));
            Assert.LessOrEqual(map.yMax, header.yMin + 0.5f, "The stage map starts at the header's bottom edge (no 4 px overlap).");
        }

        [Test]
        public void Campaign_DetailAndPlayAreFixed_NotChildrenOfTheMovingMap()
        {
            Transform c = OpenCampaign("1-1");
            var host = _spawned.Last();
            host.GetComponent<CampaignMapPresenter>().OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("1-1"));
            ScrollRect scroll = c.Find("StageScrollView").GetComponent<ScrollRect>();
            Transform launch = c.Find("StageDetailModal/DetailPanel/Btn_Launch");
            Transform close = c.Find("StageDetailModal/DetailPanel/Btn_Close");
            Assert.NotNull(launch); Assert.NotNull(close);
            Assert.IsFalse(IsUnder(launch, scroll.content) || IsUnder(close, scroll.content), "Play/Close are fixed while the map moves.");
            Rect panel = WorldRect((RectTransform)c.Find("StageDetailModal/DetailPanel"));
            Assert.AreEqual(0f, OverlapArea(panel, WorldRect((RectTransform)c.Find("StageScrollView"))), 1f, "The detail card sits in the reserved right column.");
        }

        [Test]
        public void Campaign_ReducedMotion_KeepsTheSameMapGeometry()
        {
            Transform a = OpenCampaign("1-1");
            Rect ra = WorldRect((RectTransform)a.Find("StageScrollView"));
            foreach (GameObject g in _spawned.ToArray()) Object.DestroyImmediate(g);
            _spawned.Clear();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            SaveSystem.CurrentProfile.settingsReduceMotionEnabled = true;
            MotionPolicy.ReduceMotion = true;
            Transform b = OpenCampaign("1-1");
            Rect rb = WorldRect((RectTransform)b.Find("StageScrollView"));
            Assert.AreEqual(ra.size.x, rb.size.x, 0.5f); Assert.AreEqual(ra.size.y, rb.size.y, 0.5f);
            Assert.AreEqual(ra.yMax, rb.yMax, 0.5f);
        }
    }
}
