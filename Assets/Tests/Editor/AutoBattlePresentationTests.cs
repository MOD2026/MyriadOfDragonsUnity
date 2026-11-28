using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>BS-CC11-054: Auto Battle is a Level-12, presentation-only choice for one
    /// current match. These tests intentionally prove the control state without introducing a
    /// second combat loop, save field, result field, or enemy presentation.</summary>
    public sealed class AutoBattlePresentationTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _saveRoot;

        [SetUp]
        public void SetUp()
        {
            _saveRoot = Path.Combine(Path.GetTempPath(), "MoDAutoBattle_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            SaveSystem.OverrideRootDirectoryForTests(_saveRoot);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_saveRoot != null && Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true);
        }

        private GameBootstrap SpawnAtLevel(int level, string name)
        {
            var databaseGo = new GameObject(name + "_CardDatabase");
            _spawned.Add(databaseGo);
            CardDatabase database = databaseGo.AddComponent<CardDatabase>();
            database.Initialize();
            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deck = database.AllCards.Select(c => c.Id).Where(id => id != "dragon").Take(deckSize).ToList();
            var profile = new PlayerProfile { avatarLevel = level, cardCollection = new List<string>(deck), activeDeckCardIds = new List<string>(deck) };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string rootName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == rootName && !_spawned.Contains(candidate)) _spawned.Add(candidate);
            return bootstrap;
        }

        [Test] public void AutoBattleLockedBelowAvatarLevel12()
        {
            GameBootstrap b = SpawnAtLevel(11, "AutoBattle_Locked");
            Assert.IsTrue(b.AutoBattleButtonActiveForTests);
            Assert.IsFalse(b.AutoBattleButtonInteractableForTests);
            Assert.AreEqual("Unlocks at Avatar Level 12", b.AutoBattleLabelForTests);
            b.AutoBattlePressedForTests();
            Assert.IsFalse(b.AutoBattleConfirmingForTests);
        }

        [Test] public void AutoBattleUnlocksAtAvatarLevel12()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_Unlocked");
            Assert.IsTrue(b.AutoBattleButtonInteractableForTests);
            Assert.AreEqual("AUTO BATTLE", b.AutoBattleLabelForTests);
        }

        [Test] public void AutoBattleRequiresConfirmation()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_Confirm");
            b.AutoBattlePressedForTests();
            Assert.IsTrue(b.AutoBattleConfirmingForTests);
            Assert.IsFalse(b.AutoBattleActiveForTests);
            Assert.IsTrue(b.AutoBattleConfirmButtonForTests.gameObject.activeSelf);
            Assert.IsTrue(b.AutoBattleCancelButtonForTests.gameObject.activeSelf);
            b.AutoBattleCancelForTests();
            Assert.IsFalse(b.AutoBattleConfirmingForTests);
            Assert.IsFalse(b.AutoBattleActiveForTests);
        }

        [Test] public void AutoBattleOnlyActivatesBeforeCombat()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_Phase");
            b.AutoFormationForTests();
            b.AutoBattlePressedForTests();
            b.AutoBattleConfirmForTests();
            Assert.IsTrue(b.AutoBattleActiveForTests);
            b.StartBattleForTests();
            b.AutoBattlePressedForTests();
            Assert.IsTrue(b.AutoBattleActiveForTests);
            Assert.AreEqual(BattlePhase.Combat, b.Battle.Phase);
        }

        [Test] public void AutoBattleResetsAfterResultRetryAndReplay()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_Reset");
            b.AutoFormationForTests();
            b.AutoBattlePressedForTests();
            b.AutoBattleConfirmForTests();
            b.StartBattleForTests();
            for (int i = 0; i < BattleController.MaxCombatTicks && b.Battle.Phase == BattlePhase.Combat; i++) b.Battle.AdvanceCombatTick();
            Assert.IsFalse(b.AutoBattleActiveForTests);
            b.RetryForTests();
            Assert.IsFalse(b.AutoBattleActiveForTests);
            b.PlayAgainForTests();
            Assert.IsFalse(b.AutoBattleActiveForTests);
        }

        [Test] public void AutoBattleDoesNotChangeSpellOrCombatState()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_NoCombatMutation");
            int energy = b.Battle.Energy;
            int tick = b.Battle.TickCount;
            b.AutoBattlePressedForTests();
            b.AutoBattleConfirmForTests();
            Assert.AreEqual(energy, b.Battle.Energy);
            Assert.AreEqual(tick, b.Battle.TickCount, "the confirm itself advances no combat tick");
            // CR-193 (d293aa664): the confirm now does what its label says: it fills an empty board and STARTS the battle, so the phase is Formation (nothing to start) or Combat (started)
            Assert.IsTrue(b.Battle.Phase == BattlePhase.Formation || b.Battle.Phase == BattlePhase.Combat, "phase after the confirm: " + b.Battle.Phase);
        }

        [Test] public void AutoBattleReducedMotionPreservesGeometry()
        {
            bool before = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                GameBootstrap b = SpawnAtLevel(12, "AutoBattle_ReducedMotion");
                b.AutoBattlePressedForTests();
                Assert.IsTrue(b.AutoBattleConfirmButtonForTests.gameObject.activeSelf);
                Assert.IsTrue(b.AutoBattleCancelButtonForTests.gameObject.activeSelf);
                Assert.AreEqual(b.AutoBattleCancelButtonForTests.transform.parent, b.AutoBattleConfirmButtonForTests.transform.parent, "the two answers sit in one band");
                Assert.Greater(b.AutoBattleConfirmButtonForTests.GetComponent<RectTransform>().rect.width, 0f, "the confirm keeps its geometry under Reduced Motion");
            }
            finally { MotionPolicy.ReduceMotion = before; }
        }

        [Test] public void AutoBattleDoesNotAlterTranscriptOrMatchResult()
        {
            GameBootstrap b = SpawnAtLevel(12, "AutoBattle_Contracts");
            int ledgerCount = b.Battle.CombatLedger.Count;
            b.AutoBattlePressedForTests();
            b.AutoBattleConfirmForTests();
            Assert.AreEqual(ledgerCount, b.Battle.CombatLedger.Count);
            Assert.IsFalse(b.AutoBattleButtonActiveForTests && b.Battle.Phase == BattlePhase.Resolved);
        }
    }
}
