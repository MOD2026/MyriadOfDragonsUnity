using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MyriadOfDragons.Battle.AttestationCore
{
    // Compiled by the MyriadOfDragons.Battle.AttestationCore assembly (noEngineReferences: true - a plain .NET
    // assembly with ZERO UnityEngine/MonoBehaviour reference, verified at compile time by that asmdef flag, not just
    // by convention). Everything in this namespace is what BE's IBattleAttestationVerifier seam (27c7070f) can
    // actually run inside Cloud Code: it never touches BattleController or the Unity engine. The engine-side
    // (Assets/Scripts/Battle/Attestation/*.cs, MyriadOfDragons.Battle namespace) mirrors these shapes field-for-field
    // and is the ONLY place a live BattleController/replay is ever instantiated - this assembly cannot even reference
    // that code, by construction.

    /// <summary>Mirrors Lane (Assets/Scripts/Battle/LaneState.cs) by value - Front=0, Middle=1, Back=2.</summary>
    public enum PureLane
    {
        Front = 0,
        Middle = 1,
        Back = 2,
    }

    public enum PureReplayActionKind
    {
        PlayerPlayCard = 0,
        EnemyPlayCard = 1,
        CastSpell = 2,
        Reinforce = 3,
        AdvanceTick = 4,
    }

    /// <summary>Field-for-field mirror of MyriadOfDragons.Battle.BattleReplayAction.</summary>
    public readonly struct PureReplayAction
    {
        public readonly PureReplayActionKind Kind;
        public readonly int Tick;
        public readonly string CardId;
        public readonly PureLane Lane;
        public readonly int SpellIndex;

        public PureReplayAction(PureReplayActionKind kind, int tick, string cardId, PureLane lane, int spellIndex)
        {
            Kind = kind;
            Tick = tick;
            CardId = cardId ?? string.Empty;
            Lane = lane;
            SpellIndex = spellIndex;
        }

        public string Canonical() => string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}", (int)Kind, Tick, CardId, (int)Lane, SpellIndex);
    }

    /// <summary>
    /// Field-for-field mirror of MyriadOfDragons.Battle.BattleReplayTranscript, including its EXACT Canonical() text
    /// layout - so PureReplayTranscript.Hash() equals BattleReplayTranscript.Hash() for the same match, and a blob
    /// PureReplayTranscriptSerializer round-trips is byte-identical to one BattleReplayTranscriptSerializer produced
    /// (proven by BattleAttestationCoreCrossCompatTests, the engine-side test that references both assemblies).
    /// </summary>
    public sealed class PureReplayTranscript
    {
        public int RngSeed;
        public int PlayerResourceCap, PlayerTurn1Resource, PlayerStartingAvatarHealth;
        public int EnemyResourceCap, EnemyTurn1Resource, EnemyStartingAvatarHealth;
        public int AvatarLevel = 1;
        public bool MirroredEnemySpells;
        public List<string> EquippedSpellIds = new List<string>();
        public List<string> PlayerDeckIds = new List<string>();
        public List<string> EnemyDeckIds = new List<string>();
        public List<string> PlayerOpeningHandIds = new List<string>();
        public List<string> EnemyOpeningHandIds = new List<string>();
        /// <summary>CR-106 mirror of BattleReplayTranscript.PlayerEvolutionSteps: parallel to PlayerDeckIds, empty = all 0, carried only when some step is non-zero.</summary>
        public List<int> PlayerEvolutionSteps = new List<int>();
        /// <summary>CR-1711: card levels and skill levels of the PLAYER deck cards (parallel to the deck) and the enemy's skill level, recorded ONLY when the card_skills flag is on, so a flag-off transcript keeps its exact bytes and hash.</summary>
        public List<int> PlayerCardLevels = new List<int>();
        public List<int> PlayerSkillLevels = new List<int>();
        public int EnemySkillLevel;
        /// <summary>CR-1988 (r6): the stage id of the enemy trickle schedule the match was played with (empty = none = byte-identical to a transcript without the field). Canonical line "trickle=", wire optional field "T:". Replay installs the schedule of that id (and keeps the tutorial Firestorm rule of stages 1-1..1-3).</summary>
        public string TrickleStageId = string.Empty;
        public bool HasSkillLevels => PlayerSkillLevels.Count > 0 || PlayerCardLevels.Count > 0 || EnemySkillLevel > 0;
        public readonly List<PureReplayAction> Actions = new List<PureReplayAction>();

        public bool HasEvolution
        {
            get { foreach (int s in PlayerEvolutionSteps) if (s != 0) return true; return false; }
        }

        public string Canonical()
        {
            var sb = new StringBuilder();
            sb.Append("seed=").Append(RngSeed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("pe=").Append(PlayerResourceCap).Append(',').Append(PlayerTurn1Resource).Append(',').Append(PlayerStartingAvatarHealth).Append('\n');
            sb.Append("ee=").Append(EnemyResourceCap).Append(',').Append(EnemyTurn1Resource).Append(',').Append(EnemyStartingAvatarHealth).Append('\n');
            sb.Append("lvl=").Append(AvatarLevel).Append('\n');
            sb.Append("mirror=").Append(MirroredEnemySpells ? 1 : 0).Append('\n');
            sb.Append("spells=").Append(string.Join(",", EquippedSpellIds)).Append('\n');
            sb.Append("pdeck=").Append(string.Join(",", PlayerDeckIds)).Append('\n');
            sb.Append("edeck=").Append(string.Join(",", EnemyDeckIds)).Append('\n');
            sb.Append("phand=").Append(string.Join(",", PlayerOpeningHandIds)).Append('\n');
            sb.Append("ehand=").Append(string.Join(",", EnemyOpeningHandIds)).Append('\n');
            if (HasEvolution) sb.Append("pevo=").Append(string.Join(",", PlayerEvolutionSteps.Select(s => s.ToString(CultureInfo.InvariantCulture)))).Append('\n');
            if (HasSkillLevels)      // CR-1711
            {
                sb.Append("plv=").Append(string.Join(",", PlayerCardLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))).Append('\n');
                sb.Append("psk=").Append(string.Join(",", PlayerSkillLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))).Append('\n');
                sb.Append("esk=").Append(EnemySkillLevel.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            if (!string.IsNullOrEmpty(TrickleStageId)) sb.Append("trickle=").Append(TrickleStageId).Append('\n');      // CR-1988 (r6): only when a schedule was in force
            foreach (PureReplayAction a in Actions) sb.Append(a.Canonical()).Append('\n');
            return sb.ToString();
        }

        public string Hash() => AttestationHashing.Sha256Hex(Canonical());
    }

    /// <summary>Field-for-field mirror of MyriadOfDragons.Battle.MatchResult (the frozen Battle struct) - a plain data
    /// shape, so this assembly needs no reference to BattleController.cs to speak the same hash format.</summary>
    public readonly struct PureMatchResult
    {
        public readonly bool IsVictory;
        public readonly int TicksTaken;
        public readonly int PlayerHealthRemaining;
        public readonly int PlayerMaxHealth;
        public readonly int EnemyHealthRemaining;
        public readonly int EnemyMaxHealth;
        public readonly string OutcomeReason;

        public PureMatchResult(bool isVictory, int ticksTaken, int playerHealthRemaining, int playerMaxHealth,
            int enemyHealthRemaining, int enemyMaxHealth, string outcomeReason)
        {
            IsVictory = isVictory;
            TicksTaken = ticksTaken;
            PlayerHealthRemaining = playerHealthRemaining;
            PlayerMaxHealth = playerMaxHealth;
            EnemyHealthRemaining = enemyHealthRemaining;
            EnemyMaxHealth = enemyMaxHealth;
            OutcomeReason = outcomeReason ?? string.Empty;
        }
    }

    /// <summary>Mirrors CC10Contracts.cs's BattleOutcome exactly (27c7070f/3c4e5816): Victory, Loss.</summary>
    public enum PureBattleOutcome
    {
        Victory,
        Loss,
    }

    /// <summary>Mirrors CC10Contracts.cs's BattleAttestation wire shape exactly - the object BE's MissionResultRequest/
    /// CargoRequest.Attestation actually carries: no envelope hash, EncounterSeed is an opaque string.</summary>
    public sealed class PureBattleAttestationDto
    {
        public string MissionId;
        public string EncounterId;
        public string BattleAttemptId;
        public string EncounterSeed;
        public string DeckSnapshotHash;
        public string RulesetVersion;
        public string MatchResultHash;
        public string ReplayTranscriptHash;
        public PureBattleOutcome Outcome;
    }

    /// <summary>Mirrors CC10Infrastructure.cs's AttestationVerdict exactly, name for name (27c7070f).</summary>
    public enum PureAttestationVerdict
    {
        Valid,
        Invalid,
        Unverified,
    }

    /// <summary>SHA-256 hex hashing, identical algorithm/format to MyriadOfDragons.Battle.BattleAttestationHasher (this
    /// assembly cannot reference that class, so the algorithm is duplicated here; cross-equality is proven by the
    /// engine-side cross-compat test, not merely asserted in a comment).</summary>
    public static class AttestationHashing
    {
        public static string Sha256Hex(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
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

        public static string DeckSnapshotHash(IEnumerable<string> orderedCardIds) =>
            Sha256Hex("deck\n" + string.Join(",", orderedCardIds ?? Array.Empty<string>()));

        public static string MatchResultHash(PureMatchResult r) =>
            Sha256Hex(string.Format(CultureInfo.InvariantCulture, "result\n{0}|{1}|{2}|{3}|{4}|{5}|{6}",
                r.IsVictory ? 1 : 0, r.TicksTaken, r.PlayerHealthRemaining, r.PlayerMaxHealth,
                r.EnemyHealthRemaining, r.EnemyMaxHealth, r.OutcomeReason ?? string.Empty));
    }
}
