using System.Collections.Generic;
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
    /// Shop content-in-wells regression — empty bordered chrome from shell/tile art must be filled
    /// (icon/product art + copy + BUY label), and stamina Desc must never share CreateTextElement's
    /// center-anchor pile with BUY (the long-standing overlap bug).
    /// </summary>
    public class ShopLayoutContentTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // MT-87: the Stamina ladder needs the review-build switch (a store build refuses it until connected)
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MoDShopLayoutContent_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
            {
                if (c != null && c.name == "ShopCanvas")
                    Object.DestroyImmediate(c.gameObject);
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 500, stamina = 20, maxStamina = 100 };
            CollectionSchemaMigration.Apply(profile);
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            var go = new GameObject("ShopLayoutContentHarness");
            _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile ?? SaveManager.SaveData, onBackToHome: null);
            var canvas = GameObject.Find("ShopCanvas");
            if (canvas != null)
            {
                var cr = canvas.GetComponent<RectTransform>();
                cr.sizeDelta = new Vector2(1920f, 1080f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(cr);
            }
            return shop;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float xMin = c.Min(v => v.x), xMax = c.Max(v => v.x);
            float yMin = c.Min(v => v.y), yMax = c.Max(v => v.y);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        [Test]
        public void StaminaRows_AssignIconSprite_AndCopyDoesNotOverlapBuyLabel()
        {
            ShopPresenter shop = OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;

            foreach (int gemCost in ShopStaminaCatalog.GemCosts)
            {
                string id = ShopStaminaCatalog.SkuIdForGemCost(gemCost);
                Transform card = canvas.Find($"ShopGrid/ShopCard_{id}");
                Assert.IsNotNull(card, $"Missing stamina card {id}");

                Image icon = card.Find("StaminaIcon")?.GetComponent<Image>();
                Assert.IsNotNull(icon, $"{id}: StaminaIcon missing");
                Assert.IsNotNull(icon.sprite, $"{id}: empty circle — icon sprite never assigned");

                Text copy = card.Find("Copy")?.GetComponent<Text>();
                Text price = card.Find("Price")?.GetComponent<Text>();
                Assert.IsNotNull(copy, $"{id}: Copy well missing");
                Assert.IsNotNull(price, $"{id}: price label missing");
                Assert.IsNull(card.Find("Btn_Buy"), $"{id}: a catalogue tile selects; it must not own a BUY control");
                Assert.IsNull(card.Find("Desc"), $"{id}: legacy center-anchored Desc must be gone");
                Assert.IsNull(card.Find("Title"), $"{id}: legacy center-anchored Title must be gone");

                Rect copyRect = WorldRect(copy.rectTransform);
                Rect priceRect = WorldRect(price.rectTransform);
                Assert.IsFalse(copyRect.Overlaps(priceRect),
                    $"{id}: Copy {copyRect} overlaps price {priceRect}");
                Assert.IsNotNull(card.GetComponent<Button>(), $"{id}: tile must be a selectable Button");
            }
        }

        [Test]
        public void GemPackTiles_FillProductArtWell_AndOwnNoBuy_OnlyOnePrimaryBuyExists()
        {
            OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;

            int packCards = 0;
            foreach (Transform child in canvas.Find("ShopGrid"))
            {
                if (child.name.StartsWith("ShopCard_res_")) continue;
                if (!child.name.StartsWith("ShopCard_")) continue;
                packCards++;

                Image art = child.Find("ProductArt")?.GetComponent<Image>();
                Assert.IsNotNull(art, $"{child.name}: ProductArt missing");
                Assert.IsNotNull(art.sprite,
                    $"{child.name}: ProductArt well empty — product_art_* missing and fallbacks failed");

                Assert.IsNull(child.Find("Btn_Buy"), $"{child.name}: tiles must not own a BUY control");
                Assert.IsNull(child.Find("BuyPlate"), $"{child.name}: tiles must not draw a BUY plate");
            }

            int buyButtons = 0;
            foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
                if (b.name == "Btn_Buy") buyButtons++;
            Assert.AreEqual(1, buyButtons, "Exactly one primary BUY action must exist for the selected product.");

            Assert.Greater(packCards, 0, "Expected at least one gem-pack tile on the live Shop grid.");
        }

        [Test]
        public void PrimaryAction_FollowsSelection_AndLadderLocksNonNextTier()
        {
            ShopPresenter shop = OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            Button buy = canvas.Find("Btn_Buy").GetComponent<Button>();

            Assert.IsTrue(shop.SelectItemForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Assert.AreEqual(CollectionPackCatalog.ScoutCacheSkuId, shop.SelectedItemIdForTests);
            Assert.IsTrue(buy.interactable, "A selected pack is buyable through the primary action.");

            string next = ShopStaminaCatalog.SkuIdForGemCost(ShopStaminaCatalog.GemCosts[0]);
            string later = ShopStaminaCatalog.SkuIdForGemCost(ShopStaminaCatalog.GemCosts[1]);
            Assert.IsTrue(shop.SelectItemForTests(later));
            Assert.IsFalse(buy.interactable, "A stamina tier that is not next on the ladder must not be purchasable.");
            Assert.IsTrue(shop.SelectItemForTests(next));
            Assert.IsTrue(buy.interactable);
        }

        /// <summary>Product and icon art keeps its native aspect at every size: no sprite-bearing art Image may stretch to its rect.
        /// Full-bleed backgrounds (the catalog shell, plates, selection bars) are exempt; product art, detail art and icons are not.</summary>
        [Test]
        public void ProductAndDetailArt_PreserveAspect_NeverStretch()
        {
            ShopPresenter shop = OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            int checkedCount = 0;
            foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
            {
                if (img.sprite == null) continue;
                if (img.name != "ProductArt" && img.name != "DetailArt" && img.name != "StaminaIcon" && img.name != "ResourceIcon") continue;
                checkedCount++;
                Assert.IsTrue(img.preserveAspect, img.name + " (" + img.sprite.name + ") must preserve its aspect ratio.");
                Assert.AreEqual(Image.Type.Simple, img.type, img.name + " must not be sliced/tiled.");
            }
            Assert.Greater(checkedCount, 0, "Setup: the Shop must show sprite-bearing art.");

            // Selecting a pack drives the detail art: it must also keep its aspect.
            Assert.IsTrue(shop.SelectItemForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Image detail = canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "DetailArt"); // WH-60/68: the V2 sheet moved the art to the canvas root
            Assert.IsNotNull(detail);
            Assert.IsTrue(detail.preserveAspect);
        }

        /// <summary>The Shop binds the approved finished backdrop + atmosphere overlay (non-raycast); Reduced Motion swaps in the
        /// approved static siblings and every rect stays identical.</summary>
        [Test]
        public void ShopBackdropAndAtmosphere_AreBound_NonRaycast_AndReducedMotionUsesTheStaticSiblings()
        {
            bool previous = MyriadOfDragons.UI.MotionPolicy.ReduceMotion;
            try
            {
                MyriadOfDragons.UI.MotionPolicy.ReduceMotion = false;
                OpenShop();
                Transform c = GameObject.Find("ShopCanvas").transform;
                Image back = c.Find(RuntimeBackdropLibrary.BackdropLayerName)?.GetComponent<Image>();
                Image atmo = c.Find(RuntimeBackdropLibrary.AtmosphereLayerName)?.GetComponent<Image>();
                Assert.IsNotNull(back); Assert.IsNotNull(atmo);
                Assert.AreEqual("Shop_Finished_Backdrop_1920x1080", back.sprite.name);
                Assert.AreEqual("Shop_Atmosphere_Overlay_1920x1080", atmo.sprite.name);
                Assert.IsFalse(back.raycastTarget); Assert.IsFalse(atmo.raycastTarget);
                Vector2 min = back.rectTransform.anchorMin, max = back.rectTransform.anchorMax;

                foreach (GameObject go in Object.FindObjectsOfType<Canvas>().Select(x => x.gameObject).Where(g => g.name == "ShopCanvas").ToArray())
                    Object.DestroyImmediate(go);
                MyriadOfDragons.UI.MotionPolicy.ReduceMotion = true;
                OpenShop();
                Transform rc = GameObject.Find("ShopCanvas").transform;
                Image rback = rc.Find(RuntimeBackdropLibrary.BackdropLayerName).GetComponent<Image>();
                Image ratmo = rc.Find(RuntimeBackdropLibrary.AtmosphereLayerName).GetComponent<Image>();
                Assert.AreEqual("Shop_Finished_Backdrop_1920x1080", rback.sprite.name);      // CR-293: the reduced backdrop resolves to the byte-identical master
                Assert.AreEqual("Shop_Atmosphere_Overlay_ReducedMotion_1920x1080", ratmo.sprite.name);
                Assert.AreEqual(min, rback.rectTransform.anchorMin); Assert.AreEqual(max, rback.rectTransform.anchorMax);
                Assert.IsFalse(rback.raycastTarget); Assert.IsFalse(ratmo.raycastTarget);
            }
            finally { MyriadOfDragons.UI.MotionPolicy.ReduceMotion = previous; }
        }

        [Test]
        public void Header_BackIsHitTargetOnly_NotSecondaryButtonChrome()
        {
            OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;
            Image backImg = canvas.Find("HeaderBar/Btn_Back")?.GetComponent<Image>();
            Assert.IsNotNull(backImg);
            // WH-68: the Back wears the ShopV2 back plate (no SharedFoundation secondary chrome, no 2D icon)
            Assert.IsNotNull(backImg.sprite);
            Assert.AreEqual("SX_BackButton", backImg.sprite.name, "Header Back wears the ShopV2 back plate, not ApplyNavTileButton secondary chrome.");
            Assert.IsFalse(canvas.Find("HeaderBar/Btn_Back/Icon") != null && canvas.Find("HeaderBar/Btn_Back/Icon").gameObject.activeSelf, "no 2D back icon");
            Assert.IsNotNull(canvas.Find("HeaderBar/Btn_Back/Text")?.GetComponent<Text>());
            Assert.IsNotNull(canvas.Find("HeaderBar/Title")?.GetComponent<Text>());
        }

        [Test]
        public void GemPackTiles_TitleAndPityLine_NeverTruncate_BoxAccommodatesPreferredHeight()
        {
            OpenShop();
            Transform canvas = GameObject.Find("ShopCanvas").transform;

            int testedPacks = 0;
            foreach (Transform child in canvas.Find("ShopGrid"))
            {
                if (child.name.StartsWith("ShopCard_res_")) continue;
                if (!child.name.StartsWith("ShopCard_")) continue;
                testedPacks++;

                Text title = child.Find("Title")?.GetComponent<Text>();
                Assert.IsNotNull(title, $"{child.name}: Title text component missing");
                Vector2 titleSize = title.rectTransform.rect.size;
                Assert.GreaterOrEqual(titleSize.y + 0.5f, title.preferredHeight,
                    $"{child.name}: Title box height ({titleSize.y:F1}px) must be >= preferredHeight ({title.preferredHeight:F1}px)");

                Text pity = child.Find("PityLine")?.GetComponent<Text>();
                if (pity != null && pity.gameObject.activeSelf && !string.IsNullOrEmpty(pity.text))
                {
                    Vector2 pitySize = pity.rectTransform.rect.size;
                    Assert.GreaterOrEqual(pitySize.y + 0.5f, pity.preferredHeight,
                        $"{child.name}: PityLine box height ({pitySize.y:F1}px) must be >= preferredHeight ({pity.preferredHeight:F1}px)");
                }
            }

            Assert.Greater(testedPacks, 0);
        }
    }
}
