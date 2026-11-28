using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-41 (D64): the Deck Builder's FORMATION tab board. A PREVIEW only: it never changes the saved deck, the match rules or the in-battle
    /// formation (battle formation is still chosen from the hand in the Formation phase). Three lanes (Front, Middle, Back), each with the battle's three
    /// slots; a rarity 5+ card takes two slots exactly as <see cref="LaneState"/> does. Lane bonuses come from <see cref="RepositionRules"/>, the same
    /// numbers the battle applies. Plain logic, no uGUI.</summary>
    public sealed class FormationPreview
    {
        public const int LaneCount = 3;
        public static readonly Lane[] Lanes = { Lane.Front, Lane.Middle, Lane.Back };

        private readonly List<Card>[] _lanes = { new List<Card>(), new List<Card>(), new List<Card>() };

        public IReadOnlyList<Card> CardsIn(Lane lane) => _lanes[(int)lane];

        public int SlotsUsed(Lane lane) => _lanes[(int)lane].Sum(c => c.SlotWeight);

        public int FreeSlots(Lane lane) => LaneState.MaxSlots - SlotsUsed(lane);

        public bool IsPlaced(Card card) => card != null && LaneOf(card).HasValue;

        public Lane? LaneOf(Card card)
        {
            foreach (Lane lane in Lanes)
                if (_lanes[(int)lane].Contains(card)) return lane;
            return null;
        }

        /// <summary>True when <paramref name="card"/> fits <paramref name="lane"/> (a card already on that lane counts as fitting, so a re-drop is harmless).</summary>
        public bool CanPlace(Card card, Lane lane)
        {
            if (card == null) return false;
            if (_lanes[(int)lane].Contains(card)) return true;
            return card.SlotWeight <= FreeSlots(lane);
        }

        /// <summary>Places (or moves) a card onto a lane. False, and nothing changes, when the lane has no room for it.</summary>
        public bool Place(Card card, Lane lane)
        {
            if (!CanPlace(card, lane)) return false;
            if (_lanes[(int)lane].Contains(card)) return true;
            Remove(card);
            _lanes[(int)lane].Add(card);
            return true;
        }

        public bool Remove(Card card)
        {
            foreach (Lane lane in Lanes)
                if (_lanes[(int)lane].Remove(card)) return true;
            return false;
        }

        public void Clear()
        {
            foreach (List<Card> l in _lanes) l.Clear();
        }

        public int PlacedCount => _lanes.Sum(l => l.Count);

        public static int LaneAttackBonus(Lane lane) => RepositionRules.LaneAttackBonusFor(lane);
        public static int LaneHealthBonus(Lane lane) => RepositionRules.LaneHealthBonusFor(lane);

        /// <summary>Lane bonus caption from the battle's own numbers: "+1 ATK" on Front, "+1 HP" on Middle, and on Back the Energy it feeds the side each clash while
        /// the card is alive (<see cref="BattleController.BackLaneEnergyPerCard"/>; CORE_SYSTEMS_CONSTITUTION section G).</summary>
        public static string LaneBonusCaption(Lane lane)
        {
            int atk = LaneAttackBonus(lane), hp = LaneHealthBonus(lane);
            if (atk > 0) return StringTable.F("deckformationlogic.atk", "+{0} ATK", atk);
            if (hp > 0) return StringTable.F("deckformationlogic.hp", "+{0} HP", hp);
            if (lane == Lane.Back) return StringTable.F("deckformationlogic.energy_per_clash", "+{0} Resource per clash", BattleV2HudLogic.NumberText(BattleRules.BackLaneResourcePerClash));
            return string.Empty;
        }

        /// <summary>Energy per clash the Back lane of this board would feed (every card on it counted as alive), as <see cref="BattleController.BackLaneEnergy"/> does in battle.</summary>
        public int BackEnergyPerClash => _lanes[(int)Lane.Back].Count * BattleController.BackLaneEnergyPerCard;

        public int LaneAttack(Lane lane) => _lanes[(int)lane].Sum(c => c.Attack + LaneAttackBonus(lane));
        public int LaneHealth(Lane lane) => _lanes[(int)lane].Sum(c => c.Health + LaneHealthBonus(lane));
        public int TotalAttack => Lanes.Sum(l => LaneAttack(l));
        public int TotalHealth => Lanes.Sum(l => LaneHealth(l));

        public IEnumerable<Card> AllPlaced => Lanes.SelectMany(l => _lanes[(int)l]);

        /// <summary>The squad synergy of the cards currently on the board (the existing FormationSynergy rules), live.</summary>
        public SynergyBonus Synergy => FormationSynergy.Calculate(AllPlaced.ToList());
    }

    /// <summary>MS-47: the lane a card suits, from rules the game already states (the class skill copy and the lane bonuses): Warrior and Knight are frontline
    /// (Front: +1 ATK; Knight's Taunt absorbs lane damage), a Perfect draws only from the Back, a Strategist draws on play in any lane.</summary>
    public static class CardLaneHint
    {
        public static string For(Card card)
        {
            if (card == null) return string.Empty;
            switch (card.Class)
            {
                case CardClass.Warrior:
                case CardClass.Knight: return "Front (" + FormationPreview.LaneBonusCaption(Lane.Front) + ")";
                case CardClass.Perfect: return "Back (" + FormationPreview.LaneBonusCaption(Lane.Back) + ", and it draws a card)";
                case CardClass.Strategist: return "Any lane (it draws a card on play)";
                default: return string.Empty;
            }
        }
    }

    /// <summary>MS-41 (D64): what the Collection's permanent EVOLVE panel shows, read from the same rules and balances
    /// <see cref="CollectionEvolutionService.TryEvolve"/> checks, in the same order. It decides nothing itself: the button still calls the atomic service.</summary>
    public static class CollectionEvolutionPreview
    {
        /// <summary>Copies the service requires before it will evolve (it spends one and needs one left): mirrors the service's own <c>copyCount &lt; 2</c> gate.</summary>
        public const int CopiesRequired = 2;

        public struct Result
        {
            public int Step, MaxStep, Copies, CopiesNeeded;
            public int GoldDue, GoldHave;
            public int SacrificeNeeded, SacrificeHave;
            public bool PermitNeeded;
            public int PermitHave;
            public bool CanEvolve;
            public string Reason; // empty when CanEvolve
        }

        public static Result Evaluate(PlayerProfile profile, string cardId, int rarity)
        {
            var r = new Result { MaxStep = CollectionEvolutionRules.MaxEvolutionStep, CopiesNeeded = CopiesRequired, Reason = CollectionPlayerCopy.EvolveUnavailable };
            if (profile == null || !profile.UsesCollectionV1) return r;
            CardProgressionRecord record = CollectionProgression.FindRecordForTests(profile, cardId);
            if (record == null) return r;

            r.Step = record.evolutionStep;
            r.Copies = record.copyCount;
            r.GoldHave = profile.gold;
            r.SacrificeHave = profile.collectionWallet != null ? profile.collectionWallet.genericSacrificeCredits : 0;
            r.PermitHave = profile.ascensionPermitBalance;
            r.SacrificeNeeded = CollectionEvolutionRules.GenericSacrificeCreditsRequired(record.evolutionStep);
            r.PermitNeeded = CollectionEvolutionRules.RequiresAscensionPermit(record.evolutionStep);

            if (record.evolutionStep >= CollectionEvolutionRules.MaxEvolutionStep)
            {
                r.Reason = StringTable.F("deckformationlogic.fully_evolved_step", "Fully evolved (step {0} of {1}).", r.MaxStep, r.MaxStep);
                return r;
            }

            int baseGold = CollectionEvolutionRules.GoldCostForNextStep(rarity, record.evolutionStep);
            r.GoldDue = CollectionEvolutionRules.ComputeGoldDue(profile, rarity, baseGold, out _, out _);

            if (record.copyCount < CopiesRequired)
                r.Reason = StringTable.F("deckformationlogic.needs_a_spare_copy_you_have", "Needs a spare copy: you have {0} of {1}.", record.copyCount, CopiesRequired);
            else if (profile.gold < r.GoldDue)
                r.Reason = StringTable.F("deckformationlogic.needs", "Needs {0} Gold: you have {1}.", r.GoldDue, profile.gold);
            else if (r.SacrificeNeeded > 0 && r.SacrificeHave < r.SacrificeNeeded)
                r.Reason = StringTable.F("deckformationlogic.needs_f2", "Needs {0} Sacrifice Credit{1}: you have {2}.", r.SacrificeNeeded, (r.SacrificeNeeded == 1 ? string.Empty : "s"), r.SacrificeHave);
            else if (r.PermitNeeded && r.PermitHave < 1)
                r.Reason = StringTable.T("deckformationlogic.needs_an_evolution_permit", "Needs an Evolution Permit.");
            else
            {
                r.CanEvolve = true;
                r.Reason = string.Empty;
            }

            return r;
        }
    }

    /// <summary>MS-41: the one-line skill text per card class. The strings are the battle screen's own (GameBootstrap.CardSkillDescription, which is private to
    /// the Battle seat), repeated here so the Collection and Formation panels read the same words; if the battle copy changes, change this with it.</summary>
    public static class CardSkillCopy
    {
        public static string Describe(Card card)
        {
            if (card == null) return string.Empty;
            if (MyriadOfDragons.Cards.CardSkillCatalog.Enabled)
            {
                CardSkillView view = CardProgressionService.GetView(card.Id);
                string archetype = view.Archetype;
                if (!string.IsNullOrEmpty(archetype))
                {
                    string nameKey = CardProgressionService.NameKeyOf(archetype);
                    string descKey = CardProgressionService.DescKeyOf(archetype);
                    string name = StringTable.T(nameKey, archetype);
                    string desc = StringTable.T(descKey, string.Empty);
                    if (!string.IsNullOrEmpty(desc))
                    {
                        // P2364: a skill that is not unlocked (or a card the profile does not hold) has magnitude 0: show the value it has at skill level 1 and say when it unlocks, never "Gains 0 Energy"
                        int shownValue = view.Magnitude > 0 ? view.Magnitude : MyriadOfDragons.Cards.CardSkillCatalog.Scalar(archetype, 1);
                        desc = desc.Replace("{value}", shownValue.ToString());
                        string text = name + ": " + desc;
                        if (view.Magnitude <= 0 && view.UnlockCardLevel > 0) text += " (" + StringTable.T(CardProgressionService.LockedKey, "Skill locked: reach card level {n}").Replace("{n}", view.UnlockCardLevel.ToString()) + ")";
                        return text;
                    }
                }
            }
            switch (card.Class)
            {
                case CardClass.Warrior: return "Warrior: frontline fighter (+1 Attack already included above).";
                case CardClass.Knight: return "Knight: Taunt - absorbs incoming lane damage before other cards.";
                case CardClass.Strategist: return "Strategist: On Play - draw a card.";
                case CardClass.Perfect: return "Perfect: On Play in the Back lane - draw a card (no bonus in Front/Middle).";
                default: return string.Empty;
            }
        }
    }
}
