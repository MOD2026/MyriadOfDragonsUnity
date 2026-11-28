using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-60: LayoutAudit per remaining screenshot item (Settings section nav + profile card, Friends / Battle Pass binds, Cards / Deck, Shop, Vanguard / Tavern).</summary>
    public class Wh60LayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDWh60_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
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

        private static void AssertClean(LayoutAudit.Report r, string what)
        {
            Assert.AreEqual(0, r.TextOverlaps, what + ": overlapping texts");
            Assert.AreEqual(0, r.TextOutsidePlate, what + ": text outside its plate");
            Assert.AreEqual(0, r.ButtonLabelsOutside, what + ": button label outside its button");
        }

        [Test]
        public void Friends_CountIsTruthful_AndTheAuditIsClean()
        {
            var go = new GameObject("Wh60Friends");
            _spawned.Add(go);
            var p = go.AddComponent<FriendsPresenter>();
            p.Initialize(onBack: null);
            _spawned.Add(p.CanvasObjectForTests);
            Settle(p.CanvasObjectForTests);
            Text count = p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "FriendsCount");
            Assert.IsNotNull(count);
            StringAssert.DoesNotContain("/", count.text, "no invented friend cap");
            AssertClean(LayoutAudit.Scan(p.CanvasObjectForTests.transform), "Friends");
        }

        [Test]
        public void BattlePass_AuditIsClean()
        {
            var go = new GameObject("Wh60BattlePass");
            _spawned.Add(go);
            var p = go.AddComponent<BattlePassPresenter>();
            p.Initialize(onBackToHome: null);
            _spawned.Add(p.CanvasObjectForTests);
            Settle(p.CanvasObjectForTests);
            AssertClean(LayoutAudit.Scan(p.CanvasObjectForTests.transform), "Battle Pass");
        }

        [Test]
        public void Deck_Tiles_AreBuiltAtTheSlotSize_AndNoTextIsCutOffTheTile()
        {
            var go = new GameObject("Wh60Deck");
            _spawned.Add(go);
            var p = go.AddComponent<DeckBuilderPresenter>();
            p.Initialize(() => { });
            Transform canvas = go.transform.Find("DeckBuilderCanvas");
            Assert.IsNotNull(canvas);
            Settle(canvas.gameObject);
            foreach (RectTransform tile in canvas.GetComponentsInChildren<RectTransform>(true).Where(r => r.name.StartsWith("DeckRow_")))
            {
                Rect tr = WorldRect(tile);
                Assert.AreEqual(2f / 3f, tr.width / tr.height, 0.02f, tile.name + " keeps 2:3");
                foreach (Text t in tile.GetComponentsInChildren<Text>(false))
                {
                    Rect r = WorldRect(t.rectTransform);
                    Assert.IsTrue(r.xMin >= tr.xMin - 1f && r.xMax <= tr.xMax + 1f && r.yMin >= tr.yMin - 1f && r.yMax <= tr.yMax + 1f, tile.name + "/" + t.name + " stays inside its tile");
                }
            }
        }

        [Test]
        public void Shop_SuppliesRows_WearTheV2SupplyRowPlate_AndAreDisjoint()
        {
            var go = new GameObject("Wh60Shop");
            _spawned.Add(go);
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratchSaveDir);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(new PlayerProfile(), onBackToHome: null, telemetryOutbox: outbox);
            Transform canvas = shop.CanvasObjectForTests.transform;
            Settle(shop.CanvasObjectForTests);
            Transform layer = canvas.Find("ShopV2Visuals");
            Assert.IsNotNull(layer, "the V2 layer is built");
            var plates = Enumerable.Range(1, 4).Select(i => layer.Find("SupplyRowV2_" + i)).Where(t => t != null).ToList();
            Assert.AreEqual(4, plates.Count, "one V2 supply-row plate per stamina tier");
            for (int i = 0; i < plates.Count; i++)
            {
                Rect a = WorldRect((RectTransform)plates[i]);
                Assert.GreaterOrEqual(a.yMin, 0f); Assert.LessOrEqual(a.xMax, 1920f);
                for (int j = i + 1; j < plates.Count; j++) Assert.IsFalse(a.Overlaps(WorldRect((RectTransform)plates[j])), "supply rows " + i + " and " + j);
            }
        }

        [Test]
        public void Vanguard_TileTitleAndSubtitle_AreDisjoint_AndTheAuditIsClean()
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("Wh60VanguardCanvas", new Vector2(1920, 1080));
            _spawned.Add(canvas.gameObject);
            var tabs = FieldOperationsHubKit.Tiles.Select(t => (t.Label, (UnityEngine.Events.UnityAction)(() => { }))).ToArray();
            FieldOperationsHubKit.Build(canvas.transform, tabs, a => a(), l => string.Empty);
            Settle(canvas.gameObject);
            foreach (FieldOperationsHubKit.TileSpec tile in FieldOperationsHubKit.Tiles)
            {
                Transform t = canvas.transform.Find("FieldOperationsHub/Tile_" + tile.Key);
                Assert.IsNotNull(t, tile.Key);
                Transform title = t.Find("Title"), sub = t.Find("Subtitle");
                Assert.IsNotNull(title);
                if (sub != null) Assert.IsFalse(WorldRect((RectTransform)title).Overlaps(WorldRect((RectTransform)sub)), tile.Key + ": title and subtitle rects are disjoint");
            }
            AssertClean(LayoutAudit.Scan(canvas.transform), "Vanguard hub");
        }
    }
}
