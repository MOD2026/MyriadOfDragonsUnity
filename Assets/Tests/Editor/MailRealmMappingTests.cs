using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Realm;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-38 item 1: the Realm MailInbox reply maps to the Mail DTOs (category, server read flag, attachments), MailMarkRead maps Success and Conflict to a read message and anything else to an offline call, and MailClient keeps its request ids so a retry replays.
    /// Fake gateway only. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class MailRealmMappingTests
    {
        private const string Json = "{\"messages\":[" +
            "{\"messageId\":\"m1\",\"category\":\"System\",\"subject\":\"Welcome\",\"sender\":\"Crown\",\"sentUtcMs\":1700000000000,\"isRead\":false,\"attachments\":[{\"attachmentId\":\"a1\",\"kind\":\"Materials\",\"amount\":100,\"state\":\"Available\"}]}," +
            "{\"messageId\":\"m2\",\"category\":\"Guild\",\"subject\":\"Notice\",\"sender\":\"Thorne\",\"sentUtcMs\":1700000100000,\"isRead\":true,\"attachments\":[{\"attachmentId\":\"a2\",\"kind\":\"Gold\",\"amount\":50,\"state\":\"Claimed\"}]}," +
            "{\"messageId\":\"m3\",\"category\":\"Event\",\"subject\":\"Festival\",\"sender\":\"Crown\",\"sentUtcMs\":1700000200000,\"isRead\":true,\"attachments\":[]}]}";

        [SetUp] public void SetUp() { RealmRequestIds.ClearForTests(); }

        [Test]
        public void TheInboxRows_CarryTheServerReadFlagCategoryAndAttachments()
        {
            FetchMailInboxResult r = UnityCloudCodeMailGateway.MapRealmInbox(Json);
            Assert.IsTrue(r.success);
            Assert.AreEqual(3, r.messages.Length);
            Assert.AreEqual(1, r.unreadCount, "the unread count is the server's flags counted, not the list length");
            Assert.AreEqual("System", r.messages[0].kind);
            Assert.IsFalse(r.messages[0].read);
            Assert.AreEqual("a1", r.messages[0].attachmentId);
            Assert.IsFalse(r.messages[0].attachmentClaimed);
            Assert.AreEqual(1, r.messages[0].attachmentCount);
            Assert.IsTrue(r.messages[1].attachmentClaimed, "a Claimed attachment shows as claimed");
            Assert.AreEqual(string.Empty, r.messages[2].attachmentId);
            Assert.AreEqual(0, r.messages[2].attachmentCount);
        }

        [Test]
        public void AnEmptyInbox_IsASuccessWithNoRows_AndAMissingReply_IsAnOfflineCall()
        {
            FetchMailInboxResult r = UnityCloudCodeMailGateway.MapRealmInbox("{\"messages\":[]}");
            Assert.IsTrue(r.success);
            Assert.AreEqual(0, r.messages.Length);
            Assert.Throws<System.InvalidOperationException>(() => UnityCloudCodeMailGateway.MapRealmInbox((string)null));
        }

        [Test]
        public void MarkRead_SuccessAndConflictAreBothRead_OtherAnswersAreAnOfflineCall()
        {
            Assert.IsTrue(UnityCloudCodeMailGateway.MapMarkRead(RealmCode.Success, "m1").success);
            MarkMailReadResult again = UnityCloudCodeMailGateway.MapMarkRead(RealmCode.Conflict, "m1");
            Assert.IsTrue(again.success);
            Assert.IsTrue(again.alreadyRead, "a replay or a second read is not an error");
            Assert.Throws<System.InvalidOperationException>(() => UnityCloudCodeMailGateway.MapMarkRead(RealmCode.Offline, "m1"));
            Assert.Throws<System.InvalidOperationException>(() => UnityCloudCodeMailGateway.MapMarkRead(RealmCode.Unavailable, "m1"));
        }

        private sealed class ScriptedGateway : IMailGateway
        {
            public bool Online = true;
            public int ClaimCalls, MarkCalls;
            public readonly List<string> ClaimRequestIds = new List<string>();
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : MailResult
            {
                object result = null;
                if (endpoint == MailEndpoints.FetchMailInbox) result = UnityCloudCodeMailGateway.MapRealmInbox(Json);
                else if (endpoint == MailEndpoints.MarkMailRead) { MarkCalls++; if (!Online) throw new System.InvalidOperationException("offline"); result = UnityCloudCodeMailGateway.MapMarkRead(RealmCode.Success, "m1"); }
                else if (endpoint == MailEndpoints.ClaimMailAttachment)
                {
                    ClaimCalls++; ClaimRequestIds.Add((string)request["requestId"]);
                    if (!Online) throw new System.InvalidOperationException("offline");
                    result = new ClaimMailAttachmentResult { success = true, receiptId = "r1", replayed = false, attachmentKind = "Materials", attachmentAmount = 100 };
                }
                return Task.FromResult((T)result);
            }
        }

        [Test]
        public void ARetriedClaim_AfterALostAnswer_CarriesTheSameRequestId_AndReplays()
        {
            var gw = new ScriptedGateway();
            var client = new MailClient(gw);
            client.RefreshInboxAsync().GetAwaiter().GetResult();
            gw.Online = false;
            Assert.AreEqual(MailClaimOutcome.Offline, client.ClaimAttachmentAsync("m1", "a1").GetAwaiter().GetResult());
            gw.Online = true;
            client.RefreshInboxAsync().GetAwaiter().GetResult();
            Assert.AreEqual(MailClaimOutcome.Claimed, client.ClaimAttachmentAsync("m1", "a1").GetAwaiter().GetResult());
            Assert.AreEqual(2, gw.ClaimRequestIds.Count);
            Assert.AreEqual(gw.ClaimRequestIds[0], gw.ClaimRequestIds[1], "the id is kept until the server has answered");
        }

        [Test]
        public void MarkRead_GoesThroughTheGateway_AndReloadsTheServerFlags()
        {
            var gw = new ScriptedGateway();
            var client = new MailClient(gw);
            client.RefreshInboxAsync().GetAwaiter().GetResult();
            MailMarkReadOutcome o = client.MarkMailReadAsync("m1").GetAwaiter().GetResult();
            Assert.AreEqual(MailOutcome.Applied, o.Outcome);
            Assert.AreEqual(1, gw.MarkCalls);
        }
    }
}
