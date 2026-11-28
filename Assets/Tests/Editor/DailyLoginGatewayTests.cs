using System;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Daily Login with server time authority. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class DailyLoginGatewayTests
    {
        private FakeDailyLoginGateway _server;
        private DateTime _serverNow;
        private PlayerProfile _p;

        [SetUp]
        public void SetUp()
        {
            RealmRequestIds.ClearForTests();
            _serverNow = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
            _server = new FakeDailyLoginGateway { Clock = () => _serverNow };
            _p = new PlayerProfile();
        }

        private DailyLoginQuestClaimResult Claim(IDailyLoginGateway g = null) => DailyLoginClaimFlow.ClaimAsync(g ?? _server, _p, persist: false).GetAwaiter().GetResult();

        [Test]
        public void AClaim_AppliesTheRewardForTheServersDay()
        {
            DailyLoginQuestClaimResult r = Claim();
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, r.Status);
            Assert.AreEqual("2026-10-19", _p.lastLoginClaimUtcDate);
            Assert.AreEqual(1, _p.loginStreakIndex);
        }

        [Test]
        public void ClaimingTwiceOnTheSameServerDay_PaysOnce_WhateverTheDeviceClockSays()
        {
            Claim();
            int gold = _p.gold;
            // the player moves the DEVICE clock a day ahead: the flow never reads it, the server's day is unchanged
            DailyLoginQuestClaimResult again = Claim();
            Assert.AreEqual(DailyLoginQuestClaimStatus.AlreadyClaimed, again.Status);
            Assert.AreEqual(gold, _p.gold);
            Assert.AreEqual(1, _server.Claims);
        }

        [Test]
        public void TheNextServerDay_ClaimsAgain()
        {
            Claim();
            _serverNow = _serverNow.AddDays(1);
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, Claim().Status);
            Assert.AreEqual(2, _p.loginStreakIndex);
        }

        [Test]
        public void Offline_CreditsNothing_ShowsTheNeutralLine_AndTheRetryReplaysTheSameRequest()
        {
            _server.Fail = RealmCode.Offline;
            DailyLoginQuestClaimResult r = Claim();
            Assert.AreEqual(DailyLoginQuestClaimStatus.NotComplete, r.Status);
            Assert.AreEqual(RealmCopy.Neutral, r.Message);
            Assert.AreEqual(0, _p.loginStreakIndex);
            string first = _server.LastRequestId;
            _server.Fail = RealmCode.Success;
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, Claim().Status);
            Assert.AreEqual(first, _server.LastRequestId, "the same request id on the retry");
        }

        private sealed class LostAnswerGateway : IDailyLoginGateway
        {
            private readonly FakeDailyLoginGateway _inner; public bool Drop = true;
            public LostAnswerGateway(FakeDailyLoginGateway inner) { _inner = inner; }
            public async Task<DailyLoginReply> ClaimAsync(string requestId)
            {
                DailyLoginReply r = await _inner.ClaimAsync(requestId);
                if (Drop) { Drop = false; throw new TimeoutException("answer lost"); }
                return r;
            }
        }

        [Test]
        public void ALostAnswer_ThenARetry_CreditsOnce()
        {
            var g = new LostAnswerGateway(_server);
            Assert.AreEqual(DailyLoginQuestClaimStatus.NotComplete, Claim(g).Status, "the server counted it, the client never heard");
            Assert.AreEqual(0, _p.loginStreakIndex);
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, Claim(g).Status, "the replay is applied once");
            Assert.AreEqual(1, _p.loginStreakIndex);
            Assert.AreEqual(1, _server.Claims);
        }

        private sealed class NoTimeGateway : IDailyLoginGateway
        {
            public Task<DailyLoginReply> ClaimAsync(string requestId) => Task.FromResult(new DailyLoginReply { Code = RealmCode.Success, ReceiptId = "x", ServerUtcMs = 0 });
        }

        [Test]
        public void ASuccessWithoutTheServersTime_FailsClosed()
        {
            Assert.AreEqual(DailyLoginQuestClaimStatus.NotComplete, Claim(new NoTimeGateway()).Status);
            Assert.AreEqual(0, _p.loginStreakIndex);
        }
    }
}
