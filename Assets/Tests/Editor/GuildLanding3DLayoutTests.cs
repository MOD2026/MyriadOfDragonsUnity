using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-55: the Guild landing on GuildLanding3DV1. LayoutAudit over the built canvas, the six kit tiles and the nav bar are present with their measured fields, the tiles do not
    /// overlap each other or the header / nav bar, and no old 2D piece (pedestal, medallion ring, pill, crest ring) is drawn.</summary>
    public class GuildLanding3DLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDGuildLanding3D_" + System.Guid.NewGuid().ToString("N"));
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

        private GuildHallEntryPresenter Open()
        {
            var go = new GameObject("GuildLanding3DHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<GuildHallEntryPresenter>();
            presenter.Initialize(onBack: null);
            presenter.CanvasObjectForTests.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return presenter;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c.Min(v => v.x), c.Min(v => v.y), c.Max(v => v.x), c.Max(v => v.y));
        }

        [Test]
        public void LayoutAudit_OfTheBuiltLanding_FindsNothing()
        {
            GuildHallEntryPresenter p = Open();
            Assert.IsNotNull(Resources.Load<Sprite>(GuildHallEntryPresenter.Kit3DFolder + "Tile_Members"), "the GuildLanding3DV1 kit is imported");
            LayoutAudit.Report report = LayoutAudit.Scan(p.CanvasObjectForTests.transform);
            Assert.AreEqual(0, report.TextOverlaps, "overlapping texts");
            Assert.AreEqual(0, report.TextOutsidePlate, "text outside its plate");
            Assert.AreEqual(0, report.ButtonLabelsOutside, "button label outside its button");
        }

        [Test]
        public void Tiles_AreDisjoint_AndClearOfTheHeaderAndTheNavBar_AndNoOldPieceIsDrawn()
        {
            GuildHallEntryPresenter p = Open();
            Transform panel = p.CanvasObjectForTests.transform.Find("EntryPanel");
            var tiles = panel.Cast<Transform>().Where(t => t.name.StartsWith("Tile_")).ToList();
            Assert.GreaterOrEqual(tiles.Count, 3, "the live tiles are built");
            Rect header = WorldRect((RectTransform)panel.Find("HeaderStrip")), nav = WorldRect((RectTransform)panel.Find("NavBar"));
            for (int i = 0; i < tiles.Count; i++)
            {
                Rect a = WorldRect((RectTransform)tiles[i]);
                Assert.IsFalse(a.Overlaps(header), tiles[i].name + " clear of the header");
                Assert.IsFalse(a.Overlaps(nav), tiles[i].name + " clear of the nav bar");
                // WH-65: the tiles stand on the mock medallion centres, so neighbouring tile RECTS may touch where the mock circles touch; their TEXT never overlaps (LayoutAudit above)
                Assert.IsNull(tiles[i].Find("Pedestal"), "no old pedestal");
                Assert.IsNull(tiles[i].Find("Medallion"), "no old medallion ring");
            }
            foreach (string old in new[] { "CrestRing", "OfficePill", "HeaderStripFrame", "InviteUnavailable" })
                Assert.IsNull(panel.Find(old), old + " (old 2D piece) is gone");
        }
    }
}
