using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame.DemoData;
using MyriadOfDragons.Metagame;

namespace MyriadOfDragons.Frontier
{
    /// <summary>In-memory fake Mail: five obviously fake messages. MarkMailRead flips the read flag on this object only. The real Mail
    /// contract carries no rewards, and nothing here touches the real save or any server.</summary>
    public sealed class DemoMailGateway : IMailGateway, IDemoDataSource
    {
        private readonly List<MailDetailDto> _mail = new List<MailDetailDto>();
        private readonly Dictionary<string, string> _claimReceipts = new Dictionary<string, string>();      // request id -> receipt (a replay answers the same)

        public DemoMailGateway()
        {
            _mail.AddRange(MyriadOfDragons.Metagame.DemoData.DemoSandboxMailSeed.Build());      // CC13 2026-11-08: the eight sandbox mails (founder welcome, tester thanks, a claimable reward, an update notice, four notes); the reward keeps attachment id demo-att-1
        }

        public async Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : MailResult
        {
            await Task.Yield(); // see DemoCc10FrontierGateway: avoid re-entering the screen's Render
            object result;
            switch (endpoint)
            {
                case MailEndpoints.FetchMailInbox: result = Inbox(); break;
                case MailEndpoints.FetchMailDetail: result = Detail(Id(request)); break;
                case MailEndpoints.MarkMailRead: result = MarkRead(Id(request)); break;
                case MailEndpoints.ClaimMailAttachment: result = Claim(request); break;
                default: result = new MailResult { errorCode = MailErrors.InvalidRequest }; break;
            }
            return (T)result;
        }

        private static string Id(Dictionary<string, object> r) =>
            r != null && r.TryGetValue("messageId", out object v) ? v as string : null;

        private MailDetailDto Get(string id) => id == null ? null : _mail.Find(m => m.messageId == id);

        private FetchMailInboxResult Inbox()
        {
            var rows = new MailSummaryDto[_mail.Count];
            int unread = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                MailDetailDto m = _mail[i];
                rows[i] = new MailSummaryDto { messageId = m.messageId, kind = m.kind, subject = m.subject, createdUtcMs = m.createdUtcMs, expiresUtcMs = m.expiresUtcMs, read = m.read, attachmentId = m.attachmentId, attachmentClaimed = m.attachmentClaimed };
                if (!m.read) unread++;
            }
            return new FetchMailInboxResult { success = true, messages = rows, unreadCount = unread };
        }

        private FetchMailDetailResult Detail(string id)
        {
            MailDetailDto m = Get(id);
            if (m == null) return new FetchMailDetailResult { errorCode = MailErrors.MailNotFound };
            return new FetchMailDetailResult { success = true, message = m };
        }

        /// <summary>Claim once per attachment, idempotent by request id (the same id answers the same receipt, replayed). Local only: nothing is credited.</summary>
        private ClaimMailAttachmentResult Claim(Dictionary<string, object> r)
        {
            string attachmentId = r != null && r.TryGetValue("attachmentId", out object a) ? a as string : null;
            string requestId = r != null && r.TryGetValue("requestId", out object q) ? q as string : null;
            if (string.IsNullOrEmpty(attachmentId) || string.IsNullOrEmpty(requestId)) return new ClaimMailAttachmentResult { errorCode = MailErrors.InvalidRequest };
            if (_claimReceipts.TryGetValue(requestId, out string receipt)) return new ClaimMailAttachmentResult { success = true, receiptId = receipt, replayed = true };
            LocalSandboxState sandboxState = ReleaseFlags.ClosedTestSandboxEnabled ? LocalSandboxState.Load() : null;
            if (sandboxState != null && sandboxState.HasMailAttachmentClaim(attachmentId)) return new ClaimMailAttachmentResult { errorCode = MailErrors.Conflict };
            MailDetailDto m = _mail.Find(x => x.attachmentId == attachmentId);
            if (m == null || m.attachmentClaimed) return new ClaimMailAttachmentResult { errorCode = MailErrors.Conflict };
            m.attachmentClaimed = true;
            receipt = "demo-receipt-" + (_claimReceipts.Count + 1);
            _claimReceipts[requestId] = receipt;
            if (sandboxState != null) sandboxState.RecordMailAttachmentClaim(attachmentId);
            return new ClaimMailAttachmentResult { success = true, receiptId = receipt };
        }

        private MarkMailReadResult MarkRead(string id)
        {
            MailDetailDto m = Get(id);
            if (m == null) return new MarkMailReadResult { errorCode = MailErrors.MailNotFound };
            bool already = m.read;
            m.read = true; // local only
            return new MarkMailReadResult { success = true, messageId = id, alreadyRead = already };
        }
    }
}
