using System;
using System.Collections;
using System.Collections.Generic;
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

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Client side of the deployed Guild Expedition protection (module README "Idempotency / generation protection"):
    /// optional requestId on consume, optional expectedGeneration on consume/submit/claim. Legacy gateways and fakes are
    /// called exactly as before; a retry of the same consume reuses its id (so the server replays instead of spending
    /// twice); a stale screen never mutates the replacement.
    /// </summary>
    public class GuildExpeditionRequestProtectionTests
    {
        private static readonly DateTime Now = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc); // Monday, ISO week 39
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDGuildReq_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GuildExpeditionPresenter Open(IGuildExpeditionGateway gateway, Func<DateTime> clock = null)
        {
            var go = new GameObject("GuildReqHost");
            _spawned.Add(go);
            var p = go.AddComponent<GuildExpeditionPresenter>();
            p.SetUtcNowForTests(clock ?? (() => Now));
            p.Initialize(null, gateway);
            return p;
        }

        private static IEnumerator Pump(Func<bool> until, int frames = 60)
        {
            for (int i = 0; i < frames && !until(); i++) yield return null;
        }

        // ------------------------------------------------------------------ pure pieces

        [Test]
        public void Generations_MatchTheServersKeys()
        {
            Assert.AreEqual("2026-09-21", GuildExpeditionGenerations.DayKey(Now));
            Assert.AreEqual("2026-W39", GuildExpeditionGenerations.WeekKey(Now), "Monday starts the Expedition week");
            Assert.AreEqual("2026-W38", GuildExpeditionGenerations.WeekKey(new DateTime(2026, 9, 20, 23, 59, 59, DateTimeKind.Utc)), "Sunday still belongs to the previous week");
            Assert.AreEqual("2026-W53", GuildExpeditionGenerations.WeekKey(new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)));
            Assert.AreEqual("2026-W53", GuildExpeditionGenerations.WeekKey(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)), "ISO week-year, not calendar year");
            Assert.AreEqual("2026-09-21", GuildExpeditionGenerations.DayKey(new DateTime(2026, 9, 21, 23, 59, 59, DateTimeKind.Utc)));
        }

        [Test]
        public void RequestIds_AreServerSafeTokens_AndUnique()
        {
            string a = GuildExpeditionRequestIds.New(), b = GuildExpeditionRequestIds.New();
            Assert.AreNotEqual(a, b);
            Assert.IsTrue(GuildExpeditionRequestIds.IsSafe(a));
            Assert.LessOrEqual(a.Length, GuildExpeditionRequestIds.MaxLength);
            Assert.IsFalse(GuildExpeditionRequestIds.IsSafe("bad id with spaces"));
            Assert.IsFalse(GuildExpeditionRequestIds.IsSafe(""));
            Assert.IsFalse(GuildExpeditionRequestIds.IsSafe(new string('a', GuildExpeditionRequestIds.MaxLength + 1)));
            Assert.IsTrue(GuildExpeditionRequestIds.IsSafe("Az09._:+-"));
        }

        [Test]
        public void Wire_LegacyShapesAreUnchanged_AndOptionsOnlyAddOptionalKeys()
        {
            Assert.AreEqual(0, GuildExpeditionWire.ConsumeParams(null).Count, "legacy consume sends no parameters at all");
            Assert.AreEqual(0, GuildExpeditionWire.ConsumeParams(new GuildExpeditionRequestOptions()).Count, "empty options are legacy too");

            var consume = (Dictionary<string, object>)GuildExpeditionWire.ConsumeParams(
                new GuildExpeditionRequestOptions { RequestId = "ge-1", ExpectedGeneration = "2026-09-21" })["request"];
            Assert.AreEqual("ge-1", consume["requestId"]);
            Assert.AreEqual("2026-09-21", consume["expectedGeneration"]);
            var idOnly = (Dictionary<string, object>)GuildExpeditionWire.ConsumeParams(new GuildExpeditionRequestOptions { RequestId = "ge-2" })["request"];
            CollectionAssert.AreEquivalent(new[] { "requestId" }, idOnly.Keys, "null fields are omitted");

            var legacySubmit = (Dictionary<string, object>)GuildExpeditionWire.SubmitParams("assault.x", null)["request"];
            CollectionAssert.AreEquivalent(new[] { "objectiveId" }, legacySubmit.Keys);
            var submit = (Dictionary<string, object>)GuildExpeditionWire.SubmitParams("assault.x",
                new GuildExpeditionRequestOptions { ExpectedGeneration = "2026-W39" })["request"];
            Assert.AreEqual("assault.x", submit["objectiveId"]);
            Assert.AreEqual("2026-W39", submit["expectedGeneration"]);

            var legacyClaim = (Dictionary<string, object>)GuildExpeditionWire.ClaimParams(100, null)["request"];
            CollectionAssert.AreEquivalent(new[] { "threshold" }, legacyClaim.Keys);
            Assert.AreEqual(100, legacyClaim["threshold"]);
            var claim = (Dictionary<string, object>)GuildExpeditionWire.ClaimParams(250,
                new GuildExpeditionRequestOptions { ExpectedGeneration = "2026-W39" })["request"];
            Assert.AreEqual(250, claim["threshold"]);
            Assert.AreEqual("2026-W39", claim["expectedGeneration"]);
        }

        [Test]
        public void RealGateway_IsRequestAware_AndStillALegacyGateway_AndRejectsAnUnsafeIdBeforeAnyCall()
        {
            var real = new UnityCloudCodeGuildExpeditionGateway();
            Assert.IsInstanceOf<IGuildExpeditionRequestGateway>(real);
            Assert.IsInstanceOf<IGuildExpeditionGateway>(real, "existing callers keep compiling");
            GuildExpeditionAttemptResult rejected = real.ConsumeAttemptAsync(
                new GuildExpeditionRequestOptions { RequestId = "bad id" }, CancellationToken.None).Result;
            Assert.AreEqual("INVALID_REQUEST", rejected.errorCode, "matches the server's own INVALID_REQUEST, without a network call");
        }

        // ------------------------------------------------------------------ presenter: legacy gateways

        [Test]
        public void LegacyGateway_IsCalledExactlyAsBefore_NoIdsNoGenerationsSent()
        {
            var legacy = new LegacyFake();
            GuildExpeditionPresenter p = Open(legacy);
            Task<GuildExpeditionAttemptResult> consume = p.ConsumeAttemptForTests();
            Assert.IsTrue(consume.IsCompleted);
            Assert.IsTrue(consume.Result.success);
            Assert.AreEqual(1, legacy.ConsumeCalls);
            Assert.IsNull(p.PendingConsumeRequestIdForTests, "no request id is minted for a legacy gateway");

            Assert.IsTrue(p.SubmitSelectedObjectiveForTests().Result.success);
            Assert.IsTrue(p.ClaimSelectedMilestoneForTests().Result.success);
            Assert.AreEqual(1, legacy.SubmitCalls);
            Assert.AreEqual(1, legacy.ClaimCalls);
        }

        // ------------------------------------------------------------------ presenter: request-aware gateways

        [Test]
        public void ConsumeSendsAFreshRequestId_AndTheDayGenerationCapturedWhenTheScreenWasBuilt()
        {
            var gw = new RequestFake();
            GuildExpeditionPresenter p = Open(gw);
            Assert.AreEqual("2026-09-21", p.ExpectedDayGenerationForTests);
            Assert.AreEqual("2026-W39", p.ExpectedWeekGenerationForTests);

            p.ConsumeAttemptForTests();
            Assert.AreEqual(1, gw.ConsumeOptions.Count);
            Assert.IsTrue(GuildExpeditionRequestIds.IsSafe(gw.ConsumeOptions[0].RequestId));
            Assert.AreEqual("2026-09-21", gw.ConsumeOptions[0].ExpectedGeneration);
        }

        [Test]
        public void ASuccessfulConsume_EndsItsRequest_SoTheNextTapIsANewSpend()
        {
            var gw = new RequestFake();
            GuildExpeditionPresenter p = Open(gw);
            p.ConsumeAttemptForTests();
            Assert.IsNull(p.PendingConsumeRequestIdForTests, "a definitive answer ends the request");
            p.ConsumeAttemptForTests();
            Assert.AreEqual(2, gw.ConsumeOptions.Count);
            Assert.AreNotEqual(gw.ConsumeOptions[0].RequestId, gw.ConsumeOptions[1].RequestId, "a new consume is a new request");
            Assert.AreEqual(2, gw.Spent, "two distinct requests spend twice");
        }

        [Test]
        public void ARetryAfterALostResponse_ReusesTheRequestId_SoTheServerReplaysAndSpendsOnce()
        {
            var gw = new RequestFake { ThrowAfterRecordingOnce = true }; // the server recorded the spend, the reply was lost
            GuildExpeditionPresenter p = Open(gw);

            GuildExpeditionAttemptResult first = p.ConsumeAttemptForTests().Result;
            Assert.AreEqual("CLIENT_EXCEPTION", first.errorCode);
            string pending = p.PendingConsumeRequestIdForTests;
            Assert.IsFalse(string.IsNullOrEmpty(pending), "no definitive answer: the id is kept");
            Assert.AreEqual(1, gw.Spent);

            GuildExpeditionAttemptResult retry = p.ConsumeAttemptForTests().Result;
            Assert.IsTrue(retry.success);
            Assert.AreEqual(pending, gw.ConsumeOptions[1].RequestId, "the retry reuses the same id");
            Assert.AreEqual(1, gw.Spent, "and is replayed: it did not spend twice");
            Assert.AreEqual(gw.RemainingAfter(pending), retry.remaining);
            Assert.IsNull(p.PendingConsumeRequestIdForTests);
        }

        [Test]
        public void AStorageConflict_AlsoKeepsTheId_ButARejectionEndsIt()
        {
            var gw = new RequestFake { NextErrorCode = "CONFLICT" };
            GuildExpeditionPresenter p = Open(gw);
            p.ConsumeAttemptForTests();
            string pending = p.PendingConsumeRequestIdForTests;
            Assert.IsFalse(string.IsNullOrEmpty(pending), "CONFLICT is transient");

            gw.NextErrorCode = "NO_ATTEMPTS_REMAINING";
            p.ConsumeAttemptForTests();
            Assert.AreEqual(pending, gw.ConsumeOptions[1].RequestId);
            Assert.IsNull(p.PendingConsumeRequestIdForTests, "a definitive rejection ends the request");
        }

        [Test]
        public void AStaleGenerationAnswer_EndsTheRequest_AndReReadsTheGeneration()
        {
            DateTime clock = Now;
            var gw = new RequestFake { NextErrorCode = "STALE_GENERATION" };
            GuildExpeditionPresenter p = Open(gw, () => clock);
            Assert.AreEqual("2026-09-21", p.ExpectedDayGenerationForTests);

            clock = Now.AddDays(1); // the day rolled over while the screen was open
            p.ConsumeAttemptForTests();
            Assert.AreEqual("2026-09-21", gw.ConsumeOptions[0].ExpectedGeneration, "the call carried the screen's own (stale) view");
            Assert.AreEqual("2026-09-22", p.ExpectedDayGenerationForTests, "the screen now knows the new day");
            Assert.AreEqual("2026-W39", p.ExpectedWeekGenerationForTests);
            Assert.IsNull(p.PendingConsumeRequestIdForTests);
            Assert.AreEqual("Consume failed.", p.StatusTextForTests, "player wording: no backend code");

            gw.NextErrorCode = null;
            p.ConsumeAttemptForTests();
            Assert.AreEqual("2026-09-22", gw.ConsumeOptions[1].ExpectedGeneration);
        }

        [Test]
        public void SubmitAndClaim_CarryTheWeekGeneration_AndNoRequestId()
        {
            var gw = new RequestFake();
            GuildExpeditionPresenter p = Open(gw);
            p.SubmitSelectedObjectiveForTests();
            p.ClaimSelectedMilestoneForTests();
            Assert.AreEqual("2026-W39", gw.SubmitOptions.Single().ExpectedGeneration);
            Assert.AreEqual("2026-W39", gw.ClaimOptions.Single().ExpectedGeneration);
            Assert.IsNull(gw.SubmitOptions.Single().RequestId, "already idempotent per objective/threshold per week");
            Assert.IsNull(gw.ClaimOptions.Single().RequestId);
        }

        [Test]
        public void Rebuild_KeepsAPendingIdForTheSameGateway_ButNeverForADifferentOne()
        {
            var gw = new RequestFake { NextErrorCode = "CONFLICT" };
            GuildExpeditionPresenter p = Open(gw);
            p.ConsumeAttemptForTests();
            string pending = p.PendingConsumeRequestIdForTests;

            p.Initialize(null, gw); // rebuilt against the same gateway
            Assert.AreEqual(pending, p.PendingConsumeRequestIdForTests, "a lost response is still replayable after a rebuild");

            p.Initialize(null, new RequestFake()); // a different request context
            Assert.IsNull(p.PendingConsumeRequestIdForTests, "another gateway never inherits this id");
        }

        // ------------------------------------------------------------------ stale screen never mutates the replacement

        [UnityTest]
        public IEnumerator AStaleConsumeCompletion_NeverTouchesTheReplacementScreen_ButStillSettlesTheRequest()
        {
            var hold = new TaskCompletionSource<GuildExpeditionAttemptResult>();
            var gw = new RequestFake { Hold = hold };
            GuildExpeditionPresenter p = Open(gw);
            Task<GuildExpeditionAttemptResult> old = p.ConsumeAttemptForTests();
            Assert.IsFalse(old.IsCompleted, "the first screen is waiting");
            string pending = p.PendingConsumeRequestIdForTests;
            Assert.IsFalse(string.IsNullOrEmpty(pending));

            p.Initialize(null, gw); // the screen is replaced; the same request context stays
            string statusBefore = p.StatusTextForTests;
            Assert.AreEqual(pending, p.PendingConsumeRequestIdForTests, "the in-flight request survives the rebuild");

            hold.SetResult(new GuildExpeditionAttemptResult { success = true, remaining = 5 });
            yield return Pump(() => old.IsCompleted);
            yield return null;

            Assert.AreEqual(statusBefore, p.StatusTextForTests, "the old completion wrote nothing into the replacement");
            Assert.IsFalse(p.BusyForTests, "and did not touch its busy state");
            Assert.IsNull(p.PendingConsumeRequestIdForTests, "but the definitive answer still settled the request");
        }

        // ------------------------------------------------------------------ fakes

        private sealed class LegacyFake : IGuildExpeditionGateway
        {
            public int ConsumeCalls, SubmitCalls, ClaimCalls;

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct)
            {
                ConsumeCalls++;
                return Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = 2 });
            }

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct)
            {
                SubmitCalls++;
                return Task.FromResult(new GuildExpeditionObjectiveResult { success = true, pointsAwarded = 10, totalPoints = 10 });
            }

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct)
            {
                ClaimCalls++;
                return Task.FromResult(new GuildExpeditionMilestoneResult { success = true, guildContributionGranted = 1 });
            }
        }

        /// <summary>A stand-in for the deployed module's consume ledger: an id it has seen replays its recorded remaining.</summary>
        private sealed class RequestFake : IGuildExpeditionRequestGateway
        {
            public readonly List<GuildExpeditionRequestOptions> ConsumeOptions = new List<GuildExpeditionRequestOptions>();
            public readonly List<GuildExpeditionRequestOptions> SubmitOptions = new List<GuildExpeditionRequestOptions>();
            public readonly List<GuildExpeditionRequestOptions> ClaimOptions = new List<GuildExpeditionRequestOptions>();
            private readonly Dictionary<string, int> _ledger = new Dictionary<string, int>();
            private int _available = 6;
            public int Spent;
            public bool ThrowAfterRecordingOnce;
            public string NextErrorCode;
            public TaskCompletionSource<GuildExpeditionAttemptResult> Hold;

            public int RemainingAfter(string id) => _ledger[id];

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct) =>
                ConsumeAttemptAsync(null, ct);

            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(GuildExpeditionRequestOptions options, CancellationToken ct)
            {
                ConsumeOptions.Add(options);
                if (Hold != null)
                {
                    TaskCompletionSource<GuildExpeditionAttemptResult> hold = Hold;
                    Hold = null;
                    return hold.Task;
                }

                if (NextErrorCode != null)
                    return Task.FromResult(new GuildExpeditionAttemptResult { errorCode = NextErrorCode });

                string id = options?.RequestId;
                if (id != null && _ledger.TryGetValue(id, out int replay))
                    return Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = replay });

                _available--;
                Spent++;
                if (id != null) _ledger[id] = _available;
                if (ThrowAfterRecordingOnce)
                {
                    ThrowAfterRecordingOnce = false;
                    throw new InvalidOperationException("response lost");
                }
                return Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = _available });
            }

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken ct) =>
                SubmitObjectiveResultAsync(objectiveId, null, ct);

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, GuildExpeditionRequestOptions options, CancellationToken ct)
            {
                SubmitOptions.Add(options);
                return Task.FromResult(new GuildExpeditionObjectiveResult { success = true, pointsAwarded = 10, totalPoints = 10 });
            }

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken ct) =>
                ClaimMilestoneAsync(threshold, null, ct);

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, GuildExpeditionRequestOptions options, CancellationToken ct)
            {
                ClaimOptions.Add(options);
                return Task.FromResult(new GuildExpeditionMilestoneResult { success = true, guildContributionGranted = 1 });
            }
        }
    }
}
