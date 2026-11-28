using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class DailyLoginQuestsClaimedStateTests
    {
        private GameObject _host;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsDailyLoginClaimed_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private DailyLoginQuestsPresenter Open()
        {
            _host = new GameObject("DailyLoginClaimedStateHost");
            var presenter = _host.AddComponent<DailyLoginQuestsPresenter>();
            presenter.Initialize(onBackToHome: null);
            return presenter;
        }

        [Test]
        public void ClaimedQuest_DisablesAndRemovesClaimRaycast_WithoutMovingRow()
        {
            DailyLoginQuestsPresenter presenter = Open();
            Transform claimTransform = presenter.CanvasObjectForTests.transform.Find(
                "DailyQuestsPanel/QuestRow_0/Btn_Claim");
            Assert.NotNull(claimTransform);
            Button button = claimTransform.GetComponent<Button>();
            Image image = claimTransform.GetComponent<Image>();
            Rect before = button.GetComponent<RectTransform>().rect;
            // MS-73 (315b07a1): a quest's CLAIM is live only while the quest is claimable; an incomplete quest shows it dimmed
            Assert.IsFalse(button.interactable, "An incomplete quest's claim control is not live.");
            Assert.IsFalse(image.raycastTarget, "An incomplete quest's claim control owns no raycast.");

            // Play the matches: every quest becomes ready (a refresh runs with any claim; the login claim is the harmless trigger).
            MyriadOfDragons.Data.SaveManager.SaveData.totalMatches += 50; MyriadOfDragons.Data.SaveManager.SaveData.totalWins += 50;
            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, presenter.ClaimLoginForTests(0).Status);
            Assert.IsTrue(button.interactable, "A ready quest must remain claimable.");
            Assert.IsTrue(image.raycastTarget, "A ready claim control must own its raycast.");
            Assert.IsFalse(PresentationControlState.IsDimmed(button.gameObject), "A ready control looks live.");

            Assert.AreEqual(DailyLoginQuestClaimStatus.Applied, presenter.ClaimQuestForTests(0).Status);

            Assert.IsFalse(button.interactable, "A claimed quest must not still look tappable.");
            Assert.IsFalse(image.raycastTarget, "A claimed control must no longer own a raycast.");
            Assert.IsTrue(PresentationControlState.IsDimmed(button.gameObject),
                "A claimed control must be visibly non-actionable, not just disabled.");
            Assert.IsFalse(button.GetComponent<CanvasGroup>().blocksRaycasts, "A claimed control blocks no raycasts at all.");
            Assert.IsFalse(claimTransform.Find("Text").GetComponent<Text>().raycastTarget, "Its label no longer takes taps.");
            Transform other = presenter.CanvasObjectForTests.transform.Find("DailyQuestsPanel/QuestRow_1/Btn_Claim");
            Assert.IsTrue(other.GetComponent<Image>().raycastTarget, "An unclaimed row keeps its raycast.");
            Assert.IsTrue(other.GetComponent<Button>().interactable, "Other unclaimed rows stay live.");
            Assert.IsFalse(PresentationControlState.IsDimmed(other.gameObject), "Other unclaimed rows are not dimmed.");
            StringAssert.StartsWith("CLAIM", claimTransform.Find("Text").GetComponent<Text>().text, "Label copy is unchanged (CLAIM / CLAIMED).");
            Assert.AreEqual(before, button.GetComponent<RectTransform>().rect,
                "Claim-state correction must not move or resize the existing row.");
        }

        [Test]
        public void ReopenAndTeardown_LeavesOneCanvasAndNoStaleCanvas()
        {
            DailyLoginQuestsPresenter presenter = Open();
            presenter.Initialize(onBackToHome: null);

            Assert.AreEqual(1, Object.FindObjectsOfType<Canvas>()
                .Count(canvas => canvas.name == DailyLoginQuestsPresenter.CanvasName));

            presenter.TeardownUI();

            Assert.IsNull(presenter.CanvasObjectForTests);
            Assert.IsNull(GameObject.Find(DailyLoginQuestsPresenter.CanvasName));
        }

        [Test]
        public void DecorativeBackground_RemainsNonRaycastable_AndControlsStayInsideDesignCanvas()
        {
            DailyLoginQuestsPresenter presenter = Open();
            GameObject canvas = presenter.CanvasObjectForTests;
            Assert.IsFalse(canvas.transform.Find("Background").GetComponent<Image>().raycastTarget);

            foreach (Button button in canvas.GetComponentsInChildren<Button>(true))
            {
                RectTransform rect = button.GetComponent<RectTransform>();
                Assert.GreaterOrEqual(rect.anchorMin.x, 0f);
                Assert.GreaterOrEqual(rect.anchorMin.y, 0f);
                Assert.LessOrEqual(rect.anchorMax.x, 1f);
                Assert.LessOrEqual(rect.anchorMax.y, 1f);
            }
        }
    }
}
