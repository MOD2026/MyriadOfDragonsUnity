using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// Coordination result with BE (commit 3c4e5816): BE's BattleAttestation/MissionResultRequest DTOs carry only
    /// ReplayTranscriptHash, never the transcript itself, and IBattleAttestationVerifier.VerifyAsync's signature
    /// (IExecutionContext, IGameApiClient, ...) matches every other CC10Frontier store (CloudSaveBazaarStore etc) that
    /// fetches its payload by key through apiClient rather than receiving it inline. So: BE FETCHES the transcript BY
    /// REFERENCE - the client uploads it (Cloud Save custom data, keyed by ReplayTranscriptHash - the hash already IS
    /// the natural, tamper-evident reference key) and the request only ever names that hash. This class is the
    /// Battle-owned serialization both sides must agree on; where the blob is actually stored (Cloud Save key
    /// namespace, TTL, auth) is BE/Platform's, not implemented here.
    /// </summary>
    public static class BattleReplayTranscriptSerializer
    {
        private const char FieldSep = '\u0001';
        private const char ListSep = '\u0002';
        private const char ActionSep = '\u0003';
        private const int FieldCount = 14;

        /// <summary>A compact, deterministic, hand-rolled encoding (no JSON dependency needed for this library) whose
        /// bytes are exactly what BattleReplayTranscript.Canonical() hashes - so ToJson/FromJson round-trips the hash.
        /// "Json" in the name only signals "the wire blob format"; BE may wrap this string in real JSON transport.</summary>
        public static string ToJson(BattleReplayTranscript t)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var f = new string[FieldCount];
            f[0] = t.RngSeed.ToString(CultureInfo.InvariantCulture);
            f[1] = t.PlayerResourceCap.ToString(CultureInfo.InvariantCulture);
            f[2] = t.PlayerTurn1Resource.ToString(CultureInfo.InvariantCulture);
            f[3] = t.PlayerStartingAvatarHealth.ToString(CultureInfo.InvariantCulture);
            f[4] = t.EnemyResourceCap.ToString(CultureInfo.InvariantCulture);
            f[5] = t.EnemyTurn1Resource.ToString(CultureInfo.InvariantCulture);
            f[6] = t.EnemyStartingAvatarHealth.ToString(CultureInfo.InvariantCulture);
            f[7] = t.AvatarLevel.ToString(CultureInfo.InvariantCulture);
            f[8] = t.MirroredEnemySpells ? "1" : "0";
            f[9] = string.Join(ListSep.ToString(), t.EquippedSpellIds);
            f[10] = string.Join(ListSep.ToString(), t.PlayerDeckIds);
            f[11] = string.Join(ListSep.ToString(), t.EnemyDeckIds);
            f[12] = string.Join(ListSep.ToString(), t.PlayerOpeningHandIds);
            // Field 13 packs BOTH the enemy opening hand and the action log, sub-delimited by FieldSep-free ActionSep,
            // so the overall field count (and every earlier index) stays fixed regardless of action count.
            f[13] = string.Join(ListSep.ToString(), t.EnemyOpeningHandIds) + FieldSep +
                    string.Join(ActionSep.ToString(), t.Actions.Select(a => a.Canonical()));
            string blob = string.Join(FieldSep.ToString(), f);
            // CR-106: an OPTIONAL 15th field, written only when some step is non-zero, so a blob without evolution is byte-identical to before.
            if (t.HasEvolution) blob += FieldSep + string.Join(ListSep.ToString(), t.PlayerEvolutionSteps.Select(s => s.ToString(CultureInfo.InvariantCulture)));
            if (t.HasSkillLevels)      // CR-1711: optional prefixed fields (L: card levels, K: skill levels, E: enemy skill level), written only with the card_skills flag on
                blob += FieldSep + "L:" + string.Join(ListSep.ToString(), t.PlayerCardLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))
                      + FieldSep + "K:" + string.Join(ListSep.ToString(), t.PlayerSkillLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))
                      + FieldSep + "E:" + t.EnemySkillLevel.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(t.TrickleStageId)) blob += FieldSep + "T:" + t.TrickleStageId;      // CR-1988 (r6): optional, written only when an enemy trickle schedule was in force
            return blob;
        }

        /// <summary>Returns null on any malformed input rather than throwing - a resolver feeding a corrupt/foreign
        /// blob must fail closed (Unavailable), never crash the verifier.</summary>
        public static BattleReplayTranscript FromJson(string blob)
        {
            if (string.IsNullOrEmpty(blob)) return null;
            try
            {
                // Split with a limit so field 13's own embedded FieldSep (enemy hand | actions) survives intact.
                string[] f = blob.Split(new[] { FieldSep }, FieldCount, StringSplitOptions.None);
                if (f.Length != FieldCount) return null;
                // The last field holds "enemy hand FieldSep actions" and, when evolution is present, "FieldSep steps" (CR-106).
                string[] rest = f[FieldCount - 1].Split(FieldSep);
                if (rest.Length < 2 || rest.Length > 7) return null;
                string enemyHandField = rest[0];
                string actionsField = rest[1];

                var t = new BattleReplayTranscript
                {
                    RngSeed = int.Parse(f[0], CultureInfo.InvariantCulture),
                    PlayerResourceCap = int.Parse(f[1], CultureInfo.InvariantCulture),
                    PlayerTurn1Resource = int.Parse(f[2], CultureInfo.InvariantCulture),
                    PlayerStartingAvatarHealth = int.Parse(f[3], CultureInfo.InvariantCulture),
                    EnemyResourceCap = int.Parse(f[4], CultureInfo.InvariantCulture),
                    EnemyTurn1Resource = int.Parse(f[5], CultureInfo.InvariantCulture),
                    EnemyStartingAvatarHealth = int.Parse(f[6], CultureInfo.InvariantCulture),
                    AvatarLevel = int.Parse(f[7], CultureInfo.InvariantCulture),
                    MirroredEnemySpells = f[8] == "1",
                    EquippedSpellIds = SplitList(f[9]),
                    PlayerDeckIds = SplitList(f[10]),
                    EnemyDeckIds = SplitList(f[11]),
                    PlayerOpeningHandIds = SplitList(f[12]),
                    EnemyOpeningHandIds = SplitList(enemyHandField),
                };
                for (int ri = 2; ri < rest.Length; ri++)
                {
                    string item = rest[ri];
                    if (item.StartsWith("L:", StringComparison.Ordinal)) { foreach (string v in SplitList(item.Substring(2))) t.PlayerCardLevels.Add(int.Parse(v, CultureInfo.InvariantCulture)); }      // CR-1711
                    else if (item.StartsWith("K:", StringComparison.Ordinal)) { foreach (string v in SplitList(item.Substring(2))) t.PlayerSkillLevels.Add(int.Parse(v, CultureInfo.InvariantCulture)); }
                    else if (item.StartsWith("E:", StringComparison.Ordinal)) t.EnemySkillLevel = int.Parse(item.Substring(2), CultureInfo.InvariantCulture);
                    else if (item.StartsWith("T:", StringComparison.Ordinal)) t.TrickleStageId = item.Substring(2);      // CR-1988 (r6)
                    else
                    {
                        if (t.PlayerEvolutionSteps.Count > 0) return null;
                        foreach (string s in item.Split(ListSep)) t.PlayerEvolutionSteps.Add(int.Parse(s, CultureInfo.InvariantCulture));
                        if (t.PlayerEvolutionSteps.Count != t.PlayerDeckIds.Count) return null;
                    }
                }
                if (t.PlayerCardLevels.Count != t.PlayerSkillLevels.Count || (t.PlayerSkillLevels.Count > 0 && t.PlayerSkillLevels.Count != t.PlayerDeckIds.Count)) return null;
                if (actionsField.Length > 0)
                {
                    foreach (string actionText in actionsField.Split(ActionSep))
                    {
                        string[] af = actionText.Split('|');
                        if (af.Length != 5) return null;
                        t.Actions.Add(new BattleReplayAction(
                            (BattleReplayActionKind)int.Parse(af[0], CultureInfo.InvariantCulture),
                            int.Parse(af[1], CultureInfo.InvariantCulture),
                            af[2],
                            (Lane)int.Parse(af[3], CultureInfo.InvariantCulture),
                            int.Parse(af[4], CultureInfo.InvariantCulture)));
                    }
                }
                return t;
            }
            catch
            {
                return null;
            }
        }

        private static List<string> SplitList(string s) => string.IsNullOrEmpty(s) ? new List<string>() : s.Split(ListSep).ToList();
    }
}
