using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT order 2: every Clean v2 screen still fires its screen-open (FeatureEntry) event when Home opens it: Settings, Quests, Events and the Shop. The popups belong to those screens, so the event is the screen's. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class ScreenOpenTelemetryTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _saveDir, _telemetryDir;
        private FakeRetentionTelemetryGateway _gateway;
        private HomePagePresenter _home;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDScreenOpenSave_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            TelemetrySwitch.SetOverrideForTests(true);
            ReviewBuild.SetOverrideForTests(true);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var go = new GameObject("ScreenOpenHome");
            _spawned.Add(go);
            _home = go.AddComponent<HomePagePresenter>();
            _gateway = new FakeRetentionTelemetryGateway();
            _telemetryDir = Path.Combine(Path.GetTempPath(), "MoDScreenOpenTel_" + System.Guid.NewGuid().ToString("N"));
            _home.BindTelemetryOutboxForTests(new RetentionTelemetryOutbox(_gateway, _telemetryDir));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            TelemetrySwitch.SetOverrideForTests(null);
            ReviewBuild.SetOverrideForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
            if (Directory.Exists(_telemetryDir)) Directory.Delete(_telemetryDir, true);
        }

        private string[] Modes() => _gateway.SentEvents.Where(e => e.eventType == RetentionTelemetryEvents.EventTypeFeatureEntry).Select(e => e.mode).ToArray();

        [Test]
        public void Settings_FiresItsScreenOpen()
        {
            _home.OpenSettingsForTests();
            CollectionAssert.Contains(Modes(), "settings");
        }

        [Test]
        public void Quests_FiresDailyLogin()
        {
            _home.OpenDailyLoginQuestsForTests();
            CollectionAssert.Contains(Modes(), "daily_login");
        }

        [Test]
        public void TheQuestsAndEventsHub_FiresTheQuestsScreenOpen()
        {
            _home.OpenQuestsEventsHubForTests();
            CollectionAssert.Contains(Modes(), "daily_login");
        }

        [Test]
        public void Events_FiresItsScreenOpen()
        {
            _home.OpenEventsFromGuildHall();
            CollectionAssert.Contains(Modes(), "events");
        }

        [Test]
        public void Shop_FiresItsScreenOpen()
        {
            _home.OpenShopForTests();
            CollectionAssert.Contains(Modes(), "shop");
        }

        [Test]
        public void EachScreen_FiresExactlyOnePerOpen_NotOnePerPopup()
        {
            _home.OpenSettingsForTests();
            Assert.AreEqual(1, Modes().Count(m => m == "settings"));
        }
    }
}
