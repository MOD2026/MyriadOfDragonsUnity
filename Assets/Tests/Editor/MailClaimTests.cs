using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>Claiming a mail attachment through the mail client: idempotent by request id, fail closed, neutral outcomes. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class MailClaimTests
    {
        private sealed class ClaimGateway : IMailGateway
        {
            public readonly List<string> RequestIds = new List<string>();
            public readonly Dictionary<string, string> Receipts = new Dictionary<string, string>();
            public readonly HashSet<string> Claimed = new HashSet<string>();
            public bool DropNextAnswer;      // the server processes the claim but the answer never arrives
            public int ClaimsApplied;

            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : MailResult
            {
                if (endpoint == MailEndpoints.FetchMailInbox)
                    return Task.FromResult((T)(MailResult)new FetchMailInboxResult { success = true, messages = new[] { new MailSummaryDto { messageId = "m1", attachmentId = "a1" } } });
                if (endpoint != MailEndpoints.ClaimMailAttachment) return Task.FromResult((T)(MailResult)new MailResult { errorCode = MailErrors.InvalidRequest });
                string att = (string)request["attachmentId"], rid = (string)request["requestId"];
                RequestIds.Add(rid);
                ClaimMailAttachmentResult r;
                if (Receipts.TryGetValue(rid, out string existing)) r = new ClaimMailAttachmentResult { success = true, receiptId = existing, replayed = true };
                else if (Claimed.Contains(att)) r = new ClaimMailAttachmentResult { errorCode = MailErrors.Conflict };
                else { Claimed.Add(att); ClaimsApplied++; Receipts[rid] = "rc" + ClaimsApplied; r = new ClaimMailAttachmentResult { success = true, receiptId = Receipts[rid] }; }
                if (DropNextAnswer) { DropNextAnswer = false; throw new TimeoutException("answer lost"); }
                return Task.FromResult((T)(MailResult)r);
            }
        }

        private ClaimGateway _gw;
        private MailClient _client;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Realm.RealmRequestIds.ClearForTests();
            _gw = new ClaimGateway();
            _client = new MailClient(_gw);
            _client.RefreshInboxAsync().GetAwaiter().GetResult();      // online
        }

        private MailClaimOutcome Claim(string mail = "m1", string att = "a1") => _client.ClaimAttachmentAsync(mail, att).GetAwaiter().GetResult();

        [Test]
        public void AClaim_TakesTheAttachmentOnce()
        {
            Assert.AreEqual(MailClaimOutcome.Claimed, Claim());
            Assert.AreEqual(1, _gw.ClaimsApplied);
        }

        [Test]
        public void ARetryAfterALostAnswer_CarriesTheSameRequestId_AndIsReplayedNotClaimedTwice()
        {
            _gw.DropNextAnswer = true;
            Assert.AreEqual(MailClaimOutcome.Offline, Claim(), "the answer never arrived");
            Assert.AreEqual(MailClaimOutcome.AlreadyClaimed, Claim(), "the retry replays");
            Assert.AreEqual(1, _gw.ClaimsApplied);
            Assert.AreEqual(2, _gw.RequestIds.Count);
            Assert.AreEqual(_gw.RequestIds[0], _gw.RequestIds[1], "the same request id");
        }

        [Test]
        public void AttachmentAlreadyTakenElsewhere_IsAConflict_AndTheNextClaimUsesAFreshId()
        {
            _gw.Claimed.Add("a1");
            Assert.AreEqual(MailClaimOutcome.Conflict, Claim());
            Assert.AreEqual(MailClaimOutcome.Conflict, Claim());
            Assert.AreNotEqual(_gw.RequestIds[0], _gw.RequestIds[1]);
            Assert.AreEqual(0, _gw.ClaimsApplied);
        }

        [Test]
        public void BlankIds_FailBeforeAnyRequest()
        {
            Assert.AreEqual(MailClaimOutcome.Failed, Claim("", "a1"));
            Assert.AreEqual(MailClaimOutcome.Failed, Claim("m1", ""));
            Assert.AreEqual(0, _gw.RequestIds.Count);
        }

        [Test]
        public void NotOnline_FailsClosed_WithoutARequest()
        {
            var offline = new MailClient(_gw);      // the inbox was never loaded: not online
            Assert.AreEqual(MailClaimOutcome.Offline, offline.ClaimAttachmentAsync("m1", "a1").GetAwaiter().GetResult());
            Assert.AreEqual(0, _gw.RequestIds.Count);
        }

        [Test]
        public void TheDemoMailGateway_ClaimsEachAttachmentOnce_AndReplaysTheSameRequestId()
        {
#if MOD_DEMO_DATA
            var demo = new DemoMailGateway();
            var req = new Dictionary<string, object> { ["attachmentId"] = "demo-att-1", ["requestId"] = "q1" };
            ClaimMailAttachmentResult first = demo.CallAsync<ClaimMailAttachmentResult>(MailEndpoints.ClaimMailAttachment, req, CancellationToken.None).GetAwaiter().GetResult();
            ClaimMailAttachmentResult again = demo.CallAsync<ClaimMailAttachmentResult>(MailEndpoints.ClaimMailAttachment, req, CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsTrue(first.success); Assert.IsFalse(first.replayed);
            Assert.IsTrue(again.success); Assert.IsTrue(again.replayed);
            var other = new Dictionary<string, object> { ["attachmentId"] = "demo-att-1", ["requestId"] = "q2" };
            Assert.AreEqual(MailErrors.Conflict, demo.CallAsync<ClaimMailAttachmentResult>(MailEndpoints.ClaimMailAttachment, other, CancellationToken.None).GetAwaiter().GetResult().errorCode);
#endif
        }
    }
}
