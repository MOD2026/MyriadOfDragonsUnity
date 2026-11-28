using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MyriadOfDragons.Battle
{
    public enum BattleReplayActionKind
    {
        /// <summary>The player deploys a hand card to a lane during Formation.</summary>
        PlayerPlayCard = 0,
        /// <summary>The enemy deploys a hand card to a lane during Formation (recorded, so replay never depends on AI code).</summary>
        EnemyPlayCard = 1,
        /// <summary>The player casts a Spellbook entry (explicit lane).</summary>
        CastSpell = 2,
        /// <summary>The player deploys a reinforcement (explicit lane; the resolved lane is recorded).</summary>
        Reinforce = 3,
        /// <summary>One AdvanceCombatTick().</summary>
        AdvanceTick = 4,
    }

    /// <summary>One recorded player/enemy decision or clock step (BATTLE-SEED-REPLAY-SPECIFICATION-0.7.1 section 4).</summary>
    public readonly struct BattleReplayAction
    {
        public readonly BattleReplayActionKind Kind;
        public readonly int Tick;
        public readonly string CardId;
        public readonly Lane Lane;
        public readonly int SpellIndex;

        public BattleReplayAction(BattleReplayActionKind kind, int tick, string cardId, Lane lane, int spellIndex)
        {
            Kind = kind;
            Tick = tick;
            CardId = cardId ?? string.Empty;
            Lane = lane;
            SpellIndex = spellIndex;
        }

        internal string Canonical() =>
            string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}", (int)Kind, Tick, CardId, (int)Lane, SpellIndex);
    }

    /// <summary>
    /// The complete, ordered, input-log record of one match: the configuration that seeds it, both opening hands, and every
    /// decision/tick in order. Replaying it through a fresh BattleController (BattleReplayRunner) re-derives the
    /// MatchResult; the transcript itself carries no derived outcome and no RNG draws. Pure data - no Unity types.
    /// </summary>
    public sealed class BattleReplayTranscript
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
        /// <summary>
        /// CR-106 (D328): the Evolution step of each PLAYER deck card, parallel to <see cref="PlayerDeckIds"/> (empty = every step 0). The recorded deck is the FIELDED deck, so the replay applies
        /// <c>EvolutionStatBonus</c> to the same cards; the enemy deck never has steps. The canonical text and the wire blob carry it ONLY when some step is non-zero, so every transcript without
        /// evolution keeps its exact bytes and hash.
        /// </summary>
        public List<int> PlayerEvolutionSteps = new List<int>();
        /// <summary>CR-1711: card levels and skill levels of the PLAYER deck cards (parallel to the deck) and the enemy's skill level, recorded ONLY when the card_skills flag is on, so a flag-off transcript keeps its exact bytes and hash.</summary>
        public List<int> PlayerCardLevels = new List<int>();
        public List<int> PlayerSkillLevels = new List<int>();
        public int EnemySkillLevel;
        /// <summary>CR-1988 (r6): the stage id of the enemy trickle schedule the match was played with (empty = none = byte-identical to a transcript without the field). Canonical line "trickle=", wire optional field "T:". Replay installs the schedule of that id (and keeps the tutorial Firestorm rule of stages 1-1..1-3).</summary>
        public string TrickleStageId = string.Empty;
        public bool HasSkillLevels => PlayerSkillLevels.Count > 0 || PlayerCardLevels.Count > 0 || EnemySkillLevel > 0;
        public readonly List<BattleReplayAction> Actions = new List<BattleReplayAction>();

        public bool HasEvolution
        {
            get { foreach (int s in PlayerEvolutionSteps) if (s != 0) return true; return false; }
        }

        /// <summary>Stable text form used for hashing: fixed field order, invariant culture, one field per line.</summary>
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
            foreach (BattleReplayAction a in Actions) sb.Append(a.Canonical()).Append('\n');
            return sb.ToString();
        }

        public string Hash() => BattleAttestationHasher.Sha256Hex(Canonical());
    }
}
