using System;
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
    /// <summary>EMPIRE_BUILDING_DETAIL_MEASURED_UI_CLEANUP_HANDOFF invariants: 1920x1080 safe area, one Back, flat Guild Hall, teardown.</summary>
    public class EmpireBuildingDetailHandoffTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHandoff_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("HandoffHost");
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        // Rect of a graphic as fractions of the canvas, scaled to the 1920x1080 reference (top-left origin).
        private static Rect Ref(RectTransform canvas, RectTransform rt)
        {
            var c = new Vector3[4]; var r = new Vector3[4];
            canvas.GetWorldCorners(c); rt.GetWorldCorners(r);
            float w = c[2].x - c[0].x, h = c[2].y - c[0].y;
            float x0 = (r[0].x - c[0].x) / w * 1920f, x1 = (r[2].x - c[0].x) / w * 1920f;
            float y0 = (1f - (r[2].y - c[0].y) / h) * 1080f, y1 = (1f - (r[0].y - c[0].y) / h) * 1080f;
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        [Test]
        public void EveryVisibleTextAndControl_StaysInsideTheSafeArea_ForEveryBuilding()
        {
            var safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
            foreach (EmpireBuildingKind kind in Enum.GetValues(typeof(EmpireBuildingKind)))
            {
                var p = _host.GetComponent<EmpireBuildingDetailPresenter>() ?? _host.AddComponent<EmpireBuildingDetailPresenter>();
                p.Initialize(kind, null, null);
                Canvas.ForceUpdateCanvases();
                var canvasRt = (RectTransform)p.CanvasObjectForTests.transform;
                foreach (Text t in p.CanvasObjectForTests.GetComponentsInChildren<Text>(false))
                {
                    if (!t.enabled || string.IsNullOrWhiteSpace(t.text)) continue;
                    Rect r = Ref(canvasRt, t.rectTransform);
                    Assert.GreaterOrEqual(r.xMin, safe.xMin - 1f, kind + " " + t.name);
                    Assert.LessOrEqual(r.xMax, safe.xMax + 1f, kind + " " + t.name);
                    Assert.GreaterOrEqual(r.yMin, safe.yMin - 1f, kind + " " + t.name);
                    Assert.LessOrEqual(r.yMax, safe.yMax + 1f, kind + " " + t.name);
                }
                foreach (Button b in p.CanvasObjectForTests.GetComponentsInChildren<Button>(false))
                {
                    Rect r = Ref(canvasRt, (RectTransform)b.transform);
                    Assert.GreaterOrEqual(r.xMin, safe.xMin - 1f, kind + " " + b.name);
                    Assert.LessOrEqual(r.xMax, safe.xMax + 1f, kind + " " + b.name);
                    Assert.LessOrEqual(r.yMax, safe.yMax + 1f, kind + " " + b.name);
                }
                p.TeardownUI();
            }
        }

        [Test]
        public void GuildHall_IsFlat_NoLevelBenefitCostDurationOrUpgrade()
        {
            var g = _host.AddComponent<GuildHallEntryPresenter>();
            g.Initialize(null);
            foreach (Text t in g.CanvasObjectForTests.GetComponentsInChildren<Text>(true))
            {
                if (!t.enabled) continue;
                // the Guild Research tile (Unlock Guild Upgrades) opens the Frontier research board; it is not a building upgrade
                string s = t.text.ToLowerInvariant().Replace("no upgrade ladder", "").Replace(StringTable.T("guildhallentrypresenter.unlock_guild_upgrades", "Unlock Guild Upgrades").ToLowerInvariant(), "");
                Assert.IsFalse(s.Contains("upgrade") || s.Contains("next benefit") || s.Contains("duration") || s.Contains("level"), t.name + ": " + t.text);
            }
            Assert.IsFalse(g.CanvasObjectForTests.GetComponentsInChildren<Button>(true).Any(b => b.name.Contains("Upgrade")));
        }

        [Test]
        public void ReopenAndTeardown_LeaveNoStaleCanvas()
        {
            var p = _host.AddComponent<EmpireBuildingDetailPresenter>();
            p.Initialize(EmpireBuildingKind.Castle, null, null);
            p.Initialize(EmpireBuildingKind.Barracks, null, null);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name.Contains("Detail")));
            p.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name.Contains("Detail")));
        }

        [TestCase("Deck")]
        [TestCase("Campaign")]
        [TestCase("Evolve")]
        [TestCase("Skills")]
        [TestCase("Guild")]
        public void HomeBuildingFeatureRoute_OpensTargetRoot(string key)
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetOverrideForTests(true);
            try
            {
                HomePagePresenter home = _host.AddComponent<HomePagePresenter>();
                home.BuildHomePageUIForTests();
                Assert.IsNotNull(EmpireBuildingDetailPresenter.FeatureRoute, "Home must register the building feature route.");
                EmpireBuildingDetailPresenter.FeatureRoute(key);
                string[] roots = key == "Deck" ? new[] { "DeckBuilderCanvas" } : key == "Campaign" ? new[] { "CampaignMapCanvas", "StoryCanvas" } : key == "Guild" ? new[] { "GuildHallEntryCanvas", "Cc10FrontierCanvas" } : new[] { "CollectionCanvas" };
                Assert.IsTrue(roots.Any(root => GameObject.Find(root) != null), key + " must open a target screen root.");
            }
            finally
            {
                MyriadOfDragons.Metagame.ReleaseFlags.SetOverrideForTests(null);
            }
        }
    }
}
