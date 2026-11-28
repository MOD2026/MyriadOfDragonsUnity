using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>
    /// Campaign map navigation over the measured node layout, through a real EventSystem raycast: every node's
    /// measured centre hits that node, tapping a playable node opens the detail modal (which does not swallow taps
    /// on other nodes), the locked teaser opens nothing, and Back stays reachable.
    /// </summary>
    public sealed class CampaignNodeNavigationPlayModeTests
    {
        private string _saveDir;
        private GameObject _host;
        private GameObject _eventSystem;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDNodeNav_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator Open(bool[] backed, params string[] unlocked)
        {
            var profile = new PlayerProfile { unlockedStageIds = new List<string>(unlocked) };
            Assert.IsTrue(SaveSystem.Save(profile));
            SaveSystem.ResetCurrentProfileForTests();
            if (EventSystem.current == null) _eventSystem = new GameObject("NodeNavEventSystem", typeof(EventSystem));
            _host = new GameObject("NodeNavHost");
            var p = _host.AddComponent<CampaignMapPresenter>();
            p.Initialize(() => backed[0] = true, null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static Vector2 NodeScreen(Transform node) => RectTransformUtility.WorldToScreenPoint(null, node.position);

        private static GameObject TopHitAtScreen(Vector2 screen)
        {
            var data = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count == 0 ? null : hits[0].gameObject;
        }

        private static string HitButtonName(Transform node)
        {
            GameObject hit = TopHitAtScreen(NodeScreen(node));
            return hit == null ? "<none>" : (hit.GetComponentInParent<Button>()?.name ?? "<no button: " + hit.name + ">");
        }

        private static GameObject Canvas1() => GameObject.Find("CampaignMapCanvas");

        [UnityTest]
        public IEnumerator EveryVisibleNodeCentre_RaycastsToThatNode_WhenInteractable()
        {
            var backed = new bool[1];
            yield return Open(backed, "1-1", "1-2", "1-3", "1-4", "1-5", "1-6");

            // Surface 1 - the chapter overview Campaign always enters on: its stage cells are the visible nodes.
            Transform cells = Canvas1().transform.Find("ChapterView/ChapterStages");
            Assert.IsNotNull(cells, "Campaign enters on the chapter overview.");
            int overviewInteractable = 0;
            foreach (Transform cell in cells)
            {
                if (!cell.GetComponent<Button>().interactable) continue;
                overviewInteractable++;
                Assert.AreEqual(cell.name, HitButtonName(cell), "Centre of " + cell.name + " hits its own cell.");
            }
            Assert.GreaterOrEqual(overviewInteractable, 1, "At least the playable frontier stage is interactable.");

            // The measured route is not a second visible/raycastable layer under the overview.
            Assert.IsFalse(_host.GetComponent<CampaignMapPresenter>().StageRouteLayerVisibleForTests, "One stage map layer.");
            Assert.IsNull(Canvas1().transform.Find("ChapterView/Btn_ChapterBack"), "One Back (the Campaign Back).");
        }

        private static bool TryStageNumber(string nodeName, out int n) =>
            CampaignMapPresenter.TryParseStageNumber(nodeName.Replace("StageNode_", ""), out n);

        [UnityTest]
        public IEnumerator TappingAPlayableNode_OpensDetail_AndTheNodeStaysTheTopHit()
        {
            var backed = new bool[1];
            yield return Open(backed, "1-1");
            var p = _host.GetComponent<CampaignMapPresenter>();

            // The visible node on entry is the overview cell for stage 1-1.
            Transform cell = Canvas1().transform.Find("ChapterView/ChapterStages/ChapterStage_1-1");
            GameObject hit = TopHitAtScreen(NodeScreen(cell));
            Assert.AreEqual("ChapterStage_1-1", hit.GetComponentInParent<Button>()?.name);
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return null;
            Assert.IsTrue(p.IsDetailModalOpenForTests, "Tapping stage 1 opens its detail.");

            // The open detail must not intercept map taps: the node is still hit, not the modal.
            Assert.AreEqual("ChapterStage_1-1", HitButtonName(Canvas1().transform.Find("ChapterView/ChapterStages/ChapterStage_1-1")),
                "The modal does not cover the map.");
        }

        [UnityTest]
        public IEnumerator LockedTeaser_OpensNothing_AndBackIsReachable()
        {
            var backed = new bool[1];
            yield return Open(backed, "1-1");
            var p = _host.GetComponent<CampaignMapPresenter>();

            GameObject teaser = TopHitAtScreen(NodeScreen(GameObject.Find("CampaignMapCanvas").transform.Find("StageScrollView/Viewport/StageNodesContent/StageNode_1-2")));
            if (teaser != null)
                ExecuteEvents.ExecuteHierarchy(teaser, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            yield return null;
            Assert.IsFalse(p.IsDetailModalOpenForTests, "A locked teaser never opens detail.");

            var back = GameObject.Find("CampaignMapCanvas").GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back");
            Vector2 c = RectTransformUtility.WorldToScreenPoint(null, back.transform.position);
            var data = new PointerEventData(EventSystem.current) { position = c };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsTrue(hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == back, "Back is the top raycast hit at its centre.");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
            Assert.IsTrue(backed[0], "Back callback fires.");
        }
    }
}
