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
    /// EmpireExpedition screen layout/geometry coverage - one of 16 screens with zero prior
    /// layout regression coverage. Same method as EmpireBuildingDetailLayoutTests/
    /// TacticalPuzzleLayoutTests: measure the BUILT hierarchy's real world rects, only flag art
    /// that draws AFTER a button it geometrically overlaps (real depth-first paint/raycast order).
    /// </summary>
    public class EmpireExpeditionLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDEmpireExpeditionLayout_" + System.Guid.NewGuid().ToString("N"));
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

        private EmpireExpeditionPresenter Open()
        {
            var go = new GameObject("EmpireExpeditionLayoutHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<EmpireExpeditionPresenter>();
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
        public void EmpireExpedition_ActuallyBuildsItsCanvas()
        {
            EmpireExpeditionPresenter presenter = Open();
            Assert.IsNotNull(presenter.CanvasObjectForTests, "EmpireExpedition built no canvas.");
            Assert.Greater(presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).Length, 3,
                "EmpireExpedition built a suspiciously empty canvas.");
        }

        [Test]
        public void EmpireExpedition_NeverDrawsArtOnTopOfAnInteractiveControl()
        {
            EmpireExpeditionPresenter presenter = Open();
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
                    // Non-raycastable art cannot receive a tap at all, so it cannot be the thing a
                    // tap "lands on" - uGUI skips it during the raycast entirely. Without this the
                    // check reports a failure it has already ruled out by construction: every
                    // AddLocalGradientScrim graphic is created with raycastTarget = false
                    // (UISharedFoundation.AddLocalGradientScrim), and the Empire backdrop now clears
                    // it too (VS-REVAMPV2-009). Overlap alone was never the hazard - overlap plus
                    // input interception is.
                    if (!img.raycastTarget) continue;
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
        /// Regression lock for a real, MEASURED overflow (UiGeometryRegressionTests): at a fixed
        /// 22pt, StatusLine needed 50.0px against a 47.5px band (2.5px over) - real text clipping
        /// risk. Fixed by enabling best-fit auto-shrink. Pins the fix's configuration directly,
        /// same discipline as the equivalent Empire/CampaignMap/War Room regression tests.
        /// </summary>
        [Test]
        public void StatusLine_UsesBestFitSizing_SoTextCannotOverflowItsBand()
        {
            EmpireExpeditionPresenter presenter = Open();
            Text statusLine = presenter.CanvasObjectForTests.transform
                .GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "StatusLine");
            if (statusLine == null)
            {
                // WH-97 (2026-10-17): the status rail is no longer built (the mock layout shows the stage windows and the daily line instead); there is no StatusLine left to overflow
                Assert.IsNull(presenter.CanvasObjectForTests.transform.Find("StatusRail"), "No StatusLine means no StatusRail either.");
                return;
            }

            Assert.IsTrue(statusLine.resizeTextForBestFit,
                "StatusLine must auto-shrink to fit its band - a fixed size measurably overflowed it by 2.5px.");
            Assert.GreaterOrEqual(statusLine.resizeTextMinSize, 12, "Best-fit's floor must stay legible.");
            Assert.LessOrEqual(statusLine.resizeTextMaxSize, 22, "Best-fit's ceiling must not exceed the design's intended size.");
        }
    }
}
