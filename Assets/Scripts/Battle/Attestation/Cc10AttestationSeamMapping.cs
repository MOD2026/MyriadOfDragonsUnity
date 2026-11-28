namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// Mirrors CloudCode/CC10Frontier/CC10Infrastructure.cs's AttestationVerdict exactly, name for name (commit
    /// 27c7070f, "THE BE SEAM FOR CR"): Valid settles, Invalid is a real rejection AND a persisted anti-cheat strike
    /// (CC10FrontierService.Missions.cs's Strike()), Unverified fails closed - retryable, never a strike. This local
    /// mirror exists because 27c7070f lives on a different branch/base (be/canonical-final-b33a63f) than this
    /// worktree's `cr/battle-attestation-adapter` (based on fr/final-beta-r3) - see the commit for the exact source.
    /// Declaring the real BE enum's name and values here (rather than inventing different ones) is what makes
    /// MapToSeamVerdict a pure, checkable 1:1 relabeling once the branches are merged and CR's real
    /// IBattleAttestationVerifier implementation is authored against the actual BE assembly.
    /// </summary>
    public enum Cc10SeamAttestationVerdict
    {
        Valid,
        Invalid,
        Unverified,
    }

    /// <summary>Maps this adapter's own BattleAttestationVerdict (Valid/Invalid/Unavailable, used throughout
    /// Cc10BattleAttestationVerifier) onto BE's exact AttestationVerdict names. A 1:1 positional mapping - Battle
    /// introduces no fourth state and reorders nothing.</summary>
    public static class Cc10AttestationSeamMapping
    {
        public static Cc10SeamAttestationVerdict MapToSeamVerdict(BattleAttestationVerdict verdict) => verdict switch
        {
            BattleAttestationVerdict.Valid => Cc10SeamAttestationVerdict.Valid,
            BattleAttestationVerdict.Invalid => Cc10SeamAttestationVerdict.Invalid,
            BattleAttestationVerdict.Unavailable => Cc10SeamAttestationVerdict.Unverified,
            _ => Cc10SeamAttestationVerdict.Unverified, // fail closed on any verdict this mapping does not recognize
        };

        /// <summary>Runs the full VerifyByReference check and returns BE's exact verdict name - the value a real
        /// IBattleAttestationVerifier.VerifyAsync implementation (once wired against the actual BE assembly) would
        /// return from this same call.</summary>
        public static Cc10SeamAttestationVerdict VerifyForSeam(Cc10BattleAttestationDto dto, Cc10ExpectedBinding expected,
            System.Func<string, string> fetchTranscriptBlob, MatchResult claimedResult, BattleController freshController,
            System.Func<string, MyriadOfDragons.Cards.Card> resolveCard) =>
            MapToSeamVerdict(Cc10BattleAttestationVerifier.VerifyByReference(dto, expected, fetchTranscriptBlob, claimedResult, freshController, resolveCard).Verdict);
    }
}
