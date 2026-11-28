using System;
using System.Threading.Tasks;
using MyriadOfDragons.Realm;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Season
{
    /// <summary>The server's answer to a Daily Login claim (Realm /v1/daily-login/claim). <see cref="ServerUtcMs"/> is the SERVER's clock at the claim: the UTC day it counts is the day of that instant, never the device's. Success = claimed now
    /// (or replayed for the same request id); Conflict = this account already claimed that UTC day.</summary>
    public sealed class DailyLoginReply
    {
        public RealmCode Code;
        public string ReceiptId;
        public bool Replayed;
        public long ServerUtcMs;
    }

    /// <summary>Daily Login claims with server time authority: a device-clock change cannot claim twice, because the day is decided by the server.</summary>
    public interface IDailyLoginGateway
    {
        Task<DailyLoginReply> ClaimAsync(string requestId);
    }

    /// <summary>In-memory server for the review build and tests. It uses the DEVICE clock for its "server" time (the review build has no server), keeps one claim per UTC day and replays a repeated request id.</summary>
    public sealed class FakeDailyLoginGateway : IDailyLoginGateway
    {
        public Func<DateTime> Clock = () => DateTime.UtcNow;
        public RealmCode Fail = RealmCode.Success;      // Offline or Unavailable to simulate a failure
        public int Claims;
        public string LastRequestId;
        private readonly System.Collections.Generic.Dictionary<string, DailyLoginReply> _byRequest = new System.Collections.Generic.Dictionary<string, DailyLoginReply>();
        private DateTime _lastDay = DateTime.MinValue;

        public Task<DailyLoginReply> ClaimAsync(string requestId)
        {
            LastRequestId = requestId;      // MT-87: recorded for a failed attempt too, so a test can see the retry replays the same id
            if (Fail != RealmCode.Success) return Task.FromResult(new DailyLoginReply { Code = Fail });
            DateTime now = Clock();
            if (!string.IsNullOrEmpty(requestId) && _byRequest.TryGetValue(requestId, out DailyLoginReply prior))
                return Task.FromResult(new DailyLoginReply { Code = prior.Code, ReceiptId = prior.ReceiptId, Replayed = true, ServerUtcMs = Ms(now) });
            if (now.Date <= _lastDay) return Task.FromResult(new DailyLoginReply { Code = RealmCode.Conflict, ServerUtcMs = Ms(now) });
            _lastDay = now.Date;
            Claims++;
            var reply = new DailyLoginReply { Code = RealmCode.Success, ReceiptId = "dl-" + Claims, ServerUtcMs = Ms(now) };
            if (!string.IsNullOrEmpty(requestId)) _byRequest[requestId] = reply;
            return Task.FromResult(reply);
        }

        private static long Ms(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
    }

    /// <summary>The Realm service through Cloud Code (docs/REALM_CLIENT_ROUTES.md: DailyLoginClaim { requestId } -> { result, serverUtcMs }). Without serverUtcMs a claim fails closed.</summary>
    public sealed class UnityDailyLoginGateway : IDailyLoginGateway
    {
        public async Task<DailyLoginReply> ClaimAsync(string requestId)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.DailyLogin)) return new DailyLoginReply { Code = RealmCode.Unavailable };
            RealmCloudCode.DailyReply r = await RealmCloudCode.CallRawAsync<RealmCloudCode.DailyReply>("DailyLoginClaim", new System.Collections.Generic.Dictionary<string, object> { { "requestId", requestId } });
            if (r == null || r.result == null) return new DailyLoginReply { Code = RealmCode.Offline };
            return new DailyLoginReply { Code = RealmCloudCode.ParseCode(r.result.code), ReceiptId = r.result.receipt != null ? r.result.receipt.receiptId : null, Replayed = r.result.receipt != null && r.result.receipt.replayed, ServerUtcMs = r.serverUtcMs };
        }
    }

    public static class DailyLoginServices
    {
        private static FakeDailyLoginGateway _review;

        public static IDailyLoginGateway Gateway()
        {
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return _review ?? (_review = new FakeDailyLoginGateway());
            return new UnityDailyLoginGateway();
        }
    }

    /// <summary>One Daily Login claim end to end: ask the server, and only on its Success apply the day's reward for the SERVER's day. A device clock moved forward or back changes nothing: the day comes from the server, and the existing
    /// "today is not after the last claim" refusal still applies to that day. Offline or unavailable: nothing is credited and the same request id is kept so a retry replays.</summary>
    public static class DailyLoginClaimFlow
    {
        private const string Intent = "daily-login";

        public static async Task<DailyLoginQuestClaimResult> ClaimAsync(IDailyLoginGateway gateway, PlayerProfile profile, bool persist = true)
        {
            if (profile == null) return DailyLoginQuestsService.ClaimLogin(null, DateTime.UtcNow, persist);
            DailyLoginReply reply;
            try { reply = await gateway.ClaimAsync(RealmRequestIds.Intent(Intent)); }
            catch (Exception) { reply = new DailyLoginReply { Code = RealmCode.Offline }; }
            if (reply != null && reply.ServerUtcMs > 0) ServerClock.Learn(reply.ServerUtcMs);      // MT-38: the server's day for the screens that say 'claimed today'

            if (reply.Code == RealmCode.Success && reply.ServerUtcMs > 0)
            {
                RealmRequestIds.Done(Intent);
                DailyLoginQuestClaimResult claimed = DailyLoginQuestsService.ClaimLogin(profile, DateTimeOffset.FromUnixTimeMilliseconds(reply.ServerUtcMs).UtcDateTime, persist);
                if (claimed.Status == DailyLoginQuestClaimStatus.Applied) { try { MyriadOfDragons.Notifications.LocalNotificationServices.Current.OnFirstRewardMoment(); } catch (Exception) { } }      // a reward has just landed: the first time, ask for the notification permission
                return claimed;
            }
            if (reply.Code == RealmCode.Conflict)
            {
                RealmRequestIds.Done(Intent);
                return new DailyLoginQuestClaimResult { Status = DailyLoginQuestClaimStatus.AlreadyClaimed, SlotIndex = DailyLoginQuestsService.CurrentLoginTier(profile), Message = "Already claimed for this UTC day." };
            }
            return new DailyLoginQuestClaimResult { Status = DailyLoginQuestClaimStatus.NotComplete, SlotIndex = DailyLoginQuestsService.CurrentLoginTier(profile), Message = RealmCopy.Neutral };
        }
    }
}
