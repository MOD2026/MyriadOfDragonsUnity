using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class MailShellTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsMailShell_" + System.Guid.NewGuid().ToString("N"));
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
        public void Presenter_BuildsArtShell()
        {
            var go = new GameObject("MailHarness");
            _spawned.Add(go);
            var presenter = go.AddComponent<MailInboxPresenter>();
            presenter.Initialize(onBack: null);

            GameObject canvas = presenter.CanvasObjectForTests;
            Assert.NotNull(canvas);

            Assert.IsTrue(MailInboxUiLibrary.HasMailInboxV1Pack);
            // MT-87: the registered Social backdrop replaced the old guild-shell raster; the relationship is "a backdrop sprite is bound", not its file name.
            StringAssert.Contains("Backdrop", canvas.transform.Find("Background")?.GetComponent<Image>()?.sprite?.name);
            Assert.NotNull(canvas.transform.Find("MessageList/MailRow_5"));
            // No attachments/rewards per the approved scope - the old placeholder CLAIM control no
            // longer exists at all, not merely refusing.
            Assert.IsNull(canvas.transform.Find("MessageDetail/Btn_ClaimAttachment"));
        }

        [Test]
        public void Home_MailButton_OpensShell_AndBackReturnsHome()
        {
            // Real reachability path since the Home IA rebuild - Mail is a tab inside the global
            // Social drawer, not a direct Home button. Chat is the drawer's default tab, so Mail
            // needs an explicit tab tap.
            var go = new GameObject("HomeMailReach");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            home.OpenSocialDrawerForTests();
            GameObject drawer = home.SocialDrawerObjectForTests;
            Assert.NotNull(drawer, "Setup: expected the Social drawer to open.");
            Button mailTab = drawer.transform.Find("TabBar/Dest_MAIL")?.GetComponent<Button>();
            Assert.NotNull(mailTab, "Setup: expected a MAIL tab in the Social drawer.");
            mailTab.onClick.Invoke();
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find(MailInboxPresenter.CanvasName));

            Button back = GameObject.Find(MailInboxPresenter.CanvasName).transform
                .Find("MailInboxHeader/Btn_Back")?.GetComponent<Button>();
            Assert.NotNull(back);
            back.onClick.Invoke();
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(go.GetComponent<MailInboxPresenter>());
            Assert.IsNull(home.SocialDrawerObjectForTests,
                "The sub-presenter's own Back button must close the whole drawer, not strand it empty.");
        }

    }
}
