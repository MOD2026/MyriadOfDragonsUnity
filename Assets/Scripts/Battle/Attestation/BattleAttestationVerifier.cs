using System;
using System.Globalization;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>Mirrors BE's AttestationVerdict (the return of IBattleAttestationVerifier.VerifyAsync, commit
    /// 3c4e5816): Valid commits; Invalid earns a persisted tamper strike (CheckAttestationAsync); anything else is a
    /// plain rejection (AttestationUnverified) that changes no state and can be retried.</summary>
    public enum BattleAttestationVerdict
    {
        Valid,
        Invalid,
        Unavailable,
    }

    public readonly struct BattleAttestationVerification
    {
        public readonly BattleAttestationVerdict Verdict;
        public readonly string Detail;

        public BattleAttestationVerification(BattleAttestationVerdict verdict, string detail = null)
        {
            Verdict = verdict;
            Detail = detail ?? string.Empty;
        }

        public bool IsValid => Verdict == BattleAttestationVerdict.Valid;
    }

    /// <summary>The server-issued values one mission/encounter/cargo record actually carries - what BE's
    /// CheckAttestationAsync binds an incoming attestation against (missionId, encounterId, encounterSeed,
    /// deckSnapshotHash, rulesetVersion). Battle never issues these; a caller (a test, or BE's real verifier
    /// implementation) supplies them from its own authoritative record.</summary>
    public readonly struct Cc10ExpectedBinding
    {
        public readonly string MissionId, EncounterId, EncounterSeed, DeckSnapshotHash, RulesetVersion;

        public Cc10ExpectedBinding(string missionId, string encounterId, string encounterSeed, string deckSnapshotHash, string rulesetVersion)
        {
            MissionId = missionId;
            EncounterId = encounterId;
            EncounterSeed = encounterSeed;
            DeckSnapshotHash = deckSnapshotHash;
            RulesetVersion = rulesetVersion;
        }
    }

    /// <summary>
    /// The Battle-owned replay/hash verifier library: given a BE-shaped Cc10BattleAttestationDto, the server-issued
    /// binding it must match, the claimed MatchResult, and the actual transcript, it (1) reproduces BE's own
    /// structural "bound" check from CC10FrontierService.CheckAttestationAsync field for field, then (2) re-derives
    /// the outcome by REPLAYING the transcript on a fresh BattleController and comparing hashes. Only a replayed
    /// result whose hash matches the claim is Valid. This is the library BE's real IBattleAttestationVerifier
    /// implementation calls into once it has fetched the transcript (fetching it, signing, and the durable receipt
    /// store are BE/Platform's, not implemented here).
    /// </summary>
    public static class Cc10BattleAttestationVerifier
    {
        /// <summary>Fetches the transcript BY REFERENCE (keyed by dto.ReplayTranscriptHash, the reference plumbing
        /// decision this class documents at its own header) and verifies it. `fetchTranscriptBlob` is however BE's
        /// real store resolves that key (Cloud Save GetItems keyed by hash, in production); it must return null - not
        /// throw - when the key is missing, which this method treats as fail-closed Unavailable, never Valid.</summary>
        public static BattleAttestationVerification VerifyByReference(Cc10BattleAttestationDto dto, Cc10ExpectedBinding expected,
            Func<string, string> fetchTranscriptBlob, MatchResult claimedResult, BattleController freshController, Func<string, Card> resolveCard)
        {
            if (dto == null)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "missing attestation");
            if (!BattleAttestationHasher.IsHex64(dto.ReplayTranscriptHash))
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "ReplayTranscriptHash is not well-formed");

            string blob;
            try
            {
                blob = fetchTranscriptBlob != null ? fetchTranscriptBlob(dto.ReplayTranscriptHash) : null;
            }
            catch (Exception ex)
            {
                // The store itself failed (network, storage outage, etc.) - not evidence of tampering. Fail closed:
                // reject without a strike, exactly BE's "AttestationUnverified, retryable" default case.
                return new BattleAttestationVerification(BattleAttestationVerdict.Unavailable, "transcript fetch failed: " + ex.Message);
            }
            if (string.IsNullOrEmpty(blob))
                return new BattleAttestationVerification(BattleAttestationVerdict.Unavailable, "transcript not found for the referenced hash");

            BattleReplayTranscript transcript = BattleReplayTranscriptSerializer.FromJson(blob);
            if (transcript == null)
                // A key that resolves to garbage/foreign data is corruption, not a benign miss - but it is still not
                // provably the SUBMITTER's tampering (the store could be at fault), so this still fails closed rather
                // than spending a strike.
                return new BattleAttestationVerification(BattleAttestationVerdict.Unavailable, "resolved transcript blob is malformed");

            return Verify(dto, expected, transcript, claimedResult, freshController, resolveCard);
        }

        public static BattleAttestationVerification Verify(Cc10BattleAttestationDto dto, Cc10ExpectedBinding expected,
            BattleReplayTranscript transcript, MatchResult claimedResult, BattleController freshController, Func<string, Card> resolveCard)
        {
            if (dto == null)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "missing attestation");

            // Exactly BE's own "bound" predicate (CheckAttestationAsync): every field must equal the server-issued
            // mission/encounter record, and both hashes must be well-formed hex64.
            bool bound =
                string.Equals(dto.MissionId, expected.MissionId, StringComparison.Ordinal)
                && string.Equals(dto.EncounterId, expected.EncounterId, StringComparison.Ordinal)
                && string.Equals(dto.EncounterSeed, expected.EncounterSeed, StringComparison.Ordinal)
                && string.Equals(dto.DeckSnapshotHash, expected.DeckSnapshotHash, StringComparison.OrdinalIgnoreCase)
                && string.Equals(dto.RulesetVersion, expected.RulesetVersion, StringComparison.Ordinal)
                && BattleAttestationHasher.IsHex64(dto.MatchResultHash)
                && BattleAttestationHasher.IsHex64(dto.ReplayTranscriptHash)
                && Enum.IsDefined(typeof(Cc10BattleOutcome), dto.Outcome);
            if (!bound)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "attestation does not bind to the server-issued mission/encounter");

            if (transcript == null)
                return new BattleAttestationVerification(BattleAttestationVerdict.Unavailable, "no transcript supplied to the verifier");
            if (transcript.Hash() != dto.ReplayTranscriptHash)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "transcript does not hash to ReplayTranscriptHash");
            if (transcript.RngSeed.ToString(CultureInfo.InvariantCulture) != dto.EncounterSeed)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "transcript seed does not match EncounterSeed");
            if (BattleAttestationHasher.DeckSnapshotHash(transcript.PlayerDeckIds) != dto.DeckSnapshotHash)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "transcript deck does not hash to DeckSnapshotHash");
            if (BattleAttestationHasher.MatchResultHash(claimedResult) != dto.MatchResultHash)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "claimed result does not hash to MatchResultHash");

            Cc10BattleOutcome claimedOutcome = claimedResult.IsVictory ? Cc10BattleOutcome.Victory : Cc10BattleOutcome.Loss;
            if (claimedOutcome != dto.Outcome)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "outcome disagrees with the claimed MatchResult");

            string implausible = ValidateResult(claimedResult);
            if (implausible != null)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, implausible);

            BattleReplayOutcome replay = BattleReplayRunner.Replay(transcript, freshController, resolveCard);
            if (!replay.Completed)
                return new BattleAttestationVerification(BattleAttestationVerdict.Unavailable, replay.Error);
            if (BattleAttestationHasher.MatchResultHash(replay.Result) != dto.MatchResultHash)
                return new BattleAttestationVerification(BattleAttestationVerdict.Invalid, "replayed result differs from the claim");

            return new BattleAttestationVerification(BattleAttestationVerdict.Valid);
        }

        /// <summary>Structural sanity of a MatchResult, independent of any replay. Returns null when plausible, else the reason
        /// (mirrors BE's own RESULT_IMPLAUSIBLE error).</summary>
        public static string ValidateResult(MatchResult r)
        {
            if (r.TicksTaken < 0 || r.TicksTaken > BattleController.MaxCombatTicks) return "ticks out of range";
            if (r.PlayerMaxHealth <= 0 || r.EnemyMaxHealth <= 0) return "non-positive max health";
            if (r.PlayerHealthRemaining < 0 || r.PlayerHealthRemaining > r.PlayerMaxHealth) return "player health out of range";
            if (r.EnemyHealthRemaining < 0 || r.EnemyHealthRemaining > r.EnemyMaxHealth) return "enemy health out of range";
            if (r.IsVictory && r.EnemyHealthRemaining > 0 && string.IsNullOrEmpty(r.OutcomeReason)) return "victory with the enemy Avatar standing and no tick-cap reason";
            if (!r.IsVictory && r.PlayerHealthRemaining > 0 && r.EnemyHealthRemaining <= 0) return "defeat although only the enemy Avatar fell";
            return null;
        }
    }
}
