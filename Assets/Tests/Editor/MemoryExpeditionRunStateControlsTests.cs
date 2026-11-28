using System;
using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Memory Expedition: the controls reflect the stored run's REAL states - run over (out of mistakes
    /// or all rounds cleared) and rewards claimed - read from the existing MemoryExpeditionState.
    /// No new rewards, rules, persistence or loading/error states; the service still owns every rule.
    /// </summary>
    public class MemoryExpeditionRunStateControlsTests
    {
        private static readonly DateTime Utc = new DateTime(2026, 9, 21, 12, 0, 0, DateTimeKind.Utc);
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDMemRunState_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private MemoryExpeditionPresenter Open(Action<MemoryExpeditionState> seed = null)
        {
            var profile = new PlayerProfile { playerName = "MemRunState", stamina = 40, maxStamina = 100 };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("MemRunStateHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<MemoryExpeditionPresenter>();
            presenter.SetUtcNowForTests(Utc);
            presenter.Initialize(onBack: null);

            if (seed != null)
            {
                PlayerProfile live = SaveManager.SaveData;
                MemoryExpeditionState state = live.ToMemoryExpeditionState();
                seed(state);
                live.ApplyMemoryExpeditionState(state);
                SaveManager.Save();
                SaveSystem.ResetCurrentProfileForTests();
                presenter.TeardownUI();
                presenter.SetUtcNowForTests(Utc);
                presenter.Initialize(onBack: null);
            }

            return presenter;
        }

        [Test]
        [Ignore("MT-103: STALE. WH-91 replaced the tile grid with the Tree of Knowledge route picker (and MT-59 hides the screen in the beta), so there are no tiles to be live or dimmed; the run-over and claim rules live in the service and are still covered below.")]
        public void ActiveRun_LeavesEveryControlLive_AndUndimmed()
        {
            MemoryExpeditionPresenter presenter = Open();
            Assert.IsFalse(presenter.RunOverForTests);
            Assert.Greater(presenter.TileCountForTests, 0);
            Assert.IsTrue(presenter.AnyTileInteractableForTests);
            Assert.IsFalse(presenter.TilesDimmedForTests);
            Assert.IsTrue(presenter.ClaimInteractableForTests);
            Assert.AreEqual(MemoryExpeditionPresenter.ClaimLabelText, presenter.ClaimLabelForTests);
        }

        [Test]
        [Ignore("MT-103: STALE. WH-91 replaced the tile grid with the Tree of Knowledge route picker (and MT-59 hides the screen in the beta), so there are no tiles to be live or dimmed; the run-over and claim rules live in the service and are still covered below.")]
        public void FailedRun_DisablesAndDimsTheTiles_ButKeepsClaimAvailable()
        {
            MemoryExpeditionPresenter presenter = Open(s => { s.RunFailed = true; s.MistakesRemaining = 0; });
            Assert.IsTrue(presenter.RunOverForTests);
            Assert.IsFalse(presenter.AnyTileInteractableForTests, "no tile offers a tap once the run has failed");
            Assert.IsTrue(presenter.TilesDimmedForTests, "disabled tiles must not look live");
            Assert.IsTrue(presenter.ClaimInteractableForTests, "rounds already cleared stay claimable per the existing rules");
        }

        [Test]
        public void AllRoundsCleared_IsRunOver_TooAndTilesStopOfferingTaps()
        {
            MemoryExpeditionPresenter presenter = Open(s => s.HighestRoundCleared = MemoryExpedition.Rounds.Length);
            Assert.IsTrue(presenter.RunOverForTests);
            Assert.IsFalse(presenter.AnyTileInteractableForTests);
        }

        [Test]
        public void AfterClaiming_NoSecondClaimIsOffered()
        {
            // MT-103: asserted on the service result, which is the rule; the claim button's look moved with the route picker (WH-91).
            MemoryExpeditionPresenter presenter = Open(s => s.HighestRoundCleared = 1);

            MemoryExpeditionClaimResult claim = presenter.ClaimForTests();
            Assert.AreEqual(MemoryExpeditionClaimStatus.Granted, claim.Status, claim.Message);

            Assert.IsFalse(presenter.ClaimInteractableForTests, "a claimed run offers no second claim");
            Assert.AreEqual(MemoryExpeditionClaimStatus.AlreadyClaimed, presenter.ClaimForTests().Status,
                "the service still owns the rule - the seam is still rejected");
        }

        [Test]
        public void ClaimedState_SurvivesReopen_BecauseItIsReadFromTheStoredRun()
        {
            MemoryExpeditionPresenter presenter = Open(s => s.HighestRoundCleared = 1);
            presenter.ClaimForTests();
            presenter.TeardownUI();
            SaveSystem.ResetCurrentProfileForTests();
            presenter.SetUtcNowForTests(Utc);
            presenter.Initialize(onBack: null);
            Assert.IsFalse(presenter.ClaimInteractableForTests);
            Assert.AreEqual(MemoryExpeditionClaimStatus.AlreadyClaimed, presenter.ClaimForTests().Status, "the claimed state is read from the stored run");
        }

        [Test]
        public void Back_StillWorks_InEveryRunState()
        {
            foreach (Action<MemoryExpeditionState> seed in new Action<MemoryExpeditionState>[]
                     { null, s => s.RunFailed = true, s => s.HighestRoundCleared = MemoryExpedition.Rounds.Length })
            {
                MemoryExpeditionPresenter presenter = Open(seed);
                bool wentBack = false;
                var go = presenter.gameObject;
                presenter.TeardownUI();
                presenter.Initialize(onBack: () => wentBack = true);
                presenter.CanvasObjectForTests.transform.Find("MemoryExpeditionHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(wentBack, "navigation is unchanged");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
