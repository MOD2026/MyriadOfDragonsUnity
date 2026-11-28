using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-56: LayoutAudit over the Command Circuit, War Room and Memory Expedition screens. The Formation card's task text owns a rect clear of its reward chips,
    /// the War Room intro texts sit inside the intro panel, and the Memory round counter is in the ring (no extra pill over the carved bar).</summary>
    public class Wh56LayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDWh56_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private static void Settle(GameObject canvas)
        {
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        private static void AssertClean(LayoutAudit.Report report, string what)
        {
            Assert.AreEqual(0, report.TextOverlaps, what + ": overlapping texts");
            Assert.AreEqual(0, report.TextOutsidePlate, what + ": text outside its plate");
            Assert.AreEqual(0, report.ButtonLabelsOutside, what + ": button label outside its button");
        }

        [Test]
        public void CommandCircuit_FormationCard_TaskTextIsClearOfTheRewardChips()
        {
            var go = new GameObject("Wh56Solo");
            _spawned.Add(go);
            var presenter = go.AddComponent<SoloCircuitPresenter>();
            presenter.Initialize(SaveSystem.CurrentProfile, new DateTime(2026, 8, 26, 12, 0, 0, DateTimeKind.Utc), onBack: null);
            _spawned.Add(presenter.CanvasObjectForTests);
            Settle(presenter.CanvasObjectForTests);
            Transform card = presenter.CanvasObjectForTests.transform.Find("TrialList/Trial_" + SoloCircuitTrial.Formation);
            Assert.IsNotNull(card, "the Formation card is built");
            Rect status = WorldRect((RectTransform)card.Find("Status"));
            Rect chips = WorldRect((RectTransform)card.Find("RewardChips"));
            Assert.IsFalse(status.Overlaps(chips), "the task text and the reward chips are disjoint");
            AssertClean(LayoutAudit.Scan(presenter.CanvasObjectForTests.transform), "Command Circuit");
        }

        [Test]
        public void WarRoom_IntroTexts_AreInsideTheIntroPanel_AndTheAuditIsClean()
        {
            var go = new GameObject("Wh56Tactical");
            _spawned.Add(go);
            var presenter = go.AddComponent<TacticalPuzzlePresenter>();
            presenter.Initialize(new TacticalPuzzleDefinition[0]);
            _spawned.Add(presenter.CanvasObjectForTests);
            Settle(presenter.CanvasObjectForTests);
            Transform view = presenter.CanvasObjectForTests.transform.Find("Content");
            Rect panel = WorldRect((RectTransform)view.Find("IntroPanel"));
            foreach (string name in new[] { "Intro", "IntroStep_1", "IntroStep_2", "IntroStep_3" })
            {
                Transform t = view.Find(name);
                if (t == null) continue;
                Rect r = WorldRect((RectTransform)t);
                Assert.IsTrue(r.xMin >= panel.xMin - 0.5f && r.xMax <= panel.xMax + 0.5f && r.yMin >= panel.yMin - 0.5f && r.yMax <= panel.yMax + 0.5f, name + " sits inside the intro panel");
            }
            AssertClean(LayoutAudit.Scan(presenter.CanvasObjectForTests.transform), "War Room");
        }

        [Test]
        public void MemoryExpedition_RoundCounterIsInTheRing_AndNoPillSitsOnTheBar()
        {
            var go = new GameObject("Wh56Memory");
            _spawned.Add(go);
            var presenter = go.AddComponent<MemoryExpeditionPresenter>();
            presenter.Initialize(onBack: null);
            _spawned.Add(presenter.CanvasObjectForTests);
            Settle(presenter.CanvasObjectForTests);
            Transform plate = presenter.CanvasObjectForTests.transform.Find("RunHud/RoundPlate");
            Assert.IsNotNull(plate);
            Assert.IsTrue(plate.GetComponent<Image>().sprite == null, "no kit pill is drawn over the carved bar");
            Text ring = presenter.CanvasObjectForTests.transform.Find("ProgressColumn/RoundRingText").GetComponent<Text>();
            StringAssert.Contains("/", ring.text, "the round counter reads in the left ring");
            Text line = plate.Find("RoundLine").GetComponent<Text>();
            StringAssert.DoesNotContain("Round", line.text, "the bar no longer repeats the round counter");
        }
    }
}
