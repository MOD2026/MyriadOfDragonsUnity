using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace MyriadOfDragons.Frontier
{
    /// <summary>
    /// Vein Relay, the sole approved beta minigame
    /// (docs: CC10_BETA_MINIGAME_MECHANICS_SUPERSEDING_2026-09-27.md, APPROVED-BETA). Pure, testable
    /// session/transcript logic - no MonoBehaviour, no Unity API beyond SHA256.
    ///
    /// This class NEVER derives a target lane, decides correct/incorrect, or computes a score. BE's
    /// own service (verified directly, CC10FrontierService.Rankings.cs) independently replays the
    /// submitted stream against its own deterministic target sequence and computes the score itself
    /// (correctSelections x 100) - even though the target-lane formula is technically public
    /// (HMAC-SHA256 over the server-issued seed), this client never derives or acts on it, so there
    /// is no local verification path of any kind to audit, not even an unused one.
    ///
    /// Wire shape verified field-by-field against the real published BE contract
    /// (CloudCode/CC10Frontier/CC10Contracts.cs, latest tip d7616434):
    /// MinigameSubmitRequest { SessionId, Actions: List&lt;MinigameActionDto&gt;, TranscriptHash }
    /// MinigameActionDto { RoundIndex, SelectedLane (MinigameLane, wire name), ClientTick }
    /// There is no score field anywhere in the real request - it must never be sent. TranscriptHash
    /// is this client's OWN claimed canonical hash of the real stream; BE independently recomputes
    /// it from the accepted actions and fails verification (MINIGAME_INVALID_STREAM) on a mismatch,
    /// so the hash must be computed exactly the way BE does (CanonicalTranscriptHash, same file, as
    /// of d7616434 - corrected there to match this client's own original, still-shipping format):
    /// sha256(sessionId + "|" + seed + ("|" + roundIndex + ":" + LaneName + ":" + clientTick)*12).
    /// rulesetVersion is deliberately NOT folded into the hash (BE's own comment: it's independently
    /// server-bound per session, never a client-supplied value the hash needs to protect) - it stays
    /// display-only here, read from the session DTO but never hashed or submitted.
    /// </summary>
    public readonly struct Cc10VeinRelayAction
    {
        public readonly int RoundIndex;
        public readonly string SelectedLane;
        public readonly long ClientTick;

        public Cc10VeinRelayAction(int roundIndex, string selectedLane, long clientTick)
        {
            RoundIndex = roundIndex;
            SelectedLane = selectedLane;
            ClientTick = clientTick;
        }
    }

    /// <summary>One in-progress Vein Relay play surface's local input state, bound to one real,
    /// server-issued Active session (id, seed, rulesetVersion). Everything it produces is either a
    /// fact about what the player actually pressed or a pure function of that fact - never a
    /// correctness judgement, since this class is never told the targets.</summary>
    public sealed class Cc10VeinRelaySession
    {
        public const int RoundCount = 12;
        public const int SuccessThreshold = 9; // display copy only - BE decides pass/fail, never this class
        public const float SessionDurationSeconds = 30f;
        public const float RetryCooldownSeconds = 600f;

        /// <summary>The existing three-lane vocabulary (MyriadOfDragons.Battle.Lane / Cc10MinigameLane).</summary>
        public static readonly string[] Lanes = { Cc10MinigameLane.Front, Cc10MinigameLane.Middle, Cc10MinigameLane.Back };

        public string SessionId { get; }
        public string Seed { get; }
        public string RulesetVersion { get; }
        private readonly List<Cc10VeinRelayAction> _actions = new List<Cc10VeinRelayAction>();
        public IReadOnlyList<Cc10VeinRelayAction> Actions => _actions;
        public int CurrentRound => _actions.Count;
        public bool IsComplete => CurrentRound >= RoundCount;

        public Cc10VeinRelaySession(string sessionId, string seed, string rulesetVersion)
        {
            SessionId = sessionId ?? string.Empty;
            Seed = seed ?? string.Empty;
            RulesetVersion = rulesetVersion ?? string.Empty;
        }

        public static bool IsKnownLane(string lane) => System.Array.IndexOf(Lanes, lane) >= 0;

        /// <summary>Records one real input for the current round, in strict order (round index is
        /// always CurrentRound - there is no way to insert out of order through this API). No-op
        /// (returns false) once complete or for an unrecognised lane name - input validation, never
        /// target verification; it never checks whether the selection was "correct".</summary>
        public bool SelectLane(string lane, long clientTickMs)
        {
            if (IsComplete || !IsKnownLane(lane)) return false;
            _actions.Add(new Cc10VeinRelayAction(CurrentRound, lane, clientTickMs));
            return true;
        }

        /// <summary>BE's own canonical form as of d7616434 (CC10FrontierService.Rankings.cs,
        /// CanonicalTranscriptHash): "sessionId|seed" then "|roundIndex:LaneName:clientTick" per
        /// action, in order - lane by its wire STRING NAME (Front/Middle/Back), not a numeric value,
        /// and rulesetVersion is never folded in. A checksum of what actually happened, not a
        /// verification result - BE alone decides whether it matches.</summary>
        public string ComputeTranscriptHash()
        {
            var sb = new StringBuilder();
            sb.Append(SessionId).Append('|').Append(Seed);
            foreach (Cc10VeinRelayAction a in _actions)
                sb.Append('|').Append(a.RoundIndex).Append(':').Append(a.SelectedLane).Append(':').Append(a.ClientTick);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) hex.Append(b.ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>The real submit body, matching the published MinigameSubmitRequest exactly:
        /// sessionId, the ordered action stream, and this client's claimed transcriptHash. No score,
        /// no verdict, no proof beyond the hash - BE alone verifies, replays and scores.</summary>
        public Dictionary<string, object> BuildSubmitPayload()
        {
            var actionList = _actions.Select(a => (object)new Dictionary<string, object>
            {
                { "roundIndex", a.RoundIndex },
                { "selectedLane", a.SelectedLane },
                { "clientTick", a.ClientTick },
            }).ToList();
            return new Dictionary<string, object>
            {
                { "sessionId", SessionId },
                { "actions", actionList },
                { "transcriptHash", ComputeTranscriptHash() },
            };
        }
    }
}
