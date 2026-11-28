using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// CC13 QA sweep: one CaptureQa_&lt;Screen&gt; test per player-facing screen, each built with the real presenter on the demo review profile with the closed-test sandbox
    /// flag forced on, rendered at 1920x1080 to artifacts/cc13_qa/&lt;name&gt;.png under the project root. Standalone (not derived from MockProofCapture, whose [Test] methods would
    /// otherwise be inherited and re-run). It asserts only that the screen builds and renders; no layer or button audit is applied.
    /// Screens deliberately not built here: none skipped; "Commander" and "AvatarSummary" are the same AvatarPresenter summary view (one file each, same capture).
    /// </summary>
    public sealed class MockProofCaptureQa
    {
        private const int W = 1920, H = 1080;
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _saveDir;

        private static string QaDir()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "artifacts", "cc13_qa"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDQa_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            ReviewBuild.SetOverrideForTests(null);
            ReleaseFlags.SetOverrideForTests(null);
            GuildHallEntryPresenter.StoreClientOverrideForTests = null;
            GuildHallEntryPresenter.DemoLookForTests = false;
            EmpirePresenter.OpenAsHome = false;
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = null;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private GameObject Host(string name) { var go = new GameObject(name); _spawned.Add(go); return go; }

        /// <summary>The demo review profile (Avatar 30, Chapter 10, 85 cards, a saved deck, 4 spells), the review build on, and the closed-test sandbox flag forced on.</summary>
        private void Begin()
        {
            PlayerProfile demo = MyriadOfDragons.Metagame.DemoData.DemoReviewProfile.Build();
            SaveSystem.Save(demo); SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            ReleaseFlags.Snapshot snap = ReleaseFlags.Defaults(true);
            snap.closed_test_sandbox = true;
            ReleaseFlags.SetSnapshotForTests(snap);
            if (CardDatabase.Instance == null) Host("QaCardDb").AddComponent<CardDatabase>().Initialize();
        }

        private static void SettleCanvas(GameObject canvas)
        {
            if (canvas == null) return;
            var rt = canvas.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
        }

        private void Shot(string name, GameObject canvasObj)
        {
            Assert.IsNotNull(canvasObj, name + " produced no canvas");
            SettleCanvas(canvasObj);
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            Assert.IsNotNull(canvas, name + ": object has no Canvas");
            Camera cam = Host("QaCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            foreach (CanvasGroup g in canvasObj.GetComponents<CanvasGroup>()) if (g.alpha < 1f) g.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            string path = Path.Combine(QaDir(), name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            Assert.IsTrue(File.Exists(path));
        }

        private static GameObject CanvasOf(Component c) => c.GetComponentInParent<Canvas>().gameObject;

        // ------------------------------------------------------------------ Empire
        [Test]
        public void CaptureQa_EmpireHome()
        {
            Begin();
            EmpirePresenter.OpenAsHome = true;
            var empire = Host("QaEmpireHome").AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: () => { });
            Shot("EmpireHome", empire.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_EmpireBuildingDetail()
        {
            Begin();
            var d = Host("QaBuilding").AddComponent<EmpireBuildingDetailPresenter>();
            d.Initialize(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, () => { });
            Shot("EmpireBuildingDetail", GameObject.Find(EmpireBuildingDetailPresenter.CanvasName));
        }

        // ------------------------------------------------------------------ Shop (0 FEATURED, 1 CARD PACKS, 2 SUPPLIES)
        private void ShopTab(string name, int tab)
        {
            Begin();
            var shop = Host("Qa" + name).AddComponent<ShopPresenter>();
            shop.Initialize(SaveSystem.CurrentProfile, onBackToHome: () => { });
            shop.SelectTabForTests(tab);
            Shot(name, shop.CanvasObjectForTests);
        }

        [Test] public void CaptureQa_ShopPacks() => ShopTab("ShopPacks", 1);
        [Test] public void CaptureQa_ShopFeatured() => ShopTab("ShopFeatured", 0);
        [Test] public void CaptureQa_ShopSupplies() => ShopTab("ShopSupplies", 2);

        // ------------------------------------------------------------------ Deck builder / Collection
        [Test]
        public void CaptureQa_DeckBuilderCards()
        {
            // the shell's COLLECTION tab is DeckBuilderPresenter's owned-cards view (DeckShellTab.Collection)
            Begin();
            var d = Host("QaDeckCards").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { });
            d.ShowCollectionTab();
            Shot("DeckBuilderCards", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureQa_DeckBuilderDeck()
        {
            // the default DeckBuilderPresenter view with the saved 10-card active deck (same call as MockProofCapture.CaptureDeck)
            Begin();
            var d = Host("QaDeck").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { });
            Shot("DeckBuilderDeck", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureQa_DeckBuilderFormation()
        {
            Begin();
            var d = Host("QaFormation").AddComponent<DeckBuilderPresenter>();
            d.Initialize(onBackToHome: () => { }, startOnFormation: true);
            Shot("DeckBuilderFormation", GameObject.Find("DeckBuilderCanvas"));
        }

        [Test]
        public void CaptureQa_CollectionCards()
        {
            Begin();
            var prof = SaveSystem.CurrentProfile;
            prof.collectionSchemaVersion = CollectionSchemaRules.CurrentCollectionSchemaVersion;
            prof.cardProgression = new List<CardProgressionRecord>();
            foreach (string id in prof.cardCollection) prof.cardProgression.Add(new CardProgressionRecord { cardId = id, copyCount = 2, cardLevel = 12, evolutionStep = 0 });
            var c = Host("QaCollection").AddComponent<CollectionPresenter>();
            c.Initialize(onBackToHome: () => { }, onOpenDeckBuilder: () => { });
            Shot("CollectionCards", c.CanvasObjectForTests);
        }

        // ------------------------------------------------------------------ Guild
        private static MyriadOfDragons.Frontier.Cc10FrontierClient GuildClient() => new MyriadOfDragons.Frontier.Cc10FrontierClient(new MockProofGuildGateway());

        [Test]
        public void CaptureQa_GuildHall()
        {
            Begin();
            var p = Host("QaGuildHall").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            Shot("GuildHall", p.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_GuildMembers()
        {
            Begin();
            var client = GuildClient();
            var m = Host("QaGuildMembers").AddComponent<GuildHallManagementPresenter>();
            m.Initialize(onBack: () => { }, clientOrNull: client);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            Shot("GuildMembers", CanvasOf(m.RootForTests));
        }

        [Test]
        public void CaptureQa_GuildStore()
        {
            Begin();
            var storeClient = GuildClient();
            GuildHallEntryPresenter.StoreClientOverrideForTests = () => storeClient;
            storeClient.RefreshGuildIdentityAsync().GetAwaiter().GetResult(); storeClient.RefreshGuildHallManagementAsync().GetAwaiter().GetResult();
            var p = Host("QaGuildStore").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.OpenGuildStoreForTests();
            Shot("GuildStore", p.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_GuildDonations()      // the Embassy / Donations tile panel
        {
            Begin();
            var p = Host("QaGuildDonations").AddComponent<GuildHallEntryPresenter>();
            p.Initialize(onBack: () => { });
            p.OpenTilePanelForTests("Donations", "DONATIONS");
            Shot("GuildDonations", p.CanvasObjectForTests);
        }

        private GameObject OpenFrontierScreen(string section, string rankScope)
        {
            var client = GuildClient();
            var f = Host("QaFrontier" + section).AddComponent<Cc10FrontierPresenter>();
            f.Initialize(onBack: () => { }, client: client, guildId: () => client.GuildId);
            client.RefreshGuildIdentityAsync().GetAwaiter().GetResult();
            client.RefreshAsync().GetAwaiter().GetResult();
            client.RefreshResearchCatalogAsync().GetAwaiter().GetResult();
            if (rankScope != null) client.RefreshRankingViewAsync(rankScope, "S1", client.GuildId).GetAwaiter().GetResult();
            f.SelectSection(section);
            if (rankScope != null) f.SelectSection(section);
            return CanvasOf(f.Root);
        }

        [Test]
        public void CaptureQa_GuildResearch()
        {
            Begin();
            Shot("GuildResearch", OpenFrontierScreen(Cc10SystemId.GuildResearch, null));
        }

        [Test]
        public void CaptureQa_GuildRankings()
        {
            Begin();
            Shot("GuildRankings", OpenFrontierScreen(Cc10SystemId.GuildRankings, Cc10RankingScope.Guild));
        }

        [Test]
        public void CaptureQa_GuildExpedition()
        {
            Begin();
            var g = Host("QaGuildExp").AddComponent<GuildExpeditionPresenter>();
            g.Initialize(onBack: () => { });
            Shot("GuildExpedition", GameObject.Find(GuildExpeditionPresenter.CanvasName));
        }

        // ------------------------------------------------------------------ Frontier (Missions, Vein Relay, World Map), Circuit, War Room
        private sealed class QaMapGateway : ICc10FrontierGateway
        {
            public Cc10FrontierSnapshot Snap;
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, System.Threading.CancellationToken ct) where T : Cc10ResultBase
            {
                if (typeof(T) == typeof(Cc10FrontierSnapshot)) return System.Threading.Tasks.Task.FromResult((T)(Cc10ResultBase)Snap);
                T other = Activator.CreateInstance<T>(); other.success = true;
                return System.Threading.Tasks.Task.FromResult(other);
            }
        }

        private static Cc10MapNodeDto MapNode(string id, string region, int x, int y, bool owned, bool unlocked, bool discovered, bool available, bool contest, params string[] nb) =>
            new Cc10MapNodeDto { nodeId = id, regionId = region, phase = Cc10MapPhase.HomeOutpost, encounterBand = "A", layoutX = x, layoutY = y, owned = owned, phaseUnlocked = unlocked, discovered = discovered, available = available, isContestDistrict = contest, neighbors = nb };

        [Test]
        public void CaptureQa_Missions()
        {
            Begin();
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1,
                phases = new[] { new Cc10PhaseDto { phase = Cc10MapPhase.HomeOutpost, unlocked = true } },
                tavern = new Cc10TavernDto { level = 3, activeMissionSlots = 3 },
                missions = new[]
                {
                    new Cc10MissionDto { missionId = "QA Mission Front", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, spotId = "Front", nodeId = "Stormwatch", readyUtcMs = 11000, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 30, demoDailyAttempts = 3, demoRewardGold = 300, demoRewardMaterials = 200, demoRewardStamina = 5 },
                    new Cc10MissionDto { missionId = "QA Mission Middle", type = Cc10MissionType.RelicRescue, status = Cc10MissionStatus.Completed, spotId = "Middle", nodeId = "Glenhollow", readyUtcMs = 900, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 45, demoDailyAttempts = 3, demoRewardGold = 450, demoRewardMaterials = 260, demoRewardStamina = 5 },
                    new Cc10MissionDto { missionId = "QA Mission Back", type = Cc10MissionType.VeinConvoy, status = Cc10MissionStatus.Active, spotId = "Back", nodeId = "Ravenford", readyUtcMs = 11000, demoPowerRequirement = 1000, demoHeroesMin = 1, demoHeroesMax = 3, demoStaminaCost = 10, demoDurationMinutes = 60, demoDailyAttempts = 3, demoRewardGold = 600, demoRewardMaterials = 400, demoRewardStamina = 5 },
                } };
            var client = new Cc10FrontierClient(new QaMapGateway { Snap = snap }, new Cc10ServerClock(() => 1000));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            var presenter = Host("QaMissions").AddComponent<Cc10FrontierPresenter>();
            presenter.Initialize(() => { }, client);
            presenter.SelectSection(Cc10SystemId.Missions);
            Shot("Missions", CanvasOf(presenter.Root));
        }

        [Test]
        public void CaptureQa_CommandCircuit()
        {
            Begin();
            var c = Host("QaCircuit").AddComponent<SoloCircuitPresenter>();
            c.Initialize(SaveSystem.CurrentProfile, DateTime.UtcNow, onBack: () => { });
            Shot("CommandCircuit", GameObject.Find(SoloCircuitPresenter.CanvasName));
        }

        [Test]
        public void CaptureQa_WarRoomPicker()
        {
            Begin();
            var warRoom = Host("QaWarRoomPicker").AddComponent<TacticalPuzzlePresenter>();
            warRoom.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), () => { });
            Shot("WarRoomPicker", warRoom.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_WarRoomPuzzle()
        {
            Begin();
            var warRoom = Host("QaWarRoomPuzzle").AddComponent<TacticalPuzzlePresenter>();
            var puzzles = TacticalPuzzleLibrary.AvailablePuzzles();
            warRoom.Initialize(puzzles, () => { });
            bool opened = false;
            for (int i = 0; i < puzzles.Count && !opened; i++)
            {
                if (puzzles[i] == null || puzzles[i].PlayerBoard == null || puzzles[i].PlayerBoard.Count == 0) continue;
                opened = warRoom.OpenSlotForTests(i);
            }
            Assert.IsTrue(opened, "War Room unit puzzle did not open");
            Shot("WarRoomPuzzle", warRoom.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_VeinRelay()
        {
            Begin();
            var snap = new Cc10FrontierSnapshot { success = true, serverUtcMs = 1000, stateVersion = 1,
                nodes = Array.Empty<Cc10MapNodeDto>(), phases = Array.Empty<Cc10PhaseDto>(),
                minigame = new Cc10MinigameSessionDto { sessionId = "demo-relay", seed = "demo-seed", rulesetVersion = "demo-v1", status = Cc10MinigameStatus.Active, startedUtcMs = 1000, expiresUtcMs = 31000 } };
            var client = new Cc10FrontierClient(new QaMapGateway { Snap = snap }, new Cc10ServerClock(() => 1000));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            var p = Host("QaVeinRelay").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, client);
            var open = typeof(Cc10FrontierPresenter).GetMethod("OpenMinigamePlaySurface", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(open, "Cc10FrontierPresenter.OpenMinigamePlaySurface not found (reflection)");
            open.Invoke(p, new object[] { snap.minigame });
            var lane = p.Root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.gameObject.name == "Btn_Lane_Front");
            if (lane != null) lane.onClick.Invoke();
            Shot("VeinRelay", CanvasOf(p.Root));
        }

        [Test]
        public void CaptureQa_WorldMap()
        {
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
            Begin();
            var client = new Cc10FrontierClient(new QaMapGateway { Snap = snap }, new Cc10ServerClock(() => 0));
            Assert.IsTrue(client.RefreshAsync().GetAwaiter().GetResult());
            var p = Host("QaWorldMap").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, client);
            p.SelectSection(Cc10SystemId.WorldMap);
            var openMap = typeof(Cc10FrontierPresenter).GetMethod("OpenWorldMapSpatialView", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (openMap != null) openMap.Invoke(p, null);
            Shot("WorldMap", CanvasOf(p.Root));
        }

        // ------------------------------------------------------------------ Avatar / Commander
        private AvatarPresenter BuildAvatar()
        {
            Begin();
            MyriadOfDragons.Save.AchievementFlags.MemoryOverride = new HashSet<string> { "FirstWin", "FirstEvolve" };
            var avatar = Host("QaAvatar").AddComponent<AvatarPresenter>();
            avatar.Initialize(onBackToHome: () => { }, onOpenSpellLoadout: () => { }, onOpenStory: () => { });
            return avatar;
        }

        [Test]
        public void CaptureQa_CommanderSummary()
        {
            var a = BuildAvatar();
            Shot("CommanderSummary", a.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_AvatarSummary()
        {
            var a = BuildAvatar();
            a.SetSummaryVisibleForTests(true);
            Shot("AvatarSummary", a.CanvasObjectForTests);
        }

        private void AvatarTab(int tab)
        {
            var a = BuildAvatar();
            a.SetSummaryVisibleForTests(false);      // the tabs live behind the summary (LevelInfo button toggles SetSummaryVisible(false))
            a.ShowAvatarTab(tab);
            Shot("AvatarTab" + tab, a.CanvasObjectForTests);
        }

        [Test] public void CaptureQa_AvatarTab0() => AvatarTab(0);
        [Test] public void CaptureQa_AvatarTab1() => AvatarTab(1);
        [Test] public void CaptureQa_AvatarTab2() => AvatarTab(2);
        [Test] public void CaptureQa_AvatarTab3() => AvatarTab(3);

        // ------------------------------------------------------------------ Campaign / Story
        [Test]
        public void CaptureQa_CampaignChapters()
        {
            Begin();
            var hub = Host("QaChapterHub").AddComponent<CampaignChapterHubPresenter>();
            hub.Initialize(SaveSystem.CurrentProfile, openChapter: _ => { }, back: () => { });
            Shot("CampaignChapters", hub.transform.Find("CampaignChapterHubCanvas").gameObject);      // the hub parents its canvas under the presenter host
        }

        [Test]
        public void CaptureQa_CampaignStagePopup()
        {
            Begin();
            var campaign = Host("QaCampaignPopup").AddComponent<CampaignMapPresenter>();
            campaign.Initialize(() => { }, _ => CampaignLaunchOutcome.BlockedInvalidConfig);
            campaign.OpenChapterViewForTests(1);
            campaign.OpenBigStagePanelForTests(0, "1-1");
            Shot("CampaignStagePopup", campaign.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_StoryScene()
        {
            Begin();
            var seq = MyriadOfDragons.Story.StoryDatabase.GetSequence("1-1_pre");
            var story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(seq, () => { });
            story.AdvanceForTests();
            Shot("StoryScene", story.CanvasObjectForTests);
        }

        // ------------------------------------------------------------------ Battle
        private GameBootstrap SpawnBattle(int deckSize, int level)
        {
            PlayerBattleState.SetShuffleSeedForTests(298);
            var dbGo = Host("QaBattleDb"); var db = dbGo.AddComponent<CardDatabase>(); db.Initialize();
            var ids = new List<string>();
            foreach (var c in db.AllCards) { if (c.Id != "dragon") ids.Add(c.Id); if (ids.Count >= deckSize) break; }
            var profile = new PlayerProfile { avatarLevel = level, cardCollection = new List<string>(ids), activeDeckCardIds = new List<string>(ids) };
            SaveSystem.Save(profile); SaveSystem.ResetCurrentProfileForTests();
            ReviewBuild.SetOverrideForTests(true);
            var go = Host("QaBattle"); var b = go.AddComponent<GameBootstrap>(); b.Initialize();
            foreach (string n in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject c in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (c.name == n && !_spawned.Contains(c)) _spawned.Add(c);
            return b;
        }

        private static void PlaceDemoLineup(GameBootstrap b, int max)
        {
            Lane[] order = { Lane.Front, Lane.Middle, Lane.Back, Lane.Front, Lane.Middle, Lane.Back, Lane.Front, Lane.Middle, Lane.Back };
            for (int n = 0; n < max && n < order.Length; n++)
            {
                var hand = new List<Card>(b.Battle.PlayerState.Hand);
                hand.Sort((x, y) => (y.Attack + y.Health).CompareTo(x.Attack + x.Health));
                bool placed = false;
                foreach (Card c in hand)
                {
                    if (c.ResourceCost > b.Battle.PlayerState.Resource) continue;
                    foreach (Lane tryLane in new[] { order[n], Lane.Front, Lane.Middle, Lane.Back })
                    {
                        if (!b.Battle.PlayerState.Lanes[tryLane].HasRoomFor(c)) continue;
                        b.HandCardPressedForTests(c);
                        if (b.SelectedCardForTests != c) { b.HandCardPressedForTests(c); if (b.SelectedCardForTests != c) break; }
                        b.LanePressedForTests(tryLane); placed = true; break;
                    }
                    if (placed) break;
                }
                if (!placed) break;
            }
        }

        [Test]
        public void CaptureQa_BattlePlacing()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 4);
            b.ForceStageBoardForTests = true; b.RefreshAllForTests();
            b.ApplyStageBackdropForTests("3-14");
            Shot("BattlePlacing", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureQa_BattleCombat()
        {
            var b = SpawnBattle(10, 20);
            b.Battle.PlayerState.Resource = 60;
            PlaceDemoLineup(b, 6);
            b.ForceStageBoardForTests = true;
            b.StartBattleForTests();
            foreach (Lane fl in new[] { Lane.Front, Lane.Middle, Lane.Back }) { foreach (var u in b.Battle.PlayerState.Lanes[fl].Cards) u.BuffMaxHealth(100); foreach (var u in b.Battle.EnemyState.Lanes[fl].Cards) u.BuffMaxHealth(100); }
            for (int i = 0; i < 3; i++) b.AdvanceTickWithFeedbackForTests();
            b.ApplyStageBackdropForTests("3-14");
            Shot("BattleCombat", GameObject.Find("Canvas"));
        }

        [Test]
        public void CaptureQa_BattleVictory()
        {
            var b = SpawnBattle(10, 20);
            bool wasReduced = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            try
            {
                b.SuppressLevelUpPopupForTests(true);
                b.ForceMatchEndForTests(true, new CampaignStageData("1-1", "Stage 1-1", "Orc Scout", "", "", 120, 5, true, null, 40));
                b.ForceStarsForTests(2);
                b.RevealResultOverlayForTests();
                if (b.ResultOverlayGroupForTests != null) b.ResultOverlayGroupForTests.alpha = 1f;
                Shot("BattleVictory", GameObject.Find("Canvas"));
            }
            finally { MotionPolicy.ReduceMotion = wasReduced; }
        }

        // ------------------------------------------------------------------ Social / season / misc
        [Test]
        public void CaptureQa_Events()
        {
            Begin();
            var e = Host("QaEvents").AddComponent<EventsPresenter>();
            e.Initialize(() => { }, (out string n, out string c) => { n = "Dragon Festival"; c = "2d 18h"; return true; }, () => { });
            Shot("Events", GameObject.Find("EventsCanvas") ?? GameObject.FindObjectOfType<Canvas>().gameObject);
        }

        [Test]
        public void CaptureQa_BattlePass()
        {
            Begin();
            var b = Host("QaPass").AddComponent<BattlePassPresenter>();
            b.Initialize(() => { });
            Shot("BattlePass", b.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_DailyLogin()
        {
            // DailyLoginQuestsPresenter is both the Daily Login strip and the Quests screen; the login-day-3 state is captured here, Quests below
            Begin();
            var prof = SaveSystem.CurrentProfile; prof.loginStreakIndex = 2; prof.lastLoginClaimUtcDate = string.Empty;
            var q = Host("QaDailyLogin").AddComponent<DailyLoginQuestsPresenter>();
            q.Initialize(() => { }, null, null, () => { });
            Shot("DailyLogin", q.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Quests()
        {
            Begin();
            var q = Host("QaQuests").AddComponent<DailyLoginQuestsPresenter>();
            q.Initialize(() => { }, null, null, () => { });
            Shot("Quests", q.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Chat()
        {
            Begin();
            var c = Host("QaChat").AddComponent<ChatSocialPresenter>();
            c.Initialize(() => { }, new MyriadOfDragons.Metagame.DemoData.DemoChatSocialGateway());
            Shot("Chat", c.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Friends()
        {
            Begin();
            var f = Host("QaFriends").AddComponent<FriendsPresenter>();
            f.Initialize(() => { }, new MockProofFriendsGateway());
            Shot("Friends", f.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Mail()
        {
            Begin();
            var m = Host("QaMail").AddComponent<MailInboxPresenter>();
            m.Initialize(() => { }, new MyriadOfDragons.Frontier.MailClient(new MockProofMailGateway()));
            Shot("Mail", m.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Bazaar()
        {
            Begin();
            var p = Host("QaBazaar").AddComponent<BazaarPresenter>();
            p.Initialize(onBack: () => { }, gateway: new MyriadOfDragons.Metagame.DemoData.DemoBazaarGateway());
            Shot("Bazaar", p.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_Settings()
        {
            Begin();
            var s = Host("QaSettings").AddComponent<SettingsPresenter>();
            s.Initialize(() => { }, null, () => { });
            Shot("Settings", s.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_SpellLoadout()
        {
            Begin();
            var s = Host("QaSpellLoadout").AddComponent<SpellLoadoutPickerPresenter>();
            s.Initialize(onBack: () => { });
            Shot("SpellLoadout", s.CanvasObjectForTests);
        }

        [Test]
        public void CaptureQa_SpellLibrary()
        {
            // The Spell Library is the same presenter as the loadout picker (Library3D / LibraryV2 partials); a fresh build with the first slot selected so the detail side shows.
            Begin();
            var s = Host("QaSpellLibrary").AddComponent<SpellLoadoutPickerPresenter>();
            s.Initialize(onBack: () => { });
            s.SelectSlotForTests(0);
            Shot("SpellLibrary", s.CanvasObjectForTests);
        }

        // ------------------------------------------------------------------ Index
        [Test]
        public void CaptureQa_Index()
        {
            string dir = QaDir();
            var files = Directory.GetFiles(dir, "*.png").Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            File.WriteAllText(Path.Combine(dir, "INDEX.txt"),
                "CC13 QA captures (1920x1080), " + files.Count + " files. Run the other CaptureQa_* tests first (this lists what is on disk).\n" + string.Join("\n", files) + "\n");
            Assert.IsTrue(File.Exists(Path.Combine(dir, "INDEX.txt")));
        }
    }
}
