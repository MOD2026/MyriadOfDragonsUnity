using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// The approved Daily Login/Quests shell bakes its own section titles; the runtime must not draw the
    /// same words over them. Static titles are suppressed (component kept, disabled) while every dynamic
    /// state text stays visible and non-empty.
    /// </summary>
    public class DailyLoginQuestsBakedTitleTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDDailyBaked_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            // These pin the baked-shell fallback path (used only when the registered backdrop is not imported).
            DailyLoginQuestsPresenter.BackdropAvailableOverrideForTests = false;
        }

        [TearDown]
        public void TearDown()
        {
            DailyLoginQuestsPresenter.BackdropAvailableOverrideForTests = null;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Transform Open()
        {
            _host = new GameObject("DailyBakedTitleHost");
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBackToHome: null);
            return p.CanvasObjectForTests.transform;
        }

        [Test]
        public void ShellBound_ControlsAreTransparentHitRegions_NoSecondLabelOrFrame()
        {
            Transform canvas = Open();
            Transform back = canvas.Find("DailyLoginHeader/Btn_Back");
            Assert.IsNotNull(back);
            // MS-33: the screen wears the shared Back button (one label of its own), not a transparent hit region over a baked BACK
            Assert.LessOrEqual(back.GetComponentsInChildren<Text>(true).Length, 1, "no second BACK label");
            for (int i = 0; i < 6; i++)
            {
                Transform well = canvas.Find("DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_" + i);
                Assert.IsNotNull(well, "LoginWell_" + i);
                Assert.AreEqual(0f, well.GetComponent<Image>().color.a, 0.01f, "the well is an (almost) invisible hit region over its kit card");
                Assert.IsNull(well.Find("DayIndexPlate"), "baked badge already says DAY n");
            }
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
            {
                if (!t.enabled) continue;
                Assert.IsFalse(t.text.Contains("[") || t.text.Contains("runtime"), t.name + ": " + t.text);
                if (t.GetComponentInParent<Button>() != null) continue;
                Assert.IsFalse(t.text.Contains("[") || t.text.Contains("runtime"), t.name + ": " + t.text);
                Assert.IsFalse(t.raycastTarget, t.name + " text must not block the controls beneath");
            }
        }

        [Test]
        public void StaticTitles_ThatTheShellArtAlreadyBakes_AreSuppressed_NotDrawnTwice()
        {
            Assert.IsTrue(DailyLoginQuestsUiLibrary.HasDailyLoginQuestsV1Pack, "Setup: the approved shell art is present.");
            Transform canvas = Open();

            // MS-40 / MS-33 (f927d1c1, 24fb5b5b): the kit panels bake no titles; the runtime draws each section title ONCE (QUESTS over the plaque, DAILY LOGIN, DAILY QUESTS)
            Assert.AreEqual("QUESTS", canvas.Find("DailyLoginPanel/Header")?.GetComponent<Text>()?.text, "The screen title is drawn on the plaque.");
            foreach (string title in new[] { "QUESTS", "DAILY LOGIN", "DAILY QUESTS" })
                Assert.AreEqual(1, canvas.GetComponentsInChildren<Text>(false).Count(t => t.enabled && t.text == title), title + " is drawn exactly once.");
        }

        [Test]
        public void DynamicStateText_StaysVisibleAndNonEmpty()
        {
            Transform canvas = Open();
            foreach (string path in new[] { "DailyQuestsPanel/QuestRow_0/QuestCopy", "DailyQuestsPanel/QuestRow_1/QuestCopy",
                                            "DailyQuestsPanel/QuestRow_2/QuestCopy", "DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_0/RewardAmount" })
            {
                Text t = canvas.Find(path)?.GetComponent<Text>();
                Assert.IsNotNull(t, path);
                Assert.IsTrue(t.enabled, path + " is dynamic state and stays drawn.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(t.text), path + " must not be empty.");
            }
            Assert.IsFalse(string.IsNullOrWhiteSpace(_host.GetComponent<DailyLoginQuestsPresenter>().StatusTextForTests));
        }

        [Test]
        public void ControlsAreUnchanged_BackLoginWellsAndClaimButtonsRemain()
        {
            Transform canvas = Open();
            Assert.IsNotNull(canvas.Find("DailyLoginHeader/Btn_Back"));
            Assert.AreEqual(3, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Claim"));
        }
        [Test]
        public void QuestProgressBar_FillTracksRealProgress_NotAStaticFullBlock()
        {
            Transform canvas = Open();
            RectTransform fill0 = (RectTransform)canvas.Find("DailyQuestsPanel/QuestRow_0/ProgressBar/ProgressFill");
            Assert.IsNotNull(fill0, "The bar has a fill child.");
            Assert.AreEqual(0f, fill0.anchorMax.x, 1e-5f, "0/1 progress must read as empty, not full.");

            var presenter = _host.GetComponent<DailyLoginQuestsPresenter>();
            // MS-45 (fb5f322c): quest 0 is a play / win goal now (not "claim today's login"); play enough matches and the bar fills
            MyriadOfDragons.Data.SaveManager.SaveData.totalMatches += 50; MyriadOfDragons.Data.SaveManager.SaveData.totalWins += 50;
            presenter.ClaimLoginForTests(0);   // any claim refreshes the screen
            Assert.AreEqual(1f, fill0.anchorMax.x, 1e-5f, "A met goal fills the bar.");
            Text copy = canvas.Find("DailyQuestsPanel/QuestRow_0/ProgressCopy").GetComponent<Text>();
            StringAssert.StartsWith(copy.text.Split('/')[0].Trim(), copy.text, "The progress copy reads n / target.");
            Assert.AreEqual(copy.text.Split('/')[0].Trim(), copy.text.Split('/')[1].Trim(), "A met goal reads target / target.");
        }
        [Test]
        public void ClaimedToday_LoginWellsStopLookingAndBeingTappable_CopyAndRewardsUnchanged()
        {
            Transform canvas = Open();
            var presenter = _host.GetComponent<DailyLoginQuestsPresenter>();
            string[] rewardsBefore = new string[MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount];
            Assert.AreEqual(1, Enumerable.Range(0, MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount).Count(k => canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{k}").GetComponent<Button>().interactable), "Before claiming, exactly today's card is live.");
            for (int i = 0; i < MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount; i++)
            {
                Button well = canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}").GetComponent<Button>();
                // CR-183.1b: locked cards remain readable; only today's card is interactable.
                Assert.IsFalse(PresentationControlState.IsDimmed(well.gameObject), $"LoginWell_{i}: locked cards are not dimmed to near-black.");
                Color wellColor = well.targetGraphic != null ? well.targetGraphic.color : Color.white;
                Assert.IsTrue(wellColor.r >= 0.25f || wellColor.g >= 0.25f || wellColor.b >= 0.25f, $"LoginWell_{i}: readable minimum brightness.");
                rewardsBefore[i] = canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}/RewardAmount").GetComponent<Text>().text;
            }

            Assert.AreEqual(MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, presenter.ClaimLoginForTests(0).Status);

            for (int i = 0; i < MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount; i++)
            {
                Button well = canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}").GetComponent<Button>();
                Assert.IsFalse(well.interactable, $"LoginWell_{i} cannot claim again today.");
                Assert.IsFalse(well.targetGraphic.raycastTarget, $"LoginWell_{i} no longer owns a raycast.");
                Assert.IsTrue(PresentationControlState.IsDimmed(well.gameObject), $"LoginWell_{i} is visibly non-actionable.");
                Text reward = canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}/RewardAmount").GetComponent<Text>();
                Assert.IsTrue(reward.enabled);
                Assert.AreEqual(rewardsBefore[i].TrimEnd('*'), reward.text.TrimEnd('*'), "Reward amounts are unchanged.");
            }
            Assert.IsFalse(string.IsNullOrWhiteSpace(presenter.StatusTextForTests), "The status line still reports the claim result.");
            Assert.IsNotNull(canvas.Find("DailyQuestsPanel/QuestRow_0/Btn_Claim"), "The quest claim control is unchanged by the login claim.");
        }
        [Test]
        public void PausedStreak_ShowsTheApprovedCopy_AsRuntimeText_NonRaycast_ShellUntouched()
        {
            var profile = new PlayerProfile { lastLoginClaimUtcDate = System.DateTime.UtcNow.Date.AddDays(-5).ToString("yyyy-MM-dd") };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            Transform canvas = Open();
            Text status = canvas.Find("DailyLoginPanel/StreakStatusBar/StreakStatus").GetComponent<Text>();
            Assert.AreEqual("PAUSED — STREAK NOT RESET", status.text, "Approved paused-state copy, runtime-owned.");
            Assert.IsTrue(status.enabled && status.gameObject.activeInHierarchy && status.color.a > 0f, "Visible.");
            Assert.IsFalse(status.raycastTarget, "State copy never owns a tap.");
            Image bar = canvas.Find("DailyLoginPanel/StreakStatusBar").GetComponent<Image>(); // MS-33: the bar is a plain container; its plate is a child
            Assert.IsTrue(bar == null || !bar.raycastTarget, "Status bar is non-raycast.");
            StringAssert.DoesNotContain("[runtime]", status.text);

            // Login wells stay live (not claimed today) and keep their rewards.
            Assert.AreEqual(1, Enumerable.Range(0, MyriadOfDragons.Season.DailyLoginQuestsService.LoginWellCount).Count(i => canvas.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}").GetComponent<Button>().interactable), "Today's card is live.");
        }
    }
}
