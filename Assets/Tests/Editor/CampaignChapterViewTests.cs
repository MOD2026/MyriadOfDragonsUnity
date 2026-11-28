using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Chapter view: clicking the chapter header opens a focused, procedural view of every stage in the chapter (existing node
    /// sprites only). Back restores the board; Launch Battle still runs the existing callback; Reduced Motion skips the tween.</summary>
    public class CampaignChapterViewTests
    {
        private GameObject _host;
        private string _dir;
        private bool _previousReduceMotion;

        [SetUp]
        public void SetUp()
        {
            _previousReduceMotion = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDChapterView_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _previousReduceMotion;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private CampaignMapPresenter Open(System.Action onBack = null, System.Func<CampaignStageData, CampaignLaunchOutcome> onLaunch = null,
            string chapterPrefix = "1-")
        {
            var profile = new PlayerProfile { stamina = 80, maxStamina = 100 };
            CollectionSchemaMigration.Apply(profile);
            profile.unlockedStageIds = CampaignMapPresenter.GetAllStagesForTests()
                .Where(s => s.stageId.StartsWith(chapterPrefix)).Select(s => s.stageId).ToList();
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("ChapterViewHost");
            var presenter = _host.AddComponent<CampaignMapPresenter>();
            presenter.Initialize(onBack, onLaunch ?? (_ => CampaignLaunchOutcome.Launched));
            return presenter;
        }

        private static Transform Find(GameObject canvas, string path) => canvas.transform.Find(path);

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private static Rect WorldRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float x0 = corners.Min(c => c.x), x1 = corners.Max(c => c.x);
            float y0 = corners.Min(c => c.y), y1 = corners.Max(c => c.y);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        [Test]
        public void Campaign_EntersOnTheChapterOverview_WithNoDeadChapterEntryHitRegion()
        {
            CampaignMapPresenter p = Open();
            Assert.IsTrue(p.IsChapterViewOpenForTests, "Campaign enters on the chapter overview.");
            Assert.IsNull(FindDeep(GameObject.Find("CampaignMapCanvas").transform, "Btn_ChapterEntry"),
                "No transparent title hit region that only re-opens the already-open overview.");
        }

        [Test]
        public void ChapterView_ExposesAFlatNodeForEveryStage_LabelledWithItsOwnId()
        {
            // CR-375: the flat map (CR-363) shows every stage of the chapter as a node labelled with its real id; the node owns the tap.
            CampaignMapPresenter p = Open();
            p.OpenChapterViewForTests(1);
            var chapterStages = CampaignMapPresenter.GetAllStagesForTests().Where(s => s.stageId.StartsWith("1-")).ToList();
            Assert.Greater(chapterStages.Count, 7, "Setup: chapter 1 has more stages than a single screen's fixed anchors.");
            foreach (CampaignStageData stage in chapterStages)
            {
                Button node = p.FlatNodeForTests(stage.stageId);
                Assert.IsNotNull(node, stage.stageId + " must be reachable from the chapter map.");
                Assert.IsTrue(node.targetGraphic != null && node.targetGraphic.raycastTarget, "The node is tappable.");
                Text id = node.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Id");
                Assert.IsNotNull(id, "Each node carries its id label.");
                Assert.AreEqual(stage.stageId, id.text, "The label is the stage's own id.");
            }
        }

        [Test]
        public void ChapterView_IsTheSingleMapLayer_OneBack_OneHeading_NoStackedHeaderText()
        {
            CampaignMapPresenter p = Open();
            GameObject canvas = GameObject.Find("CampaignMapCanvas");
            p.OpenChapterViewForTests(1);
            Transform view = p.ChapterViewObjectForTests.transform;

            Assert.IsNull(FindDeep(view, "Btn_ChapterBack"), "The map has no Back of its own.");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Back"), "One Back: the Campaign Back.");
            Assert.AreEqual(1, view.GetComponentsInChildren<Text>(true).Count(t => t.name == "ChapterTitle"), "One chapter heading, owned by the flat map.");
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
                if (t.name == "TitleText" || t.name == "ProgressHint")
                    Assert.IsFalse(t.gameObject.activeInHierarchy, t.name + " of the header is hidden (it printed over the flat map's heading).");
            Assert.IsFalse(p.StageRouteLayerVisibleForTests, "The measured route is not a second visible map layer under the map.");
        }

        [Test]
        public void TappingAStageNode_OpensItsPopup_AndPlayInvokesTheExistingLaunchCallback()
        {
            CampaignStageData launched = null;
            // EditMode completes any pre-battle story immediately (StoryOverlayPresenter), so PLAY reaches the callback.
            CampaignMapPresenter p = Open(onLaunch: s => { launched = s; return CampaignLaunchOutcome.Launched; });
            p.OpenChapterViewForTests(1);
            CampaignStageData target = CampaignMapPresenter.GetAllStagesForTests().First(s => s.stageId == "1-1");
            p.FlatNodeForTests(target.stageId).onClick.Invoke();
            Assert.IsNotNull(p.StagePopupForTests, "A node opens ONE stage popup.");
            Text head = FindDeep(p.StagePopupForTests.transform, "StageId").GetComponent<Text>();
            StringAssert.StartsWith(target.stageId, head.text, "The popup shows the tapped stage's own id.");
            Transform play = FindDeep(p.StagePopupForTests.transform, "Btn_Play");
            Assert.IsNotNull(play);
            play.GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(launched, "PLAY runs the existing launch callback.");
            Assert.AreEqual(target.stageId, launched.stageId);
        }

        [Test]
        public void StagePopup_TitleBandIsClearOfStars()
        {
            CampaignMapPresenter p = Open();
            p.OpenStagePopupForTests("1-1");
            Transform popup = p.StagePopupForTests.transform;
            RectTransform title = FindDeep(popup, "StageId").GetComponent<RectTransform>();
            Rect titleRect = WorldRect(title);
            foreach (Transform star in popup.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("StarSocket_")))
            {
                RectTransform starRect = star.GetComponent<RectTransform>();
                Assert.IsFalse(titleRect.Overlaps(WorldRect(starRect)), "Stage title and star sockets must occupy separate popup bands.");
            }
        }

        /// <summary>CR-518: every element of the stage popup stands in its own band inside the 900 x 640 panel (title, star sockets, enemy, description, rewards label and chips, PLAY, close): no two overlap, none leaves the panel, and the text stays at 22 px or more.</summary>
        [Test]
        public void StagePopup_EveryElementIsInsideThePanel_AndNoTwoOverlap()
        {
            CampaignMapPresenter p = Open();
            // CR-520: the popup's elements are placed in 1920x1080 pixels but its panel by screen fractions: an EditMode canvas is as big as the Game view (the panel came out 300 px wide), so the test sizes the canvas to the reference first, as the layout fixtures do
            var canvasRect = GameObject.Find("CampaignMapCanvas").GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            p.OpenStagePopupForTests("1-1");
            Transform popup = p.StagePopupForTests.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRect);
            Rect panel = WorldRect(FindDeep(popup, "Panel").GetComponent<RectTransform>());
            var items = new System.Collections.Generic.List<(string name, Rect rect)>();
            foreach (string n in new[] { "StageId", "Enemy", "Description", "RewardsLabel", "Btn_Play", "Btn_ClosePopup" })
            {
                Transform t = FindDeep(popup, n); Assert.IsNotNull(t, n + " exists");
                items.Add((n, WorldRect(t.GetComponent<RectTransform>())));
            }
            foreach (Transform t in popup.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("StarSocket_") || t.name.StartsWith("Reward_")))
                items.Add((t.name, WorldRect(t.GetComponent<RectTransform>())));
            Assert.GreaterOrEqual(items.Count(i => i.name.StartsWith("StarSocket_")), 3, "three star sockets");
            foreach (var item in items)
                Assert.IsTrue(panel.Contains(item.rect.min) && panel.Contains(item.rect.max), item.name + " " + item.rect + " is inside the panel " + panel);
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    Assert.IsFalse(items[i].rect.Overlaps(items[j].rect), items[i].name + " " + items[i].rect + " overlaps " + items[j].name + " " + items[j].rect);
            foreach (string n in new[] { "Enemy", "Description", "RewardsLabel" })
                Assert.GreaterOrEqual(FindDeep(popup, n).GetComponent<Text>().fontSize, 22, n + " is 22 px or more");
        }

        [Test]
        public void ReducedMotion_SkipsTheTransition_AndMotionUsesTheShortTween()
        {
            MotionPolicy.ReduceMotion = true;
            CampaignMapPresenter p = Open();
            Assert.AreEqual(0f, CampaignMapPresenter.ChapterViewTransitionSecondsForTests, "Reduced Motion is instant.");
            p.OpenChapterViewForTests(1);
            Assert.AreEqual(Vector3.one, p.ChapterViewObjectForTests.transform.localScale, "Shown at final scale immediately.");
            Assert.IsFalse(p.ChapterViewObjectForTests.GetComponents<MonoBehaviour>().Any(m => m.GetType().Name == "ChapterViewOpenTween"), "No tween component under Reduced Motion.");

            Object.DestroyImmediate(_host);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            MotionPolicy.ReduceMotion = false;
            CampaignMapPresenter p2 = Open();
            Assert.Greater(CampaignMapPresenter.ChapterViewTransitionSecondsForTests, 0f);
            p2.OpenChapterViewForTests(1);
            Assert.IsTrue(p2.ChapterViewObjectForTests.GetComponents<MonoBehaviour>().Any(m => m.GetType().Name == "ChapterViewOpenTween"), "A short tween runs with motion on.");
        }

        [Test]
        public void ChapterView_RegistersNoNewRuntimeArt_OnlyDiscsAndTheExistingStarsAreUsed()
        {
            CampaignMapPresenter p = Open();
            p.OpenChapterViewForTests(1);
            foreach (Image img in p.ChapterViewObjectForTests.GetComponentsInChildren<Image>(true))
            {
                if (img.sprite == null) continue;
                // CR-520: since WH-262 the flat map's nodes, pedestals, stars and chapter arrows are the approved Campaign3DV1 kit pieces (Node_Cleared / Node_Current / Node_Locked, Pedestal_*, Stars_*, Next_Stage_Arrow_*), besides the procedural disc and the Result3DV1 stars. Anything else is still stray art.
                string n = img.sprite.name;
                bool ok = n.Contains("Disc") || n.Contains("Star") || n.StartsWith("Node_") || n.StartsWith("Pedestal_") || n.StartsWith("Next_Stage_Arrow") || n.StartsWith("Frame_");
                Assert.IsTrue(ok, "Unexpected new sprite '" + n + "' on '" + img.name + "'.");
            }
            string source = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/CampaignMapPresenter.cs"));
            StringAssert.DoesNotContain("board_campaign_states_distinct", source);
        }
    }
}
