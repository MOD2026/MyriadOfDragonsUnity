using System.IO;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-81: the hub's Back fires once however fast it is pressed, and a Shop Gems overlay never outlives the Shop (the leftover overlay was the second "Back" the smoke route picked). Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class HubBackTests
    {
        private GameObject _go;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHubBack_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            ReviewBuild.SetOverrideForTests(null);
            if (_go != null) Object.DestroyImmediate(_go);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            foreach (GameObject g in Object.FindObjectsOfType<GameObject>()) if (g != null && g.name == "ShopGemsHost") Object.DestroyImmediate(g);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void PressingTheHubBackTwiceQuickly_FiresOnce_AndLeavesHomeShown()
        {
            _go = new GameObject("HubBackHome");
            var home = _go.AddComponent<HomePagePresenter>();
            home.OpenActivitiesHubForTests();
            GameObject hub = home.TabHubObjectForTests;
            Assert.IsNotNull(hub);
            Button back = hub.transform.Find("Btn_Back").GetComponent<Button>();

            back.onClick.Invoke();
            back.onClick.Invoke();      // the second press arrives before the hub canvas is gone from the player's point of view

            Assert.AreEqual(1, home.HubBackCountForTests, "one Back, not two");
            Assert.IsNull(home.TabHubObjectForTests);
        }

        [Test]
        public void TheShopGemsOverlay_GoesWithTheShop()
        {
            _go = new GameObject("ShopGemsHome");
            var shop = _go.AddComponent<ShopPresenter>();
            shop.Initialize(new PlayerProfile(), onBackToHome: null);
            shop.OpenGemsOverlay();
            Assert.IsTrue(shop.GemsOverlayOpenForTests);
            Assert.IsNotNull(GameObject.Find("ShopGemsCanvas"));

            shop.TeardownUI();

            Assert.IsFalse(shop.GemsOverlayOpenForTests);
            Assert.IsNull(GameObject.Find("ShopGemsCanvas"), "no overlay is left over the next screen");
        }

        [Test]
        public void ASecondTapOnGems_DoesNotStackASecondOverlay()
        {
            _go = new GameObject("ShopGemsTwice");
            var shop = _go.AddComponent<ShopPresenter>();
            shop.Initialize(new PlayerProfile(), onBackToHome: null);
            shop.OpenGemsOverlay();
            shop.OpenGemsOverlay();
            int canvases = 0;
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c.name == "ShopGemsCanvas") canvases++;
            Assert.AreEqual(1, canvases);
        }
    }
}
