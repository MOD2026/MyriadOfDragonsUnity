using System.IO;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-140: written, NOT run. The Home = Empire rules as pure decisions, plus the landing's opacity. The full Back-from-every-screen walk needs the Home presenter's own routes (Metagame seat) and a play run.</summary>
    public class EmpireHomeNavigationTests
    {
        private static EmpireHomeTakeover.Decision D(bool takeover, bool waiting) => new EmpireHomeTakeover.Decision(takeover, waiting, "x");

        [Test]
        public void TheOldHome_IsHidden_WhileTheTakeoverIsOpeningWaitingOrOpen_AndOnlyTheThreeFailureRuleRestoresIt()
        {
            Assert.IsTrue(EmpireHomePolicy.OldHomeMustBeHidden(D(true, false), 0), "opening");
            Assert.IsTrue(EmpireHomePolicy.OldHomeMustBeHidden(D(false, true), 2), "waiting (another screen, or the Empire already open)");
            Assert.IsFalse(EmpireHomePolicy.OldHomeMustBeHidden(D(false, true), EmpireHomeTakeover.MaxFailedOpens), "3 failed opens: the old Home may return");
            Assert.IsFalse(EmpireHomePolicy.OldHomeMustBeHidden(D(false, false), 0), "flag off / asset missing: the old Home is the Home");
        }

        [Test]
        public void EveryEmpireIsTheHomeEmpire_WhenTheTakeoverIsOn_ExceptTheTestSeam()
        {
            Assert.IsTrue(EmpireHomePolicy.IsHomeMode(true, false, false), "the boot's open");
            Assert.IsTrue(EmpireHomePolicy.IsHomeMode(false, true, false), "the Home tile / a Back from Avatar or Campaign: still the Home Empire, not a second screen");
            Assert.IsFalse(EmpireHomePolicy.IsHomeMode(false, true, true), "ForceClassicMapForTests keeps the classic map for tests only");
            Assert.IsFalse(EmpireHomePolicy.IsHomeMode(false, false, false), "takeover off: unchanged");
        }

        [Test]
        public void TheLanding_IsTheTopmostOpaqueScreen_AndAbsorbsEveryTap()
        {
            string dir = Path.Combine(Path.GetTempPath(), "MoDLanding_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir);
            SaveSystem.ResetCurrentProfileForTests();
            var host = new GameObject("LandingHost");
            try
            {
                var landing = host.AddComponent<StartupSoftLandingPresenter>();
                if (!StartupSoftLandingPresenter.IsUp) landing.Initialize();      // CR-528: Awake does not run for AddComponent in EditMode; the other Startup tests call Initialize() the same way
                Assert.IsTrue(StartupSoftLandingPresenter.IsUp);
                Canvas c = landing.CanvasObjectForTests.GetComponent<Canvas>();
                Assert.IsTrue(c.overrideSorting);
                Assert.Greater(c.sortingOrder, 90, "above Home (20..30) and Battle (90)");
                Image blocker = landing.CanvasObjectForTests.transform.Find("LandingOpaqueBlocker").GetComponent<Image>();
                Assert.IsTrue(blocker.raycastTarget); Assert.AreEqual(1f, blocker.color.a);
                Assert.AreEqual(0, blocker.transform.GetSiblingIndex(), "behind the backdrop and the Continue button");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Assert.IsFalse(StartupSoftLandingPresenter.IsUp, "gone with the canvas");
                SaveSystem.ClearRootDirectoryOverride();
                SaveSystem.ResetCurrentProfileForTests();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
