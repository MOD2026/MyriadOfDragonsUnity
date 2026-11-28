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
    /// BattlePass screen layout/geometry after design-token rollout batch 2 (5c4538c). Same method
    /// as EmpireBuildingDetailLayoutTests/TacticalPuzzleLayoutTests: measure the BUILT hierarchy's
    /// real world rects, only flag art that draws AFTER a button it geometrically overlaps
    /// (real depth-first paint/raycast order).
    /// </summary>
    public class BattlePassLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDBattlePassLayout_" + System.Guid.NewGuid().ToString("N"));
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

        private BattlePassPresenter Open()
        {
            var go = new GameObject("BattlePassLayoutHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<BattlePassPresenter>();
            presenter.Initialize(onBackToHome: null);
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
        public void BattlePass_ActuallyBuildsItsCanvas()
        {
            BattlePassPresenter presenter = Open();
            Assert.IsNotNull(presenter.CanvasObjectForTests, "BattlePass built no canvas.");
            Assert.Greater(presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).Length, 3,
                "BattlePass built a suspiciously empty canvas.");
        }

        [Test]
        public void BattlePassHeaderUsesThePlayerFacingTitleInsideItsBuiltHeader()
        {
            BattlePassPresenter presenter = Open();
            Transform header = presenter.CanvasObjectForTests.transform.Find("BattlePassHeader");
            Text title = header == null ? null : header.Find("Title")?.GetComponent<Text>();
            Assert.IsNotNull(title, "The built Battle Pass header must have a title.");
            Assert.AreEqual("BATTLE PASS", title.text);
            Rect titleRect = WorldRect(title.rectTransform);
            Rect headerRect = WorldRect(header.GetComponent<RectTransform>());
            Assert.GreaterOrEqual(titleRect.xMin, headerRect.xMin);
            Assert.LessOrEqual(titleRect.xMax, headerRect.xMax);
            Assert.GreaterOrEqual(titleRect.yMin, headerRect.yMin);
            Assert.LessOrEqual(titleRect.yMax, headerRect.yMax);
        }

        [Test]
        public void BattlePass_NeverDrawsArtOnTopOfAnInteractiveControl()
        {
            BattlePassPresenter presenter = Open();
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
    }
}
