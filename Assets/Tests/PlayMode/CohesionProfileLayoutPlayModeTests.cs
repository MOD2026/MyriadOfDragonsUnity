using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>PlayMode: Guild Expedition Retry lifecycle in a running scene, and Daily Login profile rects under a real canvas.</summary>
    public class CohesionProfileLayoutPlayModeTests
    {
        private string _dir;
        private bool _reduceBefore;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDProfilePlay_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("ProfilePlayHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            PackOpenGeometry.ScreenSizeOverrideForTests = default;
            if (_host != null) UnityEngine.Object.Destroy(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
        }

        private sealed class FlakyGateway : IGuildExpeditionGateway
        {
            public bool Fail = true;
            public int Calls;
            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct)
            {
                Calls++;
                if (Fail) throw new InvalidOperationException("offline");
                return Task.FromResult(new GuildExpeditionAttemptResult { success = true });
            }
            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string id, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });
            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int t, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });
        }

        [UnityTest]
        public IEnumerator GuildExpedition_RetryShowsOnlyAfterAReconnectError_AndReopenStartsClean_InBothMotionModes()
        {
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                var gateway = new FlakyGateway();
                var g = _host.GetComponent<GuildExpeditionPresenter>() ?? _host.AddComponent<GuildExpeditionPresenter>();
                g.Initialize(null, gateway);
                Transform panel = g.CanvasObjectForTests.transform.Find("ExpeditionPanel");
                Assert.IsFalse(panel.Find("Btn_Retry").gameObject.activeSelf, "hidden before any error (reduced=" + reduced + ")");

                Task<GuildExpeditionAttemptResult> t = g.ConsumeAttemptForTests();
                while (!t.IsCompleted) yield return null;
                yield return null;
                Assert.IsTrue(g.RetryVisibleForTests);
                Assert.IsTrue(panel.Find("Btn_Retry").gameObject.activeSelf);
                Assert.IsFalse(panel.Find("Btn_ClaimMilestone").gameObject.activeSelf, "primary hidden while Retry is the recovery");

                gateway.Fail = false;
                panel.Find("Btn_Retry").GetComponent<Button>().onClick.Invoke();
                for (int i = 0; i < 30 && g.RetryVisibleForTests; i++) yield return null;
                Assert.IsFalse(g.RetryVisibleForTests, "success clears the error state");
                Assert.GreaterOrEqual(gateway.Calls, 2);

                g.Initialize(null, new FlakyGateway { Fail = false }); // reopen over the existing screen
                yield return null;
                Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName && c.gameObject.activeInHierarchy));
                Assert.IsFalse(g.CanvasObjectForTests.transform.Find("ExpeditionPanel/Btn_Retry").gameObject.activeSelf);
                g.TeardownUI();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DailyLogin_ClaimRectsAreIdenticalInNormalAndReducedMotion_At1280x720()
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = new Vector2(1280f, 720f);
            Vector2[] normal = null;
            foreach (bool reduced in new[] { false, true })
            {
                MotionPolicy.ReduceMotion = reduced;
                var p = _host.GetComponent<DailyLoginQuestsPresenter>() ?? _host.AddComponent<DailyLoginQuestsPresenter>();
                p.Initialize(null);
                yield return null;
                Vector2[] now = Enumerable.Range(0, 3).Select(i =>
                {
                    var rt = (RectTransform)p.CanvasObjectForTests.transform.Find($"DailyQuestsPanel/QuestRow_{i}/Btn_Claim");
                    return rt.anchorMin + rt.anchorMax * 10f;
                }).ToArray();
                if (normal == null) normal = now;
                else for (int i = 0; i < 3; i++) Assert.AreEqual(normal[i], now[i], "same claim anchors in Reduced Motion");
                p.TeardownUI();
                yield return null;
            }
        }
    }
}
