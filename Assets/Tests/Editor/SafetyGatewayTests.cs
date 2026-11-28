using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Social;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Report and block through ISafetyGateway: request ids, neutral failure, local hiding. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class SafetyGatewayTests
    {
        private FakeSafetyGateway _fake;
        private SafetyGatewayAdapter _adapter;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeSafetyGateway();
            _adapter = new SafetyGatewayAdapter(_fake);
            _path = Path.Combine(Path.GetTempPath(), "blocked_" + System.Guid.NewGuid().ToString("N") + ".json");
            BlockedPlayers.UsePathForTests(_path);
            RealmRequestIds.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            BlockedPlayers.ResetForTests();
            RealmRequestIds.ClearForTests();
            if (File.Exists(_path)) File.Delete(_path);
        }

        private static T Run<T>(Task<T> t) => t.GetAwaiter().GetResult();

        [Test]
        public void ARepeatedReportRequestId_ReplaysInsteadOfCountingTwice()
        {
            Assert.IsTrue(Run(_fake.ReportAsync("acc-9", "Spam", "r1")).Ok);
            RealmResult again = Run(_fake.ReportAsync("acc-9", "Spam", "r1"));
            Assert.IsTrue(again.Ok);
            Assert.IsTrue(again.Replayed);
            Assert.AreEqual(1, _fake.Reports.Count);
        }

        [Test]
        public void ARetryAfterAFailure_CarriesTheSameRequestId_AndCountsOnce()
        {
            _fake.Fail = RealmCode.Offline;
            Assert.Throws<SocialSafetyGatewayException>(() => _adapter.SubmitReportAsync("acc-9", "Spam", null, CancellationToken.None).GetAwaiter().GetResult());
            Assert.AreEqual(0, _fake.Reports.Count);
            _fake.Fail = RealmCode.Success;
            _adapter.SubmitReportAsync("acc-9", "Spam", null, CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(1, _fake.Reports.Count);
            _adapter.SubmitReportAsync("acc-9", "Spam", null, CancellationToken.None).GetAwaiter().GetResult();      // a new report later is a new intent
            Assert.AreEqual(2, _fake.Reports.Count);
        }

        [Test]
        public void ABlock_HidesThePlayerLocally_OnlyAfterTheServerAccepted()
        {
            _fake.Fail = RealmCode.Offline;
            Assert.Throws<SocialSafetyGatewayException>(() => _adapter.BlockAccountAsync("acc-5", CancellationToken.None).GetAwaiter().GetResult());
            Assert.IsFalse(BlockedPlayers.IsBlocked("acc-5"), "no local claim of a block that did not happen");
            _fake.Fail = RealmCode.Success;
            Assert.IsTrue(_adapter.BlockAccountAsync("acc-5", CancellationToken.None).GetAwaiter().GetResult().changed);
            Assert.IsTrue(BlockedPlayers.IsBlocked("acc-5"));
            Assert.IsTrue(_fake.Blocked.Contains("acc-5"));
        }

        [Test]
        public void BlockedPlayers_AreFilteredOutOfLists_AndSurviveARestart()
        {
            BlockedPlayers.Add("acc-1");
            var names = new List<string> { "acc-1", "acc-2", "acc-3" };
            CollectionAssert.AreEqual(new[] { "acc-2", "acc-3" }, BlockedPlayers.Visible(names, n => n));
            BlockedPlayers.UsePathForTests(_path);      // a fresh start reads the file again
            Assert.IsTrue(BlockedPlayers.IsBlocked("acc-1"));
        }

        [Test]
        public void Unblock_BringsThePlayerBack()
        {
            Run(_adapter.BlockAccountAsync("acc-7", CancellationToken.None));
            Run(_adapter.UnblockAccountAsync("acc-7", CancellationToken.None));
            Assert.IsFalse(BlockedPlayers.IsBlocked("acc-7"));
            Assert.IsFalse(_fake.Blocked.Contains("acc-7"));
        }

        [Test]
        public void Failures_UseTheNeutralText()
        {
            Assert.AreEqual(RealmCopy.Neutral, RealmCopy.For(RealmCode.Offline));
            Assert.AreEqual(RealmCopy.Neutral, RealmCopy.For(RealmCode.Unavailable));
            Assert.AreEqual(string.Empty, RealmCopy.For(RealmCode.Success));
            Assert.AreEqual(RealmCode.Unavailable, RealmCloudCode.ParseCode("???"));
            Assert.AreEqual(RealmCode.CooldownActive, RealmCloudCode.ParseCode("CooldownActive"));
        }
    }
}
