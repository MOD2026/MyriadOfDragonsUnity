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
    /// <summary>WH-54: the Avatar screen text. LayoutAudit.Scan over the built Avatar canvas, once per tab of the tall Overview panel: no two visible texts overlap, no text outside its
    /// plate, no button label outside its button, no old / legacy layer drawn. The panel, the tabs, the figure and the text lines are disjoint and inside the safe area.</summary>
    public class AvatarTextLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDAvatarText_" + System.Guid.NewGuid().ToString("N"));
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

        private AvatarPresenter Open()
        {
            var go = new GameObject("AvatarTextHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<AvatarPresenter>();
            presenter.Initialize(onBackToHome: null, onOpenEmpire: null, onOpenSpellLoadout: () => { });
            presenter.CanvasObjectForTests.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return presenter;
        }

        [Test]
        public void LayoutAudit_OfTheBuiltAvatar_FindsNothing_OnEveryTab()
        {
            AvatarPresenter presenter = Open();
            Assert.IsTrue(AvatarPresenter.Kit3DReady(), "the Avatar3DV1 kit and the hero backdrop are imported");
            presenter.SetSummaryVisibleForTests(false);      // CR-521: the audit is of the TABBED view (MANAGE opens it); the summary, the first view, stands over it with its own texts, so both active at once counted as overlaps
            for (int tab = 0; tab < 4; tab++)
            {
                presenter.ShowAvatarTab(tab);
                LayoutAudit.Report report = LayoutAudit.Scan(presenter.CanvasObjectForTests.transform);
                Assert.AreEqual(0, report.TextOverlaps, "tab " + tab + ": overlapping texts");
                Assert.AreEqual(0, report.TextOutsidePlate, "tab " + tab + ": text outside its plate");
                Assert.AreEqual(0, report.ButtonLabelsOutside, "tab " + tab + ": button label outside its button");
                Assert.AreEqual(0, report.ActiveOldLayers, "tab " + tab + ": an old / legacy layer is drawn");
            }
        }

        [Test]
        public void PanelTabsFigureAndTextLines_AreInsideTheSafeArea_AndDoNotOverlap()
        {
            Rect[] regions = Avatar3DLayout.MajorRegions;
            for (int a = 0; a < regions.Length; a++)
            {
                Assert.GreaterOrEqual(regions[a].xMin, Avatar3DLayout.Safe.xMin); Assert.LessOrEqual(regions[a].xMax, Avatar3DLayout.Safe.xMax);
                Assert.GreaterOrEqual(regions[a].yMin, Avatar3DLayout.Safe.yMin); Assert.LessOrEqual(regions[a].yMax, Avatar3DLayout.Safe.yMax);
                for (int b = a + 1; b < regions.Length; b++) Assert.IsFalse(regions[a].Overlaps(regions[b]), "region " + a + " overlaps region " + b);
            }
            Assert.GreaterOrEqual(Avatar3DLayout.NameLine.yMin, 940f, "the text lines start below the dais (it ends about y 940)");
            Assert.GreaterOrEqual(Avatar3DLayout.NameLine.height, 30f); Assert.GreaterOrEqual(Avatar3DLayout.CosmeticLine.height, 26f); Assert.GreaterOrEqual(Avatar3DLayout.NoticeLine.height, 26f);
        }

        [Test]
        public void MeasuredPanelFields_LieInsideThePanel_AndDoNotOverlap()
        {
            var rects = new List<Rect>();
            rects.Add(Field("header"));
            for (int i = 1; i <= 4; i++) rects.Add(Field("stat_socket_" + i));
            for (int i = 1; i <= 2; i++) rects.Add(Field("progress_bar_" + i));
            for (int i = 1; i <= 6; i++) rects.Add(Field("stat_row_" + i));
            for (int i = 0; i < rects.Count; i++)
            {
                Assert.GreaterOrEqual(rects[i].xMin, 0f); Assert.GreaterOrEqual(rects[i].yMin, 0f); Assert.LessOrEqual(rects[i].xMax, 1f); Assert.LessOrEqual(rects[i].yMax, 1f);
                for (int j = i + 1; j < rects.Count; j++) Assert.IsFalse(rects[i].Overlaps(rects[j]), "fields " + i + " and " + j);
            }
        }

        private static Rect Field(string name)
        {
            PlateField f = PlateTextField.Load(Avatar3DLayout.PanelPiece, name, Avatar3DLayout.Fields);
            return Rect.MinMaxRect(f.x0, f.y0, f.x1, f.y1);
        }
    }
}
