using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Realm;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-49 step 3: nothing on the startup path waits on the network for more than 8 seconds. A fake transport that never answers makes each call come back empty (offline) within the shortened limit, and the callers treat that as "offline", not as an error.
    /// Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class OfflineStartTests
    {
        [SetUp]
        public void SetUp()
        {
            ReleaseFlags.SetOverrideForTests(true);
            NetworkTimeout.OverrideMsForTests = 150;
            RealmCloudCode.TransportForTests = (endpoint, request) => new TaskCompletionSource<object>().Task;      // never answers
        }

        [TearDown]
        public void TearDown()
        {
            RealmCloudCode.TransportForTests = null;
            NetworkTimeout.OverrideMsForTests = 0;
            ReleaseFlags.SetOverrideForTests(null);
        }

        [Test]
        public void TheLimit_IsNeverAboveEightSeconds()
        {
            NetworkTimeout.OverrideMsForTests = 0;
            Assert.LessOrEqual(NetworkTimeout.LimitMs, 8000);
            NetworkTimeout.OverrideMsForTests = 60000;
            Assert.LessOrEqual(NetworkTimeout.LimitMs, 8000, "a test override can only shorten the wait");
        }

        [Test]
        public async Task ARealmCallThatNeverAnswers_ReturnsOffline_WithinTheLimit()
        {
            var sw = Stopwatch.StartNew();
            RealmResult r = await RealmCloudCode.CallAsync("MailClaim", new Dictionary<string, object>());
            sw.Stop();
            Assert.AreEqual(RealmCode.Offline, r.Code);
            Assert.Less(sw.ElapsedMilliseconds, 3000);
        }

        [Test]
        public async Task TheLaunchGrantRecovery_ReturnsMinusOne_WithoutBlocking()
        {
            var sw = Stopwatch.StartNew();
            int n = await GrantServices.RecoverAsync(new UnityGrantGateway(), new MyriadOfDragons.Save.PlayerProfile(), new AppliedGrantStore());
            sw.Stop();
            Assert.AreEqual(-1, n, "no answer: nothing applied, nothing lost");
            Assert.Less(sw.ElapsedMilliseconds, 3000);
        }

        [Test]
        public void AnAnswerInTime_IsReturnedUnchanged()
        {
            Task<string> quick = Task.FromResult("ok");
            Assert.AreEqual("ok", NetworkTimeout.Run(quick).GetAwaiter().GetResult());
        }

        [Test]
        public void TheOfflineLine_IsNeutral()
        {
            Assert.IsTrue(OfflineRetryState.IsClean(OfflineRetryState.Line));
        }

        [Test]
        public void EveryStartupNetworkCall_GoesThroughTheTimeout()
        {
            string root = Path.Combine(Application.dataPath, "Scripts");
            string[] mustUse = { "Realm/RealmGateway.cs", "Purchasing/WalletModels.cs", "Account/AccountServerGateway.cs", "Account/CloudSaveProviders.cs", "Metagame/ChatSocialGateway.cs" };
            foreach (string f in mustUse)
                StringAssert.Contains("NetworkTimeout.Run", File.ReadAllText(Path.Combine(root, f)), f + " waits on the network, so it must be time-limited");
            Assert.IsFalse(File.ReadAllText(Path.Combine(root, "Frontier/MailGateway.cs")).Contains("TimeoutMs = 15000"), "mail waits at most 8 s");
        }
    }
}
