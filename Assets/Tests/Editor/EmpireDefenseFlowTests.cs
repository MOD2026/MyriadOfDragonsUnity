using System;
using System.IO;
using MyriadOfDragons.Cards;
using MyriadOfDragons.EmpireDefense;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2613: the playable flow through the REAL presenter path: taps are the buttons' own onClick (hand card, pad, retry), time goes in through the presenter's Advance, and the result panel is read off the canvas.
    /// The reward and profile saves run against a temp save root and a temp progress file. Relationships only.</summary>
    public sealed class EmpireDefenseFlowTests
    {
        private GameObject _host; private string _dir;

        [SetUp] public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "ed_flow_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.CurrentProfile = new PlayerProfile { gold = 1000 };
            EmpireDefenseProgress.PathOverrideForTests = Path.Combine(_dir, "empire_defense.json");
        }

        [TearDown] public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            EmpireDefenseProgress.PathOverrideForTests = null; SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetSnapshotForTests(null);
            try { Directory.Delete(_dir, true); } catch (Exception) { }
        }

        private EmpireDefensePresenter Open()
        {
            if (CardDatabase.Instance == null) new GameObject("CardDb").AddComponent<CardDatabase>().Initialize();
            _host = new GameObject("EmpireDefenseFlowHost"); var p = _host.AddComponent<EmpireDefensePresenter>(); p.Initialize(() => { }); return p;
        }

        private static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { Transform f = Deep(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }

        private static void Tap(EmpireDefensePresenter p, string name)
        {
            Transform t = Deep(p.CanvasObjectForTests.transform, name); Assert.IsNotNull(t, name + " must be on screen");
            Button b = t.GetComponent<Button>(); Assert.IsNotNull(b, name + " is a button"); b.onClick.Invoke(); p.AdvanceForTests(0f);
        }

        private static string TextOf(EmpireDefensePresenter p, string name) { Transform t = Deep(p.CanvasObjectForTests.transform, name); return t == null ? null : t.GetComponent<Text>().text; }

        private static int TowerCount(EmpireDefenseCore c) { int n = 0; for (int l = 0; l < 3; l++) for (int pd = 0; pd < 2; pd++) if (c.TowerAt(l, pd) != null) n++; return n; }

        /// <summary>One real turn: tap the first affordable hand card, then the first empty pad. False when nothing can be placed now.</summary>
        private static bool TapPlaceOne(EmpireDefensePresenter p)
        {
            EmpireDefenseCore c = p.CoreForTests; int card = -1;
            for (int i = 0; i < c.Hand.Count; i++) if (c.Hand[i].Cost <= c.Resource) { card = i; break; }
            if (card < 0) return false;
            for (int l = 0; l < 3; l++) for (int pd = 0; pd < 2; pd++) if (c.PadEmpty(l, pd)) { Tap(p, "Card_" + card); Tap(p, "Pad_" + l + "_" + pd); return true; }
            return false;
        }

        [Test] public void TapCardThenEmptyPad_PlacesATower_AndSpendsTheCardCost()
        {
            EmpireDefensePresenter p = Open(); p.StartRun(0, 5); EmpireDefenseCore c = p.CoreForTests;
            int card = -1; for (int i = 0; i < c.Hand.Count; i++) if (c.Hand[i].Cost <= c.Resource) { card = i; break; }
            Assert.GreaterOrEqual(card, 0, "the opening hand has a card the starting Resource can pay");
            int cost = c.Hand[card].Cost, before = c.Resource; string id = c.Hand[card].Id;
            Tap(p, "Card_" + card); Assert.AreEqual(before, c.Resource, "selecting a card spends nothing");
            Tap(p, "Pad_1_0");
            Assert.IsNotNull(c.TowerAt(1, 0)); Assert.AreEqual(id, c.TowerAt(1, 0).Card.Id);
            Assert.AreEqual(before - cost, c.Resource, "the tower cost its card's Resource");
            Assert.IsNotNull(Deep(p.CanvasObjectForTests.transform, "Tower_1_0"), "the tower is drawn on that pad");
        }

        [Test] public void TapAnOccupiedPad_ChangesNothing()
        {
            EmpireDefensePresenter p = Open(); p.StartRun(0, 5); EmpireDefenseCore c = p.CoreForTests;
            Assert.IsTrue(TapPlaceOne(p)); int towers = TowerCount(c), resource = c.Resource; string firstId = null;
            for (int l = 0; l < 3 && firstId == null; l++) for (int pd = 0; pd < 2; pd++) if (c.TowerAt(l, pd) != null) { firstId = c.TowerAt(l, pd).Card.Id; Tap(p, "Card_0"); Tap(p, "Pad_" + l + "_" + pd); break; }
            Assert.AreEqual(towers, TowerCount(c)); Assert.AreEqual(resource, c.Resource, "a tap on a taken pad spends nothing");
        }

        [Test] public void TapAPadWithNoCardPicked_ChangesNothing()
        {
            EmpireDefensePresenter p = Open(); p.StartRun(0, 5); EmpireDefenseCore c = p.CoreForTests; int before = c.Resource;
            Tap(p, "Pad_0_0"); Assert.AreEqual(0, TowerCount(c)); Assert.AreEqual(before, c.Resource);
        }

        [Test] public void RunToVictory_ShowsTheResultPanel_WithTheFirstClearReward_AndARepeatPaysNothing()
        {
            EmpireDefensePresenter p = Open(); EmpireDefenseCore c = null; int goldBefore = SaveSystem.CurrentProfile.gold;
            for (int seed = 1; seed <= 40 && (c == null || c.Outcome != EmpireDefenseOutcome.Won); seed++)
            {
                p.StartRun(0, seed); c = p.CoreForTests;
                for (int step = 0; step < 600 && c.Outcome == EmpireDefenseOutcome.Running; step++) { TapPlaceOne(p); p.AdvanceForTests(1f); }
                if (c.Outcome == EmpireDefenseOutcome.Lost) EmpireDefenseProgressReset();
            }
            Assert.AreEqual(EmpireDefenseOutcome.Won, c.Outcome, "a player who keeps tapping cards onto pads wins D1 on some seed");
            Assert.AreEqual("VICTORY", TextOf(p, "ResultTitle"));
            Assert.AreEqual("Reward: +100 Gold, +50 Materials", TextOf(p, "ResultReward"));
            Assert.AreEqual(goldBefore + 100, SaveSystem.CurrentProfile.gold, "the reward reached the profile");
            Assert.IsTrue(EmpireDefenseProgress.IsCleared(0));
            Assert.IsNotNull(Deep(p.CanvasObjectForTests.transform, "ResultRetry")); Assert.IsNotNull(Deep(p.CanvasObjectForTests.transform, "ResultBack"));
            // a repeat clear: same seed again through the TRY AGAIN button's own path
            int goldAfterFirst = SaveSystem.CurrentProfile.gold;
            Tap(p, "ResultRetry"); Assert.IsNull(Deep(p.CanvasObjectForTests.transform, "ResultTitle"), "TRY AGAIN starts a fresh run");
            c = p.CoreForTests; Assert.AreEqual(EmpireDefenseOutcome.Running, c.Outcome);
            for (int guard = 0; guard < 4 && c.Outcome != EmpireDefenseOutcome.Won; guard++)
            {
                for (int step = 0; step < 600 && c.Outcome == EmpireDefenseOutcome.Running; step++) { TapPlaceOne(p); p.AdvanceForTests(1f); }
                if (c.Outcome == EmpireDefenseOutcome.Won) break; Tap(p, "ResultRetry"); c = p.CoreForTests;
            }
            Assert.AreEqual(EmpireDefenseOutcome.Won, c.Outcome);
            StringAssert.StartsWith("No reward", TextOf(p, "ResultReward")); Assert.AreEqual(goldAfterFirst, SaveSystem.CurrentProfile.gold);
        }

        private static void EmpireDefenseProgressReset() { }      // a loss never marks a clear, so nothing to undo; kept as an explicit note that the loop relies on it

        [Test] public void RunToDefeat_ShowsTheResultPanel_AndPaysNothing()
        {
            EmpireDefensePresenter p = Open(); p.StartRun(0, 5); EmpireDefenseCore c = p.CoreForTests; int goldBefore = SaveSystem.CurrentProfile.gold;
            for (int step = 0; step < 400 && c.Outcome == EmpireDefenseOutcome.Running; step++) p.AdvanceForTests(1f);      // no tower is ever placed
            Assert.AreEqual(EmpireDefenseOutcome.Lost, c.Outcome);
            Assert.AreEqual("DEFEAT", TextOf(p, "ResultTitle")); StringAssert.StartsWith("No reward", TextOf(p, "ResultReward"));
            Assert.AreEqual(goldBefore, SaveSystem.CurrentProfile.gold); Assert.IsFalse(EmpireDefenseProgress.IsCleared(0));
        }

        [Test] public void TheHubTile_ExistsAndOpensTheEntry()
        {
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text); ReleaseFlags.SetSnapshotForTests(s);
            Assert.IsTrue(ReleaseFlags.EmpireDefenseVisible, "the shipped flag shows the tile");
            _host = new GameObject("HubHost"); var home = _host.AddComponent<HomePagePresenter>();
            CollectionAssert.Contains(home.ActivitiesHubLabelsForTests(), StringTable.T("homepagepresenter.empire_defense", "EMPIRE DEFENSE"));
            if (CardDatabase.Instance == null) new GameObject("CardDb").AddComponent<CardDatabase>().Initialize();
            home.OpenEmpireDefenseForTests();      // the tile's own action
            var ed = _host.GetComponent<EmpireDefensePresenter>(); Assert.IsNotNull(ed, "the tile opened the Empire Defense presenter");
            Assert.IsNotNull(Deep(ed.CanvasObjectForTests.transform, "Start_0")); Assert.IsNotNull(Deep(ed.CanvasObjectForTests.transform, "Start_2"));
            Tap(ed, "Start_1"); Assert.IsNotNull(ed.CoreForTests, "START opens the board"); Assert.IsNotNull(Deep(ed.CanvasObjectForTests.transform, "Pad_2_1"));
        }
    }
}
