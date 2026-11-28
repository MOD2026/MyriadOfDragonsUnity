namespace MyriadOfDragons.Battle
{
    /// <summary>Mirrors CloudCode/CC10Frontier/CC10Contracts.cs's BattleOutcome exactly (name-for-name, so a
    /// StringEnumConverter-serialized value round-trips unchanged across the two projects).</summary>
    public enum Cc10BattleOutcome
    {
        Victory,
        Loss,
    }

    /// <summary>
    /// The exact wire shape of CC10Contracts.cs's BattleAttestation (BE-authoritative, commit 3c4e5816). Field names,
    /// nullability and types mirror that class one-for-one: EncounterSeed is a string (not an int - BE's contract
    /// treats it as an opaque server-issued value), and there is no AttestationHash field - BE's
    /// CC10FrontierService.CheckAttestationAsync binds each field individually against the server-issued mission
    /// record instead of trusting a client-computed envelope hash. This type carries no logic; it is the data BE's
    /// endpoint actually receives.
    /// </summary>
    public sealed class Cc10BattleAttestationDto
    {
        public string MissionId;
        public string EncounterId;
        public string BattleAttemptId;
        public string EncounterSeed;
        public string DeckSnapshotHash;
        public string RulesetVersion;
        public string MatchResultHash;
        public string ReplayTranscriptHash;
        public Cc10BattleOutcome Outcome;
    }
}
