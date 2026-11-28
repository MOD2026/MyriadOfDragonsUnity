using System;
using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    public sealed class CommandCircuitTrialsTests
    {
        private GameObject _databaseObject;

        [SetUp]
        public void SetUp()
        {
            CardDatabase.ResetForTests();
            _databaseObject = new GameObject("CommandCircuitCardDatabase");
            _databaseObject.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            if (_databaseObject != null) UnityEngine.Object.DestroyImmediate(_databaseObject);
            CardDatabase.ResetForTests();
            GameObject canvas = GameObject.Find(SoloCircuitPresenter.CanvasName);
            if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas);
        }

        [Test]
        public void AuthoredTrialsCarryTheExactTenCardEnemyDecks()
        {
            AssertDefinition(SoloCircuitTrial.Formation, "Broken Causeway", 1, "Causeway Warden",
                "warrior:F,cyclops:F,minotaur:F,ogre:M,forest:M,cleric:M,archer_elf:B,fox:B,bunny:B,goblin_shaman:R");
            AssertDefinition(SoloCircuitTrial.Collection, "Silent Gardens", 2, "Garden Keeper",
                "guardian:F,protector:F,shaman:M,druid:M,drain:M,ladyinlake:B,elfangel:B,cleric:R,forest_fairy:R,medusa:R");
            AssertDefinition(SoloCircuitTrial.TacticalBrief, "Forgotten Sanctum", 3, "Sanctum Guardian",
                "guardian:F,warrior:F,arcanemage:M,shaman:M,witch:B,drain:B,druid:R,forest:R,cleric:R,goblin_shaman:R");
        }

        [Test]
        public void AuthoredFormationsRespectThreeWeightedSlotsPerLane()
        {
            CardDatabase database = CardDatabase.Instance;
            foreach (CommandCircuitTrialDefinition trial in CommandCircuitTrials.All)
            {
                foreach (CommandCircuitLane lane in new[] { CommandCircuitLane.Front, CommandCircuitLane.Middle, CommandCircuitLane.Back })
                {
                    int slots = trial.cards.Where(p => p.lane == lane).Sum(p => database.GetCard(p.cardId).SlotWeight);
                    Assert.LessOrEqual(slots, LaneState.MaxSlots, trial.title + " " + lane);
                }
            }
        }

        [Test]
        public void ForgottenSanctumUnlocksOnlyAfterTheFirstTwoClears()
        {
            DateTime now = new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
            PlayerProfile profile = new PlayerProfile();
            profile.soloCircuitProgress.dayKeyUtc = SoloCollectionCircuit.UtcDayKey(now);
            GameObject host = new GameObject("CommandCircuitPresenter");
            SoloCircuitPresenter presenter = host.AddComponent<SoloCircuitPresenter>();
            presenter.Initialize(profile, now, null);
            Assert.IsFalse(presenter.PlayInteractableForTests(SoloCircuitTrial.TacticalBrief));

            profile.soloCircuitProgress.trialsClearedTodayMask =
                (1 << (int)SoloCircuitTrial.Formation) | (1 << (int)SoloCircuitTrial.Collection);
            presenter.Initialize(profile, now, null);
            Assert.IsTrue(presenter.PlayInteractableForTests(SoloCircuitTrial.TacticalBrief));
            UnityEngine.Object.DestroyImmediate(host);
        }

        private static void AssertDefinition(SoloCircuitTrial trial, string title, int difficulty, string avatar, string expected)
        {
            CommandCircuitTrialDefinition definition = CommandCircuitTrials.For(trial);
            Assert.IsNotNull(definition);
            Assert.AreEqual(title, definition.title);
            Assert.AreEqual(difficulty, definition.difficulty);
            Assert.AreEqual(avatar, definition.enemyAvatarName);
            Assert.AreEqual(10, definition.cards.Length);
            string actual = string.Join(",", definition.cards.Select(p => p.cardId + ":" + LaneCode(p.lane)));
            Assert.AreEqual(expected, actual);
            Assert.AreEqual(10, new HashSet<string>(definition.cards.Select(p => p.cardId)).Count);
        }

        private static string LaneCode(CommandCircuitLane lane) => lane == CommandCircuitLane.Front ? "F"
            : lane == CommandCircuitLane.Middle ? "M"
            : lane == CommandCircuitLane.Back ? "B" : "R";
    }
}
