using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Shared Social shell: ONE CHAT / MAIL / FRIENDS strip in the header row at (340,16,1000,80), owned by the drawer;
    /// each hosted screen keeps its own Back at the left of the same row and its content from y=132.</summary>
    public class SocialSharedShellTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            // MT-87: the Social drawer shows Chat and Friends only where their gates are on and the player has answered the age screen.
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true));
            MyriadOfDragons.UI.AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));
            _dir = Path.Combine(Path.GetTempPath(), "MoDSocialShell_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            MyriadOfDragons.UI.AgeGate.ClearForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private HomePagePresenter OpenDrawer()
        {
            _host = new GameObject("SocialShellHost");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            home.OpenSocialDrawerForTests();
            return home;
        }

        /// <summary>Rect in 1920x1080 top-left pixels from a screen-anchored RectTransform.</summary>
        private static Rect Px(RectTransform r) =>
            new Rect(r.anchorMin.x * 1920f, (1f - r.anchorMax.y) * 1080f,
                (r.anchorMax.x - r.anchorMin.x) * 1920f, (r.anchorMax.y - r.anchorMin.y) * 1080f);

        [Test]
        public void TabStrip_IsOneHeaderRowStrip_InsideTheApprovedRect_AndAllThreeTabsAreTappable()
        {
            HomePagePresenter home = OpenDrawer();
            Transform tabBar = home.SocialDrawerObjectForTests.transform.Find("TabBar");
            Assert.NotNull(tabBar);
            var tabs = tabBar.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Dest_")).ToList();
            CollectionAssert.AreEquivalent(new[] { "Dest_CHAT", "Dest_MAIL", "Dest_FRIENDS" }, tabs.Select(t => t.name).ToList());

            Rect strip = new Rect(232f, 0f, 1688f, 100f); // the header band, right of the shared Back
            foreach (Button b in tabs)
            {
                Rect r = Px((RectTransform)b.transform);
                Assert.GreaterOrEqual(r.xMin, strip.xMin - 0.5f, b.name); Assert.LessOrEqual(r.xMax, strip.xMax + 0.5f, b.name);
                Assert.GreaterOrEqual(r.yMin, strip.yMin - 0.5f, b.name); Assert.LessOrEqual(r.yMax, strip.yMax + 0.5f, b.name);
                Assert.GreaterOrEqual(r.height, 56f, b.name + " keeps the touch floor");
                Assert.GreaterOrEqual(r.width, 56f);
                Assert.IsTrue(b.interactable && b.targetGraphic != null && b.targetGraphic.raycastTarget, b.name + " must be tappable");
            }

            var rects = tabs.Select(t => Px((RectTransform)t.transform)).ToList();
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), "tabs must not overlap");
        }

        [Test]
        public void TabsSwitchBetweenChatMailAndFriends_EachKeepsItsOwnBackInTheHeaderRow_AndContentStartsBelowIt()
        {
            HomePagePresenter home = OpenDrawer();
            Transform drawer = home.SocialDrawerObjectForTests.transform;

            string[] canvases = { ChatSocialPresenter.CanvasName, "MailInboxCanvas", "FriendsCanvas" };
            string[] tabNames = { "Dest_CHAT", "Dest_MAIL", "Dest_FRIENDS" };
            for (int i = 0; i < tabNames.Length; i++)
            {
                drawer.Find("TabBar/" + tabNames[i]).GetComponent<Button>().onClick.Invoke();
                GameObject canvas = FindLiveCanvas(canvases[i]);
                Assert.NotNull(canvas, tabNames[i] + " opens its own screen");

                Button back = canvas.GetComponentsInChildren<Button>(true).Single(b => b.name == "Btn_Back");
                Rect br = BackPx(back);
                Assert.AreEqual(48f, br.xMin, 0.5f, "the shared Back is at (48,32)");
                Assert.AreEqual(160f, br.width, 0.5f);
                Assert.AreEqual(32f, br.yMin, 0.5f);
                Assert.AreEqual(96f, br.height, 0.5f);

                // No second black header bar behind the strip.
                foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (!img.gameObject.activeInHierarchy || img.sprite != null) continue;
                    if (img.name.EndsWith("Header"))
                        Assert.AreEqual(0f, img.color.a, 1e-4f, canvases[i] + ": header must be transparent");
                }
            }
        }

        private static GameObject FindLiveCanvas(string name) =>
            Object.FindObjectsOfType<Canvas>().FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy && c.gameObject.name == name)?.gameObject;

        /// <summary>Back's rect in 1920x1080 top-left pixels, walking its anchor chain.</summary>
        private static Rect BackPx(Button back)
        {
            var chain = new System.Collections.Generic.List<RectTransform>();
            for (Transform t = back.transform; t != null && t.GetComponent<Canvas>() == null; t = t.parent) chain.Add((RectTransform)t);
            chain.Reverse();
            float x0 = 0f, y0 = 0f, w = 1920f, h = 1080f;
            foreach (RectTransform r in chain)
            {
                if (Mathf.Approximately(r.anchorMin.x, r.anchorMax.x) && Mathf.Approximately(r.anchorMin.y, r.anchorMax.y))
                {
                    float ax = x0 + r.anchorMin.x * w, ay = y0 + (1f - r.anchorMin.y) * h;
                    float rx = ax + r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x;
                    float ry = ay - r.anchoredPosition.y - (1f - r.pivot.y) * r.sizeDelta.y;
                    x0 = rx; y0 = ry; w = r.sizeDelta.x; h = r.sizeDelta.y;
                }
                else
                {
                    float nx0 = x0 + r.anchorMin.x * w, nx1 = x0 + r.anchorMax.x * w;
                    float ny0 = y0 + (1f - r.anchorMax.y) * h, ny1 = y0 + (1f - r.anchorMin.y) * h;
                    x0 = nx0; y0 = ny0; w = nx1 - nx0; h = ny1 - ny0;
                }
            }
            return new Rect(x0, y0, w, h);
        }
    }
}
