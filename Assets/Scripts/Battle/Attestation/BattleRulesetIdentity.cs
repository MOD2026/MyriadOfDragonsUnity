using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>How a build's ruleset compares with the ruleset a server (or a worker) expects.</summary>
    public enum RulesetCompatibility
    {
        /// <summary>Exactly equal - the only state in which a transcript may be replayed or an attested mission accepted.</summary>
        Match,
        /// <summary>Same family, the OTHER side has a higher revision: this build is behind and must update.</summary>
        ThisBuildIsBehind,
        /// <summary>Same family, the OTHER side has a lower revision: the other side is behind.</summary>
        ThisBuildIsAhead,
        /// <summary>Different family (a spec/transcript-format lineage change): never compatible.</summary>
        FamilyMismatch,
        /// <summary>Not a "family/rN" ruleset string.</summary>
        Malformed,
    }

    /// <summary>
    /// The ONE ruleset identifier attestations bind to, and its owner-defined bump policy (docs/BATTLE_RULESET_OWNERSHIP_2026-09-28.md).
    ///
    /// Current = Family + "/r" + Revision. Family names the transcript/replay specification lineage (a format change is a
    /// new family). Revision is the integer that MUST be incremented whenever anything that can change a replayed
    /// MatchResult changes: card combat data, the spell table, or combat code. BattleRulesetGuardTests fails the build if
    /// any of those three fingerprints differs from the committed lock while Revision is unchanged, so a combat-affecting
    /// change cannot ship without a bump.
    ///
    /// BE's real value is server-configured (ctx.Rows.RulesetVersion) and compared by exact string equality
    /// (CC10FrontierService.CheckAttestationAsync); BE's row must be updated in the same release as any bump here.
    /// </summary>
    public static class BattleAttestationRuleset
    {
        public const string Family = "MOS-1.1/battle-replay-0.7.1";
        public const int Revision = 11;     // r11 (VS, P2678): tutorial board 1-1 in beta_stage_data.json (enemy card Health 25 to 40, expected clashes 5-7 to 9-12). r10 (VS, P2630, P2639): the per-stage rule of stage 2-2 in battle_v2_chapters.json (enemy damage 0.6) and the optional per-stage spongeCapMultiple of the beta stage rows (BetaStageData, BattleV2Config; 1-1, 1-2, 1-3 = 2). r9 (CR, P2410, BS P2406-P2409): Battle V2 phase C1: the 40-clash profile (overtime from 26, late from 34, siege from 26 with a ramp), reinforcement windows 4/12/20/28/36, the unit HP / damage ruleset scalars; also the Avatar training-level rules (P2389: AI tier and stat formulas read min(level, 60)) and the engine-default spell book (P2385). r8 history:     // r8 (CR-1988, P2178): the combat changes since the r7 lock: Strategist two windows (clashes 4 and 8), enemy skill level by stage (0 = locked), the live trickle hook, the lost-run adaptive cap (1.5 x tier HP), the v10 stage targets and the 3/7 arrival clocks of stages 1-7 and 1-10 (enemy_trickle.json); BE RulesetVersion row and its fixtures must move to r8 with it, CU regenerates the lock. r7 (CR-1988, P2108): the combat code changed after the r6 lock was regenerated (CU fdab31a17): skills V2 (CardSkillsV2, SkillsV2Effects, the Hex/Mend/Shield/Ash/Strategist/Perfect rules, card_skills.json skillsV2), the boss second waves and the 1-8 trickle override (enemy_trickle.json), the lost-run rule with its cap, the probe no-damage rule and the v10 stage targets (AdaptiveEnemyHp.cs, stage_target_ticks.json), the tutorial route data; BE RulesetVersion row and its fixtures must move to r7 with it, CU regenerates the lock. r6 (CR-1988): card Health x M = 2.5 through one choke point (HealthMultiplier, battle_tuning.json), spell damage/heal/shield x M (tutorial enemy Firestorm of 1-1..1-3 keeps 4), the enemy trickle (+2 before clash 4, +2 before clash 8, boss second wave; EnemyTrickle.cs, enemy_trickle.json), the beta stage and tutorial data (BetaStageData.cs, beta_stage_data.json) and the replay transcript field TrickleStageId (canonical trickle=, wire T:); BE RulesetVersion row must move in the same release, CU regenerates the lock. r5 (CR-1880): AdaptiveEnemyHp.cs joined CombatCodePaths (CR-1830) after the r4 lock was made, so combat content changed under an unchanged revision; the lethality batch will be r6. r4 (CR-1769): the combat changes since the r3 lock: adaptive-length profile constants (BattleRules), empty-board ramp and stored shuffle seed, card skills (CardSkillCatalog, card_skills.json, generic triggers, class draw hooks) and the replay transcript levels, all behind release flags that default off; BE's RulesetVersion row must move in the same release. r3 (CR-527): EvolutionStatBonus.cs joins the fingerprint (it was combat code since CR-102 but unlisted), and the combat changes since the r2 lock (campaign AI tier by chapter, per-stage enemy HP scale, FormationSynergy overload) are declared; BE's RulesetVersion row must move in the same release. r2 (CR-106, D328): Evolution step 3 stat bonus (CR-102) + transcript PlayerEvolutionSteps; BE's RulesetVersion row must move in the same release
        public const string Current = Family + "/r11"; // keep in step with Revision (a test asserts it)

        /// <summary>How <paramref name="other"/> (a server-issued or worker-pinned ruleset) relates to this build's ruleset.</summary>
        public static RulesetCompatibility Compare(string other) => Compare(Current, other);

        public static RulesetCompatibility Compare(string self, string other)
        {
            if (!TryParse(self, out string selfFamily, out int selfRev) || !TryParse(other, out string otherFamily, out int otherRev))
                return RulesetCompatibility.Malformed;
            if (!string.Equals(selfFamily, otherFamily, StringComparison.Ordinal)) return RulesetCompatibility.FamilyMismatch;
            if (selfRev == otherRev) return string.Equals(self, other, StringComparison.Ordinal) ? RulesetCompatibility.Match : RulesetCompatibility.Malformed;
            return otherRev > selfRev ? RulesetCompatibility.ThisBuildIsBehind : RulesetCompatibility.ThisBuildIsAhead;
        }

        /// <summary>Parses "family/rN" (N a positive canonical integer, no padding). Anything else is malformed.</summary>
        public static bool TryParse(string ruleset, out string family, out int revision)
        {
            family = null;
            revision = 0;
            if (string.IsNullOrEmpty(ruleset)) return false;
            int cut = ruleset.LastIndexOf("/r", StringComparison.Ordinal);
            if (cut <= 0) return false;
            string digits = ruleset.Substring(cut + 2);
            if (digits.Length == 0 || digits[0] == '0' || !digits.All(char.IsDigit)) return false;
            if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out revision) || revision < 1) return false;
            family = ruleset.Substring(0, cut);
            return family.Length > 0;
        }
    }

    /// <summary>The three fingerprints that together describe combat behaviour, plus the ruleset they were taken under.</summary>
    [Serializable]
    public sealed class BattleRulesetIdentity
    {
        public string ruleset;
        public string cardContent;
        public string spellTable;
        public string combatCode;

        /// <summary>One hash over all four fields - what a worker publishes and a client compares in a single value.</summary>
        public string Composite() => BattleRulesetFingerprints.Sha256Hex(
            "ruleset-identity\n" + ruleset + "\n" + cardContent + "\n" + spellTable + "\n" + combatCode);

        public static BattleRulesetIdentity Compute(string ruleset, IEnumerable<Card> cards, IEnumerable<AvatarSpell> spells,
            IEnumerable<KeyValuePair<string, string>> combatSources) => new BattleRulesetIdentity
        {
            ruleset = ruleset,
            cardContent = BattleRulesetFingerprints.CardContent(cards),
            spellTable = BattleRulesetFingerprints.SpellTable(spells),
            combatCode = BattleRulesetFingerprints.CombatCode(combatSources),
        };

        /// <summary>Named reasons this identity differs from <paramref name="expected"/>; empty means identical.</summary>
        public List<string> Diff(BattleRulesetIdentity expected)
        {
            var problems = new List<string>();
            if (expected == null) { problems.Add("NO_EXPECTED_IDENTITY"); return problems; }
            if (!string.Equals(ruleset, expected.ruleset, StringComparison.Ordinal)) problems.Add("RULESET_MISMATCH");
            if (!string.Equals(cardContent, expected.cardContent, StringComparison.Ordinal)) problems.Add("CARD_CONTENT_MISMATCH");
            if (!string.Equals(spellTable, expected.spellTable, StringComparison.Ordinal)) problems.Add("SPELL_TABLE_MISMATCH");
            if (!string.Equals(combatCode, expected.combatCode, StringComparison.Ordinal)) problems.Add("COMBAT_CODE_MISMATCH");
            return problems;
        }
    }

    /// <summary>Fingerprint functions. Pure: no Unity object access, so they run in the client, the replay worker and tests alike.</summary>
    public static class BattleRulesetFingerprints
    {
        /// <summary>Where the committed lock lives (a Resources TextAsset, so a player can read the card/spell/composite it was locked at).</summary>
        public const string LockResourcePath = "Data/BattleRuleset/battle_ruleset_lock";
        public const string LockRelativeFilePath = "Assets/Resources/Data/BattleRuleset/battle_ruleset_lock.json";

        /// <summary>Combat code, project-relative. Every file that can change a replayed MatchResult: the resolver and controller, lane and
        /// unit state, card stat/skill rules, the spell catalog and its effects, the AI that drives mirrored enemy spells, and the replay
        /// runner/transcript that define what a recorded match means. Presentation (art, motion, HUD, VFX) is deliberately absent.</summary>
        public static readonly string[] CombatCodePaths =
        {
            "Assets/Scripts/Battle/BattleController.cs",
            "Assets/Scripts/Battle/LaneBattleResolver.cs",
            "Assets/Scripts/Battle/LaneState.cs",
            "Assets/Scripts/Battle/PlayerBattleState.cs",
            "Assets/Scripts/Battle/BattleCardInstance.cs",
            "Assets/Scripts/Battle/BattleV2Config.cs",      // P2496: the frozen Battle V2 chapter configuration (the reader and the apply step)
            "Assets/Resources/Config/battle_v2_chapters.json",      // P2496: the frozen Battle V2 numbers per chapter and band
            "Assets/Scripts/Battle/CardTriggerAbility.cs",
            "Assets/Scripts/Battle/AvatarSpell.cs",
            "Assets/Scripts/Battle/SpellCooldowns.cs",      // P2411 (r9): the Battle V2 cooldown table (in clashes) decides a replayed match
            "Assets/Scripts/Battle/RepositionRules.cs",
            "Assets/Scripts/Battle/SpellAffordability.cs",
            "Assets/Scripts/Cards/Card.cs",
            "Assets/Scripts/Cards/CardSkills.cs",
            "Assets/Scripts/Battle/SkillsV2Effects.cs",      // CR-1988 (P1991 S6, S7): Strategist Resource and Perfect Energy
            "Assets/Scripts/Cards/CardSkillsV2.cs",      // CR-1988 (P1991): the skills V2 budget (activations per battle) decides a replayed match
            "Assets/Scripts/Cards/CardSkillCatalog.cs",      // CR-1700
            "Assets/Resources/Config/card_skills.json",      // CR-1711: the skill data decides combat with the card_skills flag on
            "Assets/Scripts/Battle/AutoFormation.cs",      // CR-1911: the shared AUTO formation (FR-767, FR-984) chooses the placements the adaptive dry run replays
            "Assets/Scripts/Battle/AdaptiveEnemyHp.cs",      // CR-1830: the adaptive enemy HP step sets the enemy Avatar HP a match starts with (the live match and its dry run share the rules)
            "Assets/Scripts/Battle/BattleRules.cs",      // CR-1711: the length profiles (cap, overtime, siege starts) decide a replayed match
            "Assets/Scripts/Cards/EvolutionStatBonus.cs",
            "Assets/Scripts/Battle/EnemyTrickle.cs",      // CR-1988 (r6): the enemy reinforcement schedule decides a replayed match
            "Assets/Resources/Config/enemy_trickle.json",      // CR-1988 (r6): the authored arrivals (added with step 5)
            "Assets/Scripts/Battle/BetaStageData.cs",      // CR-1988 (r6): the beta stage and tutorial data reader
            "Assets/Resources/Config/beta_stage_data.json",      // CR-1988 (r6): stage targets and the tutorial encounters (enemy Avatar HP, seed) decide a replayed match
            "Assets/Scripts/Cards/HealthMultiplier.cs",      // CR-1988 (r6): the one choke point of the card Health multiplier
            "Assets/Resources/Config/battle_tuning.json",      // CR-1988 (r6): healthMultiplier (a ruleset constant, not a flag)
            "Assets/Scripts/AI/AIEnemySpellbookResolver.cs",
            "Assets/Scripts/AI/AIOpponentScaling.cs",
            "Assets/Scripts/AI/AIRepositionSelector.cs",
            "Assets/Scripts/AI/AISpellCaster.cs",
            "Assets/Scripts/AI/SimpleAIOpponent.cs",
            "Assets/Scripts/Battle/Attestation/BattleReplayRunner.cs",
            "Assets/Scripts/Battle/Attestation/BattleReplayTranscript.cs",
            "Assets/Scripts/Battle/Attestation/BattleReplayTranscriptSerializer.cs",
            "Assets/Scripts/Battle/Attestation/BattleTranscriptRecorder.cs",
        };

        /// <summary>Combat-relevant card content: id, element, class, rarity, cost, attack, health, ordered by id. Names and art are ignored.</summary>
        public static string CardContent(IEnumerable<Card> cards)
        {
            var sb = new StringBuilder("content\n");
            foreach (Card c in (cards ?? Enumerable.Empty<Card>()).OrderBy(x => x.Id, StringComparer.Ordinal))
                sb.Append(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}|{6}\n",
                    c.Id, (int)c.Element, (int)c.Class, c.Rarity, c.ResourceCost, c.Attack, c.Health));
            return Sha256Hex(sb.ToString());
        }

        /// <summary>The spell table's behaviour: id, energy cost, cooldown, effect, magnitudes and school, ordered by id. Name and description are ignored.</summary>
        public static string SpellTable(IEnumerable<AvatarSpell> spells)
        {
            var sb = new StringBuilder("spells\n");
            foreach (AvatarSpell s in (spells ?? Enumerable.Empty<AvatarSpell>()).OrderBy(x => x.Id, StringComparer.Ordinal))
                sb.Append(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4}|{5}|{6}\n",
                    s.Id, s.EnergyCost, s.CooldownTicks, (int)s.Effect, s.Magnitude, s.SecondaryMagnitude, (int)s.School));
            return Sha256Hex(sb.ToString());
        }

        /// <summary>Hash of the normalised combat source (see <see cref="NormalizeSource"/>): path-ordered, so file order never matters.</summary>
        public static string CombatCode(IEnumerable<KeyValuePair<string, string>> pathAndText)
        {
            var sb = new StringBuilder("code\n");
            foreach (KeyValuePair<string, string> f in (pathAndText ?? Enumerable.Empty<KeyValuePair<string, string>>())
                         .OrderBy(x => x.Key, StringComparer.Ordinal))
                sb.Append(f.Key).Append('\n').Append(NormalizeSource(f.Value)).Append('\n');
            return Sha256Hex(sb.ToString());
        }

        /// <summary>Reads <see cref="CombatCodePaths"/> under a project root. Throws FileNotFoundException naming a missing file: a renamed
        /// or deleted combat file must be noticed, never silently dropped from the fingerprint.</summary>
        public static List<KeyValuePair<string, string>> ReadCombatSources(string projectRoot)
        {
            var result = new List<KeyValuePair<string, string>>();
            foreach (string rel in CombatCodePaths)
            {
                string full = Path.Combine(projectRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full)) throw new FileNotFoundException("Combat code file listed in BattleRulesetFingerprints.CombatCodePaths is missing: " + rel, full);
                result.Add(new KeyValuePair<string, string>(rel, File.ReadAllText(full)));
            }
            return result;
        }

        /// <summary>
        /// Strips what cannot change behaviour so an edit to a comment, a blank line or indentation never demands a bump:
        /// // and block comments, a UTF-8 BOM, CRLF vs LF, and runs of whitespace. String and character literals are kept
        /// exactly (a "//" inside a string is not a comment). Any other change - a number, an operator, an identifier - changes the result.
        /// </summary>
        public static string NormalizeSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return string.Empty;
            if (source[0] == '﻿') source = source.Substring(1);
            var sb = new StringBuilder(source.Length);
            bool pendingSpace = false;
            int i = 0;
            while (i < source.Length)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';
                if (c == '/' && next == '/') { while (i < source.Length && source[i] != '\n') i++; pendingSpace = true; continue; }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++;
                    i = Math.Min(source.Length, i + 2);
                    pendingSpace = true;
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    bool verbatim = c == '"' && i > 0 && source[i - 1] == '@';
                    if (pendingSpace && sb.Length > 0) sb.Append(' ');
                    pendingSpace = false;
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < source.Length)
                    {
                        char d = source[i];
                        if (d == '\r') { i++; continue; }
                        sb.Append(d);
                        i++;
                        if (!verbatim && d == '\\' && i < source.Length) { sb.Append(source[i]); i++; continue; }
                        if (d == quote)
                        {
                            if (verbatim && i < source.Length && source[i] == quote) { sb.Append(source[i]); i++; continue; }
                            break;
                        }
                    }
                    continue;
                }
                if (char.IsWhiteSpace(c)) { pendingSpace = true; i++; continue; }
                if (pendingSpace && sb.Length > 0) sb.Append(' ');
                pendingSpace = false;
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        public static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
