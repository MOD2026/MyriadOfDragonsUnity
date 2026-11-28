using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Bazaar UI gap regressions on the approved measured shell (bazaar_catalog_shell_v2_rgba, never the
    /// rejected full-screen bazaar_v2 mockup): listing wells sit in the six baked frames, header items do
    /// not overlap and Back stays inside the safe area, decorative graphics never own a
    /// raycast, every visible control is a live interactable, and reopen/teardown leaves one canvas.
    /// Geometry is asserted on anchors converted to the 1920x1080 authority canvas, so it does not depend
    /// on EditMode's ambient canvas size.
    /// </summary>
    public class BazaarUiGapRegressionTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDBazaarGap_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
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
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private sealed class EmptyBazaar : IBazaarGateway
        {
            public Task<BazaarWalletResult> GetWalletAsync(CancellationToken ct) => Task.FromResult(new BazaarWalletResult());
            public Task<BazaarListingResult> ListItemAsync(string i, int a, CancellationToken ct) => Task.FromResult(new BazaarListingResult { success = false, errorCode = "X" });
            public Task<BazaarBuyResult> BuyItemAsync(string l, string k, CancellationToken ct) => Task.FromResult(new BazaarBuyResult { success = false, errorCode = "X" });
            public Task<BazaarCancelResult> CancelListingAsync(string l, CancellationToken ct) => Task.FromResult(new BazaarCancelResult { success = false, errorCode = "X" });
            public Task<BazaarListingsQueryResult> QueryListingsAsync(int p, string t, CancellationToken ct) => Task.FromResult(new BazaarListingsQueryResult { success = false, errorCode = "NOT_IMPLEMENTED" });
        }

        private BazaarPresenter Open(Action onBack = null)
        {
            var go = new GameObject("BazaarGapHost");
            _spawned.Add(go);
            var p = go.AddComponent<BazaarPresenter>();
            p.Initialize(onBack, new EmptyBazaar());
            p.CanvasObjectForTests.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            return p;
        }

        private static int CanvasCount() =>
            UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Count(c => c != null && c.name == BazaarPresenter.CanvasName);

        /// <summary>Rect of <paramref name="t"/> in 1920x1080 units (origin top-left), from anchors only.</summary>
        private static Rect Px(RectTransform t)
        {
            var chain = new List<RectTransform>();
            for (Transform c = t; c != null && c.GetComponent<Canvas>() == null; c = c.parent) chain.Add((RectTransform)c);
            chain.Reverse();
            float x0 = 0f, y0 = 0f, w = 1920f, h = 1080f;   // canvas, y measured from the top
            foreach (RectTransform r in chain)
            {
                if (Mathf.Approximately(r.anchorMin.x, r.anchorMax.x) && Mathf.Approximately(r.anchorMin.y, r.anchorMax.y))
                {
                    // point-anchored (Back button): pivot-based rect from the parent's anchor point
                    float ax = x0 + r.anchorMin.x * w, ay = y0 + (1f - r.anchorMin.y) * h;
                    float rx = ax + r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x;
                    float ry = ay - r.anchoredPosition.y - (1f - r.pivot.y) * r.sizeDelta.y;
                    x0 = rx; y0 = ry; w = r.sizeDelta.x; h = r.sizeDelta.y;
                }
                else
                {
                    float nx0 = x0 + r.anchorMin.x * w, nx1 = x0 + r.anchorMax.x * w;
                    float ny0 = y0 + (1f - r.anchorMax.y) * h, ny1 = y0 + (1f - r.anchorMin.y) * h;
                    x0 = nx0; y0 = ny0; w = nx1 - nx0; h = ny1 - ny0;
                }
            }
            return new Rect(x0, y0, w, h);
        }

        // ---------------------------------------------------------------- shell / layers

        [Test]
        public void Shell_IsTheApprovedMeasuredShell_NotTheRejectedMockup_AndDrawnOnce()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Image shell = canvas.Find("Background").GetComponent<Image>();
            Assert.AreNotEqual("bazaar_catalog_shell_v2_rgba", shell.sprite?.name, "the old baked shell is no longer the background");
            Assert.IsFalse(shell.raycastTarget, "The shell art is decoration.");
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "Background"));
            Assert.AreEqual(1, canvas.Cast<Transform>().Count(t => t.name == "BackgroundBacking"));
            Assert.IsFalse(canvas.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name == "bazaar_v2"),
                "The rejected bazaar_v2 mockup must never be bound.");
            Assert.IsFalse(canvas.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && i.sprite.name.Contains("battle_pass")),
                "No other screen's art may leak in.");
        }

        // ---------------------------------------------------------------- geometry

        [Test]
        public void ListingWells_AreCenteredInTheSixBakedFrames_AndNeverOverlap()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            float[] frameL = { 88f, 477f, 866f }, frameR = { 431f, 820f, 1209f };
            float[] frameT = { 279f, 578f }, frameB = { 557f, 856f };
            var rects = new List<Rect>();
            for (int i = 0; i < 6; i++)
            {
                int col = i % 3, row = i / 3;
                Rect well = Px((RectTransform)canvas.Find($"ListingGrid/ListingWell_{i}"));
                Assert.GreaterOrEqual(well.xMin, frameL[col], $"Well {i}");
                Assert.LessOrEqual(well.xMax, frameR[col], $"Well {i}");
                Assert.GreaterOrEqual(well.yMin, frameT[row], $"Well {i}");
                Assert.LessOrEqual(well.yMax, frameB[row], $"Well {i}");
                Assert.AreEqual((frameL[col] + frameR[col]) * 0.5f, well.center.x, 3f, $"Well {i} centered in its frame");
                rects.Add(well);
            }
            for (int i = 0; i < 6; i++)
                for (int j = i + 1; j < 6; j++)
                    Assert.IsFalse(rects[i].Overlaps(rects[j]), $"Wells {i} and {j} overlap.");
        }

        [Test]
        public void Header_BackTitleStatus_DoNotOverlap_AndBackStaysInsideTheSafeArea()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Rect back = Px((RectTransform)canvas.Find("Btn_Back"));
            Rect title = Px((RectTransform)canvas.Find("BazaarHeader/Title"));
            Rect status = Px((RectTransform)canvas.Find("BazaarHeader/StatusLine"));

            Assert.GreaterOrEqual(back.xMin, 48f, "Back inside the documented safe area (x 48..1871).");
            Assert.GreaterOrEqual(back.yMin, 32f, "Back inside the documented safe area (y 32..1047).");
            Assert.IsFalse(back.Overlaps(title), "Back must not overlap the title.");
            Assert.IsFalse(back.Overlaps(status), "Back must not overlap the status line.");
            Assert.IsFalse(title.Overlaps(status), "Title and status must not overlap.");

        }

        [Test]
        public void Tabs_Wells_SelectedPanel_AndPrimaryAction_DoNotOverlapEachOtherOrTheHeader()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Rect header = Px((RectTransform)canvas.Find("BazaarHeader"));
            Rect grid = Px((RectTransform)canvas.Find("ListingGrid"));
            Rect tabs = Px((RectTransform)canvas.Find("TabStrip"));
            Rect panel = Px((RectTransform)canvas.Find("SelectedPanel"));
            Rect action = Px((RectTransform)canvas.Find("SelectedPanel/Btn_PrimaryAction"));

            foreach (Rect r in new[] { grid, tabs, panel })
                Assert.IsFalse(r.Overlaps(header), "Body regions must sit below the header band.");
            Assert.IsFalse(grid.Overlaps(tabs), "Listing grid must not overlap the tab strip.");
            Assert.IsFalse(grid.Overlaps(panel), "Listing grid must not overlap the selected panel.");
            Assert.IsFalse(tabs.Overlaps(panel), "Tabs must not overlap the selected panel.");
            Assert.GreaterOrEqual(action.xMin, panel.xMin);
            Assert.LessOrEqual(action.xMax, panel.xMax);

            var tabRects = canvas.Find("TabStrip").Cast<Transform>().Select(t => Px((RectTransform)t)).ToList();
            Assert.AreEqual(4, tabRects.Count);
            for (int i = 0; i < tabRects.Count; i++)
                for (int j = i + 1; j < tabRects.Count; j++)
                    Assert.IsFalse(tabRects[i].Overlaps(tabRects[j]), $"Tabs {i} and {j} overlap.");
        }

        // ---------------------------------------------------------------- raycast / interactivity

        [Test]
        public void OnlyRealControls_OwnRaycasts_DecorationNeverDoes()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if (g.GetComponentInParent<Selectable>(true) != null) continue;
                Assert.IsFalse(g.raycastTarget, $"Decorative graphic '{g.name}' must not receive raycasts.");
            }
        }

        [Test]
        public void EveryControl_IsLive_NothingLooksTappableWhileDisabled()
        {
            Transform canvas = Open().CanvasObjectForTests.transform;
            Button[] buttons = canvas.GetComponentsInChildren<Button>(true);
            // Back + 4 tabs + primary action. Empty wells are not buttons (EmptyBazaar returns no listings).
            Assert.AreEqual(6, buttons.Length);
            foreach (Button b in buttons)
            {
                Assert.IsNotNull(b.targetGraphic, $"{b.name} needs a hit graphic.");
                if (b.name == "Btn_PrimaryAction")
                {
                    // Browse with no buyable listing: BUY is disabled, non-raycast and visibly dimmed.
                    Assert.IsFalse(b.interactable, "BUY has nothing buyable to act on.");
                    Assert.IsFalse(b.targetGraphic.raycastTarget, "A disabled BUY must not own a raycast.");
                    Assert.Less(b.GetComponentInChildren<Text>(true).color.a, 1f, "A disabled BUY must look disabled.");
                    continue;
                }
                Assert.IsTrue(b.interactable, $"{b.name} must be interactable.");
                Assert.IsTrue(b.targetGraphic.raycastTarget, $"{b.name} must own its raycast.");
            }
        }

        // ---------------------------------------------------------------- lifecycle

        [Test]
        public void Rebuild_AndReopen_NeverLeaveAStaleOrSecondCanvas()
        {
            Assert.AreEqual(0, CanvasCount());
            BazaarPresenter p = Open();
            Assert.AreEqual(1, CanvasCount());

            p.Initialize(null, new EmptyBazaar());   // rebuild in place
            Assert.AreEqual(1, CanvasCount(), "A rebuild must replace, not stack, the canvas.");

            p.TeardownUI();
            Assert.AreEqual(0, CanvasCount());
            p.TeardownUI();                            // idempotent
            Assert.AreEqual(0, CanvasCount());

            Open();
            Assert.AreEqual(1, CanvasCount(), "Reopen after teardown builds exactly one canvas.");
        }

        [Test]
        public void Back_RunsItsCallbackOnce_AndLeavesNoCanvas()
        {
            int backCalls = 0;
            BazaarPresenter p = Open(() => backCalls++);
            p.CanvasObjectForTests.transform.Find("BazaarHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(1, backCalls, "Back keeps its callback, exactly once.");
            Assert.AreEqual(0, CanvasCount());
            Assert.IsNull(p.CanvasObjectForTests);
        }
    }
}
