using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Two measured Home defects: (1) [retired with the Home feed: the Welcome card] and (2) the translucent identity plate let the approved art's
    /// baked "DRAGONLORD / House Veylorn" text show through beside the runtime player name.
    /// </summary>
    public class HomeWelcomeAndIdentityRegressionTests
    {
        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHomeWelcome_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private Transform BuildHome()
        {
            _host = new GameObject("HomeWelcomeHarness");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            return home.HomeCanvasObjectForTests.transform;
        }

        [Test]
        public void CoversHideEveryBakedMockValue_AreOpaque_NonRaycast_AndDrawBelowTheLiveText()
        {
            Transform canvas = BuildHome();
            Transform topHud = canvas.Find("TopHud");
            foreach (HomeArtBoundLayout.Cover c in HomeArtBoundLayout.Covers)
            {
                Transform cover = topHud.Find(c.Name);
                Assert.IsNotNull(cover, c.Name);
                Graphic g = cover.GetComponent<Graphic>();
                Assert.IsFalse(g.raycastTarget, c.Name + " must not take input");
                if (cover.GetComponent<Image>() != null) Assert.AreEqual(1f, cover.GetComponent<Image>().color.a, 1e-5f, c.Name + " must be opaque or the mock value shows through");
            }
            foreach (string live in new[] { "PlayerName", "PlayerLevelRole", "PlayerLevel", "HudValue_Gold", "HudValue_Gems", "HudValue_Stamina", "HudValue_Materials" })
            {
                Transform t = topHud.Find(live);
                Assert.IsNotNull(t, live);
                foreach (HomeArtBoundLayout.Cover c in HomeArtBoundLayout.Covers)
                    Assert.Greater(t.GetSiblingIndex(), topHud.Find(c.Name).GetSiblingIndex(), live + " must draw above cover " + c.Name);
                Assert.IsFalse(t.GetComponent<Text>().raycastTarget, live);
            }
        }

        [Test]
        public void LiveText_ShowsRealProfileValues_NeverTheArtworkMockNumbers()
        {
            SaveManager.Load();
            SaveManager.SaveData.playerName = "Aria";
            SaveManager.SaveData.gold = 1234;
            SaveManager.SaveData.gems = 56;
            SaveManager.SaveData.constructionMaterials = 7;
            Transform topHud = BuildHome().Find("TopHud");
            Assert.AreEqual("Aria", topHud.Find("PlayerName").GetComponent<Text>().text);
            Assert.AreEqual(WalletFormat.Number(1234), topHud.Find("HudValue_Gold").GetComponent<Text>().text);
            Assert.AreEqual("56", topHud.Find("HudValue_Gems").GetComponent<Text>().text);
            Assert.AreEqual(WalletFormat.Number(7), topHud.Find("HudValue_Materials").GetComponent<Text>().text);
            StringAssert.StartsWith("Avatar L", topHud.Find("PlayerLevelRole").GetComponent<Text>().text);
            foreach (string mock in new[] { "128.4K", "84.7K", "6,250", "9,310", "Dragonlord", "Veylorn", "42" })
                foreach (Text t in topHud.GetComponentsInChildren<Text>(true))
                    StringAssert.DoesNotContain(mock, t.text);
        }

        [Test]
        public void FormatHudValue_UsesTheArtworksCompactStyle()
        {
            Assert.AreEqual("999", HomePagePresenter.FormatHudValue(999));
            Assert.AreEqual("9,999", HomePagePresenter.FormatHudValue(9999), "commas below 10,000 (the shared wallet format)");
            Assert.AreEqual("12.3K", HomePagePresenter.FormatHudValue(12345));
            Assert.AreEqual("128.4K", HomePagePresenter.FormatHudValue(128400));
            Assert.AreEqual("1.5M", HomePagePresenter.FormatHudValue(1500000));
        }

        [Test]
        public void IdentityHitArea_OpensTheAvatar_AndCoversTheCrestAndName()
        {
            Transform canvas = BuildHome();
            var identity = (RectTransform)canvas.Find("TopHud/IdentityRoot");
            Assert.IsTrue(identity.GetComponent<Button>().interactable);
            Rect r = HomeArtBoundLayout.ToCanvas(HomeArtBoundLayout.Identity.Src);
            Assert.LessOrEqual(r.xMin, 24f); Assert.LessOrEqual(r.yMin, 24f); Assert.GreaterOrEqual(r.yMax, 190f);
        }
    }
}
