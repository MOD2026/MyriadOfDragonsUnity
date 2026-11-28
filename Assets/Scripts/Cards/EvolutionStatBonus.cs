using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Cards
{
    /// <summary>
    /// CR-102 (D173, LOCKED): the battle effect of Evolution. Steps 0-2 are look-only and change nothing; step 3 gives +1 to the card's WEAKER stat axis (lower of Attack / Health; on a tie the bonus goes to
    /// Health). The result is capped at <see cref="StatMax"/> (the existing 1-12 scale is untouched). Plain, deterministic functions: no state, no randomness, no profile writes. The bonus is applied to a COPY
    /// of the card when the player's battle deck is built; the shared card database and the save are never modified.
    /// </summary>
    public static class EvolutionStatBonus
    {
        public const int BonusStep = 3, Bonus = 1, StatMax = 12;

        /// <summary>The (attack, health) bonus a card with these base stats gets at <paramref name="evolutionStep"/>. Tie rule: Health.</summary>
        public static (int attack, int health) BonusFor(int baseAttack, int baseHealth, int evolutionStep)
        {
            if (evolutionStep < BonusStep) return (0, 0);
            if (baseAttack < baseHealth) return (baseAttack < StatMax ? Bonus : 0, 0);
            return (0, baseHealth < StatMax ? Bonus : 0);                               // health is the weaker axis, or the axes tie
        }

        /// <summary>The adjusted Attack / Health of <paramref name="card"/> at the given step.</summary>
        public static (int attack, int health) Adjusted(Card card, int evolutionStep)
        {
            (int a, int h) = BonusFor(card.Attack, card.BaseHealth, evolutionStep);
            return (card.Attack + a, HealthMultiplier.Apply(card.BaseHealth + h));      // CR-1988: +1 on the BASE, then the multiplier
        }

        /// <summary>The card to field: the same instance when nothing changes (steps 0-2), otherwise a copy with the bonus. Never edits <paramref name="card"/>.</summary>
        public static Card Apply(Card card, int evolutionStep)
        {
            if (card == null) return null;
            (int a, int h) = BonusFor(card.Attack, card.BaseHealth, evolutionStep);      // CR-1988: the weaker-axis test and the 12 cap use the BASE
            return a == 0 && h == 0 ? card : card.WithStatBonus(a, h);
        }

        /// <summary>A new deck list with each card adjusted by <paramref name="stepOf"/> (card id to evolution step). The input list and its cards are untouched; order is preserved.</summary>
        public static List<Card> ApplyToDeck(List<Card> deck, Func<string, int> stepOf)
        {
            var result = new List<Card>(deck != null ? deck.Count : 0);
            if (deck == null) return result;
            foreach (Card c in deck) result.Add(c == null || stepOf == null ? c : Apply(c, stepOf(c.Id)));
            return result;
        }

        /// <summary>Same, reading each card's evolution step from the profile's progression records (read only; a card with no record is step 0).</summary>
        public static List<Card> ApplyToDeck(List<Card> deck, PlayerProfile profile) => ApplyToDeck(deck, id => StepOf(profile, id));

        public static int StepOf(PlayerProfile profile, string cardId)
        {
            if (profile?.cardProgression == null || string.IsNullOrEmpty(cardId)) return 0;
            foreach (CardProgressionRecord r in profile.cardProgression)
                if (r != null && string.Equals(r.cardId, cardId, StringComparison.Ordinal)) return r.evolutionStep;
            return 0;
        }
    }
}
