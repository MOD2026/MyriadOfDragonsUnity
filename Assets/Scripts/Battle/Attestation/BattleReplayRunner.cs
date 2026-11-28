using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    public readonly struct BattleReplayOutcome
    {
        public readonly bool Completed;
        public readonly MatchResult Result;
        public readonly string Error;

        public BattleReplayOutcome(bool completed, MatchResult result, string error)
        {
            Completed = completed;
            Result = result;
            Error = error ?? string.Empty;
        }

        public static BattleReplayOutcome Failed(string error) => new BattleReplayOutcome(false, default, error);
    }

    /// <summary>
    /// Replays a transcript through a FRESH BattleController using only existing production entry points
    /// (BATTLE-SEED-REPLAY-SPECIFICATION-0.7.1 section 5): StartMatch(seed), DealFormationHand, TryPlayCard, ConfirmFormation,
    /// TryCastSpell, TryDeployReinforcement, AdvanceCombatTick. There is no second simulation and no new combat path. The
    /// caller supplies the controller (a Unity component) and a card resolver, so this class holds no engine state of its own.
    /// </summary>
    public static class BattleReplayRunner
    {
        /// <summary>CR-1711: card id to (card level, skill level) from the parallel lists of a transcript (the first copy of an id decides).</summary>
        public static Func<string, (int cardLevel, int skillLevel)> LevelsFor(IList<string> deckIds, IList<int> cardLevels, IList<int> skillLevels)
        {
            var map = new Dictionary<string, (int, int)>();
            for (int i = 0; i < deckIds.Count && i < cardLevels.Count && i < skillLevels.Count; i++) if (!map.ContainsKey(deckIds[i])) map[deckIds[i]] = (cardLevels[i], skillLevels[i]);
            return id => map.TryGetValue(id, out var v) ? v : (0, 1);
        }

        public static BattleReplayOutcome Replay(BattleReplayTranscript t, BattleController controller, Func<string, Card> resolveCard)
        {
            if (t == null) return BattleReplayOutcome.Failed("no transcript");
            if (controller == null) return BattleReplayOutcome.Failed("no controller");
            if (resolveCard == null) return BattleReplayOutcome.Failed("no card resolver");

            if (!TryResolve(t.PlayerDeckIds, resolveCard, out List<Card> playerDeck)) return BattleReplayOutcome.Failed("unknown card id in player deck");
            // CR-106 (D328): rebuild the evolved player units. The steps are parallel to the player deck; the enemy deck is never adjusted.
            if (t.PlayerEvolutionSteps != null && t.PlayerEvolutionSteps.Count > 0)
            {
                if (t.PlayerEvolutionSteps.Count != playerDeck.Count) return BattleReplayOutcome.Failed("evolution steps do not match the player deck");
                for (int i = 0; i < playerDeck.Count; i++)
                {
                    int step = t.PlayerEvolutionSteps[i];
                    if (step < 0 || step > EvolutionStatBonus.BonusStep) return BattleReplayOutcome.Failed("evolution step out of range");
                    playerDeck[i] = EvolutionStatBonus.Apply(playerDeck[i], step);
                }
            }
            if (!TryResolve(t.EnemyDeckIds, resolveCard, out List<Card> enemyDeck)) return BattleReplayOutcome.Failed("unknown card id in enemy deck");
            // CR-1711: a recording made with the card_skills flag on carries each side's levels and only reproduces with the flag on (and the reverse): the rules are part of the record
            if (t.HasSkillLevels != MyriadOfDragons.Cards.CardSkillCatalog.Enabled) return BattleReplayOutcome.Failed("card_skills flag does not match the recording");
            if (t.HasSkillLevels)
            {
                if (t.PlayerSkillLevels.Count != playerDeck.Count || t.PlayerCardLevels.Count != playerDeck.Count) return BattleReplayOutcome.Failed("skill levels do not match the player deck");
                controller.PlayerCardLevels = LevelsFor(t.PlayerDeckIds, t.PlayerCardLevels, t.PlayerSkillLevels);
                controller.EnemySkillLevel = t.EnemySkillLevel;
            }

            MatchResult? completed = null;
            void OnDone(MatchResult r) => completed = r;
            controller.OnMatchCompleted += OnDone;
            try
            {
                controller.StartMatch(playerDeck, enemyDeck,
                    new BattleController.MatchEconomy(t.PlayerResourceCap, t.PlayerTurn1Resource, t.PlayerStartingAvatarHealth),
                    new BattleController.MatchEconomy(t.EnemyResourceCap, t.EnemyTurn1Resource, t.EnemyStartingAvatarHealth),
                    t.AvatarLevel, null, t.EquippedSpellIds.Count > 0 ? t.EquippedSpellIds : null, null, t.RngSeed);
                if (t.MirroredEnemySpells) controller.EnableMirroredEnemySpellsForPvE();
                if (!string.IsNullOrEmpty(t.TrickleStageId))      // CR-1988 (r6): the recorded stage schedule (and the tutorial Firestorm rule) is part of the record
                {
                    controller.SetTrickleSchedule(EnemyTrickle.ForStage(t.TrickleStageId)); controller.TrickleCardResolver = resolveCard;
                    if (BattleController.IsUnscaledFirestormStage(t.TrickleStageId)) controller.UseUnscaledEnemyFirestorm();
                }

                // The opening hand is drawn from an unseeded shuffle in production, so it is part of the record: replay sets
                // exactly the recorded hand (each id must exist in that side's deck).
                controller.DealFormationHand(controller.PlayerState);
                controller.DealFormationHand(controller.EnemyState);
                if (!SetHand(controller.PlayerState, t.PlayerOpeningHandIds, playerDeck)) return BattleReplayOutcome.Failed("player opening hand is not drawn from the player deck");
                if (!SetHand(controller.EnemyState, t.EnemyOpeningHandIds, enemyDeck)) return BattleReplayOutcome.Failed("enemy opening hand is not drawn from the enemy deck");

                foreach (BattleReplayAction a in t.Actions)
                {
                    switch (a.Kind)
                    {
                        case BattleReplayActionKind.PlayerPlayCard:
                        case BattleReplayActionKind.EnemyPlayCard:
                        {
                            PlayerBattleState side = a.Kind == BattleReplayActionKind.PlayerPlayCard ? controller.PlayerState : controller.EnemyState;
                            Card card = side.Hand.FirstOrDefault(c => c.Id == a.CardId);
                            if (card == null || !controller.TryPlayCard(side, card, a.Lane)) return BattleReplayOutcome.Failed($"illegal card play '{a.CardId}' at tick {a.Tick}");
                            break;
                        }
                        case BattleReplayActionKind.CastSpell:
                            EnsureCombat(controller);
                            if (!controller.TryCastSpell(a.SpellIndex, a.Lane, out _)) return BattleReplayOutcome.Failed($"illegal spell cast {a.SpellIndex} at tick {a.Tick}");
                            break;
                        case BattleReplayActionKind.Reinforce:
                        {
                            EnsureCombat(controller);
                            Card card = controller.PlayerState.Hand.FirstOrDefault(c => c.Id == a.CardId);
                            if (card == null || !controller.TryDeployReinforcement(card, a.Lane)) return BattleReplayOutcome.Failed($"illegal reinforcement '{a.CardId}' at tick {a.Tick}");
                            break;
                        }
                        case BattleReplayActionKind.AdvanceTick:
                            EnsureCombat(controller);
                            if (controller.Phase != BattlePhase.Combat) return BattleReplayOutcome.Failed($"tick recorded after the match ended (tick {a.Tick})");
                            controller.AdvanceCombatTick();
                            break;
                        default:
                            return BattleReplayOutcome.Failed("unknown action kind");
                    }
                }

                return completed.HasValue
                    ? new BattleReplayOutcome(true, completed.Value, null)
                    : BattleReplayOutcome.Failed("transcript ended before the match resolved");
            }
            finally
            {
                controller.OnMatchCompleted -= OnDone;
            }
        }

        private static void EnsureCombat(BattleController controller)
        {
            if (controller.Phase == BattlePhase.Formation) controller.ConfirmFormation();
        }

        private static bool TryResolve(IEnumerable<string> ids, Func<string, Card> resolve, out List<Card> cards)
        {
            cards = new List<Card>();
            foreach (string id in ids)
            {
                Card c = resolve(id);
                if (c == null) return false;
                cards.Add(c);
            }
            return true;
        }

        private static bool SetHand(PlayerBattleState side, IReadOnlyList<string> handIds, List<Card> deck)
        {
            var hand = new List<Card>();
            foreach (string id in handIds)
            {
                Card c = deck.FirstOrDefault(d => d.Id == id);
                if (c == null) return false;
                hand.Add(c);
            }
            side.Hand.Clear();
            side.Hand.AddRange(hand);
            return true;
        }
    }
}
