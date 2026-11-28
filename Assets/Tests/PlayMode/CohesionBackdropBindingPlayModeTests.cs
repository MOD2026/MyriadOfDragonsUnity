using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>PlayMode: Daily Login and Guild Expedition backdrop binding holds in both motion modes and across reopen.</summary>
    public class CohesionBackdropBindingPlayModeTests
    {
        private string _dir;
        private bool _reduceBefore;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDCohesionPlay_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("CohesionPlayHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            if (_host != null) Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
        }

        private static int Live(string name) => Object.FindObjectsOfType<Canvas>().Count(c => c != null && c.gameObject.activeInHierarchy && c.name == name);

        private static void AssertBound(GameObject canvas, string backdropName, float atmosphereAlpha)
        {
            Image bg = canvas.transform.Find("Background").GetComponent<Image>();
            Assert.AreEqual(backdropName, bg.sprite.name);
            Assert.IsFalse(bg.raycastTarget);
            Image atmo = canvas.transform.Cast<Transform>().First(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName).GetComponent<Image>();
            Assert.AreEqual(atmosphereAlpha, atmo.color.a, 0.001f);
            Assert.IsFalse(atmo.raycastTarget);
        }

        [UnityTest]
        public IEnumerator DailyLogin_SameBindingInBothMotionModes_AndReopenLeavesOneLiveCanvas()
        {
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                var p = _host.GetComponent<DailyLoginQuestsPresenter>() ?? _host.AddComponent<DailyLoginQuestsPresenter>();
                p.Initialize(null);
                p.Initialize(null); // reopen over the existing screen in the same frame
                yield return null;
                Assert.AreEqual(1, Live(DailyLoginQuestsPresenter.CanvasName), "one live canvas (reduced=" + reduced + ")");
                AssertBound(p.CanvasObjectForTests, "DailyLogin_Finished_Backdrop_1920x1080", DailyLoginQuestsPresenter.AtmosphereAlpha);
                p.TeardownUI();
                yield return null;
                Assert.AreEqual(0, Live(DailyLoginQuestsPresenter.CanvasName), "teardown leaves no canvas");
            }
        }

        [UnityTest]
        public IEnumerator GuildExpedition_SameBindingInBothMotionModes_AndReopenLeavesOneLiveCanvas()
        {
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                var p = _host.GetComponent<GuildExpeditionPresenter>() ?? _host.AddComponent<GuildExpeditionPresenter>();
                p.Initialize(null);
                p.Initialize(null);
                yield return null;
                Assert.AreEqual(1, Live(GuildExpeditionPresenter.CanvasName), "one live canvas (reduced=" + reduced + ")");
                AssertBound(p.CanvasObjectForTests, "GuildExpedition_Finished_Backdrop_1920x1080", GuildExpeditionPresenter.AtmosphereAlpha);
                p.TeardownUI();
                yield return null;
                Assert.AreEqual(0, Live(GuildExpeditionPresenter.CanvasName), "teardown leaves no canvas");
            }
        }
    }
}
