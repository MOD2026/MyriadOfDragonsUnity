using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Cards;

namespace MyriadOfDragons.Battle
{
    /// <summary>
    /// Thin recording wrapper: it calls the SAME BattleController entry points a live match uses and appends an action to the
    /// transcript only when the controller accepted it. It adds no rule and changes no outcome; a caller that does not use it
    /// gets exactly today's behaviour. Wiring GameBootstrap through it is a separate integration step.
    /// </summary>
    public sealed class BattleTranscriptRecorder
    {
        private readonly BattleController _controller;
        public BattleReplayTranscript Transcript { get; }

        /// <summary>Starts a match on the controller and records its configuration (call before any action). <paramref name="playerDeck"/> is the FIELDED player deck (already carrying any Evolution bonus,
        /// as GameBootstrap builds it); <paramref name="playerEvolutionSteps"/> (CR-106, parallel to it, null = none) records which step each card had, so a replay can rebuild the same units.</summary>
        public BattleTranscriptRecorder(BattleController controller, List<Card> playerDeck, List<Card> enemyDeck,
            BattleController.MatchEconomy playerEconomy, BattleController.MatchEconomy enemyEconomy, int rngSeed,
            int avatarLevel = 1, IReadOnlyList<string> equippedSpellIds = null, bool mirroredEnemySpells = false,
            IReadOnlyList<int> playerEvolutionSteps = null, IReadOnlyList<int> playerCardLevels = null, IReadOnlyList<int> playerSkillLevels = null, int enemySkillLevel = 1, string trickleStageId = null)
        {
            _controller = controller;
            Transcript = new BattleReplayTranscript
            {
                RngSeed = rngSeed,
                PlayerResourceCap = playerEconomy.ResourceCap, PlayerTurn1Resource = playerEconomy.Turn1Resource, PlayerStartingAvatarHealth = playerEconomy.StartingAvatarHealth,
                EnemyResourceCap = enemyEconomy.ResourceCap, EnemyTurn1Resource = enemyEconomy.Turn1Resource, EnemyStartingAvatarHealth = enemyEconomy.StartingAvatarHealth,
                AvatarLevel = avatarLevel,
                MirroredEnemySpells = mirroredEnemySpells,
                EquippedSpellIds = equippedSpellIds != null ? new List<string>(equippedSpellIds) : new List<string>(),
                PlayerDeckIds = playerDeck.Select(c => c.Id).ToList(),
                EnemyDeckIds = enemyDeck.Select(c => c.Id).ToList(),
                PlayerEvolutionSteps = playerEvolutionSteps != null && playerEvolutionSteps.Any(s => s != 0) ? new List<int>(playerEvolutionSteps) : new List<int>(),
                TrickleStageId = trickleStageId ?? string.Empty,      // CR-1988 (r6)
            };
            if (MyriadOfDragons.Cards.CardSkillCatalog.Enabled)
            {   // CR-1711: with the card_skills flag on, each side's levels are part of the record (a caller that gives none records card level 0 = not supplied, skill level 1); with it off nothing is added
                Transcript.PlayerCardLevels = playerCardLevels != null && playerCardLevels.Count == playerDeck.Count ? new List<int>(playerCardLevels) : playerDeck.Select(_ => 0).ToList();
                Transcript.PlayerSkillLevels = playerSkillLevels != null && playerSkillLevels.Count == playerDeck.Count ? new List<int>(playerSkillLevels) : playerDeck.Select(_ => 1).ToList();
                Transcript.EnemySkillLevel = System.Math.Max(0, enemySkillLevel);      // CR-1988 (P2136): 0 = a stage without enemy skills is recorded as it was played
                controller.PlayerCardLevels = BattleReplayRunner.LevelsFor(playerDeck.Select(c => c.Id).ToList(), Transcript.PlayerCardLevels, Transcript.PlayerSkillLevels);
                controller.EnemySkillLevel = Transcript.EnemySkillLevel;
            }
            controller.StartMatch(playerDeck, enemyDeck, playerEconomy, enemyEconomy, avatarLevel, null, equippedSpellIds, null, rngSeed);
            if (mirroredEnemySpells) controller.EnableMirroredEnemySpellsForPvE();
            if (!string.IsNullOrEmpty(Transcript.TrickleStageId))      // CR-1988 (r6): the same install the replay does
            {
                controller.SetTrickleSchedule(EnemyTrickle.ForStage(Transcript.TrickleStageId));
                if (BattleController.IsUnscaledFirestormStage(Transcript.TrickleStageId)) controller.UseUnscaledEnemyFirestorm();
            }
        }

        /// <summary>Deals both formation hands (existing call) and records the opening hands the shuffle produced.</summary>
        public void DealOpeningHands()
        {
            _controller.DealFormationHand(_controller.PlayerState);
            _controller.DealFormationHand(_controller.EnemyState);
            Transcript.PlayerOpeningHandIds = _controller.PlayerState.Hand.Select(c => c.Id).ToList();
            Transcript.EnemyOpeningHandIds = _controller.EnemyState.Hand.Select(c => c.Id).ToList();
        }

        public bool PlayerPlayCard(Card card, Lane lane)
        {
            bool ok = _controller.TryPlayCard(_controller.PlayerState, card, lane);
            if (ok) Transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.PlayerPlayCard, _controller.TickCount, card.Id, lane, 0));
            return ok;
        }

        public bool EnemyPlayCard(Card card, Lane lane)
        {
            bool ok = _controller.TryPlayCard(_controller.EnemyState, card, lane);
            if (ok) Transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.EnemyPlayCard, _controller.TickCount, card.Id, lane, 0));
            return ok;
        }

        public bool ConfirmFormation() => _controller.ConfirmFormation();

        public bool CastSpell(int spellIndex, Lane lane)
        {
            bool ok = _controller.TryCastSpell(spellIndex, lane, out _);
            if (ok) Transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.CastSpell, _controller.TickCount, string.Empty, lane, spellIndex));
            return ok;
        }

        public bool Reinforce(Card card, Lane lane)
        {
            bool ok = _controller.TryDeployReinforcement(card, lane);
            if (ok) Transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.Reinforce, _controller.TickCount, card.Id, lane, 0));
            return ok;
        }

        public TurnResolutionResult Tick()
        {
            int tick = _controller.TickCount;
            bool inCombat = _controller.Phase == BattlePhase.Combat;
            TurnResolutionResult result = _controller.AdvanceCombatTick();
            // A tick requested after the match already resolved (e.g. a spell ended it) is not a game action: it is not recorded.
            if (inCombat) Transcript.Actions.Add(new BattleReplayAction(BattleReplayActionKind.AdvanceTick, tick, string.Empty, Lane.Front, 0));
            return result;
        }
    }
}
