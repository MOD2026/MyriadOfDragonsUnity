using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MyriadOfDragons.Battle.AttestationCore
{
    /// <summary>Byte-identical wire format to MyriadOfDragons.Battle.BattleReplayTranscriptSerializer (same delimiters,
    /// same field order) so a blob either side produces is readable by the other - proven by the engine-side
    /// cross-compat test. Never throws on bad input; returns null so a caller fails closed.</summary>
    public static class PureReplayTranscriptSerializer
    {
        private const char FieldSep = '\u0001';
        private const char ListSep = '\u0002';
        private const char ActionSep = '\u0003';
        private const int FieldCount = 14;

        public static string ToJson(PureReplayTranscript t)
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
            f[13] = string.Join(ListSep.ToString(), t.EnemyOpeningHandIds) + FieldSep +
                    string.Join(ActionSep.ToString(), t.Actions.Select(a => a.Canonical()));
            string blob = string.Join(FieldSep.ToString(), f);
            if (t.HasEvolution) blob += FieldSep + string.Join(ListSep.ToString(), t.PlayerEvolutionSteps.Select(s => s.ToString(CultureInfo.InvariantCulture)));   // CR-106 optional 15th field
            if (t.HasSkillLevels)      // CR-1711: optional prefixed fields (L: card levels, K: skill levels, E: enemy skill level), written only with the card_skills flag on
                blob += FieldSep + "L:" + string.Join(ListSep.ToString(), t.PlayerCardLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))
                      + FieldSep + "K:" + string.Join(ListSep.ToString(), t.PlayerSkillLevels.Select(v => v.ToString(CultureInfo.InvariantCulture)))
                      + FieldSep + "E:" + t.EnemySkillLevel.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(t.TrickleStageId)) blob += FieldSep + "T:" + t.TrickleStageId;      // CR-1988 (r6): optional, written only when an enemy trickle schedule was in force
            return blob;
        }

        public static PureReplayTranscript FromJson(string blob)
        {
            if (string.IsNullOrEmpty(blob)) return null;
            try
            {
                string[] f = blob.Split(new[] { FieldSep }, FieldCount, StringSplitOptions.None);
                if (f.Length != FieldCount) return null;
                string[] rest = f[FieldCount - 1].Split(FieldSep);
                if (rest.Length < 2 || rest.Length > 7) return null;
                string enemyHandField = rest[0];
                string actionsField = rest[1];

                var t = new PureReplayTranscript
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
                        t.Actions.Add(new PureReplayAction(
                            (PureReplayActionKind)int.Parse(af[0], CultureInfo.InvariantCulture),
                            int.Parse(af[1], CultureInfo.InvariantCulture),
                            af[2],
                            (PureLane)int.Parse(af[3], CultureInfo.InvariantCulture),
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
