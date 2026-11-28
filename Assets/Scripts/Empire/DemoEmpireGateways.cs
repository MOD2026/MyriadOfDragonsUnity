using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame.DemoData;

namespace MyriadOfDragons.Empire
{
    /// <summary>In-memory fake Guild Expedition: three attempts, objective points and milestone grants are tracked on this object only
    /// and nothing is credited anywhere. Week key is a fixed demo label.</summary>
    public sealed class DemoGuildExpeditionGateway : IGuildExpeditionGateway, IDemoDataSource
    {
        public const string DemoWeekKey = "demo-week";
        private int _remaining = 3;
        private int _points;
        private readonly System.Collections.Generic.HashSet<string> _scored = new System.Collections.Generic.HashSet<string>();
        private readonly System.Collections.Generic.HashSet<int> _claimed = new System.Collections.Generic.HashSet<int>();

        public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken cancellationToken)
        {
            if (_remaining <= 0) return Task.FromResult(new GuildExpeditionAttemptResult { errorCode = "NO_ATTEMPTS_REMAINING" });
            _remaining--;
            return Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = _remaining });
        }

        public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string objectiveId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(objectiveId)) return Task.FromResult(new GuildExpeditionObjectiveResult { errorCode = "INVALID_REQUEST" });
            bool already = !_scored.Add(objectiveId);
            int awarded = already ? 0 : 1; // placeholder single point, demo only
            _points += awarded;
            return Task.FromResult(new GuildExpeditionObjectiveResult
            {
                success = true, pointsAwarded = awarded, totalPoints = _points, weekKey = DemoWeekKey, alreadyScored = already,
            });
        }

        public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int threshold, CancellationToken cancellationToken)
        {
            if (_points < threshold) return Task.FromResult(new GuildExpeditionMilestoneResult { errorCode = "MILESTONE_NOT_REACHED", threshold = threshold });
            bool already = !_claimed.Add(threshold);
            return Task.FromResult(new GuildExpeditionMilestoneResult { success = true, threshold = threshold, alreadyClaimed = already, guildContributionGranted = 0 });
        }
    }

    /// <summary>Demo answer for the Empire Expedition guild-bonus line: a KNOWN "not eligible" (false), not "unavailable". The clear
    /// transaction treats false exactly like the real fail-closed null (base Gold only, no bonus), so nothing extra is ever credited;
    /// only the displayed line differs ("not eligible - base Gold only" instead of "unavailable").</summary>
    public sealed class DemoGuildExpeditionBonusQuery : IGuildExpeditionBonusQuery, IDemoDataSource
    {
        public bool? TryQueryExpeditionGoldBonusEligible() => false;
    }

    /// <summary>In-memory fake Permit status: a placeholder balance and weekly rate. Claiming flips a local flag and adds the rate to
    /// this object's own balance only; the real save is never touched.</summary>
    public sealed class DemoPermitWeekKeyGateway : IPermitWeekKeyGateway, IDemoDataSource
    {
        private int _balance = 1;
        private bool _claimed;
        private const int Rate = 1, Cap = 3;

        public Task<PermitStatusResult> GetStatusAsync(string activityId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(activityId)) return Task.FromResult(new PermitStatusResult { errorCode = "INVALID_REQUEST" });
            return Task.FromResult(new PermitStatusResult
            {
                balance = _balance, currentWeekKey = DemoGuildExpeditionGateway.DemoWeekKey, claimedThisWeek = _claimed, weeklyRate = Rate, hoardCap = Cap,
            });
        }

        public Task<PermitClaimResult> ClaimWeeklyAsync(string activityId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(activityId)) return Task.FromResult(new PermitClaimResult { errorCode = "INVALID_REQUEST" });
            if (_claimed) return Task.FromResult(new PermitClaimResult { success = true, alreadyClaimed = true, balance = _balance, weekKey = DemoGuildExpeditionGateway.DemoWeekKey });
            int granted = _balance + Rate > Cap ? Cap - _balance : Rate;
            _balance += granted;
            _claimed = true;
            return Task.FromResult(new PermitClaimResult { success = true, granted = granted, balance = _balance, weekKey = DemoGuildExpeditionGateway.DemoWeekKey });
        }
    }
}
