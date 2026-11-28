using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;

namespace MyriadOfDragons.Empire
{
    [Serializable]
    public sealed class GuildExpeditionAttemptResult
    {
        public bool success;
        public int remaining;
        public string errorCode;
    }

    [Serializable]
    public sealed class GuildExpeditionObjectiveResult
    {
        public bool success;
        public int pointsAwarded;
        public int totalPoints;
        public string weekKey;
        public bool alreadyScored;
        public string errorCode;
    }

    [Serializable]
    public sealed class GuildExpeditionMilestoneResult
    {
        public bool success;
        public int threshold;
        public int guildContributionGranted;
        public bool alreadyClaimed;
        public string errorCode;
    }

    /// <summary>Real client gateway for the live, deployed GuildExpedition CloudCode module
    /// (nonprod-validation, see docs/LOCKED_DECISIONS_REGISTER.md) - no local stopgap exists for
    /// this system's state (unlike PermitWeekKey's CollectionAscensionPermits), so this is a clean
    /// first wiring, not a migration decision. Request shape matches the module's real parameter
    /// name ("request", wrapping each call's fields) - the same shape bug found and fixed in
    /// SocialSafety's own gateway this session.</summary>
    public interface IGuildExpeditionGateway
    {
        Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken cancellationToken);
        Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken cancellationToken);
        Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Optional server-compatible request protection (deployed to nonprod-validation, module README "Idempotency /
    /// generation protection"). Both fields are OPTIONAL and null means "legacy call, send nothing extra".
    /// RequestId: a safe token (&lt;= 64 chars of A-Z a-z 0-9 . _ : + -); the server replays a consume it has already
    /// recorded for that id instead of spending again. ExpectedGeneration: the UTC-day key (consume) or Expedition week
    /// key (submit/claim) the caller believes is current; the server only COMPARES it and answers STALE_GENERATION with
    /// no mutation on a mismatch - it is never authority for a week key or a point value.
    /// </summary>
    public sealed class GuildExpeditionRequestOptions
    {
        public string RequestId;
        public string ExpectedGeneration;
    }

    /// <summary>Additive: a gateway that understands <see cref="GuildExpeditionRequestOptions"/>. Existing
    /// <see cref="IGuildExpeditionGateway"/> implementations (test fakes, legacy callers) are untouched and are simply
    /// called through the legacy methods.</summary>
    public interface IGuildExpeditionRequestGateway : IGuildExpeditionGateway
    {
        Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(GuildExpeditionRequestOptions options, CancellationToken cancellationToken);
        Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, GuildExpeditionRequestOptions options, CancellationToken cancellationToken);
        Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, GuildExpeditionRequestOptions options, CancellationToken cancellationToken);
    }

    /// <summary>The generation keys the server compares against, computed the same way it does (README: consume uses the
    /// UTC day "yyyy-MM-dd"; submit/claim use the Monday-00:00-UTC Expedition week "YYYY-Www", an ISO 8601 week).</summary>
    public static class GuildExpeditionGenerations
    {
        public static string DayKey(DateTime utc) => utc.ToUniversalTime().Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        public static string WeekKey(DateTime utc)
        {
            DateTime day = utc.ToUniversalTime().Date;
            int isoDayOfWeek = (int)day.DayOfWeek == 0 ? 7 : (int)day.DayOfWeek;
            DateTime thursday = day.AddDays(4 - isoDayOfWeek);
            int isoYear = thursday.Year;
            int isoWeek = ((thursday - new DateTime(isoYear, 1, 1)).Days / 7) + 1;
            return $"{isoYear:D4}-W{isoWeek:D2}";
        }
    }

    public static class GuildExpeditionRequestIds
    {
        public const int MaxLength = 64;

        /// <summary>A fresh id that satisfies the server's safe-token rule.</summary>
        public static string New() => "ge-" + Guid.NewGuid().ToString("N");

        public static bool IsSafe(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxLength) return false;
            foreach (char c in id)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')
                          || c == '.' || c == '_' || c == ':' || c == '+' || c == '-';
                if (!ok) return false;
            }
            return true;
        }
    }

    /// <summary>The exact Cloud Code parameter shapes. Legacy (no options) stays byte-for-byte what the shipped client
    /// sent; options only ever ADD keys inside the module's "request" wrapper, and null fields are omitted.</summary>
    public static class GuildExpeditionWire
    {
        public static Dictionary<string, object> ConsumeParams(GuildExpeditionRequestOptions options)
        {
            var parameters = new Dictionary<string, object>();
            Dictionary<string, object> request = OptionFields(options, null, null);
            if (request.Count > 0) parameters["request"] = request;
            return parameters;
        }

        public static Dictionary<string, object> SubmitParams(string objectiveId, GuildExpeditionRequestOptions options) =>
            new Dictionary<string, object> { { "request", OptionFields(options, "objectiveId", objectiveId) } };

        public static Dictionary<string, object> ClaimParams(int threshold, GuildExpeditionRequestOptions options) =>
            new Dictionary<string, object> { { "request", OptionFields(options, "threshold", threshold) } };

        private static Dictionary<string, object> OptionFields(GuildExpeditionRequestOptions options, string key, object value)
        {
            var request = new Dictionary<string, object>();
            if (key != null) request[key] = value;
            if (options != null)
            {
                if (!string.IsNullOrEmpty(options.RequestId)) request["requestId"] = options.RequestId;
                if (!string.IsNullOrEmpty(options.ExpectedGeneration)) request["expectedGeneration"] = options.ExpectedGeneration;
            }
            return request;
        }
    }

    public sealed class UnityCloudCodeGuildExpeditionGateway : IGuildExpeditionRequestGateway
    {
        private const string ModuleName = "GuildExpedition";

        public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken cancellationToken) =>
            ConsumeAttemptAsync(null, cancellationToken);

        public async Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(GuildExpeditionRequestOptions options, CancellationToken cancellationToken)
        {
            if (options != null && !string.IsNullOrEmpty(options.RequestId) && !GuildExpeditionRequestIds.IsSafe(options.RequestId))
                return new GuildExpeditionAttemptResult { errorCode = "INVALID_REQUEST" };

            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return new GuildExpeditionAttemptResult { errorCode = MyriadOfDragons.Metagame.ReleaseFlags.UnavailableCode };
            await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return await CloudCodeService.Instance.CallModuleEndpointAsync<GuildExpeditionAttemptResult>(
                ModuleName, "ConsumeExpeditionAttempt", GuildExpeditionWire.ConsumeParams(options)).ConfigureAwait(false);
        }

        public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken cancellationToken) =>
            SubmitObjectiveResultAsync(objectiveId, null, cancellationToken);

        public async Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, GuildExpeditionRequestOptions options, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(objectiveId))
                return new GuildExpeditionObjectiveResult { errorCode = "INVALID_REQUEST" };

            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return new GuildExpeditionObjectiveResult { errorCode = MyriadOfDragons.Metagame.ReleaseFlags.UnavailableCode };
            await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return await CloudCodeService.Instance.CallModuleEndpointAsync<GuildExpeditionObjectiveResult>(
                ModuleName, "SubmitExpeditionObjectiveResult", GuildExpeditionWire.SubmitParams(objectiveId, options)).ConfigureAwait(false);
        }

        public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken cancellationToken) =>
            ClaimMilestoneAsync(threshold, null, cancellationToken);

        public async Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, GuildExpeditionRequestOptions options, CancellationToken cancellationToken)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return new GuildExpeditionMilestoneResult { errorCode = MyriadOfDragons.Metagame.ReleaseFlags.UnavailableCode };
            await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return await CloudCodeService.Instance.CallModuleEndpointAsync<GuildExpeditionMilestoneResult>(
                ModuleName, "ClaimExpeditionMilestone", GuildExpeditionWire.ClaimParams(threshold, options)).ConfigureAwait(false);
        }

        private static async Task EnsureSignedInAsync(CancellationToken cancellationToken)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) throw new System.InvalidOperationException("Social/network disabled in this build.");
            await UnityServices.InitializeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync().ConfigureAwait(false);
            }
        }
    }
}
