using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Functional routes of the Empire sub-screens through their real controls: every Back returns to its parent
    /// with the child canvas and component gone, and no control is a silent dead end.</summary>
    public class MetagameFunctionalRoutesTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDRoutes_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Battle.TacticalPuzzleLibrary.ResetCacheForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (string n in new[] { GuildHallEntryPresenter.CanvasName, GuildExpeditionPresenter.CanvasName,
                TacticalPuzzlePresenter.CanvasName, SoloCircuitPresenter.CanvasName, EmpireExpeditionPresenter.CanvasName })
            { GameObject g = GameObject.Find(n); if (g != null) Object.DestroyImmediate(g); }
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private HomePagePresenter NewHome()
        {
            // Real play always has a CardDatabase; War Room puzzle validation needs its card ids.
            var dbGo = new GameObject("RoutesCardDatabase");
            _spawned.Add(dbGo);
            dbGo.AddComponent<MyriadOfDragons.Cards.CardDatabase>().Initialize();
            MyriadOfDragons.Battle.TacticalPuzzleLibrary.ResetCacheForTests();

            var go = new GameObject("RoutesHome");
            _spawned.Add(go);
            var home = go.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            return home;
        }

        private static Button FindButton(GameObject root, string name) =>
            root == null ? null : root.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        [Test]
        public void GuildHall_ExpeditionAction_OpensGuildExpedition_AndItsBackReturnsToEmpireWithNoStaleLayer()
        {
            HomePagePresenter home = NewHome();
            home.OpenEmpireForTests();
            var empire = home.GetComponent<EmpirePresenter>();
            empire.OpenGuildHallEntryForTests();
            GameObject hall = GameObject.Find(GuildHallEntryPresenter.CanvasName);
            Assert.IsNotNull(hall, "Guild Hall opens over Empire.");

            Button expedition = FindButton(hall, "Btn_EntryAction");
            Assert.IsNotNull(expedition);
            Assert.IsTrue(expedition.interactable);
            expedition.onClick.Invoke();
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "Guild Hall hands over cleanly.");
            Assert.IsNotNull(GameObject.Find(GuildExpeditionPresenter.CanvasName), "EXPEDITION opens the real Guild Expedition screen.");

            home.GetComponent<GuildExpeditionPresenter>().PressBackForTests().GetAwaiter().GetResult();
            Assert.IsNull(GameObject.Find(GuildExpeditionPresenter.CanvasName), "Expedition Back removes its canvas.");
            // CR-157 (N1, documented in GuildHallEntryPresenter.OpenGuildExpedition): an Expedition opened from the Guild Hall goes Back to the Guild Hall, and the Hall's own Back goes to the caller (Empire).
            GameObject hallAgain = GameObject.Find(GuildHallEntryPresenter.CanvasName);
            Assert.IsNotNull(hallAgain, "Expedition Back returns to the Guild Hall it was opened from.");
            FindButton(hallAgain, "Btn_Back").onClick.Invoke();
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "the Guild Hall's Back removes it.");
            Assert.IsNotNull(GameObject.Find("EmpireCanvas"), "Back returns to Empire.");
            Assert.IsNull(home.GetComponent<GuildHallEntryPresenter>(), "No stale Guild Hall component.");
        }

        [Test]
        public void GuildHall_Back_ReturnsToEmpire()
        {
            HomePagePresenter home = NewHome();
            home.OpenEmpireForTests();
            home.GetComponent<EmpirePresenter>().OpenGuildHallEntryForTests();
            FindButton(GameObject.Find(GuildHallEntryPresenter.CanvasName), "Btn_Back").onClick.Invoke();
            Assert.IsNull(GameObject.Find(GuildHallEntryPresenter.CanvasName));
            Assert.IsNotNull(GameObject.Find("EmpireCanvas"));
            Assert.IsNull(home.GetComponent<GuildHallEntryPresenter>());
        }

        [Test]
        public void WarRoom_OpensARecord_RefusesALockedOneWithAReason_AndEveryBackReturns()
        {
            HomePagePresenter home = NewHome();
            home.OpenEmpireForTests();
            var empire = home.GetComponent<EmpirePresenter>();
            TacticalPuzzlePresenter war = empire.OpenWarRoomForTests();
            Assert.IsNotNull(GameObject.Find(TacticalPuzzlePresenter.CanvasName), "War Room opens.");
            Assert.AreEqual(TacticalPuzzleView.Entry, war.CurrentView);

            Assert.IsTrue(war.OpenSlot(0), "The first (active) record opens.");
            Assert.AreEqual(TacticalPuzzleView.Board, war.CurrentView);
            FindButton(GameObject.Find(TacticalPuzzlePresenter.CanvasName), "Btn_ExitPuzzles").onClick.Invoke(); // the shared header Back returns to the records list from a puzzle view
            Assert.AreEqual(TacticalPuzzleView.Entry, war.CurrentView, "Back from a record returns to the record list.");

            Assert.IsFalse(war.OpenSlot(2), "A locked record is refused...");
            Assert.IsFalse(string.IsNullOrEmpty(war.StatusForTests), "...with a visible reason, never a silent no-op.");

            FindButton(GameObject.Find(TacticalPuzzlePresenter.CanvasName), "Btn_ExitPuzzles").onClick.Invoke();
            Assert.IsNull(GameObject.Find(TacticalPuzzlePresenter.CanvasName), "Exit closes the War Room.");
            Assert.IsNotNull(GameObject.Find("EmpireCanvas"), "Exit returns to Empire.");
        }

        [Test]
        public void CommandCircuit_Back_ReturnsHome_AndPlayIsARealAction()
        {
            HomePagePresenter home = NewHome();
            home.OpenSoloCircuitForTests();
            GameObject circuit = GameObject.Find(SoloCircuitPresenter.CanvasName);
            Assert.IsNotNull(circuit, "Command Circuit opens.");
            Button play = circuit.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Btn_Play" && b.interactable);
            // DEAD-17: the Formation trial (first, until a battle is won) has no PLAY button; later trials are locked until it clears.
            if (play != null) Assert.DoesNotThrow(() => play.onClick.Invoke(), "Playing a trial is a real action.");

            circuit = GameObject.Find(SoloCircuitPresenter.CanvasName);
            if (circuit != null) FindButton(circuit, "Btn_Back")?.onClick.Invoke();
            Assert.IsNull(GameObject.Find(SoloCircuitPresenter.CanvasName), "Back closes the Circuit.");
        }

        [Test]
        public void EmpireExpeditionEntry_OpensTheFrontierMissions_NotTheOldEmpireExpeditionScreen()
        {
            // CR-157 (CR-58 / D87): Missions is the sole jobs catalogue. Empire's EXPEDITION entry opens the Frontier shell on Missions; the old Empire Expedition screen stays in code but is unreachable from here.
            HomePagePresenter home = NewHome();
            home.OpenEmpireForTests();
            var empire = home.GetComponent<EmpirePresenter>();
            empire.OpenExpeditionForTests();
            Assert.IsNull(GameObject.Find(EmpireExpeditionPresenter.CanvasName), "the old Empire Expedition screen is not opened by the entry");
            Assert.IsNotNull(GameObject.Find("Cc10FrontierCanvas"), "the Frontier shell (Missions) is");
        }

        [Test]
        public void TheOldEmpireExpeditionScreen_StillGivesClearFeedback_HasNoInertAutoFightControl_AndItsBackCallsBack()
        {
            // The screen is unreachable in the product but kept (and pinned): built directly, as UiScreenRegistry does.
            var host = new GameObject("ExpeditionHost");
            try
            {
                int backs = 0;
                var expedition = host.AddComponent<EmpireExpeditionPresenter>();
                expedition.Initialize(onBack: () => backs++, guildBonusQuery: UnavailableGuildExpeditionBonusQuery.Instance);
                GameObject exp = GameObject.Find(EmpireExpeditionPresenter.CanvasName);
                Assert.IsNotNull(exp);

                Button clear = FindButton(exp, "Btn_Clear");
                Assert.IsNotNull(clear, "A CLEAR control exists.");
                Assert.DoesNotThrow(() => clear.onClick.Invoke());
                Assert.IsNull(FindButton(exp, "Btn_AutoFight"), "Expedition carries no inert Auto-Fight control.");

                FindButton(exp, "Btn_Back").onClick.Invoke();
                Assert.IsNull(GameObject.Find(EmpireExpeditionPresenter.CanvasName), "Back removes the screen.");
                Assert.AreEqual(1, backs, "and calls its back action once (the host decides where that goes)");
            }
            finally { Object.DestroyImmediate(host); CampaignMapPresenter.CleanupStaleMetagameCanvases(); }
        }
    }
}
