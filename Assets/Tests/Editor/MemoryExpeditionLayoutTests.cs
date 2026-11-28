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
    /// MemoryExpedition screen layout/geometry coverage - one of 16 screens with zero prior
    /// layout regression coverage. Same method as EmpireBuildingDetailLayoutTests/
    /// TacticalPuzzleLayoutTests: measure the BUILT hierarchy's real world rects, only flag art
    /// that draws AFTER a button it geometrically overlaps (real depth-first paint/raycast order).
    /// </summary>
    public class MemoryExpeditionLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDMemoryExpeditionLayout_" + System.Guid.NewGuid().ToString("N"));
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

        private MemoryExpeditionPresenter Open()
        {
            var go = new GameObject("MemoryExpeditionLayoutHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<MemoryExpeditionPresenter>();
            presenter.Initialize(onBack: null);
            foreach (RectTransform rt in presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            return presenter;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float xMin = c.Min(v => v.x), xMax = c.Max(v => v.x);
            float yMin = c.Min(v => v.y), yMax = c.Max(v => v.y);
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        [Test]
        public void MemoryExpedition_ActuallyBuildsItsCanvas()
        {
            MemoryExpeditionPresenter presenter = Open();
            Assert.IsNotNull(presenter.CanvasObjectForTests, "MemoryExpedition built no canvas.");
            Assert.Greater(presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).Length, 3,
                "MemoryExpedition built a suspiciously empty canvas.");
        }

        [Test]
        public void MemoryExpedition_NeverDrawsArtOnTopOfAnInteractiveControl()
        {
            MemoryExpeditionPresenter presenter = Open();
            Transform canvas = presenter.CanvasObjectForTests.transform;

            Transform[] drawOrder = canvas.GetComponentsInChildren<Transform>(true);
            var indexOf = new Dictionary<Transform, int>();
            for (int i = 0; i < drawOrder.Length; i++) indexOf[drawOrder[i]] = i;

            var collisions = new List<string>();
            foreach (Button button in canvas.GetComponentsInChildren<Button>(true))
            {
                if (!button.gameObject.activeInHierarchy) continue;
                Rect btn = WorldRect(button.GetComponent<RectTransform>());
                int buttonIndex = indexOf[button.transform];

                foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite == null || !img.gameObject.activeInHierarchy) continue;
                    if (img.GetComponent<Button>() != null) continue;
                    if (img.transform.IsChildOf(button.transform)) continue;
                    if (indexOf[img.transform] <= buttonIndex) continue;

                    Rect art = WorldRect(img.rectTransform);
                    if (art.width <= 0f || art.height <= 0f) continue;
                    if (art.Overlaps(btn))
                        collisions.Add($"'{img.name}' {art} overlaps '{button.name}' {btn} and draws AFTER it");
                }
            }

            CollectionAssert.IsEmpty(collisions,
                "Art draws on top of an interactive control, so a tap would land on art instead of the button: " +
                string.Join("  |  ", collisions));
        }

        /// <summary>
        /// Regression lock for MEMORY-EXPEDITION-OVERLAP-FIX-001: each tile's two decorative
        /// GradientScrims used tileSize*0.5f as their anchoredPosition, which - since
        /// AddLocalGradientScrim's scrim container always stretches to exactly match its parent
        /// tile and centers at the container's own local origin - shifted every scrim by half a
        /// tile's width/height toward its top-right corner. That spilled into the neighboring
        /// tile above/right, and for the top row, into Btn_Back's own corner zone (MEASURED: a
        /// 94.21x96.26 GradientScrim at (166.40, 342.40) overlapping Btn_Back at (30.00, 428.00,
        /// 160.00, 56.00)). Pins each tile's own two scrims to the tile's real built rect
        /// directly, rather than relying only on the general cross-control overlap sweep above.
        /// </summary>
        [Test]
        public void MemoryExpedition_TileGradientScrims_StayWithinTheirOwnTile()
        {
            MemoryExpeditionPresenter presenter = Open();
            Transform grid = presenter.CanvasObjectForTests.transform.Find("TileGrid");
            Assert.IsNotNull(grid, "Setup: expected the real TileGrid to exist.");
            Assert.Greater(presenter.TileCountForTests, 0, "Setup: expected at least one built tile.");

            for (int i = 0; i < presenter.TileCountForTests; i++)
            {
                Transform tile = grid.Find($"Tile_{i}");
                Assert.IsNotNull(tile, $"Setup: expected the real Tile_{i} to exist.");
                Rect tileRect = WorldRect(tile.GetComponent<RectTransform>());

                Image[] scrims = tile.GetComponentsInChildren<Image>(true)
                    .Where(img => img.name == "GradientScrim").ToArray();
                // The two per-tile scrims were removed: they rendered as a black square behind every face
                // (WhMetagameVisualDefectTests). Anything that IS added here must still stay within its tile.
                Assert.AreEqual(0, scrims.Length, $"Tile_{i}: no decorative GradientScrims (they drew black squares).");

                foreach (Image scrim in scrims)
                {
                    Rect scrimRect = WorldRect(scrim.rectTransform);
                    Assert.AreEqual(tileRect.x, scrimRect.x, 0.5f, $"Tile_{i}'s GradientScrim x must match its own tile.");
                    Assert.AreEqual(tileRect.y, scrimRect.y, 0.5f, $"Tile_{i}'s GradientScrim y must match its own tile.");
                    Assert.AreEqual(tileRect.width, scrimRect.width, 0.5f, $"Tile_{i}'s GradientScrim width must match its own tile.");
                    Assert.AreEqual(tileRect.height, scrimRect.height, 0.5f, $"Tile_{i}'s GradientScrim height must match its own tile.");
                }
            }
        }

        /// <summary>Every built control must stay inside the 1920x1080 safe area (CLAUDE.md:
        /// "THIS GAME IS LANDSCAPE 1920x1080") - a narrower geometric check than the button-vs-art
        /// overlap sweep above, but one nothing else in this file pins directly.</summary>
        [Test]
        public void MemoryExpedition_AllControlsStayInsideTheCanvas()
        {
            MemoryExpeditionPresenter presenter = Open();
            RectTransform canvasRect = presenter.CanvasObjectForTests.GetComponent<RectTransform>();
            // Pin the canvas to the game's one real resolution (CLAUDE.md: "THIS GAME IS LANDSCAPE
            // 1920x1080") before measuring - same convention as HomeDock_ArtNeverOverlapsAButton
            // (HighTrafficScreenLayoutTests.cs). Without this, a ScreenSpaceOverlay canvas's own
            // RectTransform.rect reflects this EditMode host's real (smaller) game-view size, not
            // the reference resolution every control's anchored position/size is designed against
            // - comparing against that unpinned size flags a false edge overflow.
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform rt in presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Rect canvasWorldRect = WorldRect(canvasRect);

            foreach (Button button in presenter.CanvasObjectForTests.GetComponentsInChildren<Button>(true))
            {
                if (!button.gameObject.activeInHierarchy) continue;
                Rect btnRect = WorldRect(button.GetComponent<RectTransform>());
                Assert.GreaterOrEqual(btnRect.xMin, canvasWorldRect.xMin - 0.5f, $"'{button.name}' left edge is outside the canvas.");
                Assert.LessOrEqual(btnRect.xMax, canvasWorldRect.xMax + 0.5f, $"'{button.name}' right edge is outside the canvas.");
                Assert.GreaterOrEqual(btnRect.yMin, canvasWorldRect.yMin - 0.5f, $"'{button.name}' bottom edge is outside the canvas.");
                Assert.LessOrEqual(btnRect.yMax, canvasWorldRect.yMax + 0.5f, $"'{button.name}' top edge is outside the canvas.");
            }
        }
    }
}
