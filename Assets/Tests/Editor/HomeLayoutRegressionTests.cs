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
    /// <summary>
    /// Home layout regression suite (LOCKED 2026-08-25): build at canonical 16:9, reject
    /// unintended actionable-root overlap, verify Button targetGraphic/raycast contracts,
    /// keep decorative graphics from blocking input, and assert known dead-space / Y bands.
    /// </summary>
    public class HomeLayoutRegressionTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsHomeLayout_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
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

        private HomePagePresenter BuildHome()
        {
            var go = new GameObject("HomeLayoutRegressionHarness");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject canvas = home.HomeCanvasObjectForTests;
            Assert.IsNotNull(canvas);
            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            return home;
        }

        [Test]
        public void ApplyNeutralActionButton_PreservesAlreadyAssignedSprite()
        {
            var go = new GameObject("NeutralActionPreserveSprite", typeof(RectTransform), typeof(Image), typeof(Button));
            _spawned.Add(go);
            Image img = go.GetComponent<Image>();
            Button btn = go.GetComponent<Button>();
            Sprite gear = Resources.Load<Sprite>("UI/Icons/icon_settings_gear");
            Assert.IsNotNull(gear, "Setup: settings gear sprite must exist under Resources/UI/Icons.");
            img.sprite = gear;

            HomeV3UiLibrary.ApplyNeutralActionButton(btn, img, Color.white);

            Assert.AreSame(gear, img.sprite,
                "ApplyNeutralActionButton must not null a sprite that was already assigned.");
            Assert.AreSame(img, btn.targetGraphic);
        }

        private static Transform FindByName(Transform root, string name)
        {
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == name) return tr;
            return null;
        }

        [Test]
        public void Home_Canonical16x9_ActionableRootsDoNotOverlap_AndInputContractsHold()
        {
            HomePagePresenter home = BuildHome();
            Transform canvas = home.HomeCanvasObjectForTests.transform;

            foreach (string region in HomeSemanticRegions.All)
                Assert.IsNotNull(canvas.Find(region), $"Missing semantic region '{region}'.");

            // Approved 02_home composition: header/HUD, left action rail, Events badge, and the four runtime pillars and the Shop action
            // sit over the single scenic backdrop; the legacy tile row and chat panel are retired.
            var actionable = new List<RectTransform>();
            var missing = new List<string>();
            // Controls Home deliberately does not draw in this build: HudPlus (MS-60: the "+" beside the currency pills is removed, Shop is reached from the left rail), and
            // WORLD MAP / GUILD outside a MOD_DEMO_DATA build (release gate D2: no deployed server authority, see HomePagePresenter's left rail).
#if MOD_DEMO_DATA
            var notDrawn = new HashSet<string> { "HudPlus" };
#else
            var notDrawn = new HashSet<string> { "HudPlus", "HomeRail_WorldMap", "HomeRail_Guild" };
#endif
            foreach (string name in HomeArtBoundLayout.ActiveControls.Select(c => c.Name)
                .Concat(HomePrimaryLayout.PillarNames)      // MT-115: Btn_Shop / Btn_Collection / Btn_Social are retired (5a35359e7) and nothing builds them
                .Where(n => !notDrawn.Contains(n)))      // MT-118
            {
                var found = (RectTransform)FindByName(canvas, name);
                if (found == null) missing.Add(name); else actionable.Add(found);
            }

            CollectionAssert.IsEmpty(missing, "MT-118: these actionable Home controls (HomeArtBoundLayout.ActiveControls + HomePrimaryLayout.PillarNames) are not in the built Home: " + string.Join(", ", missing));

            // Abutting edges (Identity bottom Y=100 / social top Y=100) are allowed; reject true interior overlap.
            for (int i = 0; i < actionable.Count; i++)
            {
                for (int j = i + 1; j < actionable.Count; j++)
                {
                    Rect a = UIReleaseGateTestUtility.GetScreenRect(actionable[i]);
                    Rect b = UIReleaseGateTestUtility.GetScreenRect(actionable[j]);
                    float overlapW = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    float overlapH = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    float area = Mathf.Max(0f, overlapW) * Mathf.Max(0f, overlapH);
                    Assert.Less(area, 1f,
                        $"Home actionable roots: interior overlap between '{actionable[i].name}' and '{actionable[j].name}' " +
                        $"(area={area:F1}) -> {UIReleaseGateTestUtility.BoundsText(actionable[i])} vs {UIReleaseGateTestUtility.BoundsText(actionable[j])}.");
                }
            }

            foreach (RectTransform rt in actionable)
                UIReleaseGateTestUtility.AssertActionRoot(rt.gameObject, rt.name);

            // Decorative: the backdrop must not steal clicks, and no feed/tile/rail leftovers exist.
            Image backdrop = canvas.Find("Background")?.GetComponent<Image>();
            Assert.IsNotNull(backdrop);
            Assert.IsFalse(backdrop.raycastTarget, "Home backdrop must be non-raycastable.");
            Assert.IsNull(canvas.Find("ContentPanel/HomeFeedCanvas"), "the swipeable feed is retired");
            foreach (Transform tr in canvas.GetComponentsInChildren<Transform>(true))
                Assert.IsFalse(tr.name.StartsWith("FeedCard_") || tr.name.StartsWith("HomeCommandTile_") || tr.name.StartsWith("HomeWorldObject_"), "retired Home layer: " + tr.name);
        }
    }
}
