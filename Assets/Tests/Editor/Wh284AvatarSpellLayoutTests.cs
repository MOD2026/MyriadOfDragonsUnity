using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class Wh284AvatarSpellLayoutTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();
        [TearDown] public void TearDown() { foreach (GameObject go in _created) if (go != null) Object.DestroyImmediate(go); }

        [Test]
        public void AvatarBuildHasContainedTabsAndNonOverlappingControls()
        {
            var host = new GameObject("Wh284AvatarHost"); _created.Add(host);
            var presenter = host.AddComponent<AvatarPresenter>();
            presenter.Initialize(() => { });
            Canvas.ForceUpdateCanvases();
            Assert.IsNotNull(presenter.CanvasObjectForTests);
            Transform root = presenter.CanvasObjectForTests.transform;
            var tabs = root.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("AvatarTab_")).ToArray();
            Assert.GreaterOrEqual(tabs.Length, 4);
            for (int i = 0; i < tabs.Length; i++) for (int j = i + 1; j < tabs.Length; j++)
            {
                Rect a = UIReleaseGateTestUtility.GetScreenRect((RectTransform)tabs[i].transform), b = UIReleaseGateTestUtility.GetScreenRect((RectTransform)tabs[j].transform);
                float area = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
                Assert.Less(area, 1f, tabs[i].name + " overlaps " + tabs[j].name);
            }
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                RectTransform parent = text.transform.parent as RectTransform;
                if (parent == null || !parent.name.StartsWith("AvatarTab_")) continue;
                Rect c = UIReleaseGateTestUtility.GetScreenRect(text.rectTransform), p = UIReleaseGateTestUtility.GetScreenRect(parent);
                Assert.IsTrue(c.xMin >= p.xMin - 1f && c.xMax <= p.xMax + 1f && c.yMin >= p.yMin - 1f && c.yMax <= p.yMax + 1f, text.name);
            }
        }
    }
}
