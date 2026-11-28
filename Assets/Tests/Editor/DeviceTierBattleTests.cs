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
    /// <summary>CR-405: the Low / Mid tiers in the Battle scene: floating damage numbers per clash tick, strip-effect layers, particle counts and FX frame rate. Pure rules plus one tick-level check on the real bootstrap.</summary>
    public class DeviceTierBattleTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratch;

        [SetUp]
        public void SetUp()
        {
            _scratch = Path.Combine(Path.GetTempPath(), "MoDTierBattle_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratch);
            SaveSystem.OverrideRootDirectoryForTests(_scratch);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DeviceTiers.OverrideForTests(null);
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && Directory.Exists(_scratch)) Directory.Delete(_scratch, true);
        }

        [Test]
        public void TheBattleBudgets_OnlyEverShrink_FromHighToMidToLow()
        {
            Assert.Greater(DeviceTiers.DamageNumbersMax(DeviceTier.High), DeviceTiers.DamageNumbersMax(DeviceTier.Mid));
            Assert.Greater(DeviceTiers.DamageNumbersMax(DeviceTier.Mid), DeviceTiers.DamageNumbersMax(DeviceTier.Low));
            Assert.GreaterOrEqual(DeviceTiers.DamageNumbersMax(DeviceTier.Low), 1, "even Low shows the biggest hit");
            Assert.Greater(DeviceTiers.HitFlashLayers(DeviceTier.High), DeviceTiers.HitFlashLayers(DeviceTier.Mid));
            Assert.Greater(DeviceTiers.HitFlashLayers(DeviceTier.Mid), DeviceTiers.HitFlashLayers(DeviceTier.Low));
            Assert.GreaterOrEqual(DeviceTiers.HitFlashLayers(DeviceTier.Low), 1);
        }

        [Test]
        public void BattleParticles_FollowTheTierScale_AndNeverReachZero()
        {
            Assert.AreEqual(60, DeviceTiers.BattleParticleCap(60, DeviceTier.High));
            Assert.Less(DeviceTiers.BattleParticleCap(60, DeviceTier.Mid), 60);
            Assert.Less(DeviceTiers.BattleParticleCap(60, DeviceTier.Low), DeviceTiers.BattleParticleCap(60, DeviceTier.Mid));
            Assert.GreaterOrEqual(DeviceTiers.BattleParticleCap(1, DeviceTier.Low), 1);
        }

        [Test]
        public void BattleFxFrameRate_IsHalvedOnLowOnly()
        {
            Assert.AreEqual(12f, DeviceTiers.BattleFxFps(12f, DeviceTier.High), 0.001f);
            Assert.AreEqual(12f, DeviceTiers.BattleFxFps(12f, DeviceTier.Mid), 0.001f);
            Assert.AreEqual(6f, DeviceTiers.BattleFxFps(12f, DeviceTier.Low), 0.001f);
        }

        private GameBootstrap CombatOnTier(DeviceTier tier)
        {
            DeviceTiers.OverrideForTests(tier);
            var db = new GameObject("TierBattle_CardDatabase");
            db.AddComponent<CardDatabase>().Initialize();
            CardDatabase database = CardDatabase.Instance;
            var sizing = new PlayerProfile(); sizing.ApplyDataToEmpire();
            List<string> deck = database.AllCards.Select(c => c.Id).Where(id => id != "warrior" && id != "novice_knight" && id != "goblin_caster").Take(sizing.Empire.DeckSlotCount).ToList();
            Assert.AreEqual(sizing.Empire.DeckSlotCount, deck.Count, "Setup: a full deck of real cards");
            Assert.IsTrue(SaveSystem.Save(new PlayerProfile { cardCollection = new List<string>(deck), activeDeckCardIds = new List<string>(deck), stamina = 100 }));
            SaveSystem.ResetCurrentProfileForTests();
            Object.DestroyImmediate(db);

            var go = new GameObject("TierBattleBootstrap"); _spawned.Add(go);
            GameBootstrap b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            b.AutoFormationForTests();
            b.StartBattleForTests();
            return b;
        }

        [Test]
        public void OnLow_NoClashTickDrawsMoreFloatingNumbersThanTheTierAllows()
        {
            GameBootstrap b = CombatOnTier(DeviceTier.Low);
            int cap = DeviceTiers.DamageNumbersMax(DeviceTier.Low), ticks = 0;
            while (b.Battle.Phase == BattlePhase.Combat && ticks++ < 12)
            {
                int before = b.LiveFloatingTextCountForTests;
                b.AdvanceTickWithFeedbackForTests();
                // a tick adds at most the per-lane numbers (capped) plus the two avatar-bar numbers
                Assert.LessOrEqual(b.LiveFloatingTextCountForTests - before, cap + 2, "tick " + ticks + ": the lane numbers are capped by the tier");
            }
            Assert.Greater(ticks, 0, "Setup: at least one combat tick ran");
        }
    }
}
