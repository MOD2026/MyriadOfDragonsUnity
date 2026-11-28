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
    /// <summary>CR-155: the Avatar screen's mock-measured pieces (story pill, close X, active emblem, name plate, MANAGE pill): rects, routes and honesty. The proof images come from MockProofCapture.</summary>
    public class AvatarMockLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDAvatarMock_" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir); SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear(); SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private AvatarPresenter Open(System.Action back = null, System.Action story = null)
        {
            var go = new GameObject("AvatarMockHost"); _spawned.Add(go);
            var p = go.AddComponent<AvatarPresenter>();
            p.Initialize(onBackToHome: back, onOpenSpellLoadout: () => { }, onOpenStory: story);
            return p;
        }

        private static Transform Find(Transform root, string name) { foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }

        [Test]
        public void TheMeasuredRects_AreInsideTheCanvas_AndNeverOverlap()
        {
            var rects = new Dictionary<string, Rect>
            {
                ["Story"] = Avatar3DLayout.StoryPill, ["Close"] = Avatar3DLayout.CloseButton, ["Emblem"] = Avatar3DLayout.Emblem, ["EmblemLabel"] = Avatar3DLayout.EmblemLabel,
                ["Strip"] = Avatar3DLayout.Strip, ["Figure"] = Avatar3DLayout.FigureBox, ["NamePlate"] = Avatar3DLayout.NamePlate, ["Cosmetic"] = Avatar3DLayout.CosmeticLine,
                ["Panel"] = Avatar3DLayout.OverviewPanel, ["Tabs"] = Avatar3DLayout.TabColumn, ["Manage"] = Avatar3DLayout.ManagePill,
            };
            foreach (var kv in rects) { Assert.GreaterOrEqual(kv.Value.xMin, 0f, kv.Key); Assert.GreaterOrEqual(kv.Value.yMin, 0f, kv.Key); Assert.LessOrEqual(kv.Value.xMax, 1920f, kv.Key); Assert.LessOrEqual(kv.Value.yMax, 1080f, kv.Key); }
            var keys = rects.Keys.ToList();
            for (int a = 0; a < keys.Count; a++) for (int b = a + 1; b < keys.Count; b++) Assert.IsFalse(rects[keys[a]].Overlaps(rects[keys[b]]), keys[a] + " overlaps " + keys[b]);
            Rect plate = Avatar3DLayout.NamePlate, name = Avatar3DLayout.NameLine;
            Assert.IsTrue(plate.xMin <= name.xMin && plate.xMax >= name.xMax && plate.yMin <= name.yMin && plate.yMax >= name.yMax, "the name sits inside its plate");
        }

        [Test]
        public void TheMeasuredRects_KeepTheirPiecesAspect_WithinAStatedTolerance()
        {
            void Check(string piece, Rect r, float tol)
            {
                Sprite s = Resources.Load<Sprite>("UI/Avatar3DV1/pieces/" + piece);
                Assert.IsNotNull(s, piece);
                float pieceAspect = s.rect.width / s.rect.height, rectAspect = r.width / r.height;
                Assert.AreEqual(pieceAspect, rectAspect, pieceAspect * tol, piece + " is not stretched beyond " + tol * 100f + " percent");
            }
            Check("Pill_Story", Avatar3DLayout.StoryPill, 0.25f); Check("Button_Close", Avatar3DLayout.CloseButton, 0.05f); Check("Emblem_ActiveAvatar", Avatar3DLayout.Emblem, 0.1f);
            Check("Plate_Wide_1", Avatar3DLayout.NamePlate, 0.2f); Check("Pill_Manage", Avatar3DLayout.ManagePill, 0.1f);
        }

        [Test]
        public void TheBuiltScreen_HasEveryPiece_DrawnFromTheAvatarKit()
        {
            AvatarPresenter p = Open();
            Transform root = p.CanvasObjectForTests.transform;
            foreach (string n in new[] { AvatarPresenter.StoryPillName, AvatarPresenter.CloseName, AvatarPresenter.EmblemName, AvatarPresenter.NamePlateName, "Btn_SpellLoadout" })
            {
                Transform t = Find(root, n);
                Assert.IsNotNull(t, n);
                Image im = t.GetComponent<Image>();
                Assert.IsTrue(im != null && im.sprite != null, n + " draws a kit piece");
            }
        }

        [Test]
        public void TheManagePill_IsOnEveryTab()
        {
            AvatarPresenter p = Open();
            Transform manage = Find(p.CanvasObjectForTests.transform, "Btn_SpellLoadout");
            Assert.IsNotNull(manage);
            for (int tab = 0; tab < 4; tab++) { p.ShowAvatarTab(tab); Assert.IsTrue(manage.gameObject.activeInHierarchy, "tab " + tab); }
        }

        [Test]
        public void TheCloseX_LeavesLikeTheBackArrow()
        {
            int back = 0;
            AvatarPresenter p = Open(back: () => back++);
            Button close = Find(p.CanvasObjectForTests.transform, AvatarPresenter.CloseName).GetComponent<Button>();
            Assert.IsNotNull(close);
            close.onClick.Invoke();
            Assert.GreaterOrEqual(back, 1, "the exit callback ran");
        }

        [Test]
        public void TheStoryPill_IsInertWithoutARoute_AndLiveWhenTheHostWiresOne()
        {
            Assert.IsFalse(Open().StoryPillInteractableForTests, "no story route: the pill is shown dimmed and does nothing (the Avatar has no story text of its own)");
            foreach (GameObject g in _spawned) Object.DestroyImmediate(g);
            _spawned.Clear(); CampaignMapPresenter.CleanupStaleMetagameCanvases();
            Assert.IsTrue(Open(story: () => { }).StoryPillInteractableForTests);
        }

        [Test]
        public void TheBuiltScreen_LayoutAuditFindsNothing_OnEveryTab()
        {
            AvatarPresenter p = Open();
            p.CanvasObjectForTests.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            p.SetSummaryVisibleForTests(false);      // CR-521: the audit is of the TABBED view (MANAGE opens it); the summary, the first view, stands over it with its own texts, so both active at once counted as overlaps
            for (int tab = 0; tab < 4; tab++)
            {
                p.ShowAvatarTab(tab);
                LayoutAudit.Report r = LayoutAudit.Scan(p.CanvasObjectForTests.transform);
                Assert.AreEqual(0, r.TextOverlaps, "tab " + tab); Assert.AreEqual(0, r.TextOutsidePlate, "tab " + tab); Assert.AreEqual(0, r.ButtonLabelsOutside, "tab " + tab);
            }
        }

        [Test]
        public void EveryNewText_IsAtLeastEighteenPixels()
        {
            AvatarPresenter p = Open();
            foreach (Text t in p.CanvasObjectForTests.GetComponentsInChildren<Text>(true).Where(x => x.name == "AvatarActiveLabel"))
                Assert.GreaterOrEqual(t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize, 18, t.text);
        }
    }
}
