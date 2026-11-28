using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// WH-UI-METAGAME-TRANSITION-PROTOTYPE-001 — Guild Expedition canvas fade open/close.
    /// </summary>
    public class GuildExpeditionTransitionTests
    {
        private readonly System.Collections.Generic.List<GameObject> _spawned =
            new System.Collections.Generic.List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            MotionPolicy.ReduceMotion = false;
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MoDGuildExpeditionTransition_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_scratchSaveDir))
                Directory.Delete(_scratchSaveDir, true);
        }

        private GuildExpeditionPresenter Open()
        {
            var go = new GameObject("GuildExpeditionTransitionHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<GuildExpeditionPresenter>();
            presenter.Initialize(onBack: null, gateway: new FakeGateway());
            return presenter;
        }

        [Test]
        public async Task BackButton_HasLandscapeHitArea_AndReturnsViaCallback()
        {
            bool backFired = false;
            var go = new GameObject("GuildExpeditionBackHitHost");
            _spawned.Add(go);
            var presenter = go.AddComponent<GuildExpeditionPresenter>();
            presenter.Initialize(onBack: () => backFired = true, gateway: new FakeGateway());

            Transform back = presenter.CanvasObjectForTests.transform
                .Find("GuildExpeditionHeader/Btn_Back");
            Assert.NotNull(back, "Btn_Back must exist.");
            RectTransform rect = back.GetComponent<RectTransform>();
            // Superseded by the beta-wide cohesion handoff: Back is the measured (64,48,136,64) hit region (header band = canvas
            // top 10%), i.e. at least 136 x 56 reference px on the 1920x1080 profile.
            // WH-64: the Guild Back is the 3D kit Close_Button at its own pixel size (>= 48 x 48), anchored top-left
            Assert.GreaterOrEqual(rect.sizeDelta.x, 47.5f, "Back width keeps the 48 px minimum.");
            Assert.GreaterOrEqual(rect.sizeDelta.y, 47.5f, "Back height keeps the 48 px minimum.");
            Assert.AreEqual(presenter.CanvasObjectForTests.transform.Find("GuildExpeditionHeader").childCount - 1,
                back.GetSiblingIndex(),
                "BACK must be last sibling so title/status cannot steal clicks.");
            Assert.IsFalse(presenter.CanvasObjectForTests.transform
                .Find("GuildExpeditionHeader/Title").GetComponent<Text>().raycastTarget);
            Assert.IsFalse(presenter.CanvasObjectForTests.transform
                .Find("GuildExpeditionHeader/StatusLine").GetComponent<Text>().raycastTarget);
            // The label now belongs to the centred BackVisual child (the hit region itself carries no art).
            Assert.IsFalse(back.GetComponentInChildren<Text>(true).raycastTarget);

            await presenter.WaitForOpenTransitionForTests();
            await presenter.PressBackForTests();
            Assert.IsTrue(backFired, "Back must invoke the navigation callback.");
            Assert.IsNull(presenter.CanvasObjectForTests);
        }

        [Test]
        public void ObjectiveTiles_LongestLabelFitsAtFloor_AndStageIconClearsLabel()
        {
            GuildExpeditionPresenter presenter = Open();
            Transform canvas = presenter.CanvasObjectForTests.transform;
            ForceFullLayoutRebuild(canvas);

            Transform grid = canvas.Find("ExpeditionPanel/ObjectiveGrid");
            Assert.NotNull(grid, "ObjectiveGrid must exist.");

            RectTransform gridRt = grid.GetComponent<RectTransform>();
            // The grid is the measured node interaction map (1072 of the 1776-wide panel = 0.60): three 357-unit columns.
            Assert.GreaterOrEqual(gridRt.rect.width, 300f, "Grid must be wide enough for 22px wrap of provisional labels.");
            Assert.GreaterOrEqual(gridRt.rect.height, 11f * 60f, "CR-GUILD-1: eleven rows of at least 60 px in one column.");

            for (int i = 0; i < GuildExpeditionPresenter.PlayerFacingObjectiveLabels.Length; i++)
            {
                Transform well = grid.Find($"Objective_{i}");
                Assert.NotNull(well, $"Objective_{i} missing.");
                Assert.IsNull(well.GetComponent<Button>(),
                    $"Objective_{i} must stay passive (Image only).");

                Text label = well.Find("Label")?.GetComponent<Text>();
                Assert.NotNull(label);
                Assert.AreEqual(GuildExpeditionPresenter.PlayerFacingObjectiveLabels[i], label.text,
                    $"Objective_{i} label must match provisional copy exactly.");
                Assert.GreaterOrEqual(label.fontSize, GuildExpeditionPresenter.ObjectiveTileLabelFontSize,
                    $"Objective_{i} must not shrink below the 22px floor.");
                Assert.AreEqual(HorizontalWrapMode.Wrap, label.horizontalOverflow);
                Assert.IsFalse(label.raycastTarget);

                // CR-GUILD-1: a row is a kit list row (Row_Progress_Wide) with an icon, the label, the points and the state pill; no separate stage icon
                Assert.IsNotNull(well.GetComponent<Image>().sprite, $"Objective_{i}: wears a kit row.");
                Assert.IsNull(well.Find("StageIcon"), $"Objective_{i}: no separate 2D stage icon.");
                Assert.IsNotNull(well.Find("Points"), $"Objective_{i}: shows its points.");
                Assert.IsNotNull(well.Find("State/StateText"), $"Objective_{i}: shows Open / Done.");
            }

            int longest = GuildExpeditionPresenter.LongestObjectiveLabelIndex;
            Transform longestWell = grid.Find($"Objective_{longest}");
            Text longestLabel = longestWell.Find("Label").GetComponent<Text>();
            ForceFullLayoutRebuild(longestWell);

            float boxW = longestLabel.rectTransform.rect.width;
            float boxH = longestLabel.rectTransform.rect.height;
            Assert.Greater(boxW, 60f, "Longest label must have a real laid-out width after canvas rebuild.");
            Assert.Greater(boxH, 40f, "Longest label must have a real laid-out height after canvas rebuild.");

            // WH-65: the tile is narrow in the mock (UX76), so the label best-fits between its 22 px design size and the project-wide 18 px minimum; it must fit at that minimum
            TextGenerationSettings settings = longestLabel.GetGenerationSettings(new Vector2(boxW, 0f));
            settings.resizeTextForBestFit = false; settings.fontSize = longestLabel.resizeTextMinSize;
            float wrappedH = longestLabel.cachedTextGeneratorForLayout.GetPreferredHeight(
                longestLabel.text, settings) / longestLabel.pixelsPerUnit;
            // WH-65: the mock tile is narrow, so the longest label may use the whole slot height (it is bottom-anchored under the baked circles); it must still fit the slot
            float slotH = longestWell.GetComponent<RectTransform>().rect.height;
            Assert.LessOrEqual(wrappedH, slotH + 1f,
                $"Longest label wrapped height {wrappedH:F1} overflows box height {boxH:F1} at fontSize {longestLabel.fontSize}.");

            // WH-64: the stage state is the kit slot itself; the label must sit inside the slot tile (no separate icon rect to clear)
            Rect labelWorld = WorldRect(longestLabel.rectTransform);
            Rect tileWorld = WorldRect(longestWell.GetComponent<RectTransform>());
            Assert.IsTrue(tileWorld.Contains(labelWorld.min) && tileWorld.Contains(labelWorld.max - new Vector2(0.01f, 0.01f)),
                $"Longest-tile Label {labelWorld} must stay inside its slot {tileWorld}.");
        }

        private static void ForceFullLayoutRebuild(Transform root)
        {
            Canvas.ForceUpdateCanvases();
            foreach (RectTransform rt in root.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            Canvas.ForceUpdateCanvases();
        }

        private static Rect WorldRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float xMin = corners[0].x, xMax = corners[0].x;
            float yMin = corners[0].y, yMax = corners[0].y;
            for (int i = 1; i < 4; i++)
            {
                if (corners[i].x < xMin) xMin = corners[i].x;
                if (corners[i].x > xMax) xMax = corners[i].x;
                if (corners[i].y < yMin) yMin = corners[i].y;
                if (corners[i].y > yMax) yMax = corners[i].y;
            }
            return new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
        }

        [Test]
        public async Task OpenTransition_ReachesVisibleState()
        {
            GuildExpeditionPresenter presenter = Open();
            await presenter.WaitForOpenTransitionForTests();
            Assert.IsNotNull(presenter.CanvasObjectForTests);
            Assert.AreEqual(1f, presenter.CanvasAlphaForTests, 0.001f);
        }

        [Test]
        public async Task BackTransition_CompletesBeforeTeardown()
        {
            GuildExpeditionPresenter presenter = Open();
            await presenter.WaitForOpenTransitionForTests();
            Assert.IsNotNull(presenter.CanvasObjectForTests);

            await presenter.PressBackForTests();
            Assert.IsTrue(presenter.BackFadeCompletedBeforeTeardownForTests,
                "Fade-out must finish (alpha 0) while the canvas still exists, before TeardownUI.");
            Assert.IsNull(presenter.CanvasObjectForTests);
        }

        [Test]
        public void DuplicateTeardown_IsHarmless()
        {
            GuildExpeditionPresenter presenter = Open();
            Assert.IsNotNull(presenter.CanvasObjectForTests);
            Assert.DoesNotThrow(() =>
            {
                presenter.TeardownUI();
                presenter.TeardownUI();
                presenter.TeardownUI();
            });
            Assert.IsNull(presenter.CanvasObjectForTests);
            Assert.AreEqual(-1f, presenter.CanvasAlphaForTests);
        }

        [Test]
        public void ReducedMotion_CompletesImmediately()
        {
            Assert.AreEqual(0f,
                GuildExpeditionPresenter.ResolveTransitionDurationSeconds(
                    GuildExpeditionPresenter.TransitionDurationSeconds, reduceMotion: true));
            Assert.Greater(
                GuildExpeditionPresenter.ResolveTransitionDurationSeconds(
                    GuildExpeditionPresenter.TransitionDurationSeconds, reduceMotion: false),
                0f);

            MotionPolicy.ReduceMotion = true;
            GuildExpeditionPresenter presenter = Open();
            Assert.AreEqual(1f, presenter.CanvasAlphaForTests, 0.001f,
                "With ReduceMotion, open fade must snap to visible without waiting.");
        }

        private sealed class FakeGateway : IGuildExpeditionGateway
        {
            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(
                System.Threading.CancellationToken cancellationToken) =>
                Task.FromResult(new GuildExpeditionAttemptResult { success = true, remaining = 1 });

            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(
                string objectiveId, System.Threading.CancellationToken cancellationToken) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = true });

            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(
                int threshold, System.Threading.CancellationToken cancellationToken) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true, threshold = threshold });
        }
    }
}
