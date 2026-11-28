using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>After 8fae4537 bound Gold/Gems/Stamina into the Shop shell's baked header wells through the shared wallet format: the wells are
    /// still the same decorative, non-interactive pills (8fae4537 changed only their text, never their input), and the Shop's real purchase and
    /// refill behaviour - the Buy hit region and the stamina ladder - is intact and drives those wells.</summary>
    public class ShopWalletWellsAndPurchaseTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDShopWells_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private ShopPresenter OpenShop(PlayerProfile profile)
        {
            _host = new GameObject("ShopWellsHost");
            var shop = _host.AddComponent<ShopPresenter>();
            shop.Initialize(profile, null, null, new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _dir));
            Canvas.ForceUpdateCanvases();
            return shop;
        }

        [Test]
        public void HeaderWells_AreDecorativePills_WithNoHitRegionOfTheirOwn_AsBefore()
        {
            SaveManager.Load();
            ShopPresenter shop = OpenShop(SaveManager.SaveData);
            Transform canvas = shop.CanvasObjectForTests.transform;

            foreach (string well in new[] { "GoldPill", "GemsPill", "StaminaPill" })
            {
                Transform t = canvas.GetComponentsInChildren<Transform>(true).First(x => x.name == well);
                Assert.IsNull(t.GetComponentInChildren<Button>(true), well + " never owned a Button; the shell wells only display the value");
                foreach (Graphic g in t.GetComponentsInChildren<Graphic>(true))
                    Assert.IsFalse(g.raycastTarget, well + " is decorative (non-raycast): " + g.name);
            }
        }

        [Test]
        public void BuyHitRegion_IsPresent_AndThePurchaseRefillsStaminaAndDrivesTheWells()
        {
            SaveManager.Load();
            PlayerProfile p = SaveManager.SaveData;
            p.gems = 500; p.stamina = 20; p.maxStamina = 100;
            ShopPresenter shop = OpenShop(p);
            Transform canvas = shop.CanvasObjectForTests.transform;

            Button buy = canvas.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Buy");
            Assert.IsNotNull(buy, "the Buy hit region still exists");
            Assert.IsTrue(buy.targetGraphic != null && buy.targetGraphic.raycastTarget, "Buy owns its tap");

            int gemsBefore = p.gems, staminaBefore = p.stamina;
            string sku = ShopStaminaCatalog.SkuIdForGemCost(ShopStaminaCatalog.GemCosts[0]);
            Assert.IsTrue(shop.PurchaseForTests(sku), "the stamina refill purchase goes through");

            Assert.Less(p.gems, gemsBefore, "the refill is paid in gems");
            Assert.Greater(p.stamina, staminaBefore, "the refill grants stamina");
            Text Pill(string n) => canvas.GetComponentsInChildren<Transform>(true).First(x => x.name == n).GetComponentsInChildren<Text>(true).First(t => t.name == "ResourceValue");
            Assert.AreEqual(WalletFormat.Number(p.gems), Pill("GemsPill").text, "the Gems well shows the new balance through the shared format");
            Assert.AreEqual(WalletFormat.Stamina(p.stamina, p.maxStamina), Pill("StaminaPill").text, "the Stamina well shows the refilled value");
        }
    }
}
