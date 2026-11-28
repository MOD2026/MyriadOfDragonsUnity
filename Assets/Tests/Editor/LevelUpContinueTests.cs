using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>P2617: the owner reported the level-up CONTINUE dead (R1 4, R2 12). CONTINUE is pressed through its real onClick: the popup closes and the next screen's callback runs.</summary>
    public class LevelUpContinueTests
    {
        private GameObject _host;

        [TearDown] public void TearDown() { if (_host != null) Object.DestroyImmediate(_host); }

        private Canvas NewCanvas()
        {
            _host = new GameObject("LevelUpContinueHost");
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("LevelUpContinueCanvas", new Vector2(1920, 1080));
            canvas.transform.SetParent(_host.transform, false);
            return canvas;
        }

        [TestCase(2)] [TestCase(5)] [TestCase(10)] [TestCase(11)]
        public void Continue_ClosesThePopup_AndReachesTheNextScreen(int level)
        {
            bool prev = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            try
            {
                Canvas canvas = NewCanvas();
                int reached = 0;
                LevelProgress.ShowLevelUp(canvas.transform, level, () => reached++);
                Transform popup = canvas.transform.Find(LevelProgress.PopupName);
                Assert.IsNotNull(popup, "the popup is shown");
                Button cont = popup.Find("ContinueButton").GetComponent<Button>();
                Assert.IsTrue(cont.interactable && cont.gameObject.activeInHierarchy, "CONTINUE is live");
                Assert.IsTrue(cont.targetGraphic != null && cont.targetGraphic.raycastTarget, "CONTINUE's graphic takes the tap");
                cont.onClick.Invoke();
                Assert.IsNull(canvas.transform.Find(LevelProgress.PopupName), "CONTINUE closes the popup");
                Assert.AreEqual(1, reached, "CONTINUE reaches the next screen exactly once");
            }
            finally { MotionPolicy.ReduceMotion = prev; }
        }

        [Test]
        public void Continue_IsTheTopmostRaycastBlocker_NothingSortsAboveIt()
        {
            bool prev = MotionPolicy.ReduceMotion; MotionPolicy.ReduceMotion = true;
            try
            {
                Canvas canvas = NewCanvas();
                DemoEndCard.ShowOnce(canvas.transform); ResultFeedbackLink.Build(canvas.transform);
                LevelProgress.ShowLevelUp(canvas.transform, 11, () => { });
                Canvas popupCanvas = canvas.transform.Find(LevelProgress.PopupName).GetComponent<Canvas>();
                Assert.IsTrue(popupCanvas.overrideSorting, "the popup has its own sorting layer");
                foreach (Canvas c in canvas.GetComponentsInChildren<Canvas>(true))
                    if (c != popupCanvas && c.overrideSorting) Assert.Less(c.sortingOrder, popupCanvas.sortingOrder, c.name + " must not sort over the level-up popup");
                Assert.IsTrue(popupCanvas.transform.GetComponent<GraphicRaycaster>() != null, "the popup raycasts");
            }
            finally { MotionPolicy.ReduceMotion = prev; }
        }
    }
}
