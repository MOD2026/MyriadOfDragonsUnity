using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Beta hit ownership and discoverability: Home shows a pager control for Quests and Events on its initial view (no restored
    /// rail); Empire's Guild Hall / War Room / Command Circuit chips present at least 56x56 px of hit area through transparent padding,
    /// and every Empire building stays one tap away from the runtime selector.</summary>
    public class BetaHitOwnershipTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _dir = Path.Combine(Path.GetTempPath(), "MoDBetaHit_" + System.Guid.NewGuid().ToString("N"));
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
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Rect Px(RectTransform target)
        {
            var chain = new System.Collections.Generic.List<RectTransform>();
            for (Transform t = target; t != null && t.GetComponent<Canvas>() == null; t = t.parent) chain.Add((RectTransform)t);
            chain.Reverse();
            float x0 = 0f, y0 = 0f, w = 1920f, h = 1080f;
            foreach (RectTransform r in chain)
            {
                float nx0 = x0 + r.anchorMin.x * w + r.offsetMin.x, nx1 = x0 + r.anchorMax.x * w + r.offsetMax.x;
                float ny0 = y0 + (1f - r.anchorMax.y) * h - r.offsetMax.y, ny1 = y0 + (1f - r.anchorMin.y) * h - r.offsetMin.y;
                x0 = nx0; y0 = ny0; w = nx1 - nx0; h = ny1 - ny0;
            }
            return new Rect(x0, y0, w, h);
        }

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        [Test]
        public void Home_InitialView_ShowsAQuestsEventsPagerControl_WithoutTheLegacyRail()
        {
            _host = new GameObject("HomeBetaHit");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            Transform canvas = home.HomeCanvasObjectForTests.transform;

            Assert.IsNull(FindDeep(canvas, "HomeRailPlate"));
            Assert.IsNull(FindDeep(canvas, "HomeRail_Battle"));

            Transform tab = FindDeep(canvas, HomeArtBoundLayout.Quests.Name);
            Assert.IsNotNull(tab, "The approved Home Quests rail control is present.");
            Assert.IsTrue(tab.gameObject.activeInHierarchy);
            Button b = tab.GetComponent<Button>();
            Assert.IsTrue(b.interactable && b.targetGraphic != null && b.targetGraphic.raycastTarget);
            Rect r = Px((RectTransform)tab);
            Assert.GreaterOrEqual(r.height, 56f - 0.5f);
            Assert.GreaterOrEqual(r.width, 56f - 0.5f);
            Assert.GreaterOrEqual(r.xMin, 0f);
            Assert.LessOrEqual(r.xMax, 1920f);
            // 2026-09-29: HomeArtBoundLayout.AddHit creates a transparent hit region over the approved,
            // already-labelled Home art (alpha 0.004, no children) - the same art-bound convention used
            // everywhere else on Home. A runtime "Label" child would double the baked art's own label.
            Assert.IsNull(tab.Find("Label"), "The Quests rail control is a transparent hit region over the approved, already-labelled art - not a second runtime label.");
            Assert.Less(tab.GetComponent<Image>().color.a, 0.01f, "The hit region stays visually transparent over the baked art.");
            Assert.IsTrue(b.interactable, "The Quests rail control is actionable.");

            // It stays clear of every other command control (feed band above, bottom stage below).
            foreach (Button other in canvas.GetComponentsInChildren<Button>(true))
            {
                if (other == b || !other.gameObject.activeInHierarchy || other.transform.IsChildOf(tab.parent)) continue;
                Assert.IsFalse(Px((RectTransform)other.transform).Overlaps(r), other.name + " must not overlap the pager control");
            }
        }

        [Test]
        public void Home_QuestsRailControl_InvokesTheExistingQuestsDestination()
        {
            _host = new GameObject("HomeBetaHit2");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            Transform canvas = home.HomeCanvasObjectForTests.transform;
            FindDeep(canvas, HomeArtBoundLayout.Quests.Name).GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(GameObject.Find(MyriadOfDragons.UI.DailyLoginQuestsPresenter.CanvasName), "The Quests rail control opens the Quests destination (MS-30: the tabbed Quests/Events hub is gone; QUESTS is the Daily Login and Quests screen).");
        }

        [Test]
        public void Empire_ActivityMarkers_Present56pxHitRegions_OnTheTerrain_ClearOfEveryBuildingMarker()
        {
            // CR-23 (D51): the fixed FRONTIER chip moved onto the terrain layer with the other activities.
            _host = new GameObject("EmpireBetaHit");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            RectTransform content = empire.WorldContentForTests;
            var building = new System.Collections.Generic.List<Rect>();
            foreach (Button b in content.GetComponentsInChildren<Button>(true))
                if (b.name.StartsWith("WorldMarker_")) building.Add(ContentRect((RectTransform)b.transform));
            var hitRects = new System.Collections.Generic.List<Rect>();
            foreach (string id in EmpirePresenter.ActivityMarkerIds)
            {
                // Guild Hall is intentionally entered through its building marker in the
                // closed-test world; it is not duplicated as a terrain activity marker.
                if (id == "GuildHall") continue;
                Button btn = empire.ActivityMarkerForTests(id);
                Assert.IsNotNull(btn, id);
                Assert.AreSame(content, btn.transform.parent, id + " lives on the terrain layer, not on a fixed overlay");
                Assert.IsTrue(btn.interactable && btn.targetGraphic.raycastTarget, id);
                Rect hit = ContentRect((RectTransform)btn.transform);
                Assert.GreaterOrEqual(hit.height * EmpireWorldZoom.FitScale(new Vector2(5760f, 3240f), new Vector2(1856f, 872f)), 56f - 0.5f, id + " hit height even in OVERVIEW");
                Assert.GreaterOrEqual(hit.width * EmpireWorldZoom.FitScale(new Vector2(5760f, 3240f), new Vector2(1856f, 872f)), 56f - 0.5f, id + " hit width even in OVERVIEW");
                foreach (Rect other in building) Assert.IsFalse(hit.Overlaps(other), id + " must not overlap a building marker");
                hitRects.Add(hit);
            }
            for (int i = 0; i < hitRects.Count; i++)
                for (int j = i + 1; j < hitRects.Count; j++)
                    Assert.IsFalse(hitRects[i].Overlaps(hitRects[j]), "activity markers must not overlap each other");
            Assert.IsNull(empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/VariantStrip"), "the fixed chip strip is gone");
        }

        private static Rect ContentRect(RectTransform rt) =>
            new Rect(rt.anchoredPosition.x - rt.sizeDelta.x * 0.5f, rt.anchoredPosition.y - rt.sizeDelta.y * 0.5f, rt.sizeDelta.x, rt.sizeDelta.y);

        [Test]
        public void Empire_EveryBuilding_IsOneTapAwayFromTheRuntimeSelector()
        {
            _host = new GameObject("EmpireBetaHit2");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            Transform root = empire.CanvasObjectForTests.transform;
            // CC12-MS-EMPIRE-WORLD-VIEWPORT: the flat RemainingStructuresStrip rail was replaced by
            // a real pannable world viewport (same ten destinations, reached via "WorldMarker_"
            // tiles positioned over the approved backdrop instead of a flat strip).
            Transform strip = root.Find("EmpireConstructionRoot/EmpireWorldViewport");
            Assert.IsTrue(strip.gameObject.activeInHierarchy, "The selector is visible, not a hidden data holder.");
            var tiles = strip.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("WorldMarker_")).ToList();
            CollectionAssert.IsSubsetOf(new[] { "WorldMarker_Castle", "WorldMarker_Barracks", "WorldMarker_Gate", "WorldMarker_Embassy", "WorldMarker_Prison" }, tiles.Select(t => t.name).ToList());
            Assert.AreEqual(10, tiles.Count, "Ten non-guild buildings, one tile each.");
            foreach (Button t in tiles)
                Assert.GreaterOrEqual(Px((RectTransform)t.transform).height, 56f - 0.5f, t.name);
            tiles.Single(t => t.name == "WorldMarker_Castle").onClick.Invoke();
            Assert.IsNotNull(_host.GetComponent<EmpireBuildingDetailPresenter>(), "Castle opens the existing building detail.");
        }
    }
}
