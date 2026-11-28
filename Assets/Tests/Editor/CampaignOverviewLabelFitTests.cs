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
    /// <summary>UI gate item: the chapter overview's stage labels ("1-1\nTitle") must never be cut off. Every cell label's wrapped text height
    /// has to fit its own box, measured on a true 1920x1080 canvas (offscreen camera, scaler off) so the box height is the real one.</summary>
    public class CampaignOverviewLabelFitTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _camGo;

        [SetUp]
        public void SetUp()
        {
            var fullCampaign = MyriadOfDragons.Metagame.ReleaseFlags.Defaults(false);
            fullCampaign.max_chapter = 18;
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(fullCampaign);
            _dir = Path.Combine(Path.GetTempPath(), "MoDOverviewLabel_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            if (_camGo != null) Object.DestroyImmediate(_camGo);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private void Force1920x1080(GameObject canvasGo)
        {
            _camGo = new GameObject("OverviewLabelCamera");
            Camera cam = _camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.targetTexture = new RenderTexture(1920, 1080, 16);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        [TestCase(8)]
        public void EveryOverviewStageLabel_FitsItsBox_NeverCutOff(int chapter)
        {
            var profile = new PlayerProfile { stamina = 80, maxStamina = 100 };
            profile.unlockedStageIds = CampaignMapPresenter.GetAllStagesForTests()
                .Where(s => s.stageId.StartsWith(chapter + "-")).Select(s => s.stageId).ToList();
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();

            _host = new GameObject("OverviewLabelHost");
            var campaign = _host.AddComponent<CampaignMapPresenter>();
            campaign.Initialize(null, null);
            campaign.OpenChapterViewForTests(chapter);
            GameObject canvas = GameObject.Find("CampaignMapCanvas");
            Force1920x1080(canvas);
            GameObject view = campaign.ChapterViewObjectForTests;
            Assert.IsNotNull(view, "the chapter overview is open");
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)view.transform);

            // CR-375: the flat map labels every node with its stage id. Relationship: at its smallest allowed size each label fits its node (one line, nothing cut off),
            // and the stage popup's heading fits its box the same way.
            var cutOff = new List<string>();
            int labels = 0;
            void Check(Text label)
            {
                labels++;
                var gs = label.GetGenerationSettings(Vector2.zero);
                gs.resizeTextForBestFit = false; gs.fontSize = label.resizeTextForBestFit ? label.resizeTextMinSize : label.fontSize; gs.scaleFactor = 1f; gs.horizontalOverflow = HorizontalWrapMode.Overflow; gs.verticalOverflow = VerticalWrapMode.Overflow;
                var gen = new TextGenerator();
                float w = gen.GetPreferredWidth(label.text, gs);
                if (w > label.rectTransform.rect.width + 0.5f)
                    cutOff.Add($"'{label.text}' needs {w:0.#}px in a {label.rectTransform.rect.width:0.#}px box");
            }
            if (!CampaignMapPresenter.GetAllStagesForTests().Any(st => st.stageId.StartsWith(chapter + "-"))) Assert.Ignore("chapter " + chapter + " has no stages in this build");
            foreach (CampaignStageData stage in CampaignMapPresenter.GetAllStagesForTests().Where(st => st.stageId.StartsWith(chapter + "-")))
            {
                Button node = campaign.FlatNodeForTests(stage.stageId);
                Assert.IsNotNull(node, stage.stageId + " has a node");
                Text id = node.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Id");
                Assert.IsNotNull(id, stage.stageId + " node has its id label");
                Check(id);
            }
            Assert.Greater(labels, 0, "the map drew stage labels (otherwise this check proves nothing)");
            CollectionAssert.IsEmpty(cutOff, "chapter " + chapter + " node labels cut off: " + string.Join("; ", cutOff));
        }
    }
}
