using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class Wh284VanguardWarRoomLayoutTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();
        [TearDown] public void TearDown() { foreach (GameObject go in _created) if (go != null) Object.DestroyImmediate(go); }

        [Test]
        public void WarRoomBuildHasNonOverlappingInteractiveRects()
        {
            var host = new GameObject("Wh284WarRoomHost"); _created.Add(host);
            var presenter = host.AddComponent<TacticalPuzzlePresenter>();
            presenter.Initialize(new[] { new TacticalPuzzleDefinition { PuzzleId = "layout", DisplayName = "Layout", Hand = new List<string>(), PlayerBoard = new List<TacticalPuzzleUnitSpec>(), EnemyBoard = new List<TacticalPuzzleUnitSpec>() } });
            Canvas.ForceUpdateCanvases();
            AssertNoInteractiveOverlap(presenter.CanvasObjectForTests.transform);
        }

        [Test]
        public void VanguardCompactPairBuildHasTwoActionCardsAndFittedLabels()
        {
            var canvasGo = new GameObject("Wh284VanguardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)); _created.Add(canvasGo);
            Canvas canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>(); scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            FieldOperationsHubKit.Build(canvasGo.transform, new[] { ("COMMAND CIRCUIT", (UnityEngine.Events.UnityAction)(() => { })), ("WAR ROOM", (UnityEngine.Events.UnityAction)(() => { })) }, _ => { }, _ => string.Empty);
            Canvas.ForceUpdateCanvases();
            Transform root = canvasGo.transform.Find("FieldOperationsHub");
            Assert.IsNotNull(root);
            Assert.AreEqual(2, root.GetComponentsInChildren<Button>(true).Length);
            AssertNoInteractiveOverlap(root);
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                RectTransform parent = text.transform.parent as RectTransform;
                if (parent == null) continue;
                Rect c = UIReleaseGateTestUtility.GetScreenRect(text.rectTransform), p = UIReleaseGateTestUtility.GetScreenRect(parent);
                Assert.IsTrue(c.xMin >= p.xMin - 1f && c.xMax <= p.xMax + 1f && c.yMin >= p.yMin - 1f && c.yMax <= p.yMax + 1f, text.name);
            }
        }

        private static void AssertNoInteractiveOverlap(Transform root)
        {
            RectTransform[] controls = root.GetComponentsInChildren<Selectable>(true).Select(s => s.transform as RectTransform).Where(r => r != null).ToArray();
            for (int i = 0; i < controls.Length; i++) for (int j = i + 1; j < controls.Length; j++)
            {
                if (controls[i].IsChildOf(controls[j]) || controls[j].IsChildOf(controls[i])) continue;
                Rect a = UIReleaseGateTestUtility.GetScreenRect(controls[i]), b = UIReleaseGateTestUtility.GetScreenRect(controls[j]);
                float area = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
                Assert.Less(area, 1f, controls[i].name + " overlaps " + controls[j].name);
            }
        }
    }
}
