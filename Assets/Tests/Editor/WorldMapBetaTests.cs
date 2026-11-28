using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WORLDMAP: the closed-beta World Map. A pure model test (nodes follow the player's progress) and click-through tests with real onClick calls: the Home rail's WORLD MAP, a node, the detail text, EXPAND.
    /// Flags are the shipped release_flags.json (closed_test_sandbox on, world_map on). No network: the shell runs on the sandbox's local demo gateway.</summary>
    public class WorldMapBetaTests
    {
        private readonly List<Object> _spawned = new List<Object>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWorldMap_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            SaveSystem.Save(new PlayerProfile { gold = 12_000, gems = 300, stamina = 80, maxStamina = 100, constructionMaterials = 4_000, avatarLevel = 8 });
            SaveSystem.ResetCurrentProfileForTests();
            StringTable.Clear();
            string text = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Resources", "Config", "release_flags.json"));
            ReleaseFlags.SetSnapshotForTests(ReleaseFlags.Parse(text));
            ReleaseFlags.SetBetaUnlockAllForTests(false);
            ReviewBuild.SetOverrideForTests(false);
            AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));
            Cc10FrontierPresenter.ExternalTargetOverrideForTests = null;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            Cc10FrontierPresenter.ExternalTargetOverrideForTests = null;
            foreach (Object o in _spawned) if (o != null) Object.DestroyImmediate(o);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c != null) Object.DestroyImmediate(c.gameObject);
            ReleaseFlags.SetSnapshotForTests(null); ReleaseFlags.SetBetaUnlockAllForTests(null); ReviewBuild.SetOverrideForTests(null);
            AgeGate.ClearForTests();
            StringTable.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GameObject Host(string name) { var go = new GameObject(name); _spawned.Add(go); return go; }

        private static Transform Find(Transform root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static string TextOf(Transform root, string name) { Transform t = Find(root, name); Text x = t != null ? t.GetComponent<Text>() : null; return x != null ? x.text : null; }

        private static WorldMapBetaProgress Progress(params string[] unlocked)
        {
            var p = new WorldMapBetaProgress { MaxChapter = 3, GuildOn = true, EmpireDefenseOn = true, MemoryOn = true, VeinRelayOn = true, TavernOpen = true };
            foreach (string s in unlocked) p.UnlockedStages.Add(s);
            return p;
        }

        // ---- the model: nodes follow the player's real progress

        [Test]
        public void Model_FreshPlayer_FirstChapterIsCurrent_NextChaptersAndTavernAreLocked_WithRequirements()
        {
            WorldMapBetaProgress p = Progress("1-1"); p.TavernOpen = false;
            List<WorldMapBetaNode> nodes = WorldMapBetaModel.Build(p);
            WorldMapBetaNode ch1 = nodes.First(n => n.Key == WorldMapBetaModel.ChapterKey(1)), ch2 = nodes.First(n => n.Key == WorldMapBetaModel.ChapterKey(2));
            Assert.AreEqual(WorldMapBetaState.Battle, ch1.State);
            Assert.AreEqual(WorldMapBetaState.Locked, ch2.State);
            Assert.IsTrue(ch2.Requirements.Any(r => !r.Met), "a locked node lists at least one unmet requirement");
            WorldMapBetaNode cargo = nodes.First(n => n.Key == WorldMapBetaModel.KeyCargo);
            Assert.AreEqual(WorldMapBetaState.Locked, cargo.State);
            Assert.IsTrue(cargo.Requirements.Any(r => !r.Met));
            Assert.AreEqual(WorldMapBetaState.Cleared, nodes.First(n => n.Key == WorldMapBetaModel.KeyCastle).State);
            Assert.AreEqual(nodes.Count, nodes.Select(n => n.Key).Distinct().Count(), "every node has its own key");
        }

        [Test]
        public void Model_ClearingAChapterOpensTheNext_AndTavernOpensCargoAndMissions()
        {
            WorldMapBetaProgress p = Progress("1-1", "1-2", "1-3", "2-1"); p.GateLevel = WorldMapBetaModel.GateLevelFor(2);
            List<WorldMapBetaNode> nodes = WorldMapBetaModel.Build(p);
            Assert.AreEqual(WorldMapBetaState.Cleared, nodes.First(n => n.Key == WorldMapBetaModel.ChapterKey(1)).State, "chapter 2 is unlocked, so chapter 1 is cleared");
            Assert.AreEqual(WorldMapBetaState.Battle, nodes.First(n => n.Key == WorldMapBetaModel.ChapterKey(2)).State);
            Assert.AreEqual(WorldMapBetaState.Locked, nodes.First(n => n.Key == WorldMapBetaModel.ChapterKey(3)).State);
            Assert.AreEqual(WorldMapBetaState.Available, nodes.First(n => n.Key == WorldMapBetaModel.KeyCargo).State);
            Assert.AreEqual(WorldMapBetaState.Available, nodes.First(n => n.Key == WorldMapBetaModel.KeyMissions).State);
        }

        [Test]
        public void Model_FeatureFlagsDecideWhichNodesExist_AndEveryNodeSitsInsideTheMapView()
        {
            WorldMapBetaProgress p = Progress("1-1"); p.VeinRelayOn = false; p.EmpireDefenseOn = false; p.MemoryOn = false; p.GuildOn = false;
            List<WorldMapBetaNode> nodes = WorldMapBetaModel.Build(p);
            foreach (string k in new[] { WorldMapBetaModel.KeyVein, WorldMapBetaModel.KeyDefense, WorldMapBetaModel.KeyMemory, WorldMapBetaModel.KeyGuild }) Assert.IsFalse(nodes.Any(n => n.Key == k), k + " is hidden when its feature is off");
            foreach (WorldMapBetaNode n in WorldMapBetaModel.Build(Progress("1-1")))
            {
                Assert.That(n.X, Is.InRange(60f, 1500f)); Assert.That(n.Y, Is.InRange(60f, 1000f));
                Assert.IsNotEmpty(n.Rewards, n.Key + " shows what it pays"); Assert.IsNotEmpty(n.Requirements, n.Key + " shows its requirement checklist");
            }
        }

        // ---- click through: the shell on the sandbox gateway

        private Cc10FrontierPresenter BuildMap(out Cc10FrontierClient client)
        {
            client = new Cc10FrontierClient(new DemoCc10FrontierGateway());
            var p = Host("WorldMapShell").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => { }, client);
            p.SelectSection(Cc10SystemId.WorldMap);
            return p;
        }

        private static void Click(Transform root, string name)
        {
            Transform t = Find(root, name);
            Assert.IsNotNull(t, name + " exists");
            Button b = t.GetComponent<Button>();
            Assert.IsNotNull(b, name + " is a button");
            Assert.IsTrue(b.interactable, name + " is interactable");
            b.onClick.Invoke();
        }

        [Test]
        public void Map_SelectingNodes_FillsTheDetailPanel_LockedNodeShowsItsChecklist_AndExpandOpensTheScreen()
        {
            Assert.IsTrue(ReleaseFlags.ClosedTestSandboxEnabled && ReleaseFlags.ModuleEnabled(ReleaseFlags.Module.WorldMap), "the shipped flags have the map on");
            Cc10FrontierPresenter shell = BuildMap(out _);
            Transform root = shell.Root;
            Assert.IsNotNull(Find(root, "MapView"), "the map root exists");
            Assert.IsNotNull(Find(root, "NodeDetail"), "the detail panel exists");
            Assert.IsTrue(shell.SandboxNodesForTests.Count >= 5, "the nodes come from the player's progress");

            // a locked chapter: its requirement checklist and a disabled EXPAND
            Click(root, "Node_" + WorldMapBetaModel.ChapterKey(2));
            Assert.AreEqual(WorldMapBetaModel.ChapterKey(2), shell.SelectedMapNodeForTests);
            StringAssert.Contains("Chapter 2", TextOf(root, "NodeTitle"));
            Assert.AreEqual("LOCKED", Find(Find(root, "StateChip"), "Text").GetComponent<Text>().text);
            Assert.IsNotNull(Find(root, "Req_0"), "the requirement rows exist");
            StringAssert.Contains("Clear Chapter 1", TextOf(root, "Req_0"));
            Assert.IsFalse(Find(root, "Btn_NodeAction").GetComponent<Button>().interactable, "EXPAND is disabled on a locked node");

            // an available node: Cargo Depot; EXPAND opens the Cargo section of the shell
            Click(root, "Node_" + WorldMapBetaModel.KeyCargo);
            StringAssert.Contains("Cargo Depot", TextOf(root, "NodeTitle"));
            Assert.AreEqual("EXPAND", Find(root, "ActionLabel").GetComponent<Text>().text);
            Click(root, "Btn_NodeAction");
            Assert.AreEqual(Cc10SystemId.Cargo, shell.ActiveSection, "EXPAND on Cargo Depot opens the Cargo screen");
            Assert.AreEqual(WorldMapBetaTarget.Cargo, shell.LastOpenedTarget);
        }

        [Test]
        public void Map_ExpandOnTheCurrentChapter_HandsOverToTheCampaign()
        {
            var opened = new List<WorldMapBetaTarget>();
            Cc10FrontierPresenter.ExternalTargetOverrideForTests = t => opened.Add(t);
            Cc10FrontierPresenter shell = BuildMap(out _);
            Click(shell.Root, "Node_" + WorldMapBetaModel.ChapterKey(1));
            StringAssert.Contains("Chapter 1", TextOf(shell.Root, "NodeTitle"));
            Click(shell.Root, "Btn_NodeAction");
            CollectionAssert.AreEqual(new[] { WorldMapBetaTarget.Campaign }, opened);
        }

        [Test]
        public void Map_BackButton_LeavesTheMap()
        {
            int backs = 0;
            var p = Host("WorldMapShellBack").AddComponent<Cc10FrontierPresenter>();
            p.Initialize(() => backs++, new Cc10FrontierClient(new DemoCc10FrontierGateway()));
            p.SelectSection(Cc10SystemId.WorldMap);
            Click(p.Root, "Btn_Back");
            Assert.AreEqual(1, backs, "Back runs the shell's way out");
        }

        // ---- click through: the Home rail

        [Test]
        public void HomeRail_WorldMapButton_SitsBelowGuildHall_OpensTheMap_AndBackReturnsHome()
        {
            var go = Host("WorldMapHomeHarness");
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            var canvasGo = new GameObject("WorldMapChromeCanvas", typeof(RectTransform)); _spawned.Add(canvasGo);
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EmpireHomeChrome chrome = EmpireHomeChrome.Build(canvasGo.transform, f, f, null);
            Transform root = chrome.Root.transform;

            Transform guild = Find(root, "RailHit_GUILD HALL"), world = Find(root, "RailHit_WORLD MAP");
            Assert.IsNotNull(guild, "the Guild Hall rail entry is drawn");
            Assert.IsNotNull(world, "the WORLD MAP rail entry is drawn");
            Assert.Less(((RectTransform)world).anchorMin.y, ((RectTransform)guild).anchorMin.y, "WORLD MAP is below GUILD HALL (the hit area sits lower on the screen)");
            Assert.IsNotNull(Find(root, "Rail_WORLD MAP_Icon"), "the rail entry has its kit icon");

            Button hit = world.GetComponent<Button>();
            Assert.IsNotNull(hit);
            hit.onClick.Invoke();
            var shell = go.GetComponent<Cc10FrontierPresenter>();
            Assert.IsNotNull(shell, "the click opened the map");
            Assert.AreEqual(Cc10SystemId.WorldMap, shell.ActiveSection);
            Assert.IsNotNull(Find(shell.Root, "MapView"), "the map root exists");

            Click(shell.Root, "Btn_Back");
            Assert.IsNull(go.GetComponent<Cc10FrontierPresenter>(), "Back closes the map");
        }
    }
}
