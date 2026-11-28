using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-369: the result screen's Home button ends with Home active and the Empire rebuilt (the player-build smoke found Home inactive and EmpireCanvas gone).</summary>
    public class ResultToHomeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsResultHome_" + System.Guid.NewGuid().ToString("N"));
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

        [Test]
        public void ReturnToCity_AfterABattle_ShowsHome_AndTheEmpireIsRebuilt()
        {
            var db = new GameObject("ResultHome_CardDatabase"); _spawned.Add(db); db.AddComponent<CardDatabase>().Initialize();
            var bootGo = new GameObject("ResultHome_Boot"); _spawned.Add(bootGo);
            GameBootstrap boot = bootGo.AddComponent<GameBootstrap>(); boot.Initialize();
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if ((root.name == "Canvas" || root.name == "EventSystem" || root.name == "CardDatabase" || root.name == "BattleController") && !_spawned.Contains(root)) _spawned.Add(root);

            var homeGo = new GameObject("ResultHome_Home"); _spawned.Add(homeGo);
            HomePagePresenter home = homeGo.AddComponent<HomePagePresenter>();
            home.BindBattleControllerForTests(boot.Battle);
            home.BindGameBootstrapForTests(boot);
            home.BuildHomePageUIForTests();
            // the state the smoke found: Home hidden for the battle, the Empire presenter left without its canvas (the cleanup destroyed it)
            home.HomeCanvasObjectForTests.SetActive(false);
            homeGo.AddComponent<EmpirePresenter>();

            boot.SetBattleCanvasVisible(true);
            boot.ReturnToCityForTests();      // the result screen's Home button

            Assert.IsFalse(boot.BattleCanvasVisibleForTests, "the battle canvas is hidden");
            Assert.IsTrue(home.HomeCanvasObjectForTests.activeSelf, "Home is active again");
            home.RedirectHomeHubForTests();      // the hub hands over to the Empire, as the per-frame redirect does
            Assert.IsNotNull(homeGo.GetComponent<EmpirePresenter>(), "an EmpirePresenter is present");
            Assert.IsTrue(homeGo.GetComponent<EmpirePresenter>().IsBuilt, "and it is built (EmpireCanvas exists)");
        }
    }
}
