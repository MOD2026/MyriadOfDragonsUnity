using System.Collections.Generic;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// P2411 (BS P2399-P2409): Battle V2 spells are cooldown-only. THE one table of cooldowns (in CLASHES) keyed by spell id: VS tunes it here and nowhere else. It is read only while the V2 profile is in force
    /// (<see cref="BattleRules.V2"/>); the classic rules keep each spell's own CooldownTicks and its Energy cost. The mastery reduction is defined and tested but INACTIVE in the beta window
    /// (<see cref="MasteryEnabled"/> false): level 70 takes 1 clash off a base cooldown of 17 or more, level 85 a further 1 off 10 or more, level 100 a further 1 off 7 or more, never below
    /// <see cref="MinimumClashes"/>.
    /// </summary>
    public static class SpellCooldowns
    {
        public const int MinimumClashes = 7;
        public const bool MasteryEnabled = false;
        public static readonly int[] MasteryLevels = { 70, 85, 100 };
        public static readonly int[] MasteryMinimumBaseCooldown = { 17, 10, 7 };

        private static readonly Dictionary<string, int> ClashesById = new Dictionary<string, int>
        {
            { "firestorm", 10 }, { "mend", 10 }, { "war_cry", 14 }, { "cinder_lash", 7 }, { "ember_wave", 10 }, { "fault_line", 17 }, { "vital_spark", 7 }, { "renewal", 17 },
            { "rallying_gale", 10 }, { "banner_of_ashes", 17 }, { "tempest_brand", 14 }, { "magma_rend", 20 }, { "grave_mend", 22 }, { "aegis_return", 17 }, { "ember_guard", 10 },
            { "earthward", 17 }, { "stonewall", 20 }, { "veil_of_zeus", 20 }, { "cleansing_root", 7 }, { "gale_break", 10 }, { "infernal_mark", 10 }, { "thunder_decree", 22 },
            { "ashfall", 20 }, { "stormchain", 17 }, { "scorched_sky", 24 }, { "leyline_draw", 14 }, { "oracle_sight", 14 }, { "windstep", 10 }, { "seismic_swap", 17 },
            { "volcanic_prison", 20 }, { "titan_seal", 24 },
            // Avatar strikes
            { "sun_lance", 24 }, { "blood_price", 28 }, { "divine_bolt", 32 }, { "stone_judgment", 36 }, { "celestial_verdict", 40 },
        };

        public static IReadOnlyDictionary<string, int> Table => ClashesById;

        /// <summary>The base cooldown in clashes for a spell id (false for an id the table does not list).</summary>
        public static bool TryGet(string spellId, out int clashes)
        {
            clashes = 0;
            return !string.IsNullOrEmpty(spellId) && ClashesById.TryGetValue(spellId, out clashes);
        }

        /// <summary>The cooldown a cast puts the spell on, in clashes: the table value (the spell's own CooldownTicks for an id the table does not list), less the mastery reduction when it is enabled.</summary>
        public static int ClashesFor(AvatarSpell spell, int masteryLevel = 0)
        {
            if (spell == null) return 0;
            int baseClashes = TryGet(spell.Id, out int tabled) ? tabled : spell.CooldownTicks;
            return MasteryEnabled ? WithMastery(baseClashes, masteryLevel) : baseClashes;
        }

        /// <summary>Pure: the mastery reduction at a level (70 / 85 / 100 each take one clash off, when the BASE cooldown is at least 17 / 10 / 7), never below <see cref="MinimumClashes"/>. Independent of <see cref="MasteryEnabled"/>.</summary>
        public static int WithMastery(int baseClashes, int masteryLevel)
        {
            int reduced = baseClashes;
            for (int step = 0; step < MasteryLevels.Length; step++)
                if (masteryLevel >= MasteryLevels[step] && baseClashes >= MasteryMinimumBaseCooldown[step]) reduced--;
            return reduced < MinimumClashes ? (baseClashes < MinimumClashes ? baseClashes : MinimumClashes) : reduced;
        }
    }
}
