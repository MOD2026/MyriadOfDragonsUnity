using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MyriadOfDragons.Battle
{
    public enum BattleAttestationOutcome
    {
        Defeat = 0,
        Victory = 1,
    }

    /// <summary>Hashing helpers shared by the attestation and its verifier. SHA-256, lowercase hex, UTF-8, invariant culture -
    /// matches CC10Hashing.Sha256Hex on the BE side field for field (BE's CheckAttestationAsync checks
    /// CC10Hashing.IsHex64 on these same two fields).</summary>
    public static class BattleAttestationHasher
    {
        public static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        public static bool IsHex64(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length != 64) return false;
            foreach (char c in s)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        /// <summary>The deck snapshot hash: the ordered card ids the match was started with.</summary>
        public static string DeckSnapshotHash(IEnumerable<string> orderedCardIds) =>
            Sha256Hex("deck\n" + string.Join(",", orderedCardIds ?? Array.Empty<string>()));

        /// <summary>Hash of the frozen MatchResult, field by field. MatchResult itself is not changed or extended.</summary>
        public static string MatchResultHash(MatchResult r) =>
            Sha256Hex(string.Format(CultureInfo.InvariantCulture, "result\n{0}|{1}|{2}|{3}|{4}|{5}|{6}",
                r.IsVictory ? 1 : 0, r.TicksTaken, r.PlayerHealthRemaining, r.PlayerMaxHealth,
                r.EnemyHealthRemaining, r.EnemyMaxHealth, r.OutcomeReason ?? string.Empty));
    }

    // BattleAttestationRuleset (Family/Revision/Current and the bump policy) lives in BattleRulesetIdentity.cs.

    /// <summary>
    /// The Battle-side working representation of one finished match's attestable claim - built from a real
    /// BattleReplayTranscript and the real MatchResult it produced. This is NOT the wire DTO: BE's authoritative
    /// contract (CC10Contracts.cs's BattleAttestation, commit 3c4e5816) carries no envelope hash and an opaque string
    /// seed. ToCc10Dto() produces that exact wire shape. Kept as its own type so Battle-side code (the recorder, the
    /// verifier library, tests) can work with the real int seed and the real BattleAttestationOutcome without a
    /// string round-trip at every step.
    /// </summary>
    public sealed class BattleAttestation
    {
        public readonly string MissionId;
        public readonly string EncounterId;
        public readonly string BattleAttemptId;
        public readonly int EncounterSeed;
        public readonly string DeckSnapshotHash;
        public readonly string RulesetVersion;
        public readonly string MatchResultHash;
        public readonly string ReplayTranscriptHash;
        public readonly BattleAttestationOutcome Outcome;

        public BattleAttestation(string missionId, string encounterId, string battleAttemptId, int encounterSeed,
            string deckSnapshotHash, string rulesetVersion, string matchResultHash, string replayTranscriptHash,
            BattleAttestationOutcome outcome)
        {
            MissionId = missionId ?? string.Empty;
            EncounterId = encounterId ?? string.Empty;
            BattleAttemptId = battleAttemptId ?? string.Empty;
            EncounterSeed = encounterSeed;
            DeckSnapshotHash = deckSnapshotHash ?? string.Empty;
            RulesetVersion = rulesetVersion ?? string.Empty;
            MatchResultHash = matchResultHash ?? string.Empty;
            ReplayTranscriptHash = replayTranscriptHash ?? string.Empty;
            Outcome = outcome;
        }

        public bool HasValidStructure =>
            !string.IsNullOrWhiteSpace(MissionId) && !string.IsNullOrWhiteSpace(EncounterId) && !string.IsNullOrWhiteSpace(BattleAttemptId)
            && !string.IsNullOrWhiteSpace(DeckSnapshotHash) && !string.IsNullOrWhiteSpace(RulesetVersion)
            && BattleAttestationHasher.IsHex64(MatchResultHash) && BattleAttestationHasher.IsHex64(ReplayTranscriptHash);

        /// <summary>Builds the attestation for a finished match. The transcript supplies the seed, deck and replay hash, so a
        /// caller cannot bind a seed or deck the replay was not run with.</summary>
        public static BattleAttestation Create(string missionId, string encounterId, string battleAttemptId,
            BattleReplayTranscript transcript, MatchResult result)
        {
            if (transcript == null) throw new ArgumentNullException(nameof(transcript));
            return new BattleAttestation(missionId, encounterId, battleAttemptId, transcript.RngSeed,
                BattleAttestationHasher.DeckSnapshotHash(transcript.PlayerDeckIds), BattleAttestationRuleset.Current,
                BattleAttestationHasher.MatchResultHash(result), transcript.Hash(),
                result.IsVictory ? BattleAttestationOutcome.Victory : BattleAttestationOutcome.Defeat);
        }

        /// <summary>Adapter DTO mapping (BE-required): the exact object the MissionResultRequest/CargoRequest.Attestation
        /// field expects. EncounterSeed becomes BE's opaque string via invariant int formatting - the verifier library
        /// re-parses it back the same way, so the round trip is exact.</summary>
        public Cc10BattleAttestationDto ToCc10Dto() => new Cc10BattleAttestationDto
        {
            MissionId = MissionId,
            EncounterId = EncounterId,
            BattleAttemptId = BattleAttemptId,
            EncounterSeed = EncounterSeed.ToString(CultureInfo.InvariantCulture),
            DeckSnapshotHash = DeckSnapshotHash,
            RulesetVersion = RulesetVersion,
            MatchResultHash = MatchResultHash,
            ReplayTranscriptHash = ReplayTranscriptHash,
            Outcome = Outcome == BattleAttestationOutcome.Victory ? Cc10BattleOutcome.Victory : Cc10BattleOutcome.Loss,
        };
    }
}
