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
    /// <summary>
    /// Campaign map node layout per UIUX_CODING_GEOMETRY_DECISIONS_2026-09-21 s.1: stages 1..7 sit at the seven
    /// measured route anchors (no grid, no reflow), 160x160 node parents, labels 12px below (max 180x48), inside the
    /// 96..1370 x 160..930 corridor and clear of the 500px selected-stage reserve. Unlock rules, node hit targets and
    /// the existing detail/launch controls are unchanged. Geometry is asserted from anchors on the 1920x1080
    /// authority canvas, independent of EditMode's ambient canvas size.
    /// </summary>
    public class CampaignNodeLayoutGeometryTests
    {
        private static readonly Vector2[] Anchors =
        {
            new Vector2(246f, 348f), new Vector2(561f, 325f), new Vector2(702f, 480f), new Vector2(1039f, 560f),
            new Vector2(542f, 692f), new Vector2(769f, 801f), new Vector2(1108f, 803f),
        };

        private GameObject _host;
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDCampNodes_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private CampaignMapPresenter Open(params string[] unlocked)
        {
            if (unlocked.Length > 0)
            {
                var profile = new PlayerProfile { unlockedStageIds = new List<string>(unlocked) };
                Assert.IsTrue(SaveSystem.Save(profile));
                SaveSystem.ResetCurrentProfileForTests();
            }
            _host = new GameObject("CampNodesHost");
            var p = _host.AddComponent<CampaignMapPresenter>();
            p.Initialize(null, null);
            return p;
        }

        /// <summary>Rect of a RectTransform in 1920x1080 units (origin top-left), from anchors/pivots only.</summary>
        private static Rect Px(RectTransform t)
        {
            var chain = new List<RectTransform>();
            for (Transform c = t; c != null && c.GetComponent<Canvas>() == null; c = c.parent) chain.Add((RectTransform)c);
            chain.Reverse();
            float x0 = 0f, y0 = 0f, w = 1920f, h = 1080f;
            foreach (RectTransform r in chain)
            {
                if (Mathf.Approximately(r.anchorMin.x, r.anchorMax.x) && Mathf.Approximately(r.anchorMin.y, r.anchorMax.y))
                {
                    float ax = x0 + r.anchorMin.x * w, ay = y0 + (1f - r.anchorMin.y) * h;
                    float rx = ax + r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x;
                    float ry = ay - r.anchoredPosition.y - (1f - r.pivot.y) * r.sizeDelta.y;
                    x0 = rx; y0 = ry; w = r.sizeDelta.x; h = r.sizeDelta.y;
                }
                else
                {
                    float nx0 = x0 + r.anchorMin.x * w + r.offsetMin.x, nx1 = x0 + r.anchorMax.x * w + r.offsetMax.x;
                    float ny0 = y0 + (1f - r.anchorMax.y) * h - r.offsetMax.y, ny1 = y0 + (1f - r.anchorMin.y) * h - r.offsetMin.y;
                    x0 = nx0; y0 = ny0; w = nx1 - nx0; h = ny1 - ny0;
                }
            }
            return new Rect(x0, y0, w, h);
        }

        private static RectTransform Node(CampaignMapPresenter p, string id) =>
            (RectTransform)p.StageNodesContentForTests.Find("StageNode_" + id);

        [Test]
        public void FreshProfile_TwoNodes_SitAtTheFirstTwoMeasuredAnchors_NotTheOldLeftRow()
        {
            CampaignMapPresenter p = Open();
            Rect n1 = Px(Node(p, "1-1")), n2 = Px(Node(p, "1-2"));
            Assert.AreEqual(Anchors[0].x, n1.center.x, 0.5f);
            Assert.AreEqual(Anchors[0].y, n1.center.y, 0.5f);
            Assert.AreEqual(Anchors[1].x, n2.center.x, 0.5f);
            Assert.AreEqual(Anchors[1].y, n2.center.y, 0.5f);
            Assert.AreEqual(2, p.StageNodesContentForTests.Cast<Transform>().Count(c => c.name.StartsWith("StageNode_")), "Frontier + one teaser (the decorative StageConnectors layer is not a node).");
        }

        [Test]
        public void EveryVisibleNode_IsAtItsMeasuredAnchor_160Parent_InsideTheCorridor_AndSeparated()
        {
            CampaignMapPresenter p = Open("1-1", "1-2", "1-3", "1-4", "1-5", "1-6");
            var centers = new List<Vector2>();
            for (int i = 1; i <= 7; i++)
            {
                RectTransform node = Node(p, "1-" + i);
                Assert.IsNotNull(node, "1-" + i);
                Rect r = Px(node);
                Assert.AreEqual(Anchors[i - 1].x, r.center.x, 0.5f, "1-" + i + " x");
                Assert.AreEqual(Anchors[i - 1].y, r.center.y, 0.5f, "1-" + i + " y");
                Assert.AreEqual(160f, r.width, 0.5f, "Node parent is 160x160.");
                Assert.AreEqual(160f, r.height, 0.5f);
                Assert.GreaterOrEqual(r.center.x, 96f, "Corridor x=96..1370.");
                Assert.LessOrEqual(r.center.x, 1370f);
                Assert.GreaterOrEqual(r.center.y, 160f, "Corridor y=160..930.");
                Assert.LessOrEqual(r.center.y, 930f);
                Assert.GreaterOrEqual(r.width, 48f, "Minimum 48x48 hit target.");
                centers.Add(r.center);
            }
            for (int i = 0; i < centers.Count; i++)
                for (int j = i + 1; j < centers.Count; j++)
                    Assert.GreaterOrEqual(Vector2.Distance(centers[i], centers[j]), 176f, $"Nodes {i + 1}/{j + 1} keep 176px separation.");
        }

        [Test]
        public void Labels_SitDirectlyBelowTheNode_12pxGap_Max180x48_InsideTheSafeMapWidth()
        {
            CampaignMapPresenter p = Open("1-1", "1-2", "1-3");
            for (int i = 1; i <= 4; i++)
            {
                RectTransform node = Node(p, "1-" + i);
                Rect nodeRect = Px(node);
                float top = float.MaxValue, bottom = float.MinValue, left = float.MaxValue, right = float.MinValue;
                foreach (string child in new[] { "StageNum", "Title" })
                {
                    Rect r = Px((RectTransform)node.Find(child));
                    top = Mathf.Min(top, r.yMin); bottom = Mathf.Max(bottom, r.yMax);
                    left = Mathf.Min(left, r.xMin); right = Mathf.Max(right, r.xMax);
                    Assert.IsFalse(node.Find(child).GetComponent<Text>().raycastTarget, "Labels never own a tap.");
                }
                Assert.AreEqual(nodeRect.yMax + 12f, top, 0.6f, "12px gap below the 160px parent.");
                Assert.LessOrEqual(bottom - top, 48.5f, "Label box height <= 48.");
                Assert.LessOrEqual(right - left, 180.5f, "Label box width <= 180.");
                Assert.GreaterOrEqual(left, 48f, "Label inside x=48..1371.");
                Assert.LessOrEqual(right, 1371f);
            }
        }

        [Test]
        public void UnlockRules_AndHitTargets_AreUnchanged_ArtAndBackdropNeverOwnTaps()
        {
            CampaignMapPresenter p = Open("1-1", "1-2");
            var playable = Node(p, "1-1").GetComponent<Button>();
            var second = Node(p, "1-2").GetComponent<Button>();
            var teaser = Node(p, "1-3").GetComponent<Button>();
            Assert.IsTrue(playable.interactable);
            Assert.IsTrue(second.interactable);
            Assert.IsFalse(teaser.interactable, "The single locked teaser stays non-interactable.");
            Assert.IsNull(Node(p, "1-4"), "Nothing beyond the teaser is shown.");

            foreach (Button b in new[] { playable, second, teaser })
                Assert.IsTrue(b.targetGraphic.raycastTarget, b.name + " owns its 160x160 hit region.");
            // The node parent is the only raycast owner in its subtree (labels/scrims are non-raycast).
            foreach (Graphic g in Node(p, "1-1").GetComponentsInChildren<Graphic>(true).Where(x => x.gameObject != playable.gameObject))
                Assert.IsFalse(g.raycastTarget, g.name);
        }

        [Test]
        public void Nodes_NeverOverlapTheBackControl_OrTheSelectedStageReserve()
        {
            CampaignMapPresenter p = Open("1-1", "1-2", "1-3", "1-4", "1-5", "1-6");
            Transform canvas = GameObject.Find("CampaignMapCanvas").transform;
            Rect back = Px((RectTransform)canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").transform);
            var all = Enumerable.Range(1, 7).Select(i => Px(Node(p, "1-" + i))).ToList();
            foreach (Rect r in all)
            {
                Assert.IsFalse(r.Overlaps(back), "A node must not sit under Back.");
                Assert.LessOrEqual(r.xMax, 1420f, "Nodes stay left of the 500px selected-stage reserve.");
            }
        }

        [Test]
        public void DetailModal_StaysInsideTheSelectedStageReserve_LaunchInsideTheSafeArea_AndKeepsItsCopy()
        {
            CampaignMapPresenter p = Open("1-1");
            p.OpenStageDetailsForTests(CampaignMapPresenter.GetStageForTests("1-1"));
            Transform modal = GameObject.Find("CampaignMapCanvas").transform.Find("StageDetailModal");
            Assert.IsNotNull(modal);
            Rect panel = Px((RectTransform)modal.Find("DetailPanel"));
            Assert.GreaterOrEqual(panel.xMin, 1420f - 0.5f, "Panel starts at the reserve.");
            Assert.GreaterOrEqual(panel.yMin, 96f - 0.5f);
            Assert.LessOrEqual(panel.yMax, 1080.5f);

            Rect launch = Px((RectTransform)modal.Find("DetailPanel/Btn_Launch"));
            Assert.GreaterOrEqual(launch.xMin, 1420f);
            Assert.LessOrEqual(launch.xMax, 1871f, "Launch is inside the safe area.");
            Assert.GreaterOrEqual(launch.yMin, 32f);
            Assert.LessOrEqual(launch.yMax, 1047f);
            Assert.AreEqual("LAUNCH BATTLE", modal.Find("DetailPanel/Btn_Launch/Text").GetComponent<Text>().text);
            Assert.IsFalse(modal.GetComponent<Image>().raycastTarget, "The modal dimmer never intercepts unrelated map taps.");
        }

        [Test]
        public void WindowsWithAStageBeyondSeven_KeepThePreviousScrollingRow_UntilAnchorsAreSupplied()
        {
            CampaignMapPresenter p = Open("1-1", "1-2", "1-3", "1-4", "1-5", "1-6", "1-7");   // teaser is stage 8: no measured anchor
            Assert.IsNotNull(p.StageNodesContentForTests.GetComponent<HorizontalLayoutGroup>(),
                "No measured anchor exists for stage 8, so the legacy row (and its replay scrolling) stays.");
            Assert.IsNotNull(Node(p, "1-8"));
        }

        [Test]
        public void Back_IsTheHandoffRect_TopAnchored_OwnsItsTap_AndClearsTheTitleAndStatusPlates()
        {
            CampaignMapPresenter p = Open();
            Transform canvas = GameObject.Find("CampaignMapCanvas").transform;
            var backBtn = canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back");
            Rect back = Px((RectTransform)backBtn.transform);
            Assert.AreEqual(48f, back.xMin, 0.5f); Assert.AreEqual(32f, back.yMin, 0.5f);
            Assert.AreEqual(160f, back.width, 0.5f); Assert.AreEqual(96f, back.height, 0.5f);
            Assert.IsTrue(backBtn.targetGraphic.raycastTarget);
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
            {
                if (t.transform.IsChildOf(backBtn.transform) || !t.enabled || t.name == "StageNum" || t.name == "Title" && t.transform.parent.name.StartsWith("StageNode_")) continue;
                if (t.name != "CampaignTitle" && t.name != "StatusText" && t.name != "ProgressHint") continue;
                Rect r = Px(t.rectTransform);
                Assert.IsFalse(r.Overlaps(back), t.name + " must not sit under Back.");
            }
        }

        [Test]
        public void StageTitles_AreOneLine_NeverTruncated_CopyAndBoxUnchanged()
        {
            CampaignMapPresenter p = Open("1-1", "1-2", "1-3", "1-4", "1-5", "1-6");
            for (int i = 1; i <= 7; i++)
            {
                RectTransform node = Node(p, "1-" + i);
                Text title = node.Find("Title").GetComponent<Text>();
                Assert.AreEqual(CampaignMapPresenter.GetStageForTests("1-" + i).title, title.text, "Approved stage title copy is unchanged.");

                Rect box = Px(title.rectTransform);
                Assert.AreEqual(180f, box.width, 0.5f, "Label box width is the approved 180.");
                Assert.GreaterOrEqual(box.height, 24f, "Title box keeps at least one 24px text band.");

                Assert.AreEqual(HorizontalWrapMode.Overflow, title.horizontalOverflow, "One line: no wrapping into a second line.");
                Assert.IsFalse(title.resizeTextForBestFit);
                Assert.LessOrEqual(title.preferredHeight, box.height + 0.5f, "1-" + i + " title needs " + title.preferredHeight + "px in a 24px box: glyphs would be cut off.");
                Assert.GreaterOrEqual(title.fontSize, CampaignMapPresenter.NodeTitleMinFontPx);
                Assert.LessOrEqual(title.fontSize, CampaignMapPresenter.NodeTitleMaxFontPx);
                if (title.fontSize > CampaignMapPresenter.NodeTitleMinFontPx)
                    Assert.LessOrEqual(title.preferredWidth, box.width + 0.5f, "1-" + i + " title fits the 180px box width at its chosen size.");
            }
        }

        [Test]
        public void FitAnchoredTitleToOneLine_ShrinksALongTitle_ButNeverBelowTheFloor()
        {
            var go = new GameObject("TitleProbe", typeof(RectTransform), typeof(Text));
            try
            {
                var text = go.GetComponent<Text>();
                text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                text.rectTransform.sizeDelta = new Vector2(180f, 24f);
                text.text = "Outer Border Guard of the Volcanic Ridge Citadel";
                CampaignMapPresenter.FitAnchoredTitleToOneLine(text);
                Assert.AreEqual(CampaignMapPresenter.NodeTitleMinFontPx, text.fontSize, "A very long title stops at the size floor.");
                text.text = "Ridge";
                CampaignMapPresenter.FitAnchoredTitleToOneLine(text);
                Assert.AreEqual(CampaignMapPresenter.NodeTitleMaxFontPx, text.fontSize, "A short title keeps the largest size.");
                Assert.LessOrEqual(text.preferredHeight, 24.5f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
