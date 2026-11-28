using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class AgeScreenLayoutTests
    {
        [Test]
        public void AgeScreenBuildsAContainedFormWithAUsableContinueButton()
        {
            GameObject host = new GameObject("AgeScreenLayoutHost");
            try
            {
                AgeScreenPresenter presenter = AgeScreenPresenter.Show(host, null);
                Canvas.ForceUpdateCanvases();
                Transform root = presenter.CanvasObjectForTests.transform;
                RectTransform panel = root.Find("AgePanel").GetComponent<RectTransform>();
                Rect panelRect = WorldRect(panel);
                foreach (string name in new[] { "Title", "Body", "MonthLabel", "YearLabel", "MonthField", "YearField", "Error", "Btn_Continue" })
                {
                    Transform child = root.Find(name);
                    Assert.IsNotNull(child, name);
                    Assert.IsTrue(Contains(panelRect, WorldRect(child.GetComponent<RectTransform>())), name + " must stay inside AgePanel");
                }
                Button continueButton = root.Find("Btn_Continue").GetComponent<Button>();
                Assert.IsNotNull(continueButton);
                Rect continueRect = WorldRect(continueButton.GetComponent<RectTransform>());
                Assert.Greater(continueRect.width, 0f);
                Assert.Greater(continueRect.height, 0f);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static bool Contains(Rect outer, Rect inner)
        {
            return inner.xMin >= outer.xMin && inner.xMax <= outer.xMax && inner.yMin >= outer.yMin && inner.yMax <= outer.yMax;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
