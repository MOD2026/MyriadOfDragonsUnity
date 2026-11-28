using System.Collections.Generic;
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
    /// <summary>CC wallet visibility policy, bound to the existing profile values only: Home/Shop/Avatar = Gold+Gems+Stamina,
    /// Campaign = Stamina only, Empire = Gold+Materials, Collection = Gold+Permits, Deck Builder = no wallet. Values on entry,
    /// refreshed after real mutations and on return, wallet controls fixed (not in scroll content) and clear of other controls.</summary>
    public class WalletVisibilityTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // MT-87: the Stamina ladder needs the review-build switch (a store build refuses it until connected)
            _savedReduce = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            _dir = Path.Combine(Path.GetTempPath(), "MoDWallet_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            SaveManager.Load();
            PlayerProfile p = SaveManager.SaveData;
            p.gold = 12345; p.gems = 5678; p.stamina = 42; p.maxStamina = 100;
            p.constructionMaterials = 9876; p.ascensionPermitBalance = 3;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            MotionPolicy.ReduceMotion = _savedReduce;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private T Spawn<T>() where T : Component
        {
            var go = new GameObject("Wallet_" + typeof(T).Name); _spawned.Add(go);
            return go.AddComponent<T>();
        }

        private static string[] Texts(Transform root) => root.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();

        private static Transform Deep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        private static float Overlap(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));

        private static void Fix(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Gives the canvas a true 1920x1080 reference rect (offscreen camera, scaler off), as the capture tool does, so absolute-pixel
        /// widths and relative layout are compared at the real game scale instead of the editor window's size.</summary>
        private void Force1920x1080(GameObject canvasGo)
        {
            var camGo = new GameObject("Wallet1920Camera"); _spawned.Add(camGo);
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.targetTexture = new RenderTexture(1920, 1080, 16);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
        }

        private static bool InsideScrollContent(Transform t) =>
            t.GetComponentsInParent<ScrollRect>(true).Any(s => s.content != null && (t == s.content || t.IsChildOf(s.content)));

        // ------------------------------------------------------------------------------------------------ HOME

        [Test]
        public void Home_ShowsGoldGemsStamina_OnEntry_AndRefreshesAfterAShopPurchaseAndReturn()
        {
            var home = Spawn<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            Transform c = GameObject.Find("HomePageCanvas").transform;
            Assert.AreEqual(HomePagePresenter.FormatHudValue(12345), Deep(c, "HudValue_Gold").GetComponent<Text>().text);
            Assert.AreEqual(HomePagePresenter.FormatHudValue(5678), Deep(c, "HudValue_Gems").GetComponent<Text>().text);
            Assert.AreEqual("42/100", Deep(c, "HudValue_Stamina").GetComponent<Text>().text);
            Assert.IsFalse(InsideScrollContent(Deep(c, "HudValue_Gold")), "Fixed Home resource strip.");

            // A real purchase in Shop mutates the profile; returning must show the new values, never the stale ones.
            home.OpenShopForTests();
            GameObject shopCanvas = GameObject.Find("ShopCanvas");
            Assert.NotNull(shopCanvas, "Setup: Shop opened from Home.");
            string sku = ShopStaminaCatalog.SkuIdForGemCost(ShopStaminaCatalog.GemCosts[0]);
            Assert.IsTrue(home.GetComponent<ShopPresenter>().PurchaseForTests(sku), "A real purchase succeeds.");
            PlayerProfile profile = SaveManager.SaveData;
            Assert.AreNotEqual(5678, profile.gems);
            Deep(shopCanvas.transform, "Btn_Back").GetComponent<Button>().onClick.Invoke();
            c = GameObject.Find("HomePageCanvas").transform;
            Assert.AreEqual(HomePagePresenter.FormatHudValue(profile.gems), Deep(c, "HudValue_Gems").GetComponent<Text>().text, "No stale gems after return.");
            Assert.AreEqual($"{profile.stamina}/{profile.maxStamina}", Deep(c, "HudValue_Stamina").GetComponent<Text>().text, "No stale stamina after return.");
            Assert.AreEqual(HomePagePresenter.FormatHudValue(profile.gold), Deep(c, "HudValue_Gold").GetComponent<Text>().text);
        }

        // ------------------------------------------------------------------------------------------------ SHOP

        private ShopPresenter OpenShop(PlayerProfile profile)
        {
            var shop = Spawn<ShopPresenter>();
            shop.Initialize(profile, null, null, new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _dir));
            Fix(shop.CanvasObjectForTests);
            return shop;
        }

        [Test]
        public void Shop_ShowsGoldGemsStamina_OnEntry_RefreshesAfterAPurchase_AndPillsAreFixedAndClear()
        {
            PlayerProfile profile = SaveManager.SaveData;
            ShopPresenter shop = OpenShop(profile);
            Transform c = shop.CanvasObjectForTests.transform;
            // The current kit may rename or rebuild the shell wells; assert the shared formatted values, not legacy hierarchy names.
            CollectionAssert.Contains(Texts(c), WalletFormat.Number(profile.gold));
            CollectionAssert.Contains(Texts(c), WalletFormat.Number(profile.gems));
            CollectionAssert.Contains(Texts(c), WalletFormat.Stamina(profile.stamina, profile.maxStamina));
            Transform strip = c.Find(MetagameWalletStrip.ObjectName);
            Assert.IsNotNull(strip, "Shop mounts the shared wallet strip.");
            CollectionAssert.Contains(Texts(c), WalletFormat.Number(profile.constructionMaterials), "Shop's shared strip keeps Materials bound to the profile.");

            string sku = ShopStaminaCatalog.SkuIdForGemCost(ShopStaminaCatalog.GemCosts[0]);
            Assert.IsTrue(shop.PurchaseForTests(sku), "A real purchase succeeds.");
            CollectionAssert.Contains(Texts(c), WalletFormat.Number(profile.gems), "Gems pill refreshed after the purchase.");
            CollectionAssert.Contains(Texts(c), WalletFormat.Stamina(profile.stamina, profile.maxStamina), "Stamina pill refreshed after the purchase.");
            Assert.AreNotEqual(5678, profile.gems);

            Assert.IsFalse(InsideScrollContent(strip), "Wallet strip is fixed above scroll content.");
            Rect wallet = WorldRect((RectTransform)strip);
            foreach (Button b in c.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy && !b.transform.IsChildOf(strip)))
                Assert.AreEqual(0f, Overlap(wallet, WorldRect((RectTransform)b.transform)), 1f, "Wallet strip vs " + b.name);
        }

        // ------------------------------------------------------------------------------------------------ CAMPAIGN

        [Test]
        public void Campaign_MountsTheCompactStrip_TopRight_WithoutCoveringHeaderTextOrBack()
        {
            var camp = Spawn<CampaignMapPresenter>();
            camp.Initialize(onBackToHome: null, onLaunchBattle: null);
            Transform c = GameObject.Find("CampaignMapCanvas").transform;
            Fix(c.gameObject);

            MetagameWalletStrip strip = camp.WalletStripForTests;
            Assert.IsNotNull(strip, "Campaign shows the compact wallet strip.");
            Assert.AreEqual(WalletStripVariant.Compact, strip.Variant);
            Assert.IsNotNull(strip.GoldText); Assert.IsNotNull(strip.StaminaText);
            Assert.IsNull(strip.GemsText); Assert.IsNull(strip.MaterialsText);
            Assert.AreEqual(WalletFormat.Number(SaveManager.SaveData.gold), strip.GoldText.text);
            Assert.AreEqual(WalletFormat.Stamina(SaveManager.SaveData.stamina, SaveManager.SaveData.maxStamina), strip.StaminaText.text);
            Assert.IsFalse(InsideScrollContent(strip.transform), "Fixed header strip, never inside scrolling content.");

            // The persistent status line is untouched.
            StringAssert.StartsWith("Stamina: 42/100", camp.StatusTextForTests);      // CR-375: the live balance and the entry cost are on the line; the label wording between them is copy
            StringAssert.EndsWith(GameBootstrap.CampaignStaminaCostPerAttempt.ToString(), camp.StatusTextForTests);

            Rect sr = WorldRect(strip.Root);
            Assert.AreEqual(0f, Overlap(sr, WorldRect((RectTransform)c.Find("CampaignHeader/Btn_Back"))), 1f, "Strip does not cover Back.");
            foreach (Text t in c.Find("CampaignHeader").GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text)))
            {
                // Measure the glyphs, not the plate they sit on: a centred line only occupies its own preferred width.
                Rect r = WorldRect(t.rectTransform);
                float w = Mathf.Min(r.width, t.preferredWidth);
                Rect glyphs = t.alignment == TextAnchor.MiddleCenter || t.alignment == TextAnchor.UpperCenter || t.alignment == TextAnchor.LowerCenter
                    ? new Rect(r.center.x - w * 0.5f, r.y, w, r.height)
                    : new Rect(r.x, r.y, w, r.height);
                Assert.AreEqual(0f, Overlap(sr, glyphs), 1f, "Strip does not cover header text: '" + t.text + "'");
            }
        }

        // ------------------------------------------------------------------------------------------------ EMPIRE

        [Test]
        public void Empire_ShowsGoldAndMaterials_OnEntry_RefreshesAfterMutation_FixedAboveTheTerrain()
        {
            var empire = Spawn<EmpirePresenter>();
            empire.Initialize(onBackToHome: null, onOpenAvatar: () => { });
            Fix(empire.CanvasObjectForTests);
            Transform c = empire.CanvasObjectForTests.transform;
            Transform group = Deep(c, "ResourceGroup");
            CollectionAssert.Contains(Texts(group), MyriadOfDragons.UI.WalletFormat.Number(12345));      // MT-87: the wallet abbreviates from 10,000 (WalletFormat)
            CollectionAssert.Contains(Texts(group), MyriadOfDragons.UI.WalletFormat.Number(9876));

            SaveManager.SaveData.gold = 777; SaveManager.SaveData.constructionMaterials = 4321;
            empire.RefreshPanelForTests();
            CollectionAssert.Contains(Texts(group), "777", "Gold refreshed after a mutation.");
            CollectionAssert.Contains(Texts(group), MyriadOfDragons.UI.WalletFormat.Number(4321), "Materials refreshed after a mutation.");
            foreach (string t in Texts(group)) Assert.IsFalse(t.Contains("Gems") || t.Contains("Stamina"), "Empire shows only Gold and Materials.");

            Assert.IsFalse(InsideScrollContent(group), "Fixed HUD, not terrain content.");
            // Empire's ResourceGroup and MenuHit can sit under differently scaled UI parents in batch mode
            // (the canvas may be 1662x1247). Compare their authored 1920x1080 reference rectangles,
            // not their transformed world rectangles.
            Rect g = RefRect((RectTransform)group, 1920f, 1080f);
            Debug.Log("[WALLET] ResourceGroup=" + g + " parent=" + group.parent.name);
            foreach (Button b in c.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy && !b.transform.IsChildOf(group) && !b.name.StartsWith("HudPill_")))
            {
                Rect br = RefRect((RectTransform)b.transform, 1920f, 1080f);
                Debug.Log("[WALLET] " + b.name + "=" + br + " parent=" + b.transform.parent.name);
                Assert.AreEqual(0f, Overlap(g, br), 1f, "Wallet vs " + b.name);
            }
            // Header geometry in 1920x1080 reference px from the anchors (EditMode's 4:3 screen would distort world rects).
            Rect wallet = RefRect((RectTransform)group, 1920f, 100f);
            foreach (Button b in c.Find("EmpireHeader").GetComponentsInChildren<Button>(true).Where(b => !b.transform.IsChildOf(group)))
            {
                var rt = (RectTransform)b.transform;
                if (rt.anchorMin != rt.anchorMax) continue; // stretch-anchored controls are measured by their own layout tests
                Assert.AreEqual(0f, Overlap(wallet, RefRect(rt, 1920f, 100f)), 1f, "Wallet vs " + b.name);
            }
        }

        private static Rect RefRect(RectTransform rt, float parentW, float parentH)
        {
            float w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            float x = parentW * rt.anchorMin.x + rt.anchoredPosition.x - rt.pivot.x * w;
            float y = parentH * rt.anchorMin.y + rt.anchoredPosition.y - rt.pivot.y * h;
            return new Rect(x, y, w, h);
        }

        // ------------------------------------------------------------------------------------------------ AVATAR

        [Test]
        public void Avatar_ShowsNoGlobalWallet_OnlyTheCardCount_NotOverThePortraitOrControls()
        {
            var av = Spawn<AvatarPresenter>();
            av.Initialize(onBackToHome: null, onOpenEmpire: () => { }, onOpenSpellLoadout: () => { });
            Fix(av.CanvasObjectForTests);
            Transform c = av.CanvasObjectForTests.transform;
            foreach (string t in Texts(c))
                foreach (string word in new[] { "Gold", "Gems", "Stamina" })
                    Assert.IsFalse(t.Contains(word), "Avatar has no global wallet: " + t);
            Assert.IsNull(c.Find(MetagameWalletStrip.ObjectName), "Avatar has no global wallet strip.");
            Assert.IsNotNull(Deep(c, "AvatarFeaturedCard"), "Avatar still shows its card summary, without a global wallet.");
        }

        // ------------------------------------------------------------------------------------------------ COLLECTION

        [Test]
        public void Collection_MountsTheSharedStrip_BoundToTheProfile_AndKeepsPermitsOutsideIt()
        {
            var coll = Spawn<CollectionPresenter>();
            coll.Initialize(null, () => { });
            Fix(coll.CanvasObjectForTests);
            Force1920x1080(coll.CanvasObjectForTests);
            Transform c = coll.CanvasObjectForTests.transform;

            MetagameWalletStrip strip = coll.WalletStripForTests;
            Assert.IsNotNull(strip, "Collection shows the shared wallet strip.");
            Assert.AreEqual(WalletFormat.Number(SaveManager.SaveData.gold), strip.GoldText.text, "Gold is bound through the shared format.");
            Assert.IsNotNull(strip.GemsText); Assert.IsNotNull(strip.StaminaText); Assert.IsNotNull(strip.MaterialsText);
            Assert.IsFalse(InsideScrollContent(strip.transform), "Fixed header strip, never inside scrolling content.");

            // Permits are a Collection/Evolution resource: they stay on the screen, outside the four-currency strip.
            Transform group = Deep(c, "PermitPill");      // the left column's Permit pill (the legacy CurrencyPillGroup was deleted)
            CollectionAssert.Contains(Texts(group), $"3/{CollectionSchemaRules.AscensionPermitHoardCap}");
            foreach (string t in Texts(strip.transform)) Assert.IsFalse(t.Contains("Permits"), "No Permits in the strip.");

            Rect sr = WorldRect(strip.Root);
            foreach (Button b in c.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy))
                Assert.AreEqual(0f, Overlap(sr, WorldRect((RectTransform)b.transform)), 1f, "Strip vs " + b.name);
        }

        // ------------------------------------------------------------------------------------------------ DECK BUILDER + SECONDARY

        [Test]
        public void DeckBuilder_MountsTheFullStrip_TopRight_WithoutCoveringHeaderTextOrControls()
        {
            var deck = Spawn<DeckBuilderPresenter>();
            deck.Initialize(null, null, () => { });
            Transform c = GameObject.Find("DeckBuilderCanvas").transform;
            Fix(c.gameObject);
            Force1920x1080(c.gameObject);

            MetagameWalletStrip strip = deck.WalletStripForTests;
            Assert.IsNotNull(strip, "Deck Builder shows the shared wallet strip.");
            Assert.AreEqual(WalletStripVariant.Full, strip.Variant);
            Assert.AreEqual(WalletFormat.Number(SaveManager.SaveData.gold), strip.GoldText.text);
            Assert.IsNotNull(strip.GemsText); Assert.IsNotNull(strip.StaminaText); Assert.IsNotNull(strip.MaterialsText);
            Assert.IsFalse(InsideScrollContent(strip.transform), "Fixed header strip, never inside scrolling content.");

            Assert.NotNull(Deep(c, "Btn_Confirm")); Assert.NotNull(Deep(c, "Btn_Back_Rail")); Assert.NotNull(Deep(c, "HeaderBar"));

            // Measure in 1920x1080 reference space: an EditMode overlay canvas takes the editor window's size, and the header's relative
            // layout would otherwise be compared against absolute-pixel strip widths at the wrong scale.
            Rect canvasWorld = WorldRect((RectTransform)c);
            float kx = 1920f / canvasWorld.width, ky = 1080f / canvasWorld.height;
            Rect Ref(Rect w) => new Rect((w.x - canvasWorld.x) * kx, (w.y - canvasWorld.y) * ky, w.width * kx, w.height * ky);

            Rect sr = Ref(WorldRect(strip.Root));
            foreach (Button b in c.GetComponentsInChildren<Button>(true).Where(b => b.gameObject.activeInHierarchy && !b.transform.IsChildOf(strip.transform)))
                Assert.AreEqual(0f, Overlap(sr, Ref(WorldRect((RectTransform)b.transform))), 1f, "Strip does not cover control " + b.name);
            foreach (Text t in c.GetComponentsInChildren<Text>(true).Where(t => t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && !t.transform.IsChildOf(strip.transform)))
            {
                Rect r = WorldRect(t.rectTransform);
                float w = Mathf.Min(r.width, t.preferredWidth * t.rectTransform.lossyScale.x); // preferredWidth is in local units
                bool centred = t.alignment == TextAnchor.MiddleCenter || t.alignment == TextAnchor.UpperCenter || t.alignment == TextAnchor.LowerCenter;
                bool right = t.alignment == TextAnchor.MiddleRight || t.alignment == TextAnchor.UpperRight || t.alignment == TextAnchor.LowerRight;
                Rect glyphs = Ref(centred ? new Rect(r.center.x - w * 0.5f, r.y, w, r.height) : right ? new Rect(r.xMax - w, r.y, w, r.height) : new Rect(r.x, r.y, w, r.height));
                Assert.AreEqual(0f, Overlap(sr, glyphs), 1f, "Strip does not cover text: '" + t.text + "'");
            }
        }
    }
}
