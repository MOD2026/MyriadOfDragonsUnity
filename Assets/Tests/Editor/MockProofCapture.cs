using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CR-155 / CR-156 proof harness (WH-65 method): builds a screen with the real presenter, renders it at 1920x1080 to artifacts/mock_&lt;screen&gt;_&lt;tag&gt;/&lt;screen&gt;.png and writes every Text / Image rect (1920x1080, top-left origin) to rects.txt so the
    /// placement can be compared with the approved mock-up by measurement as well as by eye. The tag is the MOCK_TAG environment variable (the commit hash), else "work". It asserts only that the screen builds and renders.
    /// </summary>
    public partial class MockProofCapture
    {
        private const int W = 1920, H = 1080;
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _saveDir;
        private readonly HashSet<GameObject> _canvasBaseline = new HashSet<GameObject>();      // P2690: the root canvases that existed before the test: any other (StartupSoftLandingCanvas from the Terms / Title captures and the like) is destroyed in TearDown

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDMock_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            SaveSystem.Save(new PlayerProfile { gold = 50_000, gems = 5_000, stamina = 100, maxStamina = 100, constructionMaterials = 50_000, avatarLevel = 10 });
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _canvasBaseline.Clear();
            foreach (Canvas bc in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (bc != null && bc.transform.parent == null) _canvasBaseline.Add(bc.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            AvatarPresenter.StoryPlayerOverrideForTests = null;      // P2677: the Story overlay a STORY tap built must not outlive its test (its InputBlocker covers every later screen)
            foreach (GameObject sh in GameObject.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (sh != null && sh.name == "StoryOverlayHost") UnityEngine.Object.DestroyImmediate(sh);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (Canvas lc in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (lc != null && lc.transform.parent == null && !_canvasBaseline.Contains(lc.gameObject)) UnityEngine.Object.DestroyImmediate(lc.gameObject);      // P2690
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static string OutDir(string screen)
        {
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_" + screen + "_" + tag);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private GameObject Host(string name) { var go = new GameObject(name); _spawned.Add(go); return go; }

        [Test]
        public void CaptureAvatar()
        {
            // CR-211 (6): the demo profile (Avatar 30, 85 cards, 10-card deck, 4 spells) through the UX44 summary
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = new System.Collections.Generic.HashSet<string> { "FirstWin", "FirstEvolve" };      // WH-162: two earned, three locked
            var avatar = Host("MockAvatar").AddComponent<AvatarPresenter>();
            avatar.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { });
            Capture("avatar", avatar.CanvasObjectForTests);
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = null;
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureVanguardHub()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockVanguardCanvas", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            var tabs = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(FieldOperationsHubKit.Tiles, t => (t.Label, (UnityEngine.Events.UnityAction)(() => { }))));
            ActivitiesHubRevisedKit.Build(canvas.transform, tabs, a => a(), l => string.Empty);
            UiBackButton.Create(canvas.transform, () => { });
            Capture("vanguard", canvas.gameObject);
        }

        [Test]
        public void CaptureCommandCircuit()
        {
            // SoloCircuitPresenter reads the authored tactical puzzle set during construction.
            // Seed the same card database used by the other proof captures first; otherwise the
            // library quite correctly reports every authored card as unknown and LogAssert marks
            // the whole capture run failed.
            if (CardDatabase.Instance == null)
            {
                var db = Host("MockCircuitDb").AddComponent<CardDatabase>();
                db.Initialize();
            }
            var c = Host("MockCircuit").AddComponent<SoloCircuitPresenter>();
            c.Initialize(SaveSystem.CurrentProfile, DateTime.UtcNow, onBack: () => { });
            Capture("circuit", GameObject.Find(SoloCircuitPresenter.CanvasName));
        }

        [Test]
        public void CaptureEmpireMap()
        {
            var empire = Host("MockEmpireMap").AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: () => { });
            Capture("empire_map", empire.CanvasObjectForTests);
        }

        [Test]
        public void CaptureEmpireTiers()      // CR-315: Castle level 5, Barracks 15, Gate 25
        {
            var pf = MyriadOfDragons.Data.SaveManager.SaveData; pf.castleLevel = 5; pf.barracksLevel = 15; pf.gateLevel = 25;
            var empire = Host("MockEmpireTiers").AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: () => { });
            Capture("empire_tiers", empire.CanvasObjectForTests);
        }

        [Test]
        public void CaptureEmpireFx()      // CR-264: the live Empire scene after two building-fx ticks
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var empire = Host("MockEmpireFx").AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            int active = empire.LivingSceneForTests != null ? empire.LivingSceneForTests.TickBuildingFxForTests() : -2;
            Debug.Log("[EmpireFx] active layers: " + active);
            Capture("empire_fx", empire.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureEmpireExpedition()
        {
            var expedition = Host("MockEmpireExpedition").AddComponent<EmpireExpeditionPresenter>();
            expedition.Initialize(onBack: () => { });
            Capture("empire_expedition", GameObject.Find(EmpireExpeditionPresenter.CanvasName));
        }

        [Test]
        public void CaptureWarRoomPicker()
        {
            if (CardDatabase.Instance == null)
            {
                var db = Host("MockWarRoomDb").AddComponent<CardDatabase>();
                db.Initialize();
            }
            var warRoom = Host("MockWarRoom").AddComponent<TacticalPuzzlePresenter>();
            warRoom.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), () => { });
            Capture("warroom_picker", GameObject.Find(TacticalPuzzlePresenter.CanvasName));
        }

        [Test]
        public void CaptureCampaignStars()      // CR-258: cleared stages with their best stars above the nodes
        {
            PlayerProfile pr = SaveSystem.CurrentProfile;
            if (pr.claimedStageRewardIds == null) pr.claimedStageRewardIds = new System.Collections.Generic.List<string>();
            foreach (string id in new[] { "1-1", "1-2", "1-3" }) if (!pr.claimedStageRewardIds.Contains(id)) pr.claimedStageRewardIds.Add(id);
            MyriadOfDragons.Save.StageStarsStore.Record("1-1", 3); MyriadOfDragons.Save.StageStarsStore.Record("1-2", 2); MyriadOfDragons.Save.StageStarsStore.Record("1-3", 1);
            var campaign = Host("MockCampaignStars").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            Capture("campaign_stars", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureCampaignLevelOne()
        {
            var campaign = Host("MockCampaignLevelOne").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            Capture("campaign_level1", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureCampaignLevelTwo()
        {
            var campaign = Host("MockCampaignLevelTwo").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            campaign.OpenBigStagePanelForTests(0, "1-1");
            Capture("campaign_level2", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureShopPacks()
        {
            var shop = Host("MockShop").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            Capture("shop_packs", shop.CanvasObjectForTests);
        }

        [Test]
        public void CaptureShopOdds()      // CR-271/272: each cache's detail panel and its ODDS & CONTENTS sheet, plus the effective-chances table
        {
            var shop = Host("MockShopOdds").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            foreach (string sku in new[] { "pack_single_sigil", "pack_scout_cache", "pack_warband_cache", "pack_legion_cache" })
            {
                shop.SelectItemForTests(sku);
                Capture("shop_odds_" + sku.Replace("pack_", string.Empty), shop.CanvasObjectForTests);
                shop.OpenOddsOverlay();
                Capture("shop_odds_sheet_" + sku.Replace("pack_", string.Empty), shop.CanvasObjectForTests);
                var ov = shop.CanvasObjectForTests.transform.Find(ShopOddsOverlay.Name); if (ov != null) UnityEngine.Object.DestroyImmediate(ov.gameObject);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine("artifacts", "pack_odds_table.txt"), MyriadOfDragons.Save.CollectionPackOdds.Table());
        }

        [Test]
        public void CaptureShopSupplies()      // CR-231: UX72_Supplies
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var shop = Host("MockShopSupplies").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            shop.SelectTabForTests(2);
            Capture("shop_supplies", shop.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureShopFeatured()      // CR-231: UX77_Featured_Caches
        {
            var shop = Host("MockShopFeatured").AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            shop.SelectTabForTests(0);
            Capture("shop_featured", shop.CanvasObjectForTests);
        }

        [Test]
        public void CaptureMemoryExpedition()
        {
            var m = Host("MockMemory").AddComponent<MemoryExpeditionPresenter>();
            m.Initialize(onBack: () => { });
            Capture("memory", GameObject.Find(MemoryExpeditionPresenter.CanvasName));
        }

        [Test]
        public void CaptureMemoryExpeditionDetails()
        {
            var m = Host("MockMemoryDetails").AddComponent<MemoryExpeditionPresenter>();
            m.Initialize(onBack: () => { });
            m.ShowRouteDetailsForCapture();
            Capture("memory_details", GameObject.Find(MemoryExpeditionPresenter.CanvasName));
        }

        [Test]
        public void CaptureGuildExpedition()
        {
            var g = Host("MockGuildExp").AddComponent<GuildExpeditionPresenter>();
            g.Initialize(onBack: () => { });
            Capture("guildexpedition", GameObject.Find(GuildExpeditionPresenter.CanvasName));
        }

        private void GiveOwnedCards()
        {
            var p = SaveSystem.CurrentProfile;
            if (CardDatabase.Instance == null) { var go = Host("MockCardDb"); go.AddComponent<CardDatabase>().Initialize(); }
            var ids = new System.Collections.Generic.List<string>();
            foreach (var c in CardDatabase.Instance.AllCards) { ids.Add(c.Id); if (ids.Count >= 24) break; }
            p.cardCollection = ids; p.collectionSchemaVersion = 0;
        }

        [Test]
        public void CaptureCards()
        {
            // CR-211 (7): the demo profile (85 cards, a 10-card deck) with progression records, so the grid, the detail and the evolution requirement rows are all real
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            // CR-177 D: a Collection V1 profile with progression records, so the evolution requirement rows draw
            var prof = SaveSystem.CurrentProfile;
            prof.collectionSchemaVersion = MyriadOfDragons.Save.CollectionSchemaRules.CurrentCollectionSchemaVersion;
            prof.cardProgression = new System.Collections.Generic.List<CardProgressionRecord>();
            foreach (string id in prof.cardCollection) prof.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = 2, cardLevel = 12, evolutionStep = 0 });
            var c = Host("MockCards").AddComponent<CollectionPresenter>();
            c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Capture("cards", c.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CapturePackReveal()
        {
            // CR-211 (8): the Pack Open result stage on the Cards3DV1 pieces: six draws (a high pull first), three revealed through the runner's snap seam
            GiveOwnedCards();
            PlayerProfile demo = SaveSystem.CurrentProfile;
            Canvas shop = UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
            var result = new PackReceiptResult { Success = true, SkuId = CollectionPackCatalog.ScoutCacheSkuId };
            for (int i = 0; i < 6; i++)
                result.Draws.Add(new ResolvedPackDraw { CardId = demo.cardCollection[i * 7 % demo.cardCollection.Count], Rarity = i == 0 ? 5 : 3, DrawKind = i == 0 ? PackDrawKind.High : PackDrawKind.Normal });
            PackOpenOverlayPresenter.Show(shop.transform, result, null);
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform);
            for (int i = 0; i < 20 && runner != null && runner.IsOpeningForTests; i++) runner.RevealNextForTests();
            if (runner != null) for (int i = 0; i < 3; i++) runner.RevealNextForTests();
            PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
            Capture("packreveal", shop.gameObject);
        }

        private void CapturePremiumReveal(int rarity, string name)
        {
            // CR-381 (WH-228/229): the pack result with a premium first pull (6 or 7 star), three cards revealed through the runner's snap seam
            GiveOwnedCards();
            PlayerProfile demo = SaveSystem.CurrentProfile;
            Canvas shop = UISharedFoundation.CreateScreenCanvas("ShopCanvas", new Vector2(1920, 1080));
            var result = new PackReceiptResult { Success = true, SkuId = CollectionPackCatalog.ScoutCacheSkuId };
            for (int i = 0; i < 6; i++)
                result.Draws.Add(new ResolvedPackDraw { CardId = demo.cardCollection[i * 7 % demo.cardCollection.Count], Rarity = i == 0 ? rarity : 3, DrawKind = i == 0 ? PackDrawKind.High : PackDrawKind.Normal });
            PackOpenOverlayPresenter.Show(shop.transform, result, null);
            PackOpenRevealRunner runner = PackOpenOverlayPresenter.RevealRunnerForTests(shop.transform);
            for (int i = 0; i < 20 && runner != null && runner.IsOpeningForTests; i++) runner.RevealNextForTests();
            if (runner != null) for (int i = 0; i < 3; i++) runner.RevealNextForTests();
            PackOpenKitView.SyncCounterForTests(shop.transform.Find(PackOpenOverlayPresenter.OverlayRootName));
            Capture(name, shop.gameObject);
        }

        [Test] public void CapturePremiumReveal6Star() => CapturePremiumReveal(6, "packreveal_6star");
        [Test] public void CapturePremiumReveal7Star() => CapturePremiumReveal(7, "packreveal_7star");

        [Test]
        public void CaptureAcademy()
        {
            // CR-381: the Academy building detail (same pattern as CaptureBuilding)
            var host = Host("MockAcademy");
            var d = host.AddComponent<EmpireBuildingDetailPresenter>();
            d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Academy, () => { });
            Capture("building_academy", GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
        }

        [Test]
        public void CaptureEvolutionSuccess()
        {
            // CR-211 (8): the evolved moment (Plate_Evolution_Swap) over the Collection, for a real card going from step 0 to 1
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var c = Host("MockCards").AddComponent<CollectionPresenter>();
            c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Card card = CardDatabase.Instance.GetCard(SaveSystem.CurrentProfile.cardCollection[0]);
            EvolutionSuccessPopup.Show(c.CanvasObjectForTests.transform, card, CardDatabase.Instance.GetArt(card), 0, 1, null);
            Capture("evolutionsuccess", c.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureAccountModals()
        {
            // CR-211 (9): the four account modals on LoginOnboarding3DV1, demo data (the review build shows the three sign-in providers)
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var age = AgeScreenPresenter.Show(Host("MockAge"), () => { });
            Capture("modal_age", age.CanvasObjectForTests);
            UnityEngine.Object.DestroyImmediate(age.CanvasObjectForTests);

            AccountLinkPrompt.Show(Host("MockLink"), null, new List<MyriadOfDragons.Account.AccountProvider> { MyriadOfDragons.Account.AccountProvider.Google, MyriadOfDragons.Account.AccountProvider.Facebook });      // LOGIN-3: the prompt shows nothing when no provider is offered, so the capture passes a set
            Capture("modal_link", GameObject.Find("AccountLinkCanvas"));
            UnityEngine.Object.DestroyImmediate(GameObject.Find("AccountLinkCanvas"));

            var del = DeleteAccountFlow.Show(Host("MockDelete"), null);
            for (int step = 1; step <= 4; step++)
            {
                del.ShowStepForTests(step);
                Capture("modal_delete" + step, GameObject.Find("DeleteAccountCanvas"));
            }
            UnityEngine.Object.DestroyImmediate(GameObject.Find("DeleteAccountCanvas"));

            var rep = ReportBlockModal.Show(Host("MockReport"), "Thorn", "You are holding the team back", "10:16 PM");
            rep.SelectReasonForTests(0);
            Capture("modal_report", GameObject.Find("ReportBlockCanvas"));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureHowItWorks()
        {
            // CR-211 (10): the HOW IT WORKS panel (UX90) on HowItWorks3DV1 for an activity with a limit and a reward line
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockHowCanvas", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            FieldOperationsHubKit.ShowInfoForTests((RectTransform)canvas.transform, "COMMAND CIRCUIT");
            Capture("howitworks", canvas.gameObject); FieldOperationsHubKit.ShowInfoForTests((RectTransform)canvas.transform, "MEMORY EXPEDITION"); Capture("howitworks_mem", canvas.gameObject); FieldOperationsHubKit.ShowInfoForTests((RectTransform)canvas.transform, "WAR ROOM"); Capture("howitworks_war", canvas.gameObject);
        }

        [Test]
        public void CaptureTutorialCallout()
        {
            // CR-211 (11): the tutorial callout (Tutorial3DV1 Callout_Frame + Ring_Highlight + the guide) over the Empire Home, pointing at the Cards slot
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var home = Host("MockHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests(); home.RedirectHomeHubForTests();
            GameObject canvas = GameObject.Find("EmpireCanvas");
            TutorialCalloutView view = TutorialCalloutView.Create(canvas.transform, HomeArtBoundLayout.CinzelBold());
            Rect target = new Rect(852f, 880f, 130f, 160f);
            string text = "Open Cards to build your deck.";
            Vector2 size = view.MeasureBubble(text);
            CalloutPlacement place = TutorialCalloutLayout.Place(target, size, TutorialCalloutView.AvatarBustSize, null);
            view.Show(place, target, text, true);
            Capture("tutorialcallout", canvas);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        // ---- CR-213 (14, 15): the Guild sub-screens on the in-memory gateway of Wh62GuildKitsLayoutTests, 1920x1080
        private static void SettleCanvas(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
        }

        [Test]
        public void CaptureGuildMembers()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var client = new MyriadOfDragons.Frontier.Cc10FrontierClient(new MockProofGuildGateway());
            var m = Host("MockGuildMembers").AddComponent<GuildHallManagementPresenter>();
            m.Initialize(onBack: () => { }, clientOrNull: client);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            GameObject canvas = m.RootForTests.GetComponentInParent<Canvas>().gameObject;
            SettleCanvas(canvas);
            Capture("guildmembers", canvas);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureGuildStore()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var storeClient = new MyriadOfDragons.Frontier.Cc10FrontierClient(new MockProofGuildGateway());
            GuildHallEntryPresenter.StoreClientOverrideForTests = () => storeClient;
            storeClient.RefreshGuildIdentityAsync().GetAwaiter().GetResult(); storeClient.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            var p = Host("MockGuildEntry").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.OpenGuildStoreForTests();
            SettleCanvas(p.CanvasObjectForTests);
            Capture("guildstore", p.CanvasObjectForTests);
            GuildHallEntryPresenter.StoreClientOverrideForTests = null;
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureGuildDonations()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var p = Host("MockGuildEntry").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.OpenTilePanelForTests("Donations", "DONATIONS");
            SettleCanvas(p.CanvasObjectForTests);
            Capture("modal_guilddonations", p.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureGuildInfoModal()      // CR-325
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var p = Host("MockGuildInfo").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.OpenTilePanelForTests("Info", "INFO");
            SettleCanvas(p.CanvasObjectForTests);
            Capture("modal_guildinfo", p.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureEmbassyHelp()      // CR-305 (UX62)
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var p = Host("MockGuildEmbassy").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.HelpForTests(2); p.HelpForTests(4);      // the data says two guilds were helped
            p.OpenTilePanelForTests("EmbassyHelp", "EMBASSY HELP");
            SettleCanvas(p.CanvasObjectForTests);
            Capture("modal_embassyhelp", p.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        private GameObject OpenFrontierScreen(string section, string rankScope)
        {
            var client = new MyriadOfDragons.Frontier.Cc10FrontierClient(new MockProofGuildGateway());
            var f = Host("MockFrontier").AddComponent<Cc10FrontierPresenter>();
            f.Initialize(onBack: () => { }, client: client, guildId: () => client.GuildId);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshAsync().GetAwaiter().GetResult();
            client.RefreshResearchCatalogAsync().GetAwaiter().GetResult();
            if (rankScope != null) client.RefreshRankingViewAsync(rankScope, "S1", client.GuildId).GetAwaiter().GetResult();
            f.SelectSection(section);
            if (rankScope != null) f.SelectSection(section);
            GameObject canvas = f.Root.GetComponentInParent<Canvas>().gameObject;
            SettleCanvas(canvas);
            return canvas;
        }

        [Test]
        public void CaptureTutorial()      // CR-230: the guided tutorial's first step, to check the SKIP plate (NEXT shows only at steps 6 and 8)
        {
            var go = Host("MockTutorialBootstrap");
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.SkipAllCinematicsForTests();
            GameObject canvasGo = GameObject.Find("Canvas");
            Capture("tutorial", canvasGo);
        }

        [Test]
        public void CaptureRealmMap()      // CR-265 step 2: the isometric chunk renderer on the demo realm
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmCanvas", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, new MyriadOfDragons.WorldMap.DemoWorldMapGateway());
            Capture("realm_map", canvas.gameObject);
        }

        [Test]
        public void CaptureRealmTap()      // CR-267 steps 3-4: an empty cell tapped, Scout and March pressed, tokens mid-route
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmTapCanvas", new Vector2(1920, 1080)); _spawned.Add(canvas.gameObject);
            var gw = new MyriadOfDragons.WorldMap.DemoWorldMapGateway();
            MyriadOfDragons.WorldMap.WorldMapMath.ClockMs = MyriadOfDragons.WorldMap.DemoWorldMapGateway.Now;
            var scr = MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, gw);
            var t = gw.GetTileAsync(MyriadOfDragons.WorldMap.WorldMapMath.LocationId(54, 53), System.Threading.CancellationToken.None).GetAwaiter().GetResult().value;
            scr.OnAction("Scout", t);
            scr.OnAction("March", t);
            Capture("realm_tap", canvas.gameObject);
        }

        [Test]
        public void CaptureRealmTick()      // CR-270 (6): the same screen 10 seconds apart on the live tick: the token, route fill and march minutes move
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmTickCanvas", new Vector2(1920, 1080)); _spawned.Add(canvas.gameObject);
            MyriadOfDragons.WorldMap.WorldMapMath.ClockMs = MyriadOfDragons.WorldMap.DemoWorldMapGateway.Now;
            var scr = MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, new MyriadOfDragons.WorldMap.DemoWorldMapGateway());
            scr.Tick(0.6f);
            Capture("realm_tick_a", canvas.gameObject);
            for (int i = 0; i < 20; i++) scr.Tick(0.5f);      // 10 s of live ticks
            Capture("realm_tick_b", canvas.gameObject);
        }

        [Test]
        public void CaptureRealmZoom()      // CR-270 (7): zoom 0.5 and 1.5 through the plain ZoomBy / PanBy / Settle methods (LOD)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmZoomCanvas", new Vector2(1920, 1080)); _spawned.Add(canvas.gameObject);
            MyriadOfDragons.WorldMap.WorldMapMath.ClockMs = MyriadOfDragons.WorldMap.DemoWorldMapGateway.Now;
            var scr = MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, new MyriadOfDragons.WorldMap.DemoWorldMapGateway());
            scr.View.ZoomBy(0.5f); scr.View.PanBy(-120f, 60f); while (scr.View.Settle(1f / 60f)) { }
            scr.View.Redraw();
            Capture("realm_zoom_half", canvas.gameObject);
            scr.View.ZoomBy(3f); scr.View.Redraw();
            Capture("realm_zoom_x15", canvas.gameObject);
        }

        [Test]
        public void CaptureRealmPlacement()      // CR-265 step 4
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmPlaceCanvas", new Vector2(1920, 1080)); _spawned.Add(canvas.gameObject);
            var gw = new MyriadOfDragons.WorldMap.DemoWorldMapGateway { Placed = false };
            MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, gw);
            Capture("realm_placement", canvas.gameObject);
        }

        [Test]
        public void CaptureRealmRelocation()      // CR-265 steps 5 and 6
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("MockRealmMoveCanvas", new Vector2(1920, 1080)); _spawned.Add(canvas.gameObject);
            var scr = MyriadOfDragons.WorldMap.WorldMapRealmScreen.Build(canvas.transform, new MyriadOfDragons.WorldMap.DemoWorldMapGateway());
            scr.ShowRelocation(62, 44);
            Capture("realm_relocation", canvas.gameObject);
        }

        [Test]
        public void CaptureShopGems()      // CR-266
        {
            var g = Host("MockShopGems").AddComponent<ShopGemsPresenter>();
            g.Initialize();
            Capture("shop_gems", g.CanvasObjectForTests);
        }

        /// <summary>MT-62: the guild captures read the seeded review realm. The real gateway is offline in the editor, so the screen showed its start / offline view and had no Leave, Donate or Store button (CaptureGuildLeave threw a NullReferenceException in OpenLeaveForTests).</summary>
        private static MyriadOfDragons.Realm.IGuildGateway ReviewGuildGateway()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try { return MyriadOfDragons.Realm.GuildServices.Gateway(); }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }

        [Test]
        public void CaptureGuildSocial()      // CR-266
        {
            var g = Host("MockGuildSocial").AddComponent<GuildSocialActionsPresenter>();
            g.Initialize(gateway: ReviewGuildGateway());
            Capture("guild_social", g.CanvasObjectForTests);
        }

        [Test]
        public void CaptureGuildLeave()      // CR-268
        {
            var g = Host("MockGuildLeave").AddComponent<GuildSocialActionsPresenter>();
            g.Initialize(gateway: ReviewGuildGateway()); g.OpenLeaveForTests();
            Capture("guild_leave", g.CanvasObjectForTests);
        }

        [Test]
        public void CaptureGuildKick()      // CR-268
        {
            var g = Host("MockGuildKick").AddComponent<GuildSocialActionsPresenter>();
            g.Initialize(gateway: ReviewGuildGateway()); g.OpenKickForTests();
            Capture("guild_kick", g.CanvasObjectForTests);
        }

        [Test]
        public void CaptureRankings()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            Capture("rankings", OpenFrontierScreen("IndividualRankings", MyriadOfDragons.Frontier.Cc10RankingScope.Individual));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }      // CR-224: UX74_Rankings

        [Test]
        public void CaptureGuildRankings() => Capture("guildrankings", OpenFrontierScreen("GuildRankings", MyriadOfDragons.Frontier.Cc10RankingScope.Guild));

        [Test]
        public void CaptureGuildResearch()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            Capture("guildresearch", OpenFrontierScreen(MyriadOfDragons.Frontier.Cc10SystemId.GuildResearch, null));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        // ---- CR-213 (16): Mail, Friends, Chat on in-memory data
        [Test]
        public void CaptureMail()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var m = Host("MockMail").AddComponent<MailInboxPresenter>();
            m.Initialize(() => { }, new MyriadOfDragons.Frontier.MailClient(new MockProofMailGateway()));
            
            SettleCanvas(m.CanvasObjectForTests);
            Capture("mail", m.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureFriends()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var f = Host("MockFriends").AddComponent<FriendsPresenter>();
            f.Initialize(() => { }, new MockProofFriendsGateway());
            
            SettleCanvas(f.CanvasObjectForTests);
            Capture("friends", f.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureChat()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var c = Host("MockChat").AddComponent<ChatSocialPresenter>();
            c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
            
            SettleCanvas(c.CanvasObjectForTests);
            Capture("chat", c.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        // ---- CR-213 (17): Events, Battle Pass, Activities hub
        [Test]
        public void CaptureEvents()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var e = Host("MockEvents").AddComponent<EventsPresenter>();
            e.Initialize(() => { }, (out string n, out string c) => { n = "Dragon Festival"; c = "2d 18h"; return true; }, () => { });
            GameObject canvas = GameObject.Find("EventsCanvas") ?? GameObject.FindObjectOfType<Canvas>().gameObject;
            SettleCanvas(canvas);
            Capture("events", canvas);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureBattlePass()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var b = Host("MockPass").AddComponent<BattlePassPresenter>();
            b.Initialize(() => { });
            SettleCanvas(b.CanvasObjectForTests);
            Capture("battlepass", b.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureDeck()
        {
            // CR-211 (7): the demo profile (85 cards, a saved deck) so the active deck, the cost curve and the totals are real
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var d = Host("MockDeck").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { });
            Capture("deck", GameObject.Find("DeckBuilderCanvas"));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureLineup()
        {
            GiveOwnedCards();
            var d = Host("MockLineup").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { }, startOnFormation: true);
            Capture("lineup", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureStaminaPill()
        {
            // CR-218: Home with stamina below the cap: 86/100, a clock 40 minutes into the interval (+1 in 2:20)
            var prof = SaveSystem.CurrentProfile;
            prof.stamina = 86; prof.maxStamina = 100; prof.staminaRegenLastUtcTicks = DateTime.UtcNow.AddMinutes(-40).Ticks;
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var home = Host("MockHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests(); home.RedirectHomeHubForTests();
            Capture("stamina_pill", GameObject.Find("EmpireCanvas"));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureHomeRoute()
        {
            // CR-165: Home is the Empire - with the hub canvas "on screen" (no leaf open) the redirect opens the Empire and the hub draws nothing.
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // CR-173: the review-build tag on Home
            var home = Host("MockHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            home.RedirectHomeHubForTests();
            GameObject empire = GameObject.Find("EmpireCanvas");
            Assert.IsNotNull(empire, "Home opens the Empire");
            CanvasGroup hub = home.HomeCanvasObjectForTests.GetComponent<CanvasGroup>();
            Assert.IsTrue(hub == null || hub.alpha == 0f, "the four-tile hub is not drawn");
            Capture("home", empire);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureLineupWithDeck()
        {
            // CR-167: the same screen with ten saved deck cards, so the tray shows its cards
            GiveOwnedCards();
            var p = SaveSystem.CurrentProfile;
            p.activeDeckCardIds = new System.Collections.Generic.List<string>(p.cardCollection.GetRange(0, 10));
            var d = Host("MockLineupDeck").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { }, startOnFormation: true);
            Capture("lineupdeck", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureBuildingTiers()      // CR-321 (e): Gate at levels 5, 15 and 25
        {
            foreach (int lv in new[] { 5, 15, 25 })
            {
                MyriadOfDragons.Data.SaveManager.SaveData.gateLevel = lv;
                var host = Host("MockBuildingTier" + lv);
                var d = host.AddComponent<EmpireBuildingDetailPresenter>();
                d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Gate, () => { });
                Capture("building_gate_l" + lv, GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
                UnityEngine.Object.DestroyImmediate(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
            }
        }

        [Test]
        public void CaptureBuilding()
        {
            // CR-162: the building detail sheet (EmpireBuildingSheet3DV1) over the Castle's own scene
            var host = Host("MockBuilding");
            var d = host.AddComponent<EmpireBuildingDetailPresenter>();
            d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, () => { });
            Capture("building", GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
        }

        private sealed class MapGateway : ICc10FrontierGateway
        {
            public Cc10FrontierSnapshot Snap;
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, System.Threading.CancellationToken ct) where T : Cc10ResultBase
            {
                if (typeof(T) == typeof(Cc10FrontierSnapshot)) return System.Threading.Tasks.Task.FromResult((T)(Cc10ResultBase)Snap);
                T other = Activator.CreateInstance<T>(); other.success = true;      // every other endpoint answers an empty success
                return System.Threading.Tasks.Task.FromResult(other);
            }
        }

        private static Cc10MapNodeDto MapNode(string id, string region, int x, int y, bool owned, bool unlocked, bool discovered, bool available, bool contest, params string[] nb) =>
            new Cc10MapNodeDto { nodeId = id, regionId = region, phase = Cc10MapPhase.HomeOutpost, encounterBand = "A", layoutX = x, layoutY = y, owned = owned, phaseUnlocked = unlocked, discovered = discovered, available = available, isContestDistrict = contest, neighbors = nb };

        [Test]
        public void CaptureWorldMap()
        {
            // CR-162: the read-only World Map (D400) on WorldMap3DV1, from a small fake snapshot (no network)
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1 };
            snap.phases = new[] { new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true } };
            snap.nodes = new[]
            {
                MapNode("home_outpost", "home", 520, 520, true, true, true, false, false, "ravenford", "glenhollow"),
                MapNode("ravenford", "home", 760, 420, false, true, true, true, false, "home_outpost", "northroad"),
                MapNode("glenhollow", "home", 460, 700, false, true, false, true, false, "home_outpost"),
                MapNode("northroad", "stonefields", 1010, 360, false, true, false, false, true, "ravenford"),
                MapNode("ashfang_outpost", "ashen", 1300, 700, false, false, false, false, false),
            };
            snap.nodes[1].rewards = new[]
            {
                new Cc10MapRewardDto { kind = "EXP", amount = 500 },
                new Cc10MapRewardDto { kind = "GOLD", amount = 1200 },
                new Cc10MapRewardDto { kind = "CHEST", amount = 2 },
                new Cc10MapRewardDto { kind = "GEM", amount = 1 },
            };
            var client = new Cc10FrontierClient(new MapGateway { Snap = snap }, new Cc10ServerClock(() => 0));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var p = Host("MockWorldMap").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, client);
            p.SelectSection(Cc10SystemId.WorldMap);
            var openMap = typeof(Cc10FrontierPresenter).GetMethod("OpenWorldMapSpatialView",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (openMap != null) openMap.Invoke(p, null);
            var selected = p.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .FirstOrDefault(b => b.gameObject.name == "Node_ravenford");
            if (selected != null) selected.onClick.Invoke();
            Capture("worldmap", p.Root.GetComponentInParent<Canvas>().gameObject);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureVeinRelay()
        {
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1,
                nodes = Array.Empty<Cc10MapNodeDto>(), phases = Array.Empty<Cc10PhaseDto>(),
                minigame = new Cc10MinigameSessionDto { sessionId = "demo-relay", seed = "demo-seed", rulesetVersion = "demo-v1", status = Cc10MinigameStatus.Active, startedUtcMs = 1000, expiresUtcMs = 31000 } };
            var client = new Cc10FrontierClient(new MapGateway { Snap = snap }, new Cc10ServerClock(() => 1000));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            var p = Host("MockVeinRelay").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, client);
            var open = typeof(Cc10FrontierPresenter).GetMethod("OpenMinigamePlaySurface", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            open.Invoke(p, new object[] { snap.minigame });
            var lane = p.Root.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.gameObject.name == "Btn_Lane_Front");
            if (lane != null) lane.onClick.Invoke();
            Capture("veinrelay", p.Root.GetComponentInParent<Canvas>().gameObject);
        }

        [Test]
        public void CaptureLanding()
        {
            // CR-168: the startup landing on LoginOnboarding3DV1 (no login flow: only the frame, header, checkbox and button)
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);      // CR-173: the review-build landing
            var s = Host("MockLanding").AddComponent<StartupSoftLandingPresenter>();
            s.Initialize();
            Capture("landing", s.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureLandingNotice()      // CR-269: the notice strip on the maintenance banner
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            StartupSoftLandingPresenter.NoticeForNextShow = "You were signed out. Please sign in again.";
            var s = Host("MockLandingNotice").AddComponent<StartupSoftLandingPresenter>();
            s.Initialize();
            Capture("landing_notice", s.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureLineupPlaced()
        {
            // CR-170.3: the board with cards placed on its slots (deck of ten, five placed over three lanes)
            GiveOwnedCards();
            var p = SaveSystem.CurrentProfile;
            var single = new System.Collections.Generic.List<string>();      // CR-190: single-slot cards only, so nine cells can fill
            foreach (string id in p.cardCollection) { Card sc = CardDatabase.Instance.GetCard(id); if (sc != null && sc.SlotWeight == 1) single.Add(id); }
            p.activeDeckCardIds = single.GetRange(0, Mathf.Min(10, single.Count));
            var d = Host("MockLineupPlaced").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { }, startOnFormation: true);
            var L = MyriadOfDragons.Battle.Lane.Front; var M = MyriadOfDragons.Battle.Lane.Middle; var K = MyriadOfDragons.Battle.Lane.Back;
            var lanes = new[] { L, L, L, M, M, M, K, K, K };
            for (int i2 = 0; i2 < lanes.Length && i2 < p.activeDeckCardIds.Count; i2++)
            {
                Card c = CardDatabase.Instance.GetCard(p.activeDeckCardIds[i2]);
                if (c != null) d.FormationPreviewForTests.Place(c, lanes[i2]);
            }
            d.SelectFormationCardForTests(CardDatabase.Instance.GetCard(p.activeDeckCardIds[Mathf.Min(4, p.activeDeckCardIds.Count - 1)]));
            FormationSession.Capture(d.FormationPreviewForTests);
            d.ShowFormationTab();
            Capture("lineupplaced", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureSettingsReview()
        {
            // CR-173: the review-build Settings: Audio / Display / Notifications only (no Language, no Account)
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var s = Host("MockSettings").AddComponent<SettingsPresenter>();
            s.Initialize(() => { }, null, () => { });
            Capture("settings", s.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureSettingsCloudRow()
        {
            // MT-19: the account card with the Cloud save row under Log Out, in place (the review build shows the row on a fake cloud)
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var s = Host("MockSettingsCloud").AddComponent<SettingsPresenter>();
            s.Initialize(() => { }, null, () => { });
            for (int i = 0; i < s.SectionCountForTests; i++) { s.SelectSectionForTests(i); Capture("settings_cloud_sec" + i, s.CanvasObjectForTests); }
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        // ---- CR-175: the Battle screens (a harness only; no behaviour change) ----
        private GameBootstrap SpawnBattle(int deckSize, int level)
        {
            PlayerBattleState.SetShuffleSeedForTests(298);      // CR-298: a fixed seed so before and after are comparable
            var dbGo = Host("MockBattleDb"); var db = dbGo.AddComponent<CardDatabase>(); db.Initialize();
            var ids = new System.Collections.Generic.List<string>();
            foreach (var c in db.AllCards) { if (c.Id != "dragon") ids.Add(c.Id); if (ids.Count >= deckSize) break; }
            var profile = new PlayerProfile { avatarLevel = level, cardCollection = new System.Collections.Generic.List<string>(ids), activeDeckCardIds = new System.Collections.Generic.List<string>(ids) };
            SaveSystem.Save(profile); SaveSystem.ResetCurrentProfileForTests();
            var go = Host("MockBattle"); var b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            return b;
        }

        /// <summary>CR-177 E2: a demo lineup: the cheapest affordable hand cards, three per lane (Front, Middle, Back), through the real select-then-lane handlers.</summary>
        private static void PlaceDemoLineup(GameBootstrap b, int max)
        {
            Lane[] order = { Lane.Front, Lane.Middle, Lane.Back, Lane.Front, Lane.Middle, Lane.Back, Lane.Front, Lane.Middle, Lane.Back };
            for (int n = 0; n < max && n < order.Length; n++)
            {
                var hand = new System.Collections.Generic.List<Card>(b.Battle.PlayerState.Hand);
                hand.Sort((x, y) => (y.Attack + y.Health).CompareTo(x.Attack + x.Health));      // the sturdiest affordable cards first, so the army survives the first ticks
                bool placed = false;
                foreach (Card c in hand)
                {
                    if (c.ResourceCost > b.Battle.PlayerState.Resource) continue;
                    foreach (Lane tryLane in new[] { order[n], Lane.Front, Lane.Middle, Lane.Back })      // a weight-2 card needs a lane with two free slots
                    {
                        if (!b.Battle.PlayerState.Lanes[tryLane].HasRoomFor(c)) continue;
                        b.HandCardPressedForTests(c);
                        if (b.SelectedCardForTests != c) { b.HandCardPressedForTests(c); if (b.SelectedCardForTests != c) break; }      // never press a lane without a selected card: that opens the lane picker
                        b.LanePressedForTests(tryLane); placed = true; break;
                    }
                    if (placed) break;
                }
                if (!placed) break;
            }
        }

        [Test]
        public void SimExportStages()
        {
            // CR-198: the Campaign stage table lives in presenter code; the offline sim harness (tools/sim) reads this export instead of re-typing it
            var sb = new StringBuilder("[");
            bool first = true;
            foreach (CampaignStageData s in CampaignMapPresenter.GetAllStagesForTests())
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"id\":\"").Append(s.stageId).Append("\",\"title\":\"").Append((s.title ?? "").Replace("\"", "'")).Append("\",\"gold\":").Append(s.goldReward).Append(",\"gems\":").Append(s.gemReward).Append(",\"materials\":").Append(s.materialsReward).Append(",\"enemyDeck\":[");
                if (s.enemyDeckCardIds != null) for (int i = 0; i < s.enemyDeckCardIds.Length; i++) { if (i > 0) sb.Append(','); sb.Append('"').Append(s.enemyDeckCardIds[i]).Append('"'); }
                sb.Append("]}");
            }
            sb.Append(']');
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "sim")); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "stages.json"), sb.ToString());
            Assert.IsTrue(sb.Length > 100);
        }

        [Test]
        public void CaptureConfirmModal()
        {
            var host = Host("MockConfirm");
            var canvasGo = new GameObject("ConfirmCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)); canvasGo.transform.SetParent(host.transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var bg = new GameObject("Bg", typeof(RectTransform), typeof(UnityEngine.UI.Image)); bg.transform.SetParent(canvasGo.transform, false);
            ((RectTransform)bg.transform).anchorMin = Vector2.zero; ((RectTransform)bg.transform).anchorMax = Vector2.one; ((RectTransform)bg.transform).offsetMin = ((RectTransform)bg.transform).offsetMax = Vector2.zero; bg.GetComponent<UnityEngine.UI.Image>().color = new Color(0.1f, 0.12f, 0.18f);
            ConfirmModal.Show(canvasGo.transform, "Leave the deck?", "Your unconfirmed deck changes will be lost.", "LEAVE", "STAY", null);
            Capture("confirmmodal", canvasGo);
        }

        [Test]
        public void CaptureBattlePlacing()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;      // harness-only: enough Resource to place a six-card demo lineup
            PlaceDemoLineup(b, 4);
            foreach (Card armed in new System.Collections.Generic.List<Card>(b.Battle.PlayerState.Hand)) if (armed.SlotWeight == 1 && armed.ResourceCost <= b.Battle.PlayerState.Resource) { b.HandCardPressedForTests(armed); break; }      // one card armed: the empty cells glow brighter
            {   // CR-310: nine cards in the tray and the enemy army shown (harness only: the real game deploys the enemy on Start Battle)
                while (b.Battle.PlayerState.Hand.Count < 9 && b.Battle.PlayerState.DrawPile.Count > 0) b.Battle.PlayerState.DrawCard();
                for (int fill = 0; b.Battle.PlayerState.Hand.Count < 9 && b.Battle.PlayerState.Hand.Count > 0 && fill < 9; fill++) b.Battle.PlayerState.Hand.Add(b.Battle.PlayerState.Hand[fill % b.Battle.PlayerState.Hand.Count]);      // harness: a full nine-card hand
                var defs = new System.Collections.Generic.List<Card>();
                foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back }) foreach (var u in b.Battle.PlayerState.Lanes[dl].Cards) if (u.Definition.SlotWeight == 1) defs.Add(u.Definition);
                foreach (Card hc in b.Battle.PlayerState.Hand) if (hc.SlotWeight == 1 && !defs.Contains(hc)) defs.Add(hc);
                int di = 0;
                foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    while (b.Battle.EnemyState.Lanes[dl].Cards.Count < 2 && defs.Count > 0 && b.Battle.EnemyState.Lanes[dl].HasOpenSlot) b.Battle.EnemyState.Lanes[dl].Cards.Add(new BattleCardInstance(defs[(di++ * 3) % defs.Count], false, 0, 0));
                b.ForceStageBoardForTests = true; b.ForceEnemyRevealForTests = true; b.RefreshAllForTests();
            }
            b.ApplyStageBackdropForTests("3-14");      // CR-308: the chapter location art behind the board
            Capture("battle_placing", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureBattlePlacingReducedMotion() { bool was = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true; try { CaptureBattlePlacing(); } finally { MotionPolicy.ReduceMotion = was; } }      // CR-304

        [Test]
        public void CaptureBattleCombatReducedMotion() { bool was = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true; try { CaptureBattleCombat(); } finally { MotionPolicy.ReduceMotion = was; } }

        [Test]
        public void CaptureBattleWindow()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 6);
            b.ForceStageBoardForTests = true;
            b.StartBattleForTests();
            foreach (Lane fl in new[] { Lane.Front, Lane.Middle, Lane.Back }) { foreach (var u in b.Battle.PlayerState.Lanes[fl].Cards) u.BuffMaxHealth(300); foreach (var u in b.Battle.EnemyState.Lanes[fl].Cards) u.BuffMaxHealth(300); }
            for (int i = 0; i < 4; i++) b.AdvanceTickWithFeedbackForTests();
            Capture("battle_window", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureBattleStageBackdrops()      // CR-287 B: three stages from three locations, lanes placed, to judge readability
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 6);
            b.ForceStageBoardForTests = true;
            foreach (string stage in new[] { "1-1", "1-3", "1-8", "2-5", "3-4", "5-12", "8-22", "10-3" })
            {
                b.ApplyStageBackdropForTests(stage);
                Capture("battle_stage_" + stage.Replace("-", "_"), GameObject.Find("Canvas"));
            }
        }

        [Test]
        public void CaptureBattleCombat()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 6);
            b.ForceStageBoardForTests = true;
            b.StartBattleForTests();
            {   // harness-only: top the enemy up to two units per lane (six of nine cells) from the player's own single-slot card definitions
                var defs = new System.Collections.Generic.List<Card>();
                foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back }) foreach (var u in b.Battle.PlayerState.Lanes[dl].Cards) if (u.Definition.SlotWeight == 1) defs.Add(u.Definition);
                int di = 0;
                foreach (Lane dl in new[] { Lane.Front, Lane.Middle, Lane.Back })
                    while (b.Battle.EnemyState.Lanes[dl].Cards.Count < 2 && defs.Count > 0 && b.Battle.EnemyState.Lanes[dl].HasOpenSlot) b.Battle.EnemyState.Lanes[dl].Cards.Add(new BattleCardInstance(defs[di++ % defs.Count], false, 0, 0));
            }
            // harness-only fixture (no balance code touched): the player's units get +100 max health through the public buff, so both armies are still standing after three real ticks
            foreach (Lane fl in new[] { Lane.Front, Lane.Middle, Lane.Back }) { foreach (var u in b.Battle.PlayerState.Lanes[fl].Cards) u.BuffMaxHealth(100); foreach (var u in b.Battle.EnemyState.Lanes[fl].Cards) u.BuffMaxHealth(100); }
            for (int i = 0; i < 3; i++) b.AdvanceTickWithFeedbackForTests();
            b.ApplyStageBackdropForTests("3-14");
            Capture("battle_combat", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureBattleResult()
        {
            var b = SpawnBattle(10, 20);
            b.ForceMatchEndForTests(false, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));      // A2: a campaign defeat
            for (int i = 0; i < 0 && !b.ResultOverlayActiveForTests; i++) b.AdvanceTickWithFeedbackForTests();
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("battle_result", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureBattleVictory()
        {
            var b = SpawnBattle(10, 20);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;      // CR-177: Reduced Motion = the one still frame of the confetti
            var stage = new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40);
            b.SuppressLevelUpPopupForTests(true);      // CR-254: the plain result tiles state
            b.ForceMatchEndForTests(true, stage);
            b.ForceStarsForTests(2);
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("battle_victory", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }

        [Test]
        public void CaptureLevelUpTier()
        {
            // CR-199: a win that takes the Avatar from level 9 to the tier level 10
            var b = SpawnBattle(10, 9);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("levelup_tier", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }

        [Test]
        public void CaptureLevelUpNonTier()
        {
            // CR-199: a win from level 10 to level 11 (no stat change)
            var b = SpawnBattle(10, 10);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("levelup_nontier", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }

        [Test]
        public void CaptureLevelUp5()
        {
            // CR-199b: level 4 -> 5, where starting HP really falls by 5 today: the Health row must read "no change"
            var b = SpawnBattle(10, 4);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            Capture("levelup_5", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }

        [Test]
        public void CaptureDemoProfile()
        {
            // CR-203: the review-build demo profile (Avatar 30, Chapter 10, 85 cards, 4 spells, 100,000 Gold, 1,650 Gems, a saved 10-card deck) through Home, Settings, Avatar, Collection and Campaign
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            Assert.AreEqual(273, demo.unlockedStageIds.Count, "chapters 1-10 open");
            Assert.AreEqual(85, demo.cardCollection.Count, "85 cards owned");
            Assert.AreEqual(10, demo.activeDeckCardIds.Count, "a saved 10-card deck");
            Assert.AreEqual(4, demo.equippedSpellIds.Count);
            Assert.AreEqual(100000, demo.gold); Assert.AreEqual(1650, demo.gems); Assert.AreEqual(30, demo.avatarLevel);
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(4, SaveSystem.CurrentProfile.equippedSpellIds.Count, "exactly 4 spells equipped after the ownership sync (load + migration)");
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var home = Host("MockHome").AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests(); home.RedirectHomeHubForTests();
            Capture("demo_home", GameObject.Find("EmpireCanvas"));
            StringAssert.Contains("Win Stage 10-1", File.ReadAllText(Path.Combine(OutDir("demo_home"), "rects.txt")), "the Home chapter card shows the real current chapter");
            UnityEngine.Object.DestroyImmediate(home.gameObject); CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var settings = Host("MockSettings").AddComponent<SettingsPresenter>(); settings.Initialize(() => { }, null, () => { });
            Capture("demo_settings", settings.CanvasObjectForTests);
            UnityEngine.Object.DestroyImmediate(settings.gameObject); CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var avatar = Host("MockAvatar").AddComponent<AvatarPresenter>(); avatar.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
            Capture("demo_avatar", avatar.CanvasObjectForTests);
            UnityEngine.Object.DestroyImmediate(avatar.gameObject); CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var c = Host("MockCards").AddComponent<CollectionPresenter>(); c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Capture("demo_collection", c.CanvasObjectForTests);
            UnityEngine.Object.DestroyImmediate(c.gameObject); CampaignMapPresenter.CleanupStaleMetagameCanvases();
            var campaign = Host("MockCampaign").AddComponent<CampaignMapPresenter>(); campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            Capture("demo_campaign", GameObject.Find("CampaignMapCanvas"));
            StringAssert.Contains("Next battle: Stage 10-1 ", File.ReadAllText(Path.Combine(OutDir("demo_campaign"), "rects.txt")), "the Campaign hint names the first open stage");
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureResultProgress()
        {
            // CR-199: the Victory result with the wins strip, the level-up popup already dismissed
            var b = SpawnBattle(10, 10);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
            b.RevealResultOverlayForTests();
            if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
            LevelProgress.Close(GameObject.Find("ResultOverlay").transform);
            Capture("result_progress", GameObject.Find("Canvas"));
            MotionPolicy.ReduceMotion = wasReduced;
        }

        [Test]
        public void CapturePremiumCard()
        {
            // CR-177: the phoenix card detail with its premium figure (GUI-131)
            GiveOwnedCards();
            var p = SaveSystem.CurrentProfile;
            if (!p.cardCollection.Contains("phoenix")) p.cardCollection.Add("phoenix");
            var c = Host("MockPremiumCards").AddComponent<CollectionPresenter>();
            c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            c.ShowDetailForTests("phoenix");
            Capture("premiumcard", c.CanvasObjectForTests);
        }

        [Test]
        public void CapturePremiumAvatar()
        {
            GiveOwnedCards();
            var p = SaveSystem.CurrentProfile;
            if (!p.cardCollection.Contains("archangel")) p.cardCollection.Add("archangel");
            p.selectedAvatarAppearanceId = "archangel";
            var avatar = Host("MockPremiumAvatar").AddComponent<AvatarPresenter>();
            avatar.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { });
            Capture("premiumavatar", avatar.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQuests()
        {
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();      // CR-211 (10): demo profile
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var q = Host("MockQuests").AddComponent<DailyLoginQuestsPresenter>();
            q.Initialize(() => { }, null, null, () => { });      // a campaign callback so GO shows
            Capture("quests", q.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureQuestsDay7()      // CR-276: the 7-day cycle on its last day (the laurel chest)
        {
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            demo.loginStreakIndex = 6; demo.lastLoginClaimUtcDate = string.Empty;
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var q = Host("MockQuestsDay7").AddComponent<DailyLoginQuestsPresenter>();
            q.Initialize(() => { }, null, null, () => { });
            Capture("quests_day7", q.CanvasObjectForTests);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureCargo()      // CR-279: the Cargo screen of the review build (the Frontier hub on the Cargo system), so it can be verified against UX210
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var presenter = BuildWhFrontier("MockCargoCr", MyriadOfDragons.Frontier.Cc10SystemId.Cargo);
            Capture("cargo_cr", presenter.Root.GetComponentInParent<Canvas>().gameObject);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        [Test]
        public void CaptureQuestsDays137()      // CR-288: the strip with today = day 1, day 3 and day 7
        {
            foreach (int idx in new[] { 0, 2, 6 })
            {
                PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
                demo.loginStreakIndex = idx; demo.lastLoginClaimUtcDate = string.Empty;
                SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
                MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
                var q = Host("MockQuestsD" + idx).AddComponent<DailyLoginQuestsPresenter>();
                q.Initialize(() => { }, null, null, () => { });
                Capture("quests_day" + (idx + 1), q.CanvasObjectForTests);
                MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            }
        }

        [Test]
        public void CaptureLoginClaimPopups()      // CR-289: the claim popup on day 5 (Pass XP row) and day 7 (the chest's three grants)
        {
            foreach (int day in new[] { 5, 7 })
            {
                PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
                SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
                MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
                var q = Host("MockClaimD" + day).AddComponent<DailyLoginQuestsPresenter>();
                q.Initialize(() => { }, null, null, () => { });
                var d = MyriadOfDragons.Season.DailyLoginQuestsService.LoginDay(day - 1);
                var res = new MyriadOfDragons.Season.DailyLoginQuestClaimResult { Status = MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, SlotIndex = day - 1, GoldGranted = d.Gold, MaterialsGranted = d.Materials, StaminaGranted = d.Stamina, PassSeasonXpGranted = d.PassXp };
                var m = DailyLoginClaimMoment.Start(q.CanvasObjectForTests.transform, res, () => { });
                m.Tick(0.6f);
                Capture("login_claim_day" + day, q.CanvasObjectForTests);
                MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            }
        }

        [Test]
        public void CaptureExportCampaignStrings()      // CR-289: writes artifacts/campaign_strings.json for tools/export_strings.py (English defaults, no language table loaded)
        {
            StringTable.Clear();
            var sb = new System.Text.StringBuilder("{\"rows\":[");
            bool first = true;
            foreach (string[] r in CampaignMapPresenter.StageTextsForExport())
            {
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"id\":").Append(Json(r[0])).Append(",\"t\":").Append(Json(r[1])).Append(",\"e\":").Append(Json(r[2])).Append(",\"d\":").Append(Json(r[3])).Append('}');
            }
            sb.Append("]}");
            System.IO.Directory.CreateDirectory("artifacts"); System.IO.File.WriteAllText(System.IO.Path.Combine("artifacts", "campaign_strings.json"), sb.ToString());
        }

        private static string Json(string s) => "\"" + (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";

        [Test]
        public void CaptureStoryBusts()      // CR-292: the player speaking (left bust) and enemy commanders of chapters 1, 4 and 8 (right busts clear of AUTO / SKIP)
        {
            foreach (string id in new[] { "1-1_pre", "4-1_pre", "8-1_pre", "10-1_pre" })
            {
                var seq = MyriadOfDragons.Story.StoryDatabase.GetSequence(id);
                var story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(seq, () => { });
                for (int i = 0; i < 8; i++)      // advance to the first line spoken by the other side too
                {
                    Capture("story_" + id.Replace("_pre", "").Replace("-", "_") + "_l" + i, story.CanvasObjectForTests);
                    story.AdvanceForTests();
                    if (story == null || story.CanvasObjectForTests == null) break;
                }
            }
        }

        [Test]
        public void CaptureStoryCommanders()      // CR-296: the Ember Spine commander (a "<stage>_enemy" line of chapter 4) and Eryx (unknown_voice, the 4-30 post hook)
        {
            foreach (string id in new[] { "4-15_pre", "4-30_post" })
            {
                var seq = MyriadOfDragons.Story.StoryDatabase.GetSequence(id);
                var story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(seq, () => { });
                for (int i = 0; i < 6; i++)
                {
                    Capture("story_cmd_" + id.Replace("_", "").Replace("-", "_") + "_l" + i, story.CanvasObjectForTests);
                    story.AdvanceForTests();
                    if (story == null || story.CanvasObjectForTests == null) break;
                }
            }
        }

        [Test]
        public void CaptureSpells()
        {
            // CR-211 (5): the demo profile (Avatar 30, 85 cards, 4 spells equipped) so the library, the loadout and the lock states are all real
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            var s = Host("MockSpells").AddComponent<SpellLoadoutPickerPresenter>();
            s.Initialize(onBack: () => { });
            Capture("spells", GameObject.Find(SpellLoadoutPickerPresenter.CanvasName));
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
        }

        public void Capture(string screen, GameObject canvasObj)
        {
            Assert.IsNotNull(canvasObj, screen + " produced no canvas");
            string dir = OutDir(screen);
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            var camGo = Host("MockCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            foreach (CanvasGroup g in canvasObj.GetComponents<CanvasGroup>()) if (g.alpha < 1f) { Debug.Log("[MockProof] " + screen + ": canvas group '" + g.name + "' alpha " + g.alpha + " -> 1 for the capture"); g.alpha = 1f; }
            Canvas.ForceUpdateCanvases();
            foreach (Camera other in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (other != cam && other.enabled && other.targetTexture != null) other.Render();      // P2530: the screens' own render-texture cameras (the building window, the avatar stage) only render in the player loop: EditMode has none, so the window showed an empty disc
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, screen + ".png"), tex.EncodeToPNG());
            File.WriteAllText(Path.Combine(dir, "rects.txt"), DumpRects(canvas));
            AuditButtons(screen, canvas);
            if (!screen.StartsWith("fontcmp_") && !screen.StartsWith("font_specimen")) LayerCheck(screen, File.ReadAllText(Path.Combine(dir, "rects.txt")));      // the font comparison only needs the picture
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            Assert.IsTrue(File.Exists(Path.Combine(dir, screen + ".png")));
        }

        // ---------------------------------------------------------------- CR-197: relationship check over rects.txt (no pixel magnitudes)
        private static readonly string[] DecorNames = { "Background", "Backdrop", "Mote", "Scene", "Floor", "Scrim", "Ambient", "Glow", "Shine", "Veil", "Fx", "Strip", "Mask", "Ring", "Arena", "Vignette", "Overlay", "Particle", "Decor" };
        private static readonly string[] PopupNames = { "Popup", "Modal", "Toast", "Tooltip", "Dialog" };

        private static readonly string[] WhScreens = { "demo_campaign", "circuit", "memory", "memory_details", "veinrelay", "warroom_picker", "worldmap", "empire_expedition", "guildexpedition", "shop_packs", "vanguard" };

        private struct RectLine { public string Path, Kind, Detail; public Rect R; }

        /// <summary>Reads one screen's rects and writes artifacts/layer_findings.txt lines: (a) a text not inside its own plate, (b) sibling texts overlapping by more than 8 percent of the smaller,
        /// (c) a rect outside the (48,32)-(1872,1048) safe area (backdrops and decor excepted), (d) a popup-named object visible. With MOCK_STRICT=1 any finding FAILS the capture.</summary>
        public static System.Collections.Generic.List<string> LayerCheck(string screen, string rectsText)
        {
            var findings = new System.Collections.Generic.List<string>();
            var lines = new System.Collections.Generic.List<RectLine>();
            var byPath = new System.Collections.Generic.Dictionary<string, RectLine>();
            foreach (string raw in rectsText.Split('\n'))
            {
                string[] f = raw.TrimEnd('\n').Split(new[] { " | " }, 4, StringSplitOptions.None);
                if (f.Length < 3) continue;
                string[] xy = f[2].Replace(" - ", ",").Split(',');
                if (xy.Length != 4 || !float.TryParse(xy[0], out float x0) || !float.TryParse(xy[1], out float y0) || !float.TryParse(xy[2], out float x1) || !float.TryParse(xy[3], out float y1)) continue;
                var rl = new RectLine { Path = f[0], Kind = f[1], Detail = f.Length > 3 ? f[3] : "", R = Rect.MinMaxRect(x0, y0, x1, y1) };
                lines.Add(rl); byPath[rl.Path] = rl;
            }
            bool Decor(string path) { foreach (string d in DecorNames) if (path.IndexOf(d, StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
            var safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
            var textsByParent = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<RectLine>>();
            foreach (RectLine l in lines)
            {
                if (l.R.width < 1f || l.R.height < 1f) continue;
                string parent = l.Path.Contains("/") ? l.Path.Substring(0, l.Path.LastIndexOf('/')) : "";
                bool scrolled = l.Path.Contains("Viewport") || l.Path.Contains("Scroll") || l.Path.Contains("/Content/");      // clipped scroll rows are not on screen
                float insideW = Mathf.Max(0f, Mathf.Min(l.R.xMax, safe.xMax) - Mathf.Max(l.R.xMin, safe.xMin)), insideH = Mathf.Max(0f, Mathf.Min(l.R.yMax, safe.yMax) - Mathf.Max(l.R.yMin, safe.yMin));
                bool wideTitleBox = l.R.width * l.R.height > 0f && insideW * insideH >= 0.75f * l.R.width * l.R.height;      // a box mostly inside: its glyphs sit inside
                if (!Decor(l.Path) && !scrolled && !wideTitleBox && (l.R.xMin < safe.xMin - 1f || l.R.yMin < safe.yMin - 1f || l.R.xMax > safe.xMax + 1f || l.R.yMax > safe.yMax + 1f) && l.Kind == "Text")
                    findings.Add("(c) " + l.Path + " outside the safe area " + RectStr(l.R));
                foreach (string seg in l.Path.Split('/')) { bool pop = false; foreach (string pn in PopupNames) if (seg.StartsWith(pn, StringComparison.OrdinalIgnoreCase) && !seg.StartsWith("Dialogue", StringComparison.OrdinalIgnoreCase)) pop = true; if (pop && screen.IndexOf("modal", StringComparison.OrdinalIgnoreCase) < 0 && !Decor(l.Path)) { findings.Add("(d) " + l.Path + " popup visible"); break; } }
                if (l.Kind == "Text")
                {
                    if (byPath.TryGetValue(parent, out RectLine pl) && pl.Kind == "Image" && !Decor(parent) && !l.Path.EndsWith("SpeakerNameText") && pl.R.width > l.R.width * 0.5f
                        && l.R.Overlaps(pl.R) && (l.R.xMin < pl.R.xMin - 2f || l.R.xMax > pl.R.xMax + 2f || l.R.yMin < pl.R.yMin - 2f || l.R.yMax > pl.R.yMax + 2f))      // partly on its plate = clipped; a text on another plate entirely is not this plate's
                        findings.Add("(a) " + l.Path + " " + RectStr(l.R) + " not inside its plate " + RectStr(pl.R));
                    if (!textsByParent.TryGetValue(parent, out var lst)) textsByParent[parent] = lst = new System.Collections.Generic.List<RectLine>();
                    lst.Add(l);
                }
            }
            foreach (var kv in textsByParent)
                for (int i = 0; i < kv.Value.Count; i++)
                    for (int j = i + 1; j < kv.Value.Count; j++)
                    {
                        Rect a = kv.Value[i].R, b = kv.Value[j].R;
                        if (kv.Value[i].Path.Contains("FloatingText") || kv.Value[i].Path.EndsWith("/Placeholder") || kv.Value[j].Path.EndsWith("/Placeholder")) continue;      // floating numbers overlap by design; a placeholder sits under the typed text by design
                        float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                        if (ox <= 0f || oy <= 0f) continue;
                        if (ox * oy > 0.08f * Mathf.Min(a.width * a.height, b.width * b.height)) findings.Add("(b) " + kv.Value[i].Path + " overlaps " + kv.Value[j].Path.Substring(kv.Value[j].Path.LastIndexOf('/') + 1));
                    }
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts"));
            File.AppendAllText(Path.Combine(root, "layer_findings.txt"), "## " + screen + " (" + findings.Count + ")\n" + string.Join("\n", findings) + (findings.Count > 0 ? "\n" : ""));
            bool whScreen = Array.IndexOf(WhScreens, screen) >= 0;      // WH-owned captures are reported, not failed
            bool strict = Environment.GetEnvironmentVariable("MOCK_STRICT") == "1" || (Environment.GetEnvironmentVariable("MOCK_STRICT") != "0" && !whScreen);      // CR-197b: strict by default for CR's captures
            if (findings.Count > 0 && strict) Assert.Fail(screen + " layer findings:\n" + string.Join("\n", findings));
            return findings;
        }

        /// <summary>CR-230 row 18: every active, interactable Button smaller than 44 px (1920x1080 px) in either direction is appended to artifacts/button_audit.txt.</summary>
        private static void AuditButtons(string screen, Canvas canvas)
        {
            var crt = (RectTransform)canvas.transform; Rect cr = crt.rect;
            var sb = new StringBuilder();
            foreach (Button b in canvas.GetComponentsInChildren<Button>(false))
            {
                if (!b.gameObject.activeInHierarchy || !b.interactable) continue;
                var corners = new Vector3[4]; ((RectTransform)b.transform).GetWorldCorners(corners);
                Vector2 p = crt.InverseTransformPoint(corners[0]), q = crt.InverseTransformPoint(corners[2]);
                float w = (q.x - p.x) / cr.width * W, h = (q.y - p.y) / cr.height * H;
                if (b.targetGraphic != null) { Vector4 pad = b.targetGraphic.raycastPadding; w += (-pad.x - pad.z) * (W / cr.width); h += (-pad.y - pad.w) * (H / cr.height); }      // the grown hit area counts
                if (w < 1f || h < 1f) continue;
                if (w < 44f || h < 44f) sb.AppendLine(screen + " | " + PathOf(b.transform, canvas.transform) + " | " + Mathf.RoundToInt(w) + "x" + Mathf.RoundToInt(h));
            }
            if (sb.Length == 0) return;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts"));
            File.AppendAllText(Path.Combine(root, "button_audit.txt"), sb.ToString());
        }

        private static string RectStr(Rect r) => Mathf.RoundToInt(r.xMin) + "," + Mathf.RoundToInt(r.yMin) + "-" + Mathf.RoundToInt(r.xMax) + "," + Mathf.RoundToInt(r.yMax);

        /// <summary>Every active Text and Image as "path | kind | x0,y0 - x1,y1 | text-or-sprite" in 1920x1080 top-left pixels.</summary>
        public static string DumpRects(Canvas canvas)
        {
            var sb = new StringBuilder();
            var crt = (RectTransform)canvas.transform;
            Rect cr = crt.rect;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(false))
            {
                if (!g.gameObject.activeInHierarchy || !g.enabled) continue;
                var corners = new Vector3[4]; g.rectTransform.GetWorldCorners(corners);
                Vector2 a = crt.InverseTransformPoint(corners[0]), b = crt.InverseTransformPoint(corners[2]);
                float x0 = (a.x - cr.xMin) / cr.width * W, x1 = (b.x - cr.xMin) / cr.width * W, y0 = (cr.yMax - b.y) / cr.height * H, y1 = (cr.yMax - a.y) / cr.height * H;
                string kind = g is Text ? "Text" : g is Image ? "Image" : g.GetType().Name;
                string what = g is Text t ? "\"" + t.text.Replace("\n", "|") + "\" " + t.fontSize + "px" : g is Image im && im.sprite != null ? im.sprite.name : string.Empty;
                sb.AppendLine(PathOf(g.transform, canvas.transform) + " | " + kind + " | " + Mathf.RoundToInt(x0) + "," + Mathf.RoundToInt(y0) + " - " + Mathf.RoundToInt(x1) + "," + Mathf.RoundToInt(y1) + " | " + what);
            }
            return sb.ToString();
        }

        private static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            while (t != null && t != root) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
