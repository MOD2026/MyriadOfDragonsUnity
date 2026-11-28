using System.Linq;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Restore Defaults resets only the four settings Settings already owns, via the real Button.onClick.</summary>
    public class SettingsRestoreDefaultsTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDSettingsRestore_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            MotionPolicy.ReduceMotion = false;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private SettingsPresenter Open()
        {
            _host = new GameObject("SettingsRestoreHost");
            var p = _host.AddComponent<SettingsPresenter>();
            p.Initialize(onBackToHome: null);
            return p;
        }

        [Test]
        public void ToggleSave_Success_ClearsStatus_AndFailure_Reports()
        {
            SettingsPresenter p = Open();
            Button audio = p.CanvasObjectForTests.transform.Find("SettingsBody/AudioRow/Btn_Toggle").GetComponent<Button>();
            audio.onClick.Invoke();
            Assert.AreEqual(string.Empty, p.StatusTextForTests);

            string blocker = Path.Combine(_dir, "blocker2.txt");
            File.WriteAllText(blocker, "x");
            SaveSystem.OverrideRootDirectoryForTests(Path.Combine(blocker, "sub"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("SaveSystem: failed to write"));
            audio.onClick.Invoke();
            StringAssert.Contains("Could not save", p.StatusTextForTests);
        }
    }
}
