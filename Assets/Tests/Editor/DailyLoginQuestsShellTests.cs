using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class DailyLoginQuestsShellTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsDailyLogin_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        [Test]
        public void OpenValues_KeepPausedStreakCopy_AndThreeQuestSlots()
        {
            Assert.AreEqual("PAUSED — STREAK NOT RESET", DailyLoginQuestsOpenValues.StreakPausedCopy);
            Assert.AreEqual(3, DailyLoginQuestsOpenValues.DailyQuestSlots);
            Assert.IsTrue(DailyLoginQuestsOpenValues.AreRewardsConfigured);
            Assert.AreEqual(DailyLoginQuestsService.LoginDay(0).Gold, DailyLoginQuestsOpenValues.LoginRewardAmount);
            Assert.AreEqual(DailyLoginQuestsService.QuestGold, DailyLoginQuestsOpenValues.QuestRewardAmount);
        }

        [Test]
        public void Presenter_ShowsReadyStatus_AndClaimsApply()
        {
            var go = new GameObject("DailyLoginHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);

            Assert.IsTrue(DailyLoginQuestsUiLibrary.HasDailyLoginQuestsV1Pack);
            GameObject canvas = presenter.CanvasObjectForTests;
            // 2026-09-29: the approved shell art (daily_login_quests_landscape_v1, = 05_daily_login_quests.png) is bound
            // first now, ahead of the older (unapproved) registered-backdrop pair.
            // MS-33 (24fb5b5b): the Quests screen binds the kit backdrop (green flames), not the old baked shell
            Assert.NotNull(canvas.transform.Find("Background")?.GetComponent<Image>()?.sprite, "A backdrop is bound.");
            StringAssert.Contains("READY", presenter.StatusTextForTests);
            Assert.NotNull(canvas.transform.Find("DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_5"));
            Assert.NotNull(canvas.transform.Find("DailyQuestsPanel/QuestRow_2/Btn_Claim"));
            // MS-45 (fb5f322c): no quest slot is "claim login" any more (the login has its own track); every row carries real copy
            Assert.IsFalse(string.IsNullOrWhiteSpace(canvas.transform.Find("DailyQuestsPanel/QuestRow_0/QuestCopy")?.GetComponent<Text>()?.text));
            StringAssert.Contains("gold",
                canvas.transform.Find("DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_0/RewardAmount")?.GetComponent<Text>()?.text?.ToLowerInvariant());
            Assert.IsNull(canvas.transform.Find("DailyLoginHeader/WalletLine"),
                "Daily Login is a secondary screen: no wallet strip (final wallet rule).");

            DailyLoginQuestClaimResult login = presenter.ClaimLoginForTests(0);
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, login.Status);
            // a quest claims only once its goal is met (MS-73): refused before, applied after the matches are played
            Assert.AreEqual(DailyLoginQuestClaimStatus.NotComplete, presenter.ClaimQuestForTests(0).Status);
            MyriadOfDragons.Data.SaveManager.SaveData.totalMatches += 50; MyriadOfDragons.Data.SaveManager.SaveData.totalWins += 50;
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, presenter.ClaimQuestForTests(0).Status);
        }

        [Test]
        public void Home_LoginButton_OpensDailyLogin_AndBackReturnsHome()
        {
            // MS-30 (5c1d79cb) removed the tabbed hub: Quests is its own destination (Home opens it directly).
            var go = new GameObject("HomeDailyLoginReach");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            home.OpenDailyLoginQuestsForTests();
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find(DailyLoginQuestsPresenter.CanvasName));

            Button back = GameObject.Find(DailyLoginQuestsPresenter.CanvasName).transform
                .Find("DailyLoginHeader/Btn_Back")?.GetComponent<Button>();
            back.onClick.Invoke();
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(go.GetComponent<DailyLoginQuestsPresenter>());
        }

        [Test]
        public void RealClaim_EmitsAModeRewardClaimedTelemetryEvent()
        {
            // Real retention-telemetry wiring check (register: "Retention telemetry architecture
            // - LOCKED" / dispatch "wire the actual emit calls into real gameplay call sites").
            // Daily Login/Quests rewards are already configured (AreRewardsConfigured == true, see
            // OpenValues_KeepPausedStreakCopy_AndThreeQuestSlots above), so this exercises the REAL
            // Applied path end to end, not a simulated one.
            var go = new GameObject("DailyLoginTelemetryHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<DailyLoginQuestsPresenter>();
            var fakeGateway = new FakeRetentionTelemetryGateway();
            var telemetryScratchDir = Path.Combine(Path.GetTempPath(), "MoDDailyLoginTelemetry_" + System.Guid.NewGuid().ToString("N"));
            var outbox = new RetentionTelemetryOutbox(fakeGateway, telemetryScratchDir);
            presenter.Initialize(onBackToHome: null, telemetryOutbox: outbox);

            DailyLoginQuestClaimResult login = presenter.ClaimLoginForTests(0);
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, login.Status, "Setup: expected a real successful claim.");

            Assert.AreEqual(1, fakeGateway.SentEvents.Count, "A real successful claim must emit exactly one telemetry event.");
            Assert.AreEqual(RetentionTelemetryEvents.EventTypeModeRewardClaimed, fakeGateway.SentEvents[0].eventType);
            Assert.AreEqual("daily_login_quests", fakeGateway.SentEvents[0].mode);
            Assert.AreEqual(0, outbox.QueuedEventsForTests.Count, "A successfully-sent event must not remain queued.");

            if (Directory.Exists(telemetryScratchDir)) Directory.Delete(telemetryScratchDir, recursive: true);
        }

        [Test]
        public void RefusedClaim_NeverEmitsTelemetry()
        {
            // Real negative check - a claim that does NOT actually succeed (already claimed,
            // not complete, etc.) must never be reported to analytics as a real reward claim.
            var go = new GameObject("DailyLoginTelemetryRefuseHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<DailyLoginQuestsPresenter>();
            var fakeGateway = new FakeRetentionTelemetryGateway();
            var telemetryScratchDir = Path.Combine(Path.GetTempPath(), "MoDDailyLoginTelemetryRefuse_" + System.Guid.NewGuid().ToString("N"));
            var outbox = new RetentionTelemetryOutbox(fakeGateway, telemetryScratchDir);
            presenter.Initialize(onBackToHome: null, telemetryOutbox: outbox);

            presenter.ClaimLoginForTests(0);
            DailyLoginQuestClaimResult secondAttempt = presenter.ClaimLoginForTests(0);
            Assert.AreNotEqual(DailyLoginQuestClaimStatus.Applied, secondAttempt.Status, "Setup: second claim of the same slot must refuse.");

            Assert.AreEqual(1, fakeGateway.SentEvents.Count, "Only the first, real successful claim should have emitted telemetry.");

            if (Directory.Exists(telemetryScratchDir)) Directory.Delete(telemetryScratchDir, recursive: true);
        }
    }
}
