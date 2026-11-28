using System.Linq;
using MyriadOfDragons.UI;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class HomeReleaseGateTests
    {
        private GameObject _spawned;

        [SetUp]
        public void Setup()
        {
            _spawned = new GameObject("HomeReleaseGateHarness");
        }

        [TearDown]
        public void TearDown()
        {
            if (_spawned != null)
            {
                Object.DestroyImmediate(_spawned);
            }
        }

        [Test]
        public void Home_ScreenRootGeometry_IsInsideCanvas_AndOrderedCorrectly()
        {
            var presenter = _spawned.AddComponent<HomePagePresenter>();
            presenter.BuildHomePageUIForTests();

            GameObject canvas = presenter.HomeCanvasObjectForTests;
            Assert.NotNull(canvas, "Home gate: expected a Home canvas to be created.");

            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            UIReleaseGateTestUtility.RequireInsideCanvas("Home canvas", canvasRect);

            // Art-bound Home: the approved artwork draws the scene; controls are transparent hit areas inside the canvas.
            Assert.IsNull(canvas.transform.Find("ContentPanel/DestinationBar"), "Home gate: the duplicate five-button dock must not return.");
            Assert.IsNull(canvas.transform.Find("ContentPanel/HomeFeedCanvas"), "Home gate: the swipeable feed is retired.");
            Assert.IsNull(canvas.transform.Find("EmpireConstructionRoot"), "Empire construction belongs on Empire screen, not Home.");
            foreach (string region in HomeSemanticRegions.All)
                Assert.IsNotNull(canvas.transform.Find(region), "Home must expose semantic region " + region);

            foreach (string controlName in BuiltControlNames())
            {
                RectTransform obj = FindByName(canvas.transform, controlName)?.GetComponent<RectTransform>();
                Assert.NotNull(obj, "Home gate: missing control " + controlName);
                UIReleaseGateTestUtility.RequireInsideCanvas(controlName, obj);
            }
        }

        /// <summary>CR-130: the controls the Home presenter really builds in THIS build. Stale since 2026-10-03: WORLD MAP and GUILD are demo-only (release gate D2), the "+" beside the pills is gone (MS-60) and Shop / Collection / Social are retired
        /// secondary names nothing builds. The four pillars, identity, the three currency hits, Events, Quests, Shop and Menu stay required. (HomeRail_WorldMap is still opened by the Empire Home through its demo-only hit; a release build has no such route by design.)</summary>
        private static System.Collections.Generic.IEnumerable<string> BuiltControlNames()
        {
            var skip = new System.Collections.Generic.HashSet<string> { HomeArtBoundLayout.HudPlus.Name };
#if !MOD_DEMO_DATA
            skip.Add(HomeArtBoundLayout.WorldMap.Name); skip.Add(HomeArtBoundLayout.Guild.Name);
#endif
            return HomeArtBoundLayout.ActiveControls.Select(c => c.Name).Where(n => !skip.Contains(n)).Concat(HomePrimaryLayout.PillarNames);
        }

        private static Transform FindByName(Transform root, string name)
        {
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == name) return tr;
            return null;
        }

        [Test]
        public void Home_NestedCoordinatesAndInput_AreSafeForClicks()
        {
            var presenter = _spawned.AddComponent<HomePagePresenter>();
            presenter.BuildHomePageUIForTests();

            GameObject canvas = presenter.HomeCanvasObjectForTests;
            Assert.NotNull(canvas, "Home gate: expected a Home canvas to be created.");

            var names = new System.Collections.Generic.List<string>();
            foreach (string controlName in BuiltControlNames())
            {
                names.Add(controlName);
                GameObject actionRoot = FindByName(canvas.transform, controlName)?.gameObject;
                UIReleaseGateTestUtility.AssertActionRoot(actionRoot, controlName);
                UIReleaseGateTestUtility.AssertDecorativeChildrenAreNonRaycastable(actionRoot, controlName);
            }

            UIReleaseGateTestUtility.AssertNoBlockingGraphicOverAction(canvas, names.ToArray());
        }
    }
}
