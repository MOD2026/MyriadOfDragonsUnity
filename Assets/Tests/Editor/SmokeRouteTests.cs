using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-68: the pure rules of the player smoke route. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class SmokeRouteTests
    {
        private GameObject _root;

        [TearDown] public void TearDown() { if (_root != null) Object.DestroyImmediate(_root); }

        private static Button MakeButton(string name, Transform parent, float w = 200f, float h = 80f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(w, h);
            return go.GetComponent<Button>();
        }

        [Test]
        public void TheRoute_IsStartedByTheArgumentOrTheEnvironment_AndNotOtherwise()
        {
            Assert.IsTrue(SmokeRoute.Requested(new[] { "game.exe", "-smoke" }, null));
            Assert.IsTrue(SmokeRoute.Requested(new[] { "game.exe", "-SMOKE" }, null));
            Assert.IsTrue(SmokeRoute.Requested(new string[0], "1"));
            Assert.IsFalse(SmokeRoute.Requested(new[] { "game.exe", "-batchmode" }, null));
            Assert.IsFalse(SmokeRoute.Requested(null, "0"));
        }

        [Test]
        public void AButtonUnderThePointer_IsNotCovered_ButACoveringImageIsNamed()
        {
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            Button b = MakeButton("Btn_Tab", _root.transform);
            Assert.IsNull(SmokeRoute.CoveredBy(b, b.gameObject), "the button itself");
            var child = new GameObject("Label", typeof(RectTransform), typeof(Image));
            child.transform.SetParent(b.transform, false);
            Assert.IsNull(SmokeRoute.CoveredBy(b, child), "its own child takes the raycast and the click goes to the button");
            var blocker = new GameObject("FullScreenBlocker", typeof(RectTransform), typeof(Image));
            blocker.transform.SetParent(_root.transform, false);
            string why = SmokeRoute.CoveredBy(b, blocker);
            StringAssert.Contains("covered by", why);
            StringAssert.Contains("FullScreenBlocker", why, "the covering object is named");
        }

        [Test]
        public void AnotherButtonOnTop_IsNamedWithWhereTheClickGoes()
        {
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            Button below = MakeButton("Below", _root.transform), above = MakeButton("Above", _root.transform);
            string why = SmokeRoute.CoveredBy(below, above.gameObject);
            StringAssert.Contains("Above", why);
            StringAssert.Contains("its click goes to", why);
        }

        [Test]
        public void NothingUnderThePointer_IsAFailure()
        {
            _root = new GameObject("Root", typeof(RectTransform), typeof(Canvas));
            StringAssert.Contains("nothing is under the pointer", SmokeRoute.CoveredBy(MakeButton("B", _root.transform), null));
        }

        [Test]
        public void VisibleGraphics_CountsOnlyWhatAPlayerCanSee()
        {
            _root = new GameObject("Screen", typeof(RectTransform), typeof(Canvas));
            for (int i = 0; i < 6; i++)
            {
                var g = new GameObject("Img" + i, typeof(RectTransform), typeof(Image));
                g.transform.SetParent(_root.transform, false);
                ((RectTransform)g.transform).sizeDelta = new Vector2(100f, 100f);
            }
            Assert.AreEqual(6, SmokeRoute.VisibleGraphics(_root));
            var clear = new GameObject("Clear", typeof(RectTransform), typeof(Image));
            clear.transform.SetParent(_root.transform, false);
            ((RectTransform)clear.transform).sizeDelta = new Vector2(100f, 100f);
            clear.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            var tiny = new GameObject("Tiny", typeof(RectTransform), typeof(Image));
            tiny.transform.SetParent(_root.transform, false);
            ((RectTransform)tiny.transform).sizeDelta = new Vector2(1f, 1f);
            var off = new GameObject("Off", typeof(RectTransform), typeof(Image));
            off.transform.SetParent(_root.transform, false);
            ((RectTransform)off.transform).sizeDelta = new Vector2(100f, 100f);
            off.SetActive(false);
            Assert.AreEqual(6, SmokeRoute.VisibleGraphics(_root), "a transparent, a tiny and an inactive graphic do not count");
            Assert.AreEqual(0, SmokeRoute.VisibleGraphics(null));
        }

        [Test]
        public void TheReportLines_StartWithPassOrFail_AndCarryTheReason()
        {
            Assert.AreEqual("PASS Shop tab 1 | ok", SmokeRoute.Line("Shop tab 1", true, "ok"));
            Assert.AreEqual("FAIL Settings | covered by Canvas/Blocker", SmokeRoute.Line("Settings", false, "covered by Canvas/Blocker"));
            Assert.AreEqual("PASS Mail", SmokeRoute.Line("Mail", true, null));
        }

        [Test]
        public void ThePath_IsTheHierarchyFromTheRoot()
        {
            _root = new GameObject("A", typeof(RectTransform));
            var b = new GameObject("B", typeof(RectTransform));
            b.transform.SetParent(_root.transform, false);
            var c = new GameObject("C", typeof(RectTransform));
            c.transform.SetParent(b.transform, false);
            Assert.AreEqual("A/B/C", SmokeRoute.PathOf(c.transform));
        }
    }
}
