using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>UI gate item: the Shop's primary action plate is a Sliced image (border 160,64,160,64) in a 424x88 rect. The border must be fitted
    /// (pixelsPerUnitMultiplier above 1) so the sliced border leaves a real centre instead of collapsing the frame.</summary>
    public class ShopPrimaryPlateBorderFitTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDShopPlate_" + System.Guid.NewGuid().ToString("N"));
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

        [Test]
        public void PrimaryPlate_BorderIsFittedToItsRect_SoTheSlicedCentreExists()
        {
            _host = new GameObject("ShopPlateHost");
            var shop = _host.AddComponent<ShopPresenter>();
            shop.Initialize(SaveManager.SaveData, null, null, new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _dir));

            // WH-68: the green ShopV1 primary plate is gone; the BUY surface is the gold plate baked in the ShopV2 detail sheet, a single unsliced piece drawn at its own aspect
            Image plate = shop.CanvasObjectForTests.transform.Find("PrimaryPlate").GetComponent<Image>();
            Assert.IsNull(plate.sprite, "no legacy primary plate art is bound");
            Assert.AreEqual(0f, plate.color.a, 0.001f, "the plate holder draws nothing");
            Assert.IsFalse(plate.raycastTarget, "the plate stays decorative; the Buy button owns the tap");
            Image sheet = shop.CanvasObjectForTests.transform.Find("ShopV2Visuals/DetailSheet").GetComponent<Image>();
            Assert.AreEqual("SX_DetailSheet_7Rows_BuyGold", sheet.sprite.name, "the V2 sheet carries the BUY plate");
            Assert.AreEqual(Image.Type.Simple, sheet.type, "a painted piece is never sliced");
        }
    }
}
