using MyriadOfDragons.Data;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class HomeArtHitAreasTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHomeHit_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == name) return tr;
            return null;
        }

        private GameObject BuildHome()
        {
            var go = new GameObject("HomeHit");
            _spawned.Add(go);
            go.AddComponent<HomePagePresenter>().BuildHomePageUIForTests();
            return GameObject.Find("HomePageCanvas");
        }

#if MOD_DEMO_DATA
        private static readonly HomeArtBoundLayout.Control[] Controls = HomeArtBoundLayout.ActiveControls.Where(c => c.Name != HomeArtBoundLayout.HudPlus.Name).ToArray();      // MT-194: MS-60 removed the "+" beside the currency pills (HudPlus is never drawn)
#else
        // release gate D2: WORLD MAP and GUILD have no deployed server authority, so a non-demo Home does not draw their rail items (HomePagePresenter builds them only under MOD_DEMO_DATA)
        private static readonly HomeArtBoundLayout.Control[] Controls = HomeArtBoundLayout.ActiveControls.Where(c => c.Name != "HomeRail_WorldMap" && c.Name != "HomeRail_Guild" && c.Name != HomeArtBoundLayout.HudPlus.Name).ToArray();
#endif

        [Test]
        public void Home_HitAreas_AreExactlyTheArtworkControls_AtTheArtworkRects()
        {
            GameObject canvas = BuildHome();
            Assert.IsNull(FindDeep(canvas.transform, "DestinationBar"), "no bottom dock");
            Assert.IsNull(FindDeep(canvas.transform, "HomeArtHitAreas"), "no legacy hit-area layer");
            foreach (Transform t in canvas.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(t.name.StartsWith("HomeCommandTile_") || t.name.StartsWith("FeedCard_") || t.name.StartsWith("HomeWorldObject_")
                    || t.name.StartsWith("HomeTile_") || t.name.StartsWith("HomeChatBox") || t.name == "Btn_Home", "retired layer: " + t.name);

            foreach (HomeArtBoundLayout.Control c in Controls)
            {
                Transform t = FindDeep(canvas.transform, c.Name);
                Assert.IsNotNull(t, c.Name);
                Assert.IsNotNull(t.GetComponent<Button>(), c.Name);
                Assert.IsTrue(t.GetComponent<Image>().raycastTarget, c.Name);
                RectTransform r = (RectTransform)t;
                Rect hitRect = HomeArtBoundLayout.HitRectForTests(c);
                Assert.AreEqual(hitRect.xMin / 1920f, r.anchorMin.x, 0.001f, c.Name + " hit x");
                Assert.AreEqual(1f - hitRect.yMax / 1080f, r.anchorMin.y, 0.001f, c.Name + " hit top");
                Assert.AreEqual(hitRect.xMax / 1920f, r.anchorMax.x, 0.001f, c.Name + " hit right");
                Assert.AreEqual(1f - hitRect.yMin / 1080f, r.anchorMax.y, 0.001f, c.Name + " hit bottom");
            }
            // The buttons on Home: the artwork controls and the four pillars, every one present; the Shop / Collection / Social secondary actions are retired (5a35359e7) and nothing builds them (MT-194).
            // Beyond those, only the two known non-tappable or banner buttons may exist: the hidden Spells route host and the Home banner. Nothing legacy.
            var expected = Controls.Select(c => c.Name).Concat(HomePrimaryLayout.PillarNames).ToArray();
            var actual = canvas.GetComponentsInChildren<Button>(true).Select(b => b.name).ToArray();
            CollectionAssert.IsSubsetOf(expected, actual, "every artwork control and pillar is a button on Home");
            var extra = actual.Except(expected).ToArray();
            CollectionAssert.IsSubsetOf(extra, new[] { "HomeRail_Spells", "HomeBanner" }, "no other button on Home: " + string.Join(", ", extra));
            foreach (string retired in HomePrimaryLayout.SecondaryNames) CollectionAssert.DoesNotContain(actual, retired, retired + " is retired");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Background"), "one scenic backdrop");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Transform>(true).Count(t => t.name == HomePrimaryLayout.Container), "one pillar container");

            // Nothing but the hit areas (and never the artwork, covers or text) takes input.
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true))
                if (g.raycastTarget) Assert.IsNotNull(g.GetComponent<Button>(), "non-button graphic takes input: " + g.name);
        }

        [Test]
        public void CampaignStoryPillar_OpensTheCampaignMap_ForAReturningPlayer()
        {
            SaveManager.Load();
            SaveManager.SaveData.totalMatches = 1;
            GameObject canvas = BuildHome();
            FindDeep(canvas.transform, HomePrimaryLayout.PillarNames[0]).GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(GameObject.Find("CampaignMapCanvas"), "The Campaign/Story pillar routes to the Campaign map.");
        }
    }
}
