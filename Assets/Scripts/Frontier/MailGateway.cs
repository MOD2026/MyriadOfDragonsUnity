using System;
using UnityEngine;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Transport seam for MyriadOfDragons.CloudCode.Mail.MailModule - a separate CloudCode
    /// module from CC10Frontier (own module name, own result base). Tests substitute a fake;
    /// production calls the real, deployed module.</summary>
    public interface IMailGateway
    {
        Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : MailResult;
    }

    public class UnityCloudCodeMailGateway : IMailGateway
    {
        /// <summary>DEPLOYMENT GATE (BE finding): no `Mail` Cloud Code module exists in CloudCode/, and no dated deployment
        /// evidence exists for one, so every real FetchMailInbox/FetchMailDetail/MarkMailRead call is a guaranteed 404
        /// "Module could not be found" with an auth round trip. While this is false the gateway returns the existing
        /// fail-closed "unavailable" result (success=false, errorCode MODULE_NOT_DEPLOYED) BEFORE any initialization,
        /// sign-in or network call, so MailClient shows its existing unavailable state and nothing is logged. No call path
        /// is removed and nothing is faked. Mirrors UnityCloudCodeRetentionTelemetryGateway.ModuleDeployed; flip to true
        /// (and delete this gate) once an authorized Mail module is deployed and verified.</summary>
        public static bool ModuleDeployed = false;

        public const string ModuleNotDeployedCode = "MODULE_NOT_DEPLOYED";

        [Serializable] private sealed class RealmAttachment { public string attachmentId, kind, state; public long amount; }
        [Serializable] private sealed class RealmInboxRow { public string messageId, category, subject, sender; public long sentUtcMs; public bool isRead; public RealmAttachment[] attachments; }
        [Serializable] private sealed class RealmInboxReply { public RealmInboxRow[] messages; }

        /// <summary>The Realm inbox rows of the last load, so opening a message can show what the server sent (the Realm MailInbox carries no body).</summary>
        private static Dictionary<string, MailDetailDto> _realmRows;

        /// <summary>Maps a Realm MailInbox reply (docs/REALM_CLIENT_ROUTES.md: messages[] { messageId, category, subject, sender, sentUtcMs, isRead, attachments[] }) to the Mail DTOs. The read flag and the unread count are the server's; the first attachment still to claim
        /// supplies the attachment id; an attachment whose state is Claimed shows as claimed. Pure: a test feeds it JSON.</summary>
        public static FetchMailInboxResult MapRealmInbox(string json)
        {
            RealmInboxReply r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<RealmInboxReply>(json);
            return MapRealmInbox(r);
        }

        private static FetchMailInboxResult MapRealmInbox(RealmInboxReply r)
        {
            if (r == null) throw new InvalidOperationException("mail inbox not available");
            RealmInboxRow[] src = r.messages ?? Array.Empty<RealmInboxRow>();
            var rows = new MailSummaryDto[src.Length];
            var details = new Dictionary<string, MailDetailDto>();
            int unread = 0;
            for (int i = 0; i < src.Length; i++)
            {
                RealmInboxRow m = src[i];
                RealmAttachment[] att = m.attachments ?? Array.Empty<RealmAttachment>();
                RealmAttachment open = Array.Find(att, x => x != null && !string.Equals(x.state, "Claimed", StringComparison.OrdinalIgnoreCase));
                RealmAttachment first = open ?? (att.Length > 0 ? att[0] : null);
                bool claimed = att.Length > 0 && open == null;
                string kind = m.category ?? string.Empty;
                if (!m.isRead) unread++;
                rows[i] = new MailSummaryDto { messageId = m.messageId, kind = kind, subject = m.subject ?? string.Empty, sender = m.sender ?? string.Empty, createdUtcMs = m.sentUtcMs, read = m.isRead, attachmentCount = att.Length, attachmentId = first != null ? first.attachmentId ?? string.Empty : string.Empty, attachmentClaimed = claimed };
                details[m.messageId ?? string.Empty] = new MailDetailDto { messageId = m.messageId, kind = kind, subject = m.subject ?? string.Empty, sender = m.sender ?? string.Empty, createdUtcMs = m.sentUtcMs, read = m.isRead, attachmentCount = att.Length, attachmentId = rows[i].attachmentId, attachmentClaimed = claimed };
            }
            _realmRows = details;
            return new FetchMailInboxResult { success = true, messages = rows, unreadCount = unread };
        }

        private static async Task<FetchMailInboxResult> InboxThroughRealmAsync()
        {
            RealmInboxReply r = await MyriadOfDragons.Realm.RealmCloudCode.CallRawAsync<RealmInboxReply>("MailInbox", new Dictionary<string, object> { { "page", 0 }, { "pageSize", 50 } });
            return MapRealmInbox(r);      // null = the call did not complete: a thrown call is offline to MailClient
        }

        /// <summary>MailMarkRead { mailId, requestId } -> { code }. The request id is kept per message until the server answers definitively, so a retry replays. Success and Conflict (already read) are both a read message; anything else is a call that did not complete.</summary>
        public static MarkMailReadResult MapMarkRead(MyriadOfDragons.Realm.RealmCode code, string messageId)
        {
            switch (code)
            {
                case MyriadOfDragons.Realm.RealmCode.Success: return new MarkMailReadResult { success = true, messageId = messageId };
                case MyriadOfDragons.Realm.RealmCode.Conflict: return new MarkMailReadResult { success = true, messageId = messageId, alreadyRead = true };
                default: throw new InvalidOperationException("mark read not available");
            }
        }

        private static async Task<MarkMailReadResult> MarkReadThroughRealmAsync(Dictionary<string, object> request)
        {
            string id = request != null && request.TryGetValue("messageId", out object v) ? v as string : null;
            string intent = "mail:read:" + id;
            MyriadOfDragons.Realm.RealmResult result = await MyriadOfDragons.Realm.RealmCloudCode.CallAsync("MailMarkRead", new Dictionary<string, object> { { "mailId", id }, { "requestId", MyriadOfDragons.Realm.RealmRequestIds.Intent(intent) } });
            if (result.Code == MyriadOfDragons.Realm.RealmCode.Success || result.Code == MyriadOfDragons.Realm.RealmCode.Conflict) MyriadOfDragons.Realm.RealmRequestIds.Done(intent);
            return MapMarkRead(result.Code, id);
        }

        private static FetchMailDetailResult DetailFromRealmRow(Dictionary<string, object> request)
        {
            string id = request != null && request.TryGetValue("messageId", out object v) ? v as string : null;
            if (id != null && _realmRows != null && _realmRows.TryGetValue(id, out MailDetailDto d)) return new FetchMailDetailResult { success = true, message = d };
            return new FetchMailDetailResult { errorCode = MailErrors.MailNotFound };
        }

        private static async Task<ClaimMailAttachmentResult> ClaimThroughRealmAsync(Dictionary<string, object> request)
        {
            string attachmentId = request != null && request.TryGetValue("attachmentId", out object a) ? a as string : null;
            string requestId = request != null && request.TryGetValue("requestId", out object r) ? r as string : null;
            MyriadOfDragons.Realm.RealmResult result = await MyriadOfDragons.Realm.RealmCloudCode.CallAsync("MailClaim", new Dictionary<string, object> { { "attachmentId", attachmentId }, { "requestId", requestId } });
            switch (result.Code)
            {
                case MyriadOfDragons.Realm.RealmCode.Success: return new ClaimMailAttachmentResult { success = true, receiptId = result.ReceiptId ?? string.Empty, replayed = result.Replayed, attachmentKind = result.AttachmentKind ?? string.Empty, attachmentAmount = result.AttachmentAmount };
                case MyriadOfDragons.Realm.RealmCode.Conflict: return new ClaimMailAttachmentResult { errorCode = MailErrors.Conflict };
                default: throw new InvalidOperationException("claim not available");      // MailClient treats a thrown call as offline and keeps the request id
            }
        }

        /// <summary>CC12-MS-METAGAME-UI-GAPS-026 (real build screenshot: Mail stuck permanently on
        /// "Loading..."): none of UnityServices.InitializeAsync/SignInAnonymouslyAsync/
        /// CallModuleEndpointAsync accept or honor an external CancellationToken, so a hang in any
        /// of them previously meant this call - and therefore MailClient.RefreshInboxAsync, and
        /// therefore MailInboxPresenter's "Loading..." state - never completed at all. Racing the
        /// real call against a timer is the only way to bound it; the real call may keep running
        /// in the background, but the caller stops waiting and MailClient's existing catch block
        /// correctly flips to Offline instead of hanging forever.</summary>
        private const int TimeoutMs = 8000;      // MT-49: at most 8 s

        /// <summary>The real Cloud Code round trip (initialize, sign in, call the module). Virtual only so a test can
        /// observe whether the gate let a call through; production never overrides it.</summary>
        protected virtual async Task<T> InvokeCloudCodeAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : MailResult
        {
            await UnityServices.InitializeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var args = new Dictionary<string, object>();
            if (request != null && request.Count > 0) args["request"] = request;
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(
                MailEndpoints.ModuleName, endpoint, args).ConfigureAwait(false);
        }

        public async Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : MailResult
        {
            if (endpoint == MailEndpoints.ClaimMailAttachment) return (T)(MailResult)await ClaimThroughRealmAsync(request);      // MT-24: the Realm service, not the read-only Mail module
            if (endpoint == MailEndpoints.MarkMailRead && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Mail)) return (T)(MailResult)await MarkReadThroughRealmAsync(request);      // MT-38: the Realm service
            if (endpoint == MailEndpoints.FetchMailInbox && MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Mail)) return (T)(MailResult)await InboxThroughRealmAsync();      // MT-25: MailInbox
            if (endpoint == MailEndpoints.FetchMailDetail && _realmRows != null) return (T)(MailResult)DetailFromRealmRow(request);
            if (!ModuleDeployed || !MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Mail))
            {
                T unavailable = Activator.CreateInstance<T>();
                unavailable.success = false;
                unavailable.errorCode = ModuleNotDeployedCode;
                return unavailable;
            }

            Task<T> call = InvokeCloudCodeAsync<T>(endpoint, request, cancellationToken);
            Task winner = await Task.WhenAny(call, Task.Delay(TimeoutMs, cancellationToken)).ConfigureAwait(false);
            if (winner != call)
                throw new TimeoutException($"{endpoint} did not respond within {TimeoutMs}ms.");
            return await call.ConfigureAwait(false);
        }
    }
}
