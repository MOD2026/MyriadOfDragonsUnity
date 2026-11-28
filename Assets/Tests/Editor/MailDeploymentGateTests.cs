using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>Client deployment gate for the Mail module (no CloudCode/Mail exists): while UnityCloudCodeMailGateway.
    /// ModuleDeployed is false, nothing reaches Cloud Code and the existing unavailable states render; flipping it to true
    /// takes the normal call path.</summary>
    public class MailDeploymentGateTests
    {
        private sealed class ProbeGateway : UnityCloudCodeMailGateway
        {
            public int CloudCodeCalls;
            public string LastEndpoint;
            protected override Task<T> InvokeCloudCodeAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            {
                CloudCodeCalls++;
                LastEndpoint = endpoint;
                object r = new FetchMailInboxResult { success = true, unreadCount = 0 };
                return Task.FromResult((T)r);
            }
        }

        private bool _savedFlag;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _savedFlag = UnityCloudCodeMailGateway.ModuleDeployed;
            // MT-55: the Realm route is taken first whenever the Mail flag is on, so the gate is only the gate with the Mail flag off (the rest of the build stays a review build so the social screens exist).
            ReleaseFlags.Snapshot gated = ReleaseFlags.Defaults(true);
            gated.mail = false;
            ReleaseFlags.SetSnapshotForTests(gated);
            _dir = Path.Combine(Path.GetTempPath(), "MoDMailGate_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            UnityCloudCodeMailGateway.ModuleDeployed = _savedFlag;
            ReleaseFlags.SetSnapshotForTests(null);
            RealmCloudCode.TransportForTests = null;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void TheFlag_DefaultsToFalse()
        {
            Assert.IsFalse(_savedFlag, "No dated deployment evidence for Mail: gated by default.");
        }

        [Test]
        public void Gated_ReturnsTheFailClosedUnavailableResult_WithoutAnyCloudCodeCall_ForEveryMailEndpoint()
        {
            UnityCloudCodeMailGateway.ModuleDeployed = false;
            var g = new ProbeGateway();

            Task<FetchMailInboxResult> inbox = g.CallAsync<FetchMailInboxResult>(MailEndpoints.FetchMailInbox, null, CancellationToken.None);
            Task<FetchMailDetailResult> detail = g.CallAsync<FetchMailDetailResult>(MailEndpoints.FetchMailDetail, new Dictionary<string, object> { ["messageId"] = "m" }, CancellationToken.None);
            Task<MarkMailReadResult> mark = g.CallAsync<MarkMailReadResult>(MailEndpoints.MarkMailRead, new Dictionary<string, object> { ["messageId"] = "m" }, CancellationToken.None);

            Assert.AreEqual(0, g.CloudCodeCalls, "No initialize, sign-in or Cloud Code call is made.");
            foreach (Task t in new Task[] { inbox, detail, mark })
                Assert.IsTrue(t.IsCompleted, "Returned immediately: no network wait.");
            Assert.IsFalse(inbox.Result.success);
            Assert.AreEqual(UnityCloudCodeMailGateway.ModuleNotDeployedCode, inbox.Result.errorCode);
            Assert.IsFalse(detail.Result.success);
            Assert.IsNull(detail.Result.message, "No message is ever invented.");
            Assert.IsFalse(mark.Result.success);
            Assert.AreEqual(0, inbox.Result.messages.Length);
        }

        [Test]
        public async Task Gated_MailClient_FailsClosed_NoInbox_NeverOnline()
        {
            UnityCloudCodeMailGateway.ModuleDeployed = false;
            var g = new ProbeGateway();
            var client = new MailClient(g);

            Assert.IsFalse(await client.RefreshInboxAsync());
            Assert.IsNull(client.Inbox);
            Assert.AreEqual(MailInboxRefresh.Offline, client.LastInboxRefresh);
            Assert.AreEqual(0, g.CloudCodeCalls);
        }

        [Test]
        public void Gated_ExistingUnavailableMailState_StillRenders()
        {
            UnityCloudCodeMailGateway.ModuleDeployed = false;
            var g = new ProbeGateway();
            var go = new GameObject("MailGateHost"); _spawned.Add(go);
            var p = go.AddComponent<MailInboxPresenter>();
            p.Initialize(null, new MailClient(g));

            CollectionAssert.Contains(new[] { MailCopy.Generic, MailCopy.ConnectionLost }, p.StatusTextForTests, "The gated screen shows one of the plain neutral status lines.");      // MT-87: the line moved to ConnectionLost
            Assert.AreEqual(0, g.CloudCodeCalls);
            Assert.IsNotNull(p.CanvasObjectForTests, "The screen is built.");
        }

        [Test]
        public async Task FlippingTheMailFlagOn_TakesTheRealmRoute_NotTheGateOrTheLegacyModule()
        {
            // MT-87: the Realm MailInbox route is the live path now; the legacy Cloud Code module is not reached once the flag is on.
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Defaults(true));
            UnityCloudCodeMailGateway.ModuleDeployed = true;
            var endpoints = new List<string>();
            RealmCloudCode.TransportForTests = (e, r) => { endpoints.Add(e); return Task.FromResult<object>(null); };
            var g = new ProbeGateway();
            var client = new MailClient(g);

            await client.RefreshInboxAsync();

            CollectionAssert.Contains(endpoints, "MailInbox", "the call went out on the Realm route");
            Assert.AreEqual(0, g.CloudCodeCalls, "the legacy module is untouched");
        }
    }
}
