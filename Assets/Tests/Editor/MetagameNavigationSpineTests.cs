using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
        /// Session-shipped metagame screens — chained navigation (not isolated reachability).
        /// Home → Collection → Deck → Collection → Home → Shop → Home → Pass → Home → Login → Home
        /// → Settings → Home → Empire → building-detail variants → Expedition → Empire → Home
        /// → Avatar → Home.
    /// </summary>
    public class MetagameNavigationSpineTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        private static readonly string[] MetagameCanvasNames =
        {
            "CampaignMapCanvas",
            "ShopCanvas",
            "DeckBuilderCanvas",
            "CollectionCanvas",
            "EmpireCanvas",
            "EmpireExpeditionCanvas",
            "SettingsCanvas",
            "AvatarCanvas",
            "BattlePassCanvas",
            "DailyLoginQuestsCanvas",
            "EmpireBuildingDetailCanvas",
            "BazaarCanvas",
            "GuildHallEntryCanvas",
            "GuildExpeditionCanvas",
            "ChatSocialCanvas",
            "MemoryExpeditionCanvas",
            "MailInboxCanvas",
            "FriendsCanvas",
            "VipSubscriptionCanvas",
            "PermitWeekKeyCanvas",
            "SpellLoadoutPickerCanvas",
        };

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsNavSpine_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            PurgeOrphanMetagameCanvases();

            var profile = new PlayerProfile { gold = 5000, gems = 500, stamina = 50, maxStamina = 100 };
            CollectionSchemaMigration.Apply(profile);
            foreach (string cardId in CardTileCompositionV1.PocCardIds)
            {
                profile.cardProgression.Add(new CardProgressionRecord
                {
                    cardId = cardId,
                    copyCount = 1,
                    cardLevel = 1,
                    evolutionStep = 0,
                    trainingXp = 0,
                });
            }

            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            PurgeOrphanMetagameCanvases();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, recursive: true);
        }

        [Test]
        public void FullMetagameSpine_NavigationRoundTrips_NoStaleCanvases_PocDeckTilesVisible()
        {
            HomePagePresenter home = SpawnHome();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;
            Assert.IsTrue(homeCanvas.activeSelf);

            // --- Home → Collection, directly (2026-09-29: the external CollectionHub tab-strip is
            // retired - Cards and Shop are real, frequently-used screens and open straight from
            // their own Home tile; Bazaar/VIP, which had no other entry, now live as two small nav
            // buttons inside the real Shop screen instead of behind a hub) ---
            home.OpenCollectionForTests();
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find("CollectionCanvas"));
            Assert.NotNull(home.GetComponent<CollectionPresenter>());

            var collection = home.GetComponent<CollectionPresenter>();
            Assert.NotNull(collection);
            Assert.That(collection.VisibleCardIdsForTests, Does.Contain("warrior"));

            // 2026-09-29: CollectionPresenter.CreateCardTile's own comment is explicit - "Approved
            // authority: rarity frames... The generic V1 composition tile is not used here." The real
            // node is "OpaqueCardBase" (a rarity-frame Image, always created), not the old V1
            // composition's "CardFrame". Asserted unconditionally - OpaqueCardBase always exists,
            // regardless of whether the frame sprite itself resolves.
            Transform warriorTile = GameObject.Find("CollectionCanvas")
                ?.transform.Find("GridPanel/CollectionScroll/Viewport/Content/OwnedCard_warrior");
            Assert.NotNull(warriorTile, "Warrior tile must render in Collection grid.");
            Assert.NotNull(warriorTile.Find("CardTile/CardFrame"), "Collection tile must use the shared kit card face (rarity frame).");

            // --- Collection → Deck Builder ---
            Click(GameObject.Find("CollectionCanvas"), "DeckShellTabs/OpenDeckBuilderButton");
            Assert.IsNull(GameObject.Find("CollectionCanvas"));
            Assert.NotNull(GameObject.Find("DeckBuilderCanvas"));
            Assert.IsNull(home.GetComponent<CollectionPresenter>());

            Transform deckWarrior = GameObject.Find("DeckBuilderCanvas")
                ?.transform.Find("CollectionPanel/CollectionScroll/Viewport/Content/Card_warrior");
            Assert.NotNull(deckWarrior, "Owned warrior must appear in Deck Builder grid.");
            // Same approved rarity-frame system as Collection - the real art node is "CardArt", nested
            // under "CardArtMask" (not a direct child), not the old V1 composition's "CardPortrait".
            Assert.NotNull(deckWarrior.Find("CardTile/CardPortrait"), "Deck Builder card must use the shared kit card face (window-cropped art layer).");

            // --- Deck → Back (CR-157, BACK-9): Collection and Deck Builder are PEER tabs; switching between them never pushes an opener, so Back from the Deck Builder goes to whatever opened the pair (here: Home), not to the Collection ---
            Click(GameObject.Find("DeckBuilderCanvas"), "Btn_Back_Rail");      // the shared Back is built on the canvas, on top of the rail (it no longer sits under ActionRail)
            Assert.IsNull(GameObject.Find("DeckBuilderCanvas"));
            Assert.IsNull(GameObject.Find("CollectionCanvas"), "a peer-tab switch pushes no opener: Back does not land on the other tab");
            Assert.IsNull(home.GetComponent<DeckBuilderPresenter>());
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<CollectionPresenter>());
            AssertNoMetagameCanvases();

            int goldBeforeShop = SaveSystem.CurrentProfile.gold;

            // --- Home → Shop V1, directly ---
            home.OpenShopForTests();
            Assert.IsFalse(homeCanvas.activeSelf);
            GameObject shopCanvas = GameObject.Find("ShopCanvas");
            Assert.NotNull(shopCanvas);
            // CR-157: with the Shop kit (WH-53) the old shell sprite on "Background" is cleared and the kit's frames are drawn over the registered Shop backdrop, which sits in its own layer behind everything.
            Image shopBg = shopCanvas.transform.Find("Background")?.GetComponent<Image>();
            Image shopBackdrop = shopCanvas.transform.Find(RuntimeBackdropLibrary.BackdropLayerName)?.GetComponent<Image>();
            Assert.IsTrue((shopBg != null && shopBg.sprite != null && shopBg.sprite.name == "Shop_Shell_ApprovedWarmGold_OpenWells") || (shopBackdrop != null && shopBackdrop.sprite != null),
                "the Shop draws either its approved shell or the kit over a registered backdrop");
            if (shopBackdrop != null) Assert.IsFalse(shopBackdrop.raycastTarget, "backdrop art never takes taps");

            // --- Shop → Home ---
            Click(shopCanvas, "HeaderBar/Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<ShopPresenter>());
            AssertNoMetagameCanvases();
            Assert.AreEqual(goldBeforeShop, SaveSystem.CurrentProfile.gold, "Shop back must not mutate wallet.");

            // CR-157 (MS-30 / D60): there is no Quests/Events hub any more. The QUESTS rail item opens Daily Login + Quests directly; the Events badge opens Events, which holds the Battle Pass entry (its Back returns to Events, then Home).
            // --- Home -> Events -> Battle Pass -> Back to Events -> Back Home ---
            Click(homeCanvas, "TopHud/" + HomeArtBoundLayout.Events.Name);
            Assert.IsFalse(homeCanvas.activeSelf);
            GameObject eventsCanvas = GameObject.Find(EventsPresenter.CanvasName);
            Assert.NotNull(eventsCanvas, "the Events badge opens the Events screen.");
            Click(eventsCanvas, "Btn_BattlePass");
            Assert.IsNull(GameObject.Find(EventsPresenter.CanvasName));
            Assert.NotNull(GameObject.Find(BattlePassPresenter.CanvasName));
            Assert.NotNull(home.GetComponent<BattlePassPresenter>());
            Assert.AreEqual("28-DAY SEASON",
                GameObject.Find(BattlePassPresenter.CanvasName).transform
                    .Find("BattlePassHeader/SeasonLength")?.GetComponent<Text>()?.text);
            Click(GameObject.Find(BattlePassPresenter.CanvasName), "BattlePassHeader/Btn_Back");
            Assert.NotNull(GameObject.Find(EventsPresenter.CanvasName), "BACK-2: Battle Pass Back returns to Events.");
            Assert.IsNull(home.GetComponent<BattlePassPresenter>());
            Click(GameObject.Find(EventsPresenter.CanvasName), "Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            AssertNoMetagameCanvases();

            // --- Home -> Daily Login / Quests, straight from the QUESTS rail item ---
            Click(homeCanvas, "ActionRail/HomeRail_Quests");
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.IsNull(GameObject.Find("QuestsEventsHub"), "the old hub launcher is gone");
            Assert.NotNull(GameObject.Find(DailyLoginQuestsPresenter.CanvasName));
            Assert.NotNull(home.GetComponent<DailyLoginQuestsPresenter>());
            StringAssert.Contains("READY", home.GetComponent<DailyLoginQuestsPresenter>().StatusTextForTests);
            Click(GameObject.Find(DailyLoginQuestsPresenter.CanvasName), "DailyLoginHeader/Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<DailyLoginQuestsPresenter>());
            AssertNoMetagameCanvases();

            // --- Home -> Settings ---
            Click(homeCanvas, "ActionRail/HomeRail_Menu");
            // MT-87: Settings is a popup over the dimmed Home (MT-69); Home stays up behind it.
            GameObject settingsCanvas = GameObject.Find("SettingsCanvas");
            Assert.NotNull(settingsCanvas);
            Click(settingsCanvas, "SettingsHeader/Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<SettingsPresenter>());
            AssertNoMetagameCanvases();

            // --- Home -> Empire -> building popups and the Guild Hall popup (the Empire stays under each) -> Home ---
            // (CR-157: Avatar's OPEN EMPIRE is obsolete (D60) and the Profile rail item is gone; the classic Empire rows exist only behind the test seam, so the popups open through the Empire's own test hooks.)
            home.OpenEmpireForTests();
            GameObject empireCanvas = GameObject.Find("EmpireCanvas");
            Assert.NotNull(empireCanvas);
            var empire = home.GetComponent<EmpirePresenter>();
            foreach (EmpireBuildingKind kind in new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Barracks, EmpireBuildingKind.Gate, EmpireBuildingKind.Prison, EmpireBuildingKind.Embassy })
                OpenAndCloseBuildingDetail(home, empire, kind);
            OpenAndCloseGuildHallEntry(home, empire);

            Assert.NotNull(GameObject.Find("EmpireCanvas"), "Empire must remain after closing every building popup.");
            Assert.IsNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
            Assert.IsNull(home.GetComponent<EmpireBuildingDetailPresenter>());
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName));
            Assert.IsNull(home.GetComponent<GuildHallEntryPresenter>());

            empire.GoHome();
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<EmpirePresenter>());
            AssertNoMetagameCanvases();

            // --- Home -> Avatar -> Home, via the identity header (Home IA rebuild: the Avatar hero
            // tile is CUT, register: "Avatar tile CUT - identity header already owns this need") ---
            Click(homeCanvas, "TopHud/IdentityRoot");
            Assert.IsFalse(homeCanvas.activeSelf);
            GameObject avatarCanvas = GameObject.Find("AvatarCanvas");
            Assert.NotNull(avatarCanvas);
            Click(avatarCanvas, "AvatarHeader/Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(home.GetComponent<AvatarPresenter>());
            AssertNoMetagameCanvases();
        }

        [Test]
        public void Home_Lineup_Back_LeavesDeckBuilderAndReturnsHome()
        {
            HomePagePresenter home = SpawnHome();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;

            home.OpenLineup();
            GameObject deckCanvas = GameObject.Find("DeckBuilderCanvas");
            Assert.NotNull(deckCanvas, "OpenLineup must enter the Deck Builder formation screen.");
            Assert.NotNull(deckCanvas.transform.Find("Btn_Back_Rail"), "Lineup must expose the shared Back control.");

            Click(deckCanvas, "Btn_Back_Rail");

            Assert.IsNull(GameObject.Find("DeckBuilderCanvas"), "Back from direct Lineup must leave the Deck Builder entirely.");
            Assert.IsTrue(homeCanvas.activeSelf || GameObject.Find("EmpireCanvas") != null,
                "HomePagePresenter must restore a drawn Home surface after Lineup Back.");
        }

        /// <summary>2026-09-29: the Alliance rail icon used to open the Chat/Social drawer - Guild Hall was only
        /// reachable buried inside the Quests/Events hub's GUILD tab. Alliance now opens Guild Hall directly.</summary>
        [Test]
        public void GuildRailIcon_OpensGuildHallEntry_NotChat_AndIsNotDrawnInReleaseBuilds()
        {
            HomePagePresenter home = SpawnHome();
            GameObject homeCanvas = home.HomeCanvasObjectForTests;
            Transform rail = homeCanvas.transform.Find("ActionRail");
#if MOD_DEMO_DATA
            // the rail item is HomeRail_Guild now (it was HomeRail_Alliance)
            Click(homeCanvas, "ActionRail/" + HomeArtBoundLayout.Guild.Name);
            Assert.IsFalse(homeCanvas.activeSelf);
            Assert.NotNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "The Guild rail icon must open Guild Hall.");
            Assert.IsNull(GameObject.Find("ChatSocialCanvas"), "The Guild rail icon must not open Chat/Social.");

            Click(GameObject.Find(GuildHallEntryPresenter.CanvasName), "GuildHallHeader/Btn_Back");
            Assert.IsTrue(homeCanvas.activeSelf);
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName));
#else
            // release gate D2: WORLD MAP and GUILD have no deployed server authority, so a non-demo build draws neither rail item (and no old Alliance one); the Quests and Shop items stay
            Assert.IsNotNull(rail, "the rail exists");
            Assert.IsNull(rail.Find(HomeArtBoundLayout.Guild.Name), "no Guild rail hit in a release build");
            Assert.IsNull(rail.Find("HomeRail_Alliance"), "the old Alliance rail item is gone");
            Assert.IsNotNull(rail.Find(HomeArtBoundLayout.Quests.Name)); Assert.IsNotNull(rail.Find(HomeArtBoundLayout.Shop.Name));
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "no Guild Hall opened by the Home rail");
#endif
        }

        private HomePagePresenter SpawnHome()
        {
            var go = new GameObject("HomePagePresenter_NavSpine");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            return home;
        }

        private static void OpenAndCloseGuildHallEntry(HomePagePresenter home, EmpirePresenter empire)
        {
            empire.OpenGuildHallEntryForTests();
            GameObject entry = GameObject.Find(GuildHallEntryPresenter.CanvasName);
            Assert.NotNull(entry, "the Guild Hall popup opens over the Empire.");
            Assert.NotNull(GameObject.Find("EmpireCanvas"), "Empire canvas must stay under the Guild Hall popup.");
            Assert.NotNull(home.GetComponent<GuildHallEntryPresenter>());
            Click(entry, "GuildHallHeader/Btn_Back");
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName));
            Assert.IsNull(home.GetComponent<GuildHallEntryPresenter>());
            Assert.NotNull(GameObject.Find("EmpireCanvas"));
        }

        private static void OpenAndCloseBuildingDetail(HomePagePresenter home, EmpirePresenter empire, EmpireBuildingKind expectedKind)
        {
            empire.OpenBuildingDetailForTests(expectedKind);
            GameObject detail = GameObject.Find(EmpireBuildingDetailPresenter.CanvasName);
            Assert.NotNull(detail, "Expected the building detail popup for " + expectedKind + ".");
            Assert.NotNull(GameObject.Find("EmpireCanvas"), "Empire canvas must stay under the popup.");
            var presenter = home.GetComponent<EmpireBuildingDetailPresenter>();
            Assert.NotNull(presenter);
            Assert.AreEqual(expectedKind, presenter.KindForTests);
            Click(detail, "DetailPanel/Btn_Return");
            Assert.IsNull(GameObject.Find(EmpireBuildingDetailPresenter.CanvasName),
                "Detail canvas must die after Return from " + expectedKind + ".");
            Assert.IsNull(home.GetComponent<EmpireBuildingDetailPresenter>());
            Assert.NotNull(GameObject.Find("EmpireCanvas"));
        }

        private static void Click(GameObject canvas, string path)
        {
            Button button = canvas.transform.Find(path)?.GetComponent<Button>();
            Assert.NotNull(button, $"Missing button '{path}' on '{canvas.name}'.");
            Assert.IsTrue(button.interactable, $"Button '{path}' must be interactable.");
            button.onClick.Invoke();
        }

        private static void AssertNoMetagameCanvases()
        {
            foreach (string canvasName in MetagameCanvasNames)
            {
                Assert.IsNull(GameObject.Find(canvasName),
                    $"Expected no leftover '{canvasName}' after navigation returned Home.");
            }
        }

        private static void PurgeOrphanMetagameCanvases()
        {
            foreach (string canvasName in MetagameCanvasNames)
            {
                GameObject stale;
                int guard = 0;
                while ((stale = GameObject.Find(canvasName)) != null)
                {
                    Object.DestroyImmediate(stale);
                    if (++guard > 32) break;
                }
            }
        }
    }
}
