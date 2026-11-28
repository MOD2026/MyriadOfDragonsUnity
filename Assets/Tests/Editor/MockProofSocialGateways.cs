using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-213: in-memory Mail and Friends data for the capture harness (the demo gateways compile only under MOD_DEMO_DATA).</summary>
    internal sealed class MockProofMailGateway : IMailGateway
    {
        private readonly List<MailDetailDto> _mail = new List<MailDetailDto>();

        public MockProofMailGateway()
        {
            string[] subjects = { "Welcome to Myriad of Dragons", "Guild notice: new officers", "Event reminder: Dragon Festival", "Patch notes 0.1.1", "A note from Brienne", "Your daily reward is ready" };
            string[] kinds = { "System", "Guild", "Event", "System", "Friend", "System" };
            for (int i = 0; i < subjects.Length; i++)
                _mail.Add(new MailDetailDto
                {
                    messageId = "mail-" + (i + 1), kind = kinds[i], subject = subjects[i],
                    body = "Commander, the realm has new things for you. Open the Guild and Events screens to see what changed this week.",
                    createdUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - i * 7_200_000L, expiresUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 30L * 86_400_000L, read = i >= 3,
                });
        }

        public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : MailResult
        {
            object result;
            if (endpoint == MailEndpoints.FetchMailInbox)
            {
                var rows = new MailSummaryDto[_mail.Count]; int unread = 0;
                for (int i = 0; i < rows.Length; i++) { MailDetailDto m = _mail[i]; rows[i] = new MailSummaryDto { messageId = m.messageId, kind = m.kind, subject = m.subject, createdUtcMs = m.createdUtcMs, expiresUtcMs = m.expiresUtcMs, read = m.read }; if (!m.read) unread++; }
                result = new FetchMailInboxResult { success = true, messages = rows, unreadCount = unread };
            }
            else if (endpoint == MailEndpoints.FetchMailDetail)
            {
                string id = request != null && request.TryGetValue("messageId", out object v) ? v as string : null;
                MailDetailDto m = _mail.Find(x => x.messageId == id);
                result = m == null ? (object)new FetchMailDetailResult { errorCode = MailErrors.MailNotFound } : new FetchMailDetailResult { success = true, message = m };
            }
            else if (endpoint == MailEndpoints.MarkMailRead) result = new MarkMailReadResult { success = true };
            else result = new MailResult { errorCode = MailErrors.InvalidRequest };
            return Task.FromResult((T)result);
        }
    }

    internal sealed class MockProofFriendsGateway : IFriendsGateway
    {
        private readonly List<FriendSummaryDto> _friends = new List<FriendSummaryDto>();

        public MockProofFriendsGateway()
        {
            string[] names = { "Brienne", "Cassian", "Dara", "Edmund", "Freya", "Gareth", "Helena", "Ivor", "Jora" };
            for (int i = 0; i < names.Length; i++)
                _friends.Add(new FriendSummaryDto { counterpartAliasId = names[i], status = i >= 6 ? "Pending" : "Accepted", isOutgoingRequest = false, canGiftToday = i < 6 && i % 3 != 0, createdUtcMs = 1_700_000_000_000 + i * 3_600_000L });
        }

        public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken ct) => Task.FromResult(new ListFriendsGatewayResult { success = true, friends = new List<FriendSummaryDto>(_friends) });
        public Task<GiftGatewayResult> SendDailyGiftAsync(string id, CancellationToken ct) => Task.FromResult(new GiftGatewayResult { success = true });
        public Task<FriendGatewayResult> AddFriendAsync(string id, CancellationToken ct) => Task.FromResult(new FriendGatewayResult { success = true });
        public Task<FriendGatewayResult> AcceptFriendAsync(string id, CancellationToken ct) => Task.FromResult(new FriendGatewayResult { success = true, status = "Accepted" });
        public Task<FriendGatewayResult> DeclineFriendAsync(string id, CancellationToken ct) => Task.FromResult(new FriendGatewayResult { success = true, status = "Declined" });
        public Task<FriendGatewayResult> RemoveFriendAsync(string id, CancellationToken ct) => Task.FromResult(new FriendGatewayResult { success = true, status = "Removed" });
    }
}
