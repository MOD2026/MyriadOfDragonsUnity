using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Working-area composition for screens that have no V3/V4 handoff table (Empire, Avatar,
    /// Settings, Expedition). Battle/Formation stay on BattleReleaseLayoutTests vs the V4 anchors.
    /// Shop and Campaign map are excluded — pending GPT art.
    /// </summary>
    public class MetagameWorkingAreaLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsWorkingArea_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
        }

        [Test]
        public void Empire_ConstructionRoot_FillsBelowHeader_AndBuildingRowsDoNotOverlapQueue()
        {
            var go = new GameObject("EmpireWorkingAreaHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpirePresenter>();
            presenter.Initialize(onBackToHome: null, onOpenAvatar: () => { });
            PrepareCanvas(presenter.CanvasObjectForTests);

            RectTransform header = (RectTransform)presenter.CanvasObjectForTests.transform.Find("EmpireHeader");
            RectTransform root = (RectTransform)presenter.CanvasObjectForTests.transform.Find("EmpireConstructionRoot");
            Assert.NotNull(header);
            Assert.NotNull(root);

            Rect headerBounds = WorldBounds(header);
            Rect rootBounds = WorldBounds(root);
            Assert.Greater(rootBounds.height, 850f,
                "Construction working area must use the space under the header, not a floating 0.12–0.82 island.");
            Assert.Greater(rootBounds.yMax + 1f, headerBounds.yMin - 40f,
                "Construction panel top must sit just under the header, not leave a decorative gap.");

            string[] regions =
            {
                "EmpireConstructionRoot/ZoomControl",
                "EmpireConstructionRoot/CastleRow",   // one selected row at a time (the others are inactive)
                "EmpireConstructionRoot/EmpireStatus",
                "EmpireConstructionRoot/ActiveProjectDetail",
                "EmpireConstructionRoot/CollectConstructionButton",
            };
            AssertNoPairOverlaps(presenter.CanvasObjectForTests.transform, regions);
        }

        [Test]
        public void Avatar_BodyFillsWorkingArea_AndDoesNotReserveEmptyCrestWell()
        {
            var go = new GameObject("AvatarWorkingAreaHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<AvatarPresenter>();
            presenter.Initialize(onBackToHome: null, onOpenEmpire: () => { });
            PrepareCanvas(presenter.CanvasObjectForTests);

            RectTransform body = (RectTransform)presenter.CanvasObjectForTests.transform.Find("AvatarBody");
            Assert.NotNull(body);
            Rect bodyBounds = RefBounds(body);
            Assert.Greater(bodyBounds.width, 1700f, "Avatar body must use the working width, not a 0.12–0.88 island.");
            Assert.Greater(bodyBounds.height, 850f, "Avatar body must fill under the header.");
            Assert.IsNull(presenter.CanvasObjectForTests.transform.Find("AvatarBody/Crest"),
                "Empty unsprited crest well is dead space — combat copy uses that column instead.");
            Assert.NotNull(presenter.CanvasObjectForTests.transform.Find("AvatarBody/CombatStats"));
            Assert.IsNull(presenter.CanvasObjectForTests.transform.Find("AvatarBody/Btn_OpenEmpire"), "D60: no OPEN EMPIRE on the Avatar");
        }

        [Test]
        public void Expedition_StageScrollUsesLowerBand_AndNodeCopyDoesNotStack()
        {
            var go = new GameObject("ExpeditionWorkingAreaHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpireExpeditionPresenter>();
            presenter.Initialize(onBack: null);
            PrepareCanvas(presenter.CanvasObjectForTests);

            // WH-29 (d2dc90b2): with three or fewer rotation stages the kit-bound screen shows them as StageWindows, not as the scroll list
            Transform windows = presenter.CanvasObjectForTests.transform.Find("StageWindows");
            RectTransform scroll = (RectTransform)presenter.CanvasObjectForTests.transform.Find("StageScrollView");
            Assert.IsTrue(windows != null || scroll != null, "The stage list (windows or scroll) must exist.");
            if (scroll != null)
            {
                Rect scrollBounds = WorldBounds(scroll);
                Assert.Less(scrollBounds.yMin, 80f, "Stage list must use the lower working band, not stop at y=0.18.");
                Assert.Greater(scrollBounds.height, 700f);
                Transform node = scroll.Find("Viewport/StageNodesContent/StageNode_exp-1");
                Assert.NotNull(node);
                AssertNoPairOverlaps(node, new[] { "Title", "Rewards", "Btn_Clear/Hint" });
            }
            else
            {
                Rect hostBounds = WorldBounds((RectTransform)windows);
                Assert.Greater(hostBounds.width, 900f, "Stage windows use the working width.");
                var texts = windows.GetComponentsInChildren<Text>(false).Where(t => !string.IsNullOrEmpty(t.text)).Select(t => Inset(WorldBounds(t.rectTransform), 2f)).ToList();
                for (int i = 0; i < texts.Count; i++)
                    for (int j = i + 1; j < texts.Count; j++)
                        Assert.IsFalse(texts[i].Overlaps(texts[j]), "Stage window copy must not stack.");
            }
        }

        [Test]
        public void BattlePass_TrackTableFillsShell_AndSeasonXpLabelDoesNotOverlapBar()
        {
            var go = new GameObject("BattlePassWorkingAreaHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<BattlePassPresenter>();
            presenter.Initialize(onBackToHome: null);
            PrepareCanvas(presenter.CanvasObjectForTests);

            RectTransform tracks = (RectTransform)presenter.CanvasObjectForTests.transform.Find("TrackTable");
            Assert.NotNull(tracks);
            Rect trackBounds = WorldBounds(tracks);
            Assert.Greater(trackBounds.width, 1600f, "Dual-track table must use the shell width, not a centre island.");
            Assert.Greater(trackBounds.height, 500f, "Dual-track table must use the mid-screen well.");

            // WH-63: the 3D kit draws the XP caption as part of the piece; the row's own text is XpValues
            RectTransform xpLabel = (RectTransform)(presenter.CanvasObjectForTests.transform.Find("SeasonXpRow/Label") ?? presenter.CanvasObjectForTests.transform.Find("SeasonXpRow/XpValues"));
            RectTransform xpBar = (RectTransform)presenter.CanvasObjectForTests.transform.Find("SeasonXpRow/XpBar");
            Assert.IsFalse(Inset(WorldBounds(xpLabel), 2f).Overlaps(Inset(WorldBounds(xpBar), 2f)));
            Assert.NotNull(presenter.CanvasObjectForTests.transform.Find("PremiumBar/Btn_UnlockPremium"));
        }

        [Test]
        public void DailyLogin_BothPanelsUseWorkingColumns_AndQuestCopyDoesNotOverlapClaim()
        {
            var go = new GameObject("DailyLoginWorkingAreaHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);
            PrepareCanvas(presenter.CanvasObjectForTests);

            RectTransform login = (RectTransform)presenter.CanvasObjectForTests.transform.Find("DailyLoginPanel");
            RectTransform quests = (RectTransform)presenter.CanvasObjectForTests.transform.Find("DailyQuestsPanel");
            Assert.Greater(RefBounds(login).height, 800f);
            Assert.Greater(RefBounds(quests).height, 800f);
            Assert.Greater(RefBounds(login).width + RefBounds(quests).width, 1500f);

            Transform row = presenter.CanvasObjectForTests.transform.Find("DailyQuestsPanel/QuestRow_0");
            AssertNoPairOverlaps(row, new[] { "QuestCopy", "Btn_Claim" });
        }

        [Test]
        public void BuildingDetail_PanelFillsOverlay_AndReturnDoesNotOverlapTitle()
        {
            var go = new GameObject("BuildingDetailWorkingAreaHarness");
            _spawned.Add(go);
            var empire = go.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null, onOpenAvatar: () => { });
            empire.OpenBuildingDetailForTests(EmpireBuildingKind.Castle);
            GameObject canvas = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName);
            PrepareCanvas(canvas);

            RectTransform panel = (RectTransform)canvas.transform.Find("DetailPanel");
            // UIUX compact handoff: ONE detail surface at (640,176,744,566), beside the Empire screen's building-art well.
            // d1f2c388: the approved shell is a full-canvas composition, so the panel holds at least the handoff's detail surface
            Assert.GreaterOrEqual(WorldBounds(panel).width, EmpireBuildingDetailPresenter.SurfacePx.width - 1.5f, "Detail popup holds the handoff's detail surface.");
            Assert.GreaterOrEqual(WorldBounds(panel).height, EmpireBuildingDetailPresenter.SurfacePx.height - 1.5f);
            // The shell-bound detail has one Back hit region (Btn_Return) and the runtime building name; the old
            // DetailHeader/Title/Btn_Close trio was superseded duplicate chrome.
            AssertNoPairOverlaps(canvas.transform.Find("DetailPanel"),
                new[] { "Btn_Return", "BuildingName" });
        }

        [Test]
        public void Home_IdentityAndHudControls_DoNotOverlapEachOther()
        {
            var go = new GameObject("HomeSeasonHudHarness");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            PrepareCanvas(home.HomeCanvasObjectForTests);

            Transform canvas = home.HomeCanvasObjectForTests.transform;
            // Since 9ac83b6b the 4th pill (Materials) is display-only: it owns no hit region (no "HudPill_Materials"), so its baked slot is checked
            // through the runtime value drawn in it ("HudValue_Materials"). The other three pills and "+" are still the hit regions.
            // CR-110 (d4a99d52): the Empire scene is the Home and its chrome owns the HUD. Identity = IdentityHit, Events = EventsHit; the pills keep their HudPill_* names
            // (Materials display only). Overlap is checked between every control that exists.
            Rect? Find(string n)
            {
                Transform t = canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n && x.gameObject.activeInHierarchy);
                return t is RectTransform rt ? WorldBounds(rt) : (Rect?)null;
            }
            string[] names = { "IdentityHit", "EventsHit", "HudPill_Gold", "HudPill_Gems", "HudPill_Stamina", "HudPill_Materials" };
            var found = new List<(string n, Rect r)>();
            foreach (string n in names) { Rect? r = Find(n); if (r.HasValue) found.Add((n, r.Value)); }
            Assert.GreaterOrEqual(found.Count, 3, "The currency pills (and the identity header, when drawn) and the currency pills must exist; found: " + string.Join(",", found.Select(f => f.n)));
            for (int i = 0; i < found.Count; i++)
                for (int j = i + 1; j < found.Count; j++)
                    Assert.IsFalse(Inset(found[i].r, 2f).Overlaps(Inset(found[j].r, 2f)), found[i].n + " overlaps " + found[j].n);
        }

        private static void PrepareCanvas(GameObject canvasGo)
        {
            Assert.NotNull(canvasGo);
            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform rt in canvasGo.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
        }

        private static void AssertNoPairOverlaps(Transform root, string[] relativePaths)
        {
            var bounds = new Dictionary<string, Rect>();
            foreach (string path in relativePaths)
            {
                Transform target = root.Find(path);
                Assert.NotNull(target, $"Missing '{path}'.");
                bounds[path] = Inset(WorldBounds((RectTransform)target), 2f);
            }

            string[] keys = bounds.Keys.ToArray();
            for (int i = 0; i < keys.Length; i++)
            {
                for (int j = i + 1; j < keys.Length; j++)
                {
                    Assert.IsFalse(bounds[keys[i]].Overlaps(bounds[keys[j]]),
                        $"'{keys[i]}' must not overlap '{keys[j]}' ({bounds[keys[i]]} vs {bounds[keys[j]]}).");
                }
            }
        }

        /// <summary>Bounds in 1920x1080 reference units, independent of the canvas scale factor the scaler applied.</summary>
        private static Rect RefBounds(RectTransform rect)
        {
            Rect world = WorldBounds(rect);
            var root = (RectTransform)rect.GetComponentInParent<Canvas>().rootCanvas.transform;
            var c = new Vector3[4];
            root.GetWorldCorners(c);
            float kx = c[2].x - c[0].x > 0f ? 1920f / (c[2].x - c[0].x) : 1f;
            float ky = c[2].y - c[0].y > 0f ? 1080f / (c[2].y - c[0].y) : 1f;
            return new Rect(world.x * kx, world.y * ky, world.width * kx, world.height * ky);
        }

        private static Rect WorldBounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float xMin = corners.Min(c => c.x);
            float xMax = corners.Max(c => c.x);
            float yMin = corners.Min(c => c.y);
            float yMax = corners.Max(c => c.y);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        private static Rect Inset(Rect rect, float pad)
        {
            return new Rect(rect.x + pad, rect.y + pad,
                Mathf.Max(0f, rect.width - pad * 2f), Mathf.Max(0f, rect.height - pad * 2f));
        }
    }
}
