using System;
using System.Collections.Generic;
using UnityEngine;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// CR-1988 (P1991, skills V2, step S1): the per-battle budget of each skill archetype (BS P1927) as DATA (Config/card_skills.json, block "skillsV2") and the pure rules around it. Behind the card_skills flag; nothing here is multiplied by the Health multiplier.
    /// An archetype has a number of activations per battle and a total per battle for skill level 1 to 5; one activation is total / activations. Rules (CC14): once per clash per archetype, no recursion, the budget resets at battle start (a new <see cref="SkillBudget"/> per unit per battle),
    /// the same for an evolved card, enemy cards use the stage's skill level.
    /// </summary>
    public static class CardSkillsV2
    {
        public const string Hex = "HexSparkDamage", Shield = "ShieldDiscipline", Mend = "BattleMend", Strategist = "StrategistDraw", Perfect = "PerfectBackDraw", Ash = "AshRebirth";
        public static readonly string[] ArchetypeIds = { Hex, Mend, Shield, Ash, Strategist, Perfect };
        public const int Levels = 5;

        /// <summary>
        /// Hex eligibility (BS P2050 pending): the STRICTER reading is in force, a clash where the card's lane has no living enemy unit does NOT spend an activation. One line flips it (true = such a clash spends an activation).
        /// </summary>
        public const bool HexNoOpposingUnitSpendsActivation = false;

        [Serializable] private sealed class Row { public string id, trigger; public int activations; public int[] totals; }
        [Serializable] private sealed class FileData { public Row[] skillsV2; }

        private static Dictionary<string, Row> _rows; private static bool _loaded;

        /// <summary>Pure parse: null, empty or malformed text gives no rows, never throws.</summary>
        private static Dictionary<string, Row> ParseRows(string json)
        {
            var d = new Dictionary<string, Row>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(json)) return d;
            try { FileData f = JsonUtility.FromJson<FileData>(json); if (f != null && f.skillsV2 != null) foreach (Row r in f.skillsV2) if (r != null && !string.IsNullOrEmpty(r.id)) d[r.id] = r; } catch (Exception) { d.Clear(); }
            return d;
        }

        private static Dictionary<string, Row> Rows
        {
            get
            {
                if (_loaded) return _rows;
                TextAsset t = Resources.Load<TextAsset>("Config/card_skills");
                _rows = ParseRows(t == null ? null : t.text); _loaded = true; return _rows;
            }
        }

        public static void SetJsonForTests(string json) { _rows = ParseRows(json); _loaded = true; }
        public static void ResetForTests() { _rows = null; _loaded = false; }

        public static bool Has(string archetype) => !string.IsNullOrEmpty(archetype) && Rows.ContainsKey(archetype);
        public static int ClampLevel(int level) => Math.Max(1, Math.Min(Levels, level));

        /// <summary>Activations per battle (0 for an unknown archetype).</summary>
        public static int Activations(string archetype) => archetype != null && Rows.TryGetValue(archetype, out Row r) ? Math.Max(0, r.activations) : 0;

        /// <summary>The total per battle at a skill level (0 for an unknown archetype).</summary>
        public static int TotalFor(string archetype, int skillLevel) => archetype != null && Rows.TryGetValue(archetype, out Row r) && r.totals != null && r.totals.Length == Levels ? r.totals[ClampLevel(skillLevel) - 1] : 0;

        /// <summary>What one activation does: the total over the activations (the data is validated divisible).</summary>
        public static int PerActivation(string archetype, int skillLevel) { int n = Activations(archetype); return n > 0 ? TotalFor(archetype, skillLevel) / n : 0; }

        /// <summary>The problems of the data (empty = valid): all six archetypes present, five totals each, activations above 0, totals divisible by their activations, totals not falling with the level.</summary>
        public static IReadOnlyList<string> Validate() => ValidateRows(Rows);

        private static IReadOnlyList<string> ValidateRows(Dictionary<string, Row> rows)
        {
            var p = new List<string>();
            foreach (string id in ArchetypeIds)
            {
                if (!rows.TryGetValue(id, out Row r)) { p.Add("missing archetype " + id); continue; }
                if (r.activations < 1) p.Add(id + ": activations " + r.activations);
                if (r.totals == null || r.totals.Length != Levels) { p.Add(id + ": needs " + Levels + " totals"); continue; }
                for (int i = 0; i < Levels; i++)
                {
                    if (r.totals[i] < 0) p.Add(id + ": negative total at level " + (i + 1));
                    if (r.activations > 0 && r.totals[i] % r.activations != 0) p.Add(id + ": total " + r.totals[i] + " at level " + (i + 1) + " is not divisible by " + r.activations + " activations");
                    if (i > 0 && r.totals[i] < r.totals[i - 1]) p.Add(id + ": the total falls from level " + i + " to " + (i + 1));
                }
            }
            return p;
        }

        public static IReadOnlyList<string> ValidateJson(string json) => ValidateRows(ParseRows(json));
    }

    /// <summary>
    /// One unit's skill budget for ONE battle (a new instance per unit per battle = "caps reset at battle start"): how many activations it has used and the last clash it activated in. Pure and tiny: the effect itself lives with each archetype's step.
    /// </summary>
    public sealed class SkillBudget
    {
        public readonly string Archetype; public readonly int Activations;
        public int Used { get; private set; }
        public int LastClash { get; private set; }

        public SkillBudget(string archetype) { Archetype = archetype; Activations = CardSkillsV2.Activations(archetype); }
        public SkillBudget(string archetype, int activations) { Archetype = archetype; Activations = activations; }

        public int Remaining => Math.Max(0, Activations - Used);

        /// <summary>True when an activation is left and this archetype has not already activated in <paramref name="clash"/> (once per clash per archetype).</summary>
        public bool CanActivate(int clash) => Used < Activations && LastClash != clash;

        /// <summary>Spends one activation for <paramref name="clash"/>; false (nothing changes) when it cannot activate.</summary>
        public bool TrySpend(int clash) { if (!CanActivate(clash)) return false; Used++; LastClash = clash; return true; }
    }
}
