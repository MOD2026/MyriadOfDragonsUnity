using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Settings layout/geometry — the only UI *Presenter among the 24 that lacked paint-order
    /// overlap coverage after the prior sweep (MetagameWorkingAreaLayoutTests covers width/row
    /// geometry only). Same method as EmpireBuildingDetailLayoutTests/TacticalPuzzleLayoutTests:
    /// measure BUILT world rects via GetWorldCorners; flag sprite art that draws AFTER a button it
    /// geometrically overlaps (depth-first paint order). Full-screen backdrops behind controls
    /// are ignored by design.
    /// </summary>
    public class SettingsLayoutTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MoDSettingsLayout_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            StringTable.Clear();
            ReleaseFlags.Snapshot flags = ReleaseFlags.Defaults(true);
            TextAsset shippedFlagsAsset = Resources.Load<TextAsset>(ReleaseFlags.ConfigResource);
            Assert.IsNotNull(shippedFlagsAsset, "the shipped release_flags.json is required for the picker test");
            ReleaseFlags.Snapshot shippedFlags = ReleaseFlags.Parse(shippedFlagsAsset.text);
            flags.ms_ready = true;
            flags.ready_languages = "zh-Hans";
            flags.offered_languages = shippedFlags.offered_languages;
            ReleaseFlags.SetSnapshotForTests(flags);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>())
            {
                if (c != null) Object.DestroyImmediate(c.gameObject);
            }
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            ReleaseFlags.SetSnapshotForTests(null);
            StringTable.Clear();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private SettingsPresenter Open()
        {
            var go = new GameObject("SettingsLayoutHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<SettingsPresenter>();
            presenter.Initialize(onBackToHome: null);
            foreach (RectTransform rt in presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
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
        public void Settings_ActuallyBuildsItsCanvas()
        {
            SettingsPresenter presenter = Open();
            Assert.IsNotNull(presenter.CanvasObjectForTests, "Settings built no canvas.");
            Assert.Greater(presenter.CanvasObjectForTests.GetComponentsInChildren<RectTransform>(true).Length, 3,
                "Settings built a suspiciously empty canvas.");
        }

        [Test]
        public void Settings_BackIsInTheCanvasSafeCorner()
        {
            SettingsPresenter presenter = Open();
            Transform back = presenter.CanvasObjectForTests.transform.Find("SettingsHeader/Btn_Back");
            Assert.IsNotNull(back, "Settings must build its Back control at the canvas root.");
            Rect r = WorldRect(back.GetComponent<RectTransform>());
            Rect canvas = WorldRect(presenter.CanvasObjectForTests.GetComponent<RectTransform>());
            Assert.GreaterOrEqual(r.xMin, canvas.xMin, "Back starts outside the canvas.");
            Assert.GreaterOrEqual(r.yMin, canvas.yMin, "Back hangs below the canvas.");
            Assert.LessOrEqual(r.xMax, canvas.xMax, "Back runs past the canvas.");
            Assert.LessOrEqual(r.yMax, canvas.yMax, "Back runs above the canvas.");
        }

        [Test]
        public void Settings_ClosedTestLanguagePickerBuildsOnlyTheThreeOfferedLanguages()
        {
            SettingsPresenter presenter = Open();
            Transform language = presenter.CanvasObjectForTests.transform.Find("SettingsBody/LanguageRow");
            Assert.IsNotNull(language, "Settings must build the language section.");
            List<Button> chips = language.GetComponentsInChildren<Button>(true)
                .Where(button => button.name.StartsWith("Btn_Language_", System.StringComparison.Ordinal))
                .ToList();
            Assert.AreEqual(3, chips.Count, "Closed test offers en, ms and id only.");
            foreach (Button chip in chips)
            {
                Rect rect = WorldRect(chip.GetComponent<RectTransform>());
                Rect canvas = WorldRect(presenter.CanvasObjectForTests.GetComponent<RectTransform>());
                Assert.GreaterOrEqual(rect.xMin, canvas.xMin);
                Assert.LessOrEqual(rect.xMax, canvas.xMax);
                Assert.GreaterOrEqual(rect.yMin, canvas.yMin);
                Assert.LessOrEqual(rect.yMax, canvas.yMax);
            }
        }

        [Test]
        public void Settings_NeverDrawsArtOnTopOfAnInteractiveControl()
        {
            SettingsPresenter presenter = Open();
            Transform canvas = presenter.CanvasObjectForTests.transform;

            Transform[] drawOrder = canvas.GetComponentsInChildren<Transform>(true);
            var indexOf = new Dictionary<Transform, int>();
            for (int i = 0; i < drawOrder.Length; i++) indexOf[drawOrder[i]] = i;

            var collisions = new List<string>();
            foreach (Button button in canvas.GetComponentsInChildren<Button>(true))
            {
                if (!button.gameObject.activeInHierarchy) continue;
                RectTransform buttonRt = button.GetComponent<RectTransform>();
                if (buttonRt == null) continue;
                Rect btn = WorldRect(buttonRt);
                if (btn.width <= 0f || btn.height <= 0f) continue;
                if (!indexOf.TryGetValue(button.transform, out int buttonIndex)) continue;

                foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite == null || !img.gameObject.activeInHierarchy) continue;
                    if (img.GetComponent<Button>() != null) continue;
                    if (img.transform.IsChildOf(button.transform)) continue;
                    if (!indexOf.TryGetValue(img.transform, out int artIndex)) continue;
                    if (artIndex <= buttonIndex) continue;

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
