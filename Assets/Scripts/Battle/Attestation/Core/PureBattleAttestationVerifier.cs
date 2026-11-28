using System;

namespace MyriadOfDragons.Battle.AttestationCore
{
    public readonly struct AttestationExpectedBinding
    {
        public readonly string MissionId, EncounterId, EncounterSeed, DeckSnapshotHash, RulesetVersion;

        public AttestationExpectedBinding(string missionId, string encounterId, string encounterSeed, string deckSnapshotHash, string rulesetVersion)
        {
            MissionId = missionId;
            EncounterId = encounterId;
            EncounterSeed = encounterSeed;
            DeckSnapshotHash = deckSnapshotHash;
            RulesetVersion = rulesetVersion;
        }
    }

    public readonly struct AttestationVerification
    {
        public readonly PureAttestationVerdict Verdict;
        public readonly string Detail;

        public AttestationVerification(PureAttestationVerdict verdict, string detail = null)
        {
            Verdict = verdict;
            Detail = detail ?? string.Empty;
        }

        public bool IsValid => Verdict == PureAttestationVerdict.Valid;
    }

    /// <summary>
    /// The engine-independent verifier boundary BE's IBattleAttestationVerifier seam (27c7070f) needs: it takes
    /// missionId/encounterId/battleAttemptId (via the dto), seed, deck snapshot hash, ruleset version (via
    /// `expected`), the claimed result and its hash, and the transcript (fetched by reference, by
    /// dto.ReplayTranscriptHash) - and returns Valid/Invalid/Unverified. It NEVER instantiates a BattleController,
    /// never touches UnityEngine (the containing assembly cannot even reference it - noEngineReferences: true), grants
    /// no reward, and mutates no SaveSystem/PlayerProfile/CC10 state.
    ///
    /// What it CAN verify without an engine: every structural/hash binding (exactly BE's own CheckAttestationAsync
    /// "bound" predicate), and - given the actual outcome of a replay that ran elsewhere (`actualReplayedResult`,
    /// produced by whatever executes BattleController deterministically, e.g. Cc10BattleAttestationVerifier on the
    /// Unity side or a future headless runner) - that the replayed result agrees with the claim. It cannot run that
    /// replay itself; when `actualReplayedResult` is not supplied, it fails closed to Unverified rather than trust the
    /// claim, exactly like BE's own "verifier could not reach a verdict" case.
    /// </summary>
    public static class PureBattleAttestationVerifier
    {
        public static AttestationVerification VerifyByReference(
            PureBattleAttestationDto dto,
            AttestationExpectedBinding expected,
            Func<string, string> fetchTranscriptBlob,
            PureMatchResult claimedResult,
            PureMatchResult? actualReplayedResult)
        {
            if (dto == null)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "missing attestation");

            bool bound =
                string.Equals(dto.MissionId, expected.MissionId, StringComparison.Ordinal)
                && string.Equals(dto.EncounterId, expected.EncounterId, StringComparison.Ordinal)
                && string.Equals(dto.EncounterSeed, expected.EncounterSeed, StringComparison.Ordinal)
                && string.Equals(dto.DeckSnapshotHash, expected.DeckSnapshotHash, StringComparison.OrdinalIgnoreCase)
                && string.Equals(dto.RulesetVersion, expected.RulesetVersion, StringComparison.Ordinal)
                && AttestationHashing.IsHex64(dto.MatchResultHash)
                && AttestationHashing.IsHex64(dto.ReplayTranscriptHash)
                && Enum.IsDefined(typeof(PureBattleOutcome), dto.Outcome);
            if (!bound)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "attestation does not bind to the server-issued mission/encounter");

            string blob;
            try
            {
                blob = fetchTranscriptBlob != null ? fetchTranscriptBlob(dto.ReplayTranscriptHash) : null;
            }
            catch (Exception ex)
            {
                // The store/verifier itself failed - not evidence of tampering. Fail closed, no strike, retryable.
                return new AttestationVerification(PureAttestationVerdict.Unverified, "transcript fetch failed: " + ex.Message);
            }
            if (string.IsNullOrEmpty(blob))
                return new AttestationVerification(PureAttestationVerdict.Unverified, "transcript not found for the referenced hash");

            PureReplayTranscript transcript = PureReplayTranscriptSerializer.FromJson(blob);
            if (transcript == null)
                return new AttestationVerification(PureAttestationVerdict.Unverified, "resolved transcript blob is malformed");

            if (transcript.Hash() != dto.ReplayTranscriptHash)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "transcript does not hash to ReplayTranscriptHash");
            if (transcript.RngSeed.ToString(System.Globalization.CultureInfo.InvariantCulture) != dto.EncounterSeed)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "transcript seed does not match EncounterSeed");
            if (AttestationHashing.DeckSnapshotHash(transcript.PlayerDeckIds) != dto.DeckSnapshotHash)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "transcript deck does not hash to DeckSnapshotHash");
            if (AttestationHashing.MatchResultHash(claimedResult) != dto.MatchResultHash)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "claimed result does not hash to MatchResultHash");

            PureBattleOutcome claimedOutcome = claimedResult.IsVictory ? PureBattleOutcome.Victory : PureBattleOutcome.Loss;
            if (claimedOutcome != dto.Outcome)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "outcome disagrees with the claimed MatchResult");

            string implausible = ValidateResult(claimedResult);
            if (implausible != null)
                return new AttestationVerification(PureAttestationVerdict.Invalid, implausible);

            // The one check this assembly cannot perform itself: whether the transcript actually PLAYS OUT to the
            // claimed result. Without a supplied replay outcome, every hash/binding check above passed but the claim
            // is still unconfirmed - fail closed rather than trust it.
            if (!actualReplayedResult.HasValue)
                return new AttestationVerification(PureAttestationVerdict.Unverified, "no replay outcome supplied - this boundary does not execute the engine");
            if (AttestationHashing.MatchResultHash(actualReplayedResult.Value) != dto.MatchResultHash)
                return new AttestationVerification(PureAttestationVerdict.Invalid, "replayed result differs from the claim");

            return new AttestationVerification(PureAttestationVerdict.Valid);
        }

        /// <summary>Structural plausibility of a claimed result, independent of any replay (mirrors BE's own
        /// RESULT_IMPLAUSIBLE, and needs only MaxCombatTicks - duplicated here as a constant so this assembly never
        /// references BattleController).</summary>
        /// <summary>CR-1650: no longer a const: 12 classic, 28 with the adaptive-length profile (BattleRules.SetAdaptiveLength keeps it in step with BattleController.MaxCombatTicks).</summary>
        public static int MaxCombatTicks = ClassicMaxCombatTicks;
        public const int ClassicMaxCombatTicks = 12, AdaptiveMaxCombatTicks = 28;      // the same two caps as BattleRules.ClassicHardCap / AdaptiveHardCap (this assembly cannot reference them)

        /// <summary>Switches the structural tick check between the classic cap (12) and the adaptive-length cap (28); the host of this verifier calls it with the same flag the battle runs on.</summary>
        /// <summary>P2410: the Battle V2 cap (the same number as BattleRules.V2HardCap; this assembly cannot reference it). The host calls UseV2Cap(true) for a Battle V2 attestation.</summary>
        public const int V2MaxCombatTicks = 40;
        public static void UseV2Cap(bool on) { MaxCombatTicks = on ? V2MaxCombatTicks : ClassicMaxCombatTicks; }

        public static void UseAdaptiveCap(bool on) { MaxCombatTicks = on ? AdaptiveMaxCombatTicks : ClassicMaxCombatTicks; }

        public static string ValidateResult(PureMatchResult r)
        {
            if (r.TicksTaken < 0 || r.TicksTaken > MaxCombatTicks) return "ticks out of range";
            if (r.PlayerMaxHealth <= 0 || r.EnemyMaxHealth <= 0) return "non-positive max health";
            if (r.PlayerHealthRemaining < 0 || r.PlayerHealthRemaining > r.PlayerMaxHealth) return "player health out of range";
            if (r.EnemyHealthRemaining < 0 || r.EnemyHealthRemaining > r.EnemyMaxHealth) return "enemy health out of range";
            if (r.IsVictory && r.EnemyHealthRemaining > 0 && string.IsNullOrEmpty(r.OutcomeReason)) return "victory with the enemy Avatar standing and no tick-cap reason";
            if (!r.IsVictory && r.PlayerHealthRemaining > 0 && r.EnemyHealthRemaining <= 0) return "defeat although only the enemy Avatar fell";
            return null;
        }
    }
}
