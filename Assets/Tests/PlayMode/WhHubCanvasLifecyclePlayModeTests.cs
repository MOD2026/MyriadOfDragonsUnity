using System;
using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Play Mode teardown for the Deck Builder and the Campaign map: Destroy() lands at the end of the frame, so a
    /// rebuild, Back or Open-Collection must hide the outgoing canvas at once - otherwise the old canvas (and its
    /// raycast targets) is live beside its replacement, or beside the screen the caller just showed.
    /// </summary>
    public class WhHubCanvasLifecyclePlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _databaseHost;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWhHubLife_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _databaseHost = new GameObject("CardDatabase_WhHub");
            _databaseHost.AddComponent<CardDatabase>().Initialize();
            _host = new GameObject("WhHubLifeHost");
            // Empire's Back/Avatar handoff runs its CC9 exit fade (ScreenTransitionPresentation)
            // before invoking the callback and tearing down - Reduced Motion collapses that to an
            // immediate, synchronous invoke (same policy the presenter itself honors), so these
            // lifecycle assertions observe the handoff on this frame, same as Deck Builder/Campaign.
            MotionPolicy.ReduceMotion = true;
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = false;
            if (_host != null) UnityEngine.Object.Destroy(_host);
            if (_databaseHost != null) UnityEngine.Object.Destroy(_databaseHost);
            foreach (string n in new[] { "DeckBuilderCanvas", "CampaignMapCanvas", "EmpireCanvas", "AvatarCanvas", "HomePageCanvas" })
            {
                GameObject leftover = GameObject.Find(n);
                if (leftover != null) UnityEngine.Object.Destroy(leftover);
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Canvas[] Live(string name) =>
            UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c => c != null && c.name == name && c.gameObject.activeInHierarchy).ToArray();

        private static int LiveRaycast(string name) =>
            UnityEngine.Object.FindObjectsOfType<Graphic>()
                .Count(g => g != null && g.raycastTarget && g.gameObject.activeInHierarchy && g.canvas != null && g.canvas.rootCanvas.name == name);

        private static Button ButtonNamed(string canvasName, string buttonName) =>
            GameObject.Find(canvasName).GetComponentsInChildren<Button>(true).First(b => b.name == buttonName);

        // ------------------------------------------------------------ Deck Builder

        [UnityTest]
        public IEnumerator DeckBuilder_Rebuild_LeavesOneLiveCanvas_ThisVeryFrame()
        {
            var p = _host.AddComponent<DeckBuilderPresenter>();
            p.Initialize(onBackToHome: null);
            GameObject first = GameObject.Find("DeckBuilderCanvas");
            Assert.IsNotNull(first);
            int raycastOne = LiveRaycast("DeckBuilderCanvas");

            p.Initialize(onBackToHome: null);
            Assert.AreEqual(1, Live("DeckBuilderCanvas").Length, "one live canvas immediately");
            Assert.IsFalse(first.activeSelf, "the outgoing canvas is hidden at once");
            Assert.AreEqual(raycastOne, LiveRaycast("DeckBuilderCanvas"), "no second set of raycast targets");

            yield return null;
            Assert.IsTrue(first == null);
            Assert.AreEqual(1, Live("DeckBuilderCanvas").Length);
        }

        [UnityTest]
        public IEnumerator DeckBuilder_Back_HidesTheCanvasBeforeTheCallback_AndFiresOnce()
        {
            int calls = 0;
            bool liveInside = true;
            var p = _host.AddComponent<DeckBuilderPresenter>();
            p.Initialize(() => { calls++; liveInside = Live("DeckBuilderCanvas").Length > 0; });

            ButtonNamed("DeckBuilderCanvas", "Btn_Back_Rail").onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsFalse(liveInside, "the caller sees the screen underneath, not a still-live Deck Builder");
            Assert.AreEqual(0, LiveRaycast("DeckBuilderCanvas"), "no stale raycast blocker");

            p.TeardownUI(); // idempotent after Back already tore down
            yield return null;
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.name == "DeckBuilderCanvas"));
        }

        [UnityTest]
        public IEnumerator DeckBuilder_OpenCollection_HidesTheCanvasBeforeTheCallback()
        {
            int opened = 0;
            bool liveInside = true;
            var p = _host.AddComponent<DeckBuilderPresenter>();
            p.Initialize(null, null, () => { opened++; liveInside = Live("DeckBuilderCanvas").Length > 0; });

            ButtonNamed("DeckBuilderCanvas", "Tab_Cards").onClick.Invoke(); // MS-35 DEAD-19: the CARDS tab is the one route to the Collection
            Assert.AreEqual(1, opened);
            Assert.IsFalse(liveInside);
            yield return null;
            Assert.AreEqual(0, Live("DeckBuilderCanvas").Length);
        }

        [UnityTest]
        public IEnumerator DeckBuilder_TeardownThenReopen_CreatesExactlyOneCanvas()
        {
            var p = _host.AddComponent<DeckBuilderPresenter>();
            p.Initialize(onBackToHome: null);
            p.TeardownUI();
            Assert.AreEqual(0, Live("DeckBuilderCanvas").Length);
            p.Initialize(onBackToHome: null);
            Assert.AreEqual(1, Live("DeckBuilderCanvas").Length);
            yield return null;
            Assert.AreEqual(1, Live("DeckBuilderCanvas").Length);
        }

        // ------------------------------------------------------------ Campaign map

        [UnityTest]
        public IEnumerator Campaign_Rebuild_LeavesOneLiveCanvas_ThisVeryFrame()
        {
            var p = _host.AddComponent<CampaignMapPresenter>();
            p.Initialize(null, _ => default);
            GameObject first = GameObject.Find("CampaignMapCanvas");
            Assert.IsNotNull(first);

            p.Initialize(null, _ => default); // rebuild
            Assert.AreEqual(1, Live("CampaignMapCanvas").Length, "one live canvas immediately");
            Assert.IsTrue(first == null || !first.activeSelf, "the outgoing map canvas is gone or hidden at once (stale-canvas cleanup already destroys it immediately)");

            yield return null;
            Assert.AreEqual(1, Live("CampaignMapCanvas").Length);
        }

        [UnityTest]
        public IEnumerator Campaign_Back_HidesTheMapBeforeTheCallback_AndFiresOnce()
        {
            int calls = 0;
            bool liveInside = true;
            var p = _host.AddComponent<CampaignMapPresenter>();
            p.Initialize(() => { calls++; liveInside = Live("CampaignMapCanvas").Length > 0; }, _ => default);

            ButtonNamed("CampaignMapCanvas", "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsFalse(liveInside, "the caller sees the screen underneath, not a still-live map");
            yield return null;
            Assert.AreEqual(0, Live("CampaignMapCanvas").Length);
        }

        // ------------------------------------------------------------ Empire

        /// <summary>EmpirePresenter.TeardownUI() destroyed its root canvas without hiding it first -
        /// the same class of bug already fixed on Deck Builder / Campaign above (Destroy() lands at
        /// the end of the frame, so Back left the Empire canvas, and its raycast targets, live
        /// beside whatever screen the caller showed that same frame).</summary>
        [UnityTest]
        public IEnumerator Empire_Back_HidesTheCanvasBeforeTheCallback_AndFiresOnce()
        {
            int calls = 0;
            bool liveInside = true;
            var p = _host.AddComponent<EmpirePresenter>();
            p.Initialize(onBackToHome: () => { calls++; liveInside = Live("EmpireCanvas").Length > 0; });

            ButtonNamed("EmpireCanvas", "Btn_Back").onClick.Invoke();
            Assert.AreEqual(1, calls);
            Assert.IsFalse(liveInside, "the caller sees the screen underneath, not a still-live Empire canvas");
            Assert.AreEqual(0, LiveRaycast("EmpireCanvas"), "no stale raycast blocker");

            yield return null;
            Assert.AreEqual(0, Live("EmpireCanvas").Length);
        }

        [UnityTest]
        public IEnumerator Empire_OpenAvatar_HidesTheCanvasBeforeTheCallback()
        {
            int opened = 0;
            bool liveInside = true;
            var p = _host.AddComponent<EmpirePresenter>();
            p.Initialize(onBackToHome: null, onOpenAvatar: () => { opened++; liveInside = Live("EmpireCanvas").Length > 0; });

            ButtonNamed("EmpireCanvas", "OpenAvatarButton").onClick.Invoke();
            Assert.AreEqual(1, opened);
            Assert.IsFalse(liveInside, "the caller sees the screen underneath, not a still-live Empire canvas");
            yield return null;
            Assert.AreEqual(0, Live("EmpireCanvas").Length);
        }

        [UnityTest]
        public IEnumerator Empire_TeardownThenReopen_CreatesExactlyOneCanvas()
        {
            var p = _host.AddComponent<EmpirePresenter>();
            p.Initialize(onBackToHome: null);
            p.TeardownUI();
            Assert.AreEqual(0, Live("EmpireCanvas").Length);
            p.Initialize(onBackToHome: null);
            Assert.AreEqual(1, Live("EmpireCanvas").Length);
            yield return null;
            Assert.AreEqual(1, Live("EmpireCanvas").Length);
        }

        // ------------------------------------------------------------ Home -> Empire -> Back/Avatar
        // (the real HomePagePresenter entry point, not EmpirePresenter driven directly - confirms the
        // fix holds through the actual production call chain: HomePagePresenter.OpenEmpire's own
        // SafeDestroy(empire) is a SECOND, deferred destroy on top of EmpirePresenter's own
        // TeardownUI(), so this closes the loop on the exact handoff a player takes.)

        [UnityTest]
        public IEnumerator Home_Empire_Back_LeavesNoStaleEmpireCanvasOrRaycastOverHome()
        {
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            // HomePagePresenter's own boot applies the SAVED profile's Reduced Motion preference
            // (PlayerSettingsService.ApplyFromProfile) - a fresh test profile defaults it to false,
            // which silently overwrites this fixture's SetUp override. Re-assert after Home boots so
            // Empire's own exit-fade coroutine (started fresh below) actually collapses to immediate.
            MotionPolicy.ReduceMotion = true;
            GameObject homeCanvas = home.HomeCanvasObjectForTests;
            Assert.IsNotNull(homeCanvas, "Home must have a canvas before entering Empire.");

            home.OpenEmpireForTests();
            Assert.IsFalse(homeCanvas.activeSelf, "Setup: Home hides while Empire is open.");
            GameObject empireCanvas = GameObject.Find("EmpireCanvas");
            Assert.IsNotNull(empireCanvas, "Setup: expected Empire to open.");

            ButtonNamed("EmpireCanvas", "Btn_Back").onClick.Invoke();

            Assert.IsTrue(homeCanvas.activeSelf, "Back must reveal Home synchronously.");
            Assert.IsFalse(empireCanvas.activeSelf, "The outgoing Empire canvas must already be hidden, not just destroy-pending.");
            Assert.AreEqual(0, LiveRaycast("EmpireCanvas"), "No stale Empire raycast target may sit over Home.");
            Assert.AreEqual(0, Live("EmpireCanvas").Length, "Empire must not read as a live canvas this same frame.");

            yield return null; // HomePagePresenter's own SafeDestroy(empire) lands here - a second, harmless teardown.
            Assert.IsTrue(empireCanvas == null, "The Empire canvas GameObject is actually gone one frame later.");
            Assert.AreEqual(0, Live("EmpireCanvas").Length);
        }

        [UnityTest]
        public IEnumerator Home_Empire_Avatar_LeavesNoStaleEmpireCanvasOrRaycastOverAvatar()
        {
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            MotionPolicy.ReduceMotion = true; // Home boot re-syncs it from the (default-false) profile.

            home.OpenEmpireForTests();
            GameObject empireCanvas = GameObject.Find("EmpireCanvas");
            Assert.IsNotNull(empireCanvas, "Setup: expected Empire to open.");

            ButtonNamed("EmpireCanvas", "OpenAvatarButton").onClick.Invoke();

            GameObject avatarCanvas = GameObject.Find("AvatarCanvas");
            Assert.IsNotNull(avatarCanvas, "Empire -> Avatar must reach the real Avatar screen.");
            Assert.IsTrue(avatarCanvas.activeSelf);
            Assert.IsFalse(empireCanvas.activeSelf, "The outgoing Empire canvas must already be hidden behind Avatar.");
            Assert.AreEqual(0, LiveRaycast("EmpireCanvas"), "No stale Empire raycast target may sit over Avatar.");
            Assert.AreEqual(0, Live("EmpireCanvas").Length);

            yield return null;
            Assert.IsTrue(empireCanvas == null);
            Assert.AreEqual(1, Live("AvatarCanvas").Length);
        }

        [UnityTest]
        public IEnumerator Home_Lineup_Back_RebuildsEmpireWhenTheOldCanvasWasCleaned()
        {
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            MotionPolicy.ReduceMotion = true;
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            // This is the production smoke route: direct Lineup entry from Home, then the
            // Deck Builder's real Back button.  The assertion is intentionally made after the
            // callback, before a deferred Destroy() can hide a newly rebuilt Empire canvas.
            home.OpenLineup();
            Assert.IsNotNull(GameObject.Find("DeckBuilderCanvas"), "Lineup entry must build the Deck Builder canvas.");
            ButtonNamed("DeckBuilderCanvas", "Btn_Back_Rail").onClick.Invoke();

            GameObject empireCanvas = GameObject.Find("EmpireCanvas");
            Assert.IsNotNull(home.GetComponent<EmpirePresenter>(), "Lineup Back must retain/rebuild the Empire presenter.");
            Assert.IsNotNull(empireCanvas, "Lineup Back must draw the Empire canvas.");
            Assert.IsTrue(empireCanvas.activeInHierarchy, "Lineup Back must leave a drawn Empire screen.");
            yield return null;
            Assert.IsNotNull(GameObject.Find("EmpireCanvas"), "Empire must remain drawn after deferred cleanup.");
        }
    }
}
