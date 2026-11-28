using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class Wh297EventsLayoutTests
    {
        [Test]
        public void ActiveEventTitleAndNextLineHaveSeparateBuiltBands()
        {
            GameObject host = new GameObject("Wh297EventsHost");
            try
            {
                EventsPresenter presenter = host.AddComponent<EventsPresenter>();
                presenter.Initialize(null, (out string name, out string countdown) =>
                {
                    name = "FRONTIER FESTIVAL";
                    countdown = "Resets in 17h 43m";
                    return true;
                }, null);
                Canvas.ForceUpdateCanvases();
                Transform root = presenter.CanvasObjectForTests.transform;
                RectTransform card = root.Find("EventCardRing").GetComponent<RectTransform>();
                RectTransform title = root.Find("EventName").GetComponent<RectTransform>();
                RectTransform next = root.Find("NextEventLine").GetComponent<RectTransform>();
                Assert.IsTrue(IsInside(title, card), "Event title must stay inside its frame.");
                Assert.IsTrue(IsInside(next, card), "Event sub-line must stay inside its frame.");
                Assert.IsFalse(WorldRect(title).Overlaps(WorldRect(next)), "Event title and sub-line must not overlap.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        private static bool IsInside(RectTransform child, RectTransform parent)
        {
            Rect c = WorldRect(child); Rect p = WorldRect(parent);
            return c.xMin >= p.xMin && c.xMax <= p.xMax && c.yMin >= p.yMin && c.yMax <= p.yMax;
        }

        private static Rect WorldRect(RectTransform rt)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
