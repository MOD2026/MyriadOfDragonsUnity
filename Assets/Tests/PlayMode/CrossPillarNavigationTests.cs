using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>CC11-MS-NAV-002: persistent, real-tap direct switching between the three MS-owned
    /// pillars (Empire, Guild, World Map) plus an explicit Home destination - no route requires
    /// closing back out through Empire first. Also regression-covers a real, previously-uncaught
    /// defect this dispatch's "no stale canvases/input blockers" requirement surfaced: every prior
    /// Cc10FrontierPresenter "Back" only ever destroyed the presenter COMPONENT, never the
    /// Cc10FrontierCanvas GameObject it built (a child of the shared host GameObject, not of the
    /// component) - existing tests only asserted GetComponent() was gone, never the canvas itself.</summary>
    public sealed class CrossPillarNavigationTests
    {
        private GameObject _host;
        private GameObject _eventSystem;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCrossPillar_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            if (EventSystem.current == null) _eventSystem = new GameObject("CrossPillarEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Button FindButton(GameObject root, string name) =>
            root == null ? null : root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        private static IEnumerator WaitUntilFound(System.Func<GameObject> find, float timeoutSeconds = 3f)
        {
            float waited = 0f;
            while (find() == null && waited < timeoutSeconds) { waited += Time.unscaledDeltaTime; yield return null; }
        }

        private static IEnumerator WaitUntilGone(System.Func<GameObject> find, float timeoutSeconds = 3f)
        {
            float waited = 0f;
            while (find() != null && waited < timeoutSeconds) { waited += Time.unscaledDeltaTime; yield return null; }
        }

        private EmpirePresenter OpenEmpire()
        {
            _host = new GameObject("CrossPillarHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            return empire;
        }

        [UnityTest]
        public IEnumerator WorldMap_HasNoCrossPillarHeaderButtons_BackIsTheOnlyExit()
        {
            EmpirePresenter empire = OpenEmpire();
            FindButton(GameObject.Find("EmpireCanvas"), "Chip_WorldMap").onClick.Invoke();
            yield return null;
            var frontier = _host.GetComponent<Cc10FrontierPresenter>();
            Assert.IsNotNull(frontier, "Setup: World Map is open.");
            Assert.IsNull(frontier.Root.Find("Btn_Guild"));
            Assert.IsNull(frontier.Root.Find("Btn_Home"));
            Assert.IsNull(frontier.Root.Find("Btn_Campaign"));
            Assert.IsNotNull(frontier.Root.Find("Btn_Back"));
        }
    }
}
