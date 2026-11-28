using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace MyriadOfDragons.Frontier
{
    /// <summary>MT-71: the locked BS-71 Vein Relay rules as plain, testable code (register row 2026-10-18 / 2026-10-21).
    /// 12 rounds in 30 s. Each round shows a lane cue (a beam to Front / Middle / Back, labelled and shape-coded) for 1.25 s, then a 1.25 s answer window.
    /// Pass 9 of 12. 1 Stamina to start, max 3 successful claims per UTC day, 100 Gold + 30 Materials per claim, 10 minute cooldown after a fail.
    /// The cue sequence is the server's own (seed, ruleset, session id, round) HMAC, so what the player sees is what the server replays.</summary>
    public static class VeinRelayRules
    {
        public const int Rounds = 12;
        public const float CueSeconds = 1.25f;
        public const float AnswerSeconds = 1.25f;
        public const float RoundSeconds = CueSeconds + AnswerSeconds;
        public const float TotalSeconds = Rounds * RoundSeconds;      // 30 s
        public const int PassMark = 9;
        public const int StaminaCost = 1;
        public const int MaxClaimsPerDay = 3;
        public const int CooldownSeconds = 600;
        public const int RewardGold = 100;
        public const int RewardMaterials = 30;

        public static readonly string[] LaneNames = { "Front", "Middle", "Back" };
        /// <summary>The shape that goes with each lane, so the cue never relies on colour alone: Front = diamond, Middle = circle, Back = triangle.</summary>
        public static readonly string[] ShapeNames = { "diamond", "circle", "triangle" };

        /// <summary>The server's TargetLaneFor (CC10FrontierService.Rankings.cs): HMAC-SHA256 keyed by the seed over ruleset + session id + round, the whole digest reduced mod 3 by Horner's method. 0 = Front, 1 = Middle, 2 = Back.</summary>
        public static int TargetLane(string seed, string rulesetVersion, string sessionId, int round)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(seed ?? string.Empty)))
            {
                byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes((rulesetVersion ?? string.Empty) + (sessionId ?? string.Empty) + round));
                int mod = 0;
                foreach (byte b in hash) mod = (mod * 256 + b) % 3;
                return mod;
            }
        }

        public static int[] Targets(string seed, string rulesetVersion, string sessionId)
        {
            var t = new int[Rounds];
            for (int i = 0; i < Rounds; i++) t[i] = TargetLane(seed, rulesetVersion, sessionId, i);
            return t;
        }

        /// <summary>A lane that is certainly not the target: the answer recorded for a round the player let run out.</summary>
        public static int WrongLaneFor(int target) => (target + 1) % 3;

        public static string LabelOf(int lane) => lane >= 0 && lane < 3 ? LaneNames[lane].ToUpperInvariant() : string.Empty;

        /// <summary>The UTC calendar day a claim belongs to ("2026-10-21"), the unit of the 3-a-day cap.</summary>
        public static string UtcDay(DateTime utc) => utc.ToUniversalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        public enum StartBlock { None, Cooldown, DailyLimit, NoStamina }

        /// <summary>Whether a run may start: the fail cooldown first, then the daily claim cap, then Stamina.</summary>
        public static StartBlock CanStart(long nowUtcMs, long cooldownUntilUtcMs, int claimsToday, int stamina)
        {
            if (nowUtcMs < cooldownUntilUtcMs) return StartBlock.Cooldown;
            if (claimsToday >= MaxClaimsPerDay) return StartBlock.DailyLimit;
            if (stamina < StaminaCost) return StartBlock.NoStamina;
            return StartBlock.None;
        }

        public static long CooldownUntil(long failedAtUtcMs) => failedAtUtcMs + CooldownSeconds * 1000L;

        public enum Phase { Cue, Answer, Done }

        /// <summary>Where the run is at <paramref name="elapsed"/> seconds after the first cue.</summary>
        public static void Locate(float elapsed, out int round, out Phase phase, out float intoPhase)
        {
            if (elapsed >= TotalSeconds) { round = Rounds; phase = Phase.Done; intoPhase = 0f; return; }
            if (elapsed < 0f) elapsed = 0f;
            round = (int)(elapsed / RoundSeconds);
            float into = elapsed - round * RoundSeconds;
            if (into < CueSeconds) { phase = Phase.Cue; intoPhase = into; }
            else { phase = Phase.Answer; intoPhase = into - CueSeconds; }
        }
    }

    /// <summary>One run of the 12 rounds. Time comes in as seconds since the first cue, so the whole thing is testable without a clock.</summary>
    public sealed class VeinRelayRun
    {
        public enum AnswerResult { Correct, Wrong, NotOpen }

        public readonly int[] Targets;
        private readonly int[] _answers = new int[VeinRelayRules.Rounds];
        private readonly float[] _answeredAt = new float[VeinRelayRules.Rounds];
        private readonly bool[] _recorded = new bool[VeinRelayRules.Rounds];
        private int _flushed;

        public int Correct { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }

        public VeinRelayRun(string seed, string rulesetVersion, string sessionId)
        {
            Targets = VeinRelayRules.Targets(seed, rulesetVersion, sessionId);
            for (int i = 0; i < _answers.Length; i++) _answers[i] = -1;
        }

        public bool IsFinished(float elapsed) => elapsed >= VeinRelayRules.TotalSeconds;
        public bool Passed => Correct >= VeinRelayRules.PassMark;

        /// <summary>The round whose cue is showing at <paramref name="elapsed"/>, or -1 in its answer window or when over.</summary>
        public int CueRound(float elapsed)
        {
            VeinRelayRules.Locate(elapsed, out int r, out VeinRelayRules.Phase p, out _);
            return p == VeinRelayRules.Phase.Cue ? r : -1;
        }

        /// <summary>The round that takes an answer at <paramref name="elapsed"/>, or -1.</summary>
        public int AnswerRound(float elapsed)
        {
            VeinRelayRules.Locate(elapsed, out int r, out VeinRelayRules.Phase p, out _);
            return p == VeinRelayRules.Phase.Answer && !_recorded[r] ? r : -1;
        }

        /// <summary>The player taps a lane. Only the first tap in a round's answer window counts; a tap while the cue shows (or after the window) is ignored and costs nothing.</summary>
        public AnswerResult Answer(int lane, float elapsed)
        {
            int r = AnswerRound(elapsed);
            if (r < 0 || lane < 0 || lane > 2) return AnswerResult.NotOpen;
            _recorded[r] = true;
            _answers[r] = lane;
            _answeredAt[r] = elapsed;
            if (lane == Targets[r]) { Correct++; Combo++; if (Combo > BestCombo) BestCombo = Combo; return AnswerResult.Correct; }
            Combo = 0;
            return AnswerResult.Wrong;
        }

        public struct Entry { public int Round; public int Lane; public bool Missed; public float At; }

        /// <summary>Every round whose answer window has closed and has not been handed out yet, in order. A round nobody answered is a miss with a lane that is certainly wrong, and it breaks the combo.</summary>
        public List<Entry> Flush(float elapsed)
        {
            var list = new List<Entry>();
            while (_flushed < VeinRelayRules.Rounds)
            {
                int r = _flushed;
                bool closed = elapsed >= (r + 1) * VeinRelayRules.RoundSeconds;
                if (!_recorded[r] && !closed) break;
                if (!_recorded[r]) { _recorded[r] = true; _answers[r] = VeinRelayRules.WrongLaneFor(Targets[r]); _answeredAt[r] = (r + 1) * VeinRelayRules.RoundSeconds; Combo = 0; list.Add(new Entry { Round = r, Lane = _answers[r], Missed = true, At = _answeredAt[r] }); }
                else list.Add(new Entry { Round = r, Lane = _answers[r], Missed = false, At = _answeredAt[r] });
                _flushed++;
            }
            return list;
        }
    }
}
