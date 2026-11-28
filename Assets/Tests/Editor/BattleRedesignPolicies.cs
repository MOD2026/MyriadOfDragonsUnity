using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The HUMAN-LIKE caster policy (P1423): every tick, cast the best READY spell with a sensible target, one cast per tick. "Best" is a plain score in unit-HP
    /// terms, so it is a transparent approximation of an attentive player, not a solved optimum:
    ///  - damage spells: HP actually removed from the target lane(s) after the defender's resistance (a kill adds the victim's Attack + 1); an EMPTY lane scores the
    ///    spell's magnitude (the damage that reaches the Avatar, in the same unit-HP scale);
    ///  - AvatarStrike: magnitude / Avatar damage multiplier, +100 when it is lethal; refused before the minimum completed clash or past the per-side cap;
    ///  - heals: HP restored on the lane; shields: min(magnitude, the opposing lane's Attack) x 0.5 when that lane is attacking; buffs: magnitude x living units x 0.6;
    ///  - draw, reposition, silence, cleanse, dispel and vulnerability are never chosen (they need target logic this policy does not have), which understates
    ///    loadouts that depend on them.
    /// It is the same policy for both sides, so mirrored comparisons stay symmetric.
    /// </summary>
    public static class BattleRedesignPolicies
    {
        public static bool SelectHumanLike(List<AvatarSpell> book, int energy, int completedClashes, PlayerBattleState self, PlayerBattleState other,
            ScenarioKnobs own, ScenarioKnobs defender, int strikesCast, out int spellIndex, out Lane lane)
        {
            spellIndex = -1;
            lane = Lane.Front;
            double best = 0;
            for (int i = 0; i < book.Count; i++)
            {
                AvatarSpell spell = book[i];
                if (!spell.IsOffCooldown || spell.EnergyCost > energy) continue;
                foreach (Lane target in new[] { Lane.Front, Lane.Middle, Lane.Back })
                {
                    double score = Score(spell, target, completedClashes, self, other, own, defender, strikesCast);
                    if (score > best + 1e-9) { best = score; spellIndex = i; lane = target; }
                }
            }

            return spellIndex >= 0;
        }

        private static double Score(AvatarSpell spell, Lane target, int completedClashes, PlayerBattleState self, PlayerBattleState other,
            ScenarioKnobs knobs, ScenarioKnobs defender, int strikesCast)
        {
            switch (spell.Effect)
            {
                case SpellEffect.AvatarStrike:
                    if (target != Lane.Front) return 0;   // lane is irrelevant; score it once
                    if (completedClashes < knobs.AvatarStrikeMinTick || strikesCast >= knobs.AvatarStrikeCapPerSide) return 0;
                    return spell.Magnitude / (double)LaneBattleResolver.AvatarDamageMultiplier + (spell.Magnitude >= other.AvatarHealth ? 100 : 0);

                case SpellEffect.LaneDamage:
                    return DamageScore(other, target, spell.Magnitude, defender);

                case SpellEffect.CrossLaneDamage:
                {
                    double total = DamageScore(other, target, spell.Magnitude, defender);
                    foreach (Lane adjacent in RepositionRules.AdjacentLanes(target)) total += DamageScore(other, adjacent, spell.SecondaryMagnitude, defender);
                    return total;
                }

                case SpellEffect.AllLaneDamage:
                    return target != Lane.Front ? 0 : other.Lanes.Keys.Sum(l => DamageScore(other, l, spell.Magnitude, defender));

                case SpellEffect.LaneHeal:
                    return self.Lanes[target].Cards.Where(u => u.IsAlive).Sum(u => Math.Min(spell.Magnitude, Math.Max(0, u.MaxHealth - u.CurrentHealth)));

                case SpellEffect.LaneShield:
                {
                    int units = self.Lanes[target].Cards.Count(u => u.IsAlive);
                    int incoming = other.Lanes[target].Cards.Where(u => u.IsAlive).Sum(u => u.Attack);
                    return units > 0 && incoming > 0 ? Math.Min(spell.Magnitude, incoming) * 0.5 * units : 0;
                }

                case SpellEffect.LaneAttackBuff:
                    return spell.Magnitude * self.Lanes[target].Cards.Count(u => u.IsAlive) * 0.6;

                case SpellEffect.AllLaneAttackBuff:
                    return target != Lane.Front ? 0 : spell.Magnitude * self.Lanes.Values.Sum(l => l.Cards.Count(u => u.IsAlive)) * 0.6;

                default:
                    return 0;
            }
        }

        private static double DamageScore(PlayerBattleState defenderState, Lane lane, int magnitude, ScenarioKnobs defender)
        {
            List<BattleCardInstance> units = defenderState.Lanes[lane].Cards.Where(u => u.IsAlive).ToList();
            if (units.Count == 0) return magnitude;   // reaches the Avatar: same unit-HP scale as a kill of a unit-sized amount
            double score = 0;
            foreach (BattleCardInstance u in units)
            {
                // The player sees the ward number on the tile, so resistance is part of the score; an existing Shield is too.
                int ward = defender?.ResistanceOf != null ? Math.Max(0, defender.ResistanceOf(u.Definition)) : 0;
                int dealt = Math.Min(Math.Max(0, magnitude - Math.Max(ward, u.Shield)), u.CurrentHealth);
                score += dealt;
                if (dealt >= u.CurrentHealth) score += u.Attack + 1;
            }

            return score;
        }
    }
}
