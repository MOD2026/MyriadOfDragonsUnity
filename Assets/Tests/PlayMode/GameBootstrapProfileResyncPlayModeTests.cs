using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Real bug found 2026-09-23 while verifying `7df2e881`'s fresh-player onboarding flow on a
    /// candidate that also carries the DontDestroyOnLoad scene-reload-survival fix (`36cf0764`):
    /// FreshProfile_OnboardingUsesRealDeckGateCampaignLaunchAndStage1_1Victory reached `Launched`
    /// instead of `BlockedNoDeck`. Root cause: a persisted GameBootstrap (DontDestroyOnLoad, so it
    /// survives beyond the Play Mode session that first booted it) only re-synced its cached
    /// _profile/_empireData on a REAL scene reload (OnSceneLoadedRefreshProfile). SaveSystem.Save()
    /// round-trips SaveSystem.CurrentProfile to a freshly deserialized instance on every save; a
    /// later test writing its own fresh-profile fixture over an earlier test's confirmed-deck save,
    /// both against the same surviving GameBootstrap.Instance and with no scene reload in between,
    /// left GameBootstrap reading the earlier, stale, deck-confirmed snapshot. A real player's own
    /// single-save-load session can never hit this (GameBootstrap boots once against the one save
    /// that exists), but a shared-Instance Play Mode test session can and did.
    ///
    /// Fix: GameBootstrap.HasValidConfirmedDeckForNormalBattle() and StartNewMatch() now both
    /// resync from the live SaveSystem/SaveManager source of truth (RefreshProfileFromSave, the
    /// same two lines OnSceneLoadedRefreshProfile already ran on a scene reload) immediately before
    /// reading _profile/_empireData, not only on a scene reload. This file proves the resync holds
    /// directly against the SAME ambient, [RuntimeInitializeOnLoadMethod]-auto-booted
    /// GameBootstrap.Instance every other real-input PlayMode suite in this project shares within
    /// one Play Mode session (CampaignInputPointerSmokeTests' own WaitForGameBootstrap pattern) -
    /// deliberately never constructing or destroying a second, competing GameBootstrap, which would
    /// itself corrupt the one shared singleton other tests in the same session depend on.
    /// </summary>
    public class GameBootstrapProfileResyncPlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsProfileResync_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            // Never destroys GameBootstrap.Instance itself - see the class comment. Only this
            // test's own CardDatabase spawn is tracked/torn down.
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();

            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
            {
                Directory.Delete(_scratchSaveDir, recursive: true);
            }
        }

        /// <summary>Same wait as CampaignInputPointerSmokeTests' own WaitForGameBootstrap: the real
        /// [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] auto-boot fires once for the whole Play
        /// Mode session, so this waits for whichever test in the session triggers it first rather
        /// than ever constructing a second, competing GameBootstrap.</summary>
        private static IEnumerator WaitForGameBootstrap(int maxFrames = 180)
        {
            int waited = 0;
            while (GameBootstrap.Instance == null && waited < maxFrames)
            {
                yield return null;
                waited++;
            }
        }

        private CardDatabase SpawnDatabase()
        {
            CardDatabase existing = CardDatabase.Instance;
            if (existing != null) return existing;
            var go = new GameObject("ProfileResync_CardDatabase");
            _spawned.Add(go);
            CardDatabase database = go.AddComponent<CardDatabase>();
            database.Initialize();
            return CardDatabase.Instance; // Initialize() may destroy this local instance if a duplicate was already live - always resolve to the survivor.
        }

        private void SaveConfirmedDeckProfile(CardDatabase database)
        {
            var sizingProfile = new PlayerProfile();
            sizingProfile.ApplyDataToEmpire();
            int deckSize = sizingProfile.Empire.DeckSlotCount;
            List<string> deckIds = database.AllCards.Select(c => c.Id).Take(deckSize).ToList();
            Assert.AreEqual(deckSize, deckIds.Count, "Setup: expected enough real cards to fill a full-size deck.");

            var profile = new PlayerProfile
            {
                cardCollection = new List<string>(deckIds),
                activeDeckCardIds = new List<string>(deckIds),
                stamina = 100,
            };
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the production save path must persist the confirmed-deck profile.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        private static void SaveFreshDecklessProfile()
        {
            // The real fresh-player default: no cardCollection, no activeDeckCardIds - exactly what
            // FreshProfile_OnboardingUsesRealDeckGateCampaignLaunchAndStage1_1Victory's own fixture
            // represents, never a seeded/confirmed deck.
            var profile = new PlayerProfile();
            Assert.IsTrue(SaveSystem.Save(profile), "Setup: the production save path must persist the fresh profile.");
            SaveSystem.ResetCurrentProfileForTests();
        }

        [UnityTest]
        public IEnumerator ConfirmedDeckProfile_ThenFreshProfile_NeverLeaksTheConfirmedDeckIntoTheLaterGate()
        {
            yield return WaitForGameBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: expected the real auto-booted GameBootstrap for this Play Mode session.");
            CardDatabase database = SpawnDatabase();

            // Phase A: a real save with a fully confirmed deck, exactly as a returning player who
            // already built one would have.
            SaveConfirmedDeckProfile(database);
            yield return null;
            Assert.IsTrue(bootstrap.HasValidConfirmedDeckForNormalBattle(),
                "Setup: Phase A's profile has a real, confirmed, full-size deck.");

            // Phase B: overwrite the save with a genuinely fresh, deck-less profile - no scene
            // reload, the identical DontDestroyOnLoad-persisted GameBootstrap.Instance from Phase A.
            SaveFreshDecklessProfile();
            yield return null;

            Assert.IsFalse(bootstrap.HasValidConfirmedDeckForNormalBattle(),
                "A confirmed deck from an earlier profile must never leak into a later fresh profile's deck gate - " +
                "the exact regression behind FreshProfile_OnboardingUsesRealDeckGateCampaignLaunchAndStage1_1Victory.");
        }

        [UnityTest]
        public IEnumerator FreshProfile_ThenConfirmedDeckProfile_TheGateCorrectlyFlipsToTrue()
        {
            // The reverse order, proving this is a real bidirectional resync and not merely "always
            // report false the second time" - the gate must track whichever save is actually current.
            yield return WaitForGameBootstrap();
            GameBootstrap bootstrap = GameBootstrap.Instance;
            Assert.IsNotNull(bootstrap, "Setup: expected the real auto-booted GameBootstrap for this Play Mode session.");
            CardDatabase database = SpawnDatabase();

            SaveFreshDecklessProfile();
            yield return null;
            Assert.IsFalse(bootstrap.HasValidConfirmedDeckForNormalBattle(), "Setup: Phase A's profile is genuinely deck-less.");

            SaveConfirmedDeckProfile(database);
            yield return null;

            Assert.IsTrue(bootstrap.HasValidConfirmedDeckForNormalBattle(),
                "Once a real confirmed deck is saved, the same persisted GameBootstrap must see it without a scene reload.");
        }
    }
}
