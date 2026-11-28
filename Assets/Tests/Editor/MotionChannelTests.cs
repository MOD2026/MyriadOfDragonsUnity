using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-63: the rigs need the canvases above their Image to deliver uv1 / uv2 to the shader; without that the shader reads zeros and nothing moves. Compile-checked only; NOT RUN.</summary>
    public class MotionChannelTests
    {
        private GameObject _root;

        [TearDown] public void TearDown() { if (_root != null) Object.DestroyImmediate(_root); }

        private Image MakeImage(bool nestedCanvas)
        {
            _root = new GameObject("MotionRoot", typeof(RectTransform), typeof(Canvas));
            Transform parent = _root.transform;
            if (nestedCanvas)
            {
                var nested = new GameObject("Nested", typeof(RectTransform), typeof(Canvas));
                nested.transform.SetParent(_root.transform, false);
                parent = nested.transform;
            }
            var go = new GameObject("Figure", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = new Vector2(100f, 200f);
            return go.GetComponent<Image>();
        }

        [Test]
        public void AttachingARig_TurnsTheChannelsOnForEveryCanvasAboveTheImage()
        {
            Image image = MakeImage(true);
            Assert.IsFalse(MotionShaderMaterials.HasChannels(image));
            FigureMotionRig.Attach(image, "elfangel");
            Assert.IsTrue(MotionShaderMaterials.HasChannels(image), "the nested canvas and the root both deliver uv1 and uv2");
            foreach (Canvas c in image.GetComponentsInParent<Canvas>(true))
                Assert.AreEqual(MotionShaderMaterials.RequiredChannels, c.additionalShaderChannels & MotionShaderMaterials.RequiredChannels, c.name);
        }

        [Test]
        public void ARigAddedBeforeTheImageIsUnderACanvas_GetsTheChannelsWhenItIsParented()
        {
            var loose = new GameObject("Loose", typeof(RectTransform), typeof(Image));
            _root = new GameObject("MotionRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                Image image = loose.GetComponent<Image>();
                FigureMotionRig.Attach(image, "x");
                Assert.IsFalse(MotionShaderMaterials.HasChannels(image), "no canvas yet");
                loose.transform.SetParent(_root.transform, false);
                // the message OnTransformParentChanged runs in the editor too; ModifyMesh also re-checks on the next rebuild
                if (MotionShaderMaterials.Figure != null) { var vh = new VertexHelper(); vh.AddVert(Vector3.zero, Color.white, Vector2.zero); vh.AddVert(Vector3.up, Color.white, Vector2.up); vh.AddVert(Vector3.one, Color.white, Vector2.one); vh.AddTriangle(0, 1, 2); loose.GetComponent<FigureMotionRig>().ModifyMesh(vh); }
                Assert.IsTrue(MotionShaderMaterials.HasChannels(image));
            }
            finally { Object.DestroyImmediate(loose); }
        }

        [Test]
        public void TheDescription_NamesTheShaderTheSupportAndTheChannels()
        {
            Image image = MakeImage(false);
            FigureMotionRig.Attach(image, "elfangel");
            string d = MotionShaderMaterials.Describe(_root);
            StringAssert.Contains("figure ", d);
            StringAssert.Contains("shader=", d);
            StringAssert.Contains("supported=", d);
            StringAssert.Contains("channels=True", d);
            if (MotionShaderMaterials.Figure != null) StringAssert.Contains("MyriadOfDragons/UI/FigureMotion", d, "the figure material is applied to the Image");
        }

        [Test]
        public void TheShadersRead_TheCaptureClock()
        {
            foreach (string n in new[] { "FigureMotion", "WorldWater" })      // the building shader is driven from the CPU clock (MT-64)
            {
                string s = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Resources", "Shaders", n + ".shader"));
                StringAssert.Contains("_MOD_TestTimeEnabled", s, n);
                StringAssert.Contains("_MOD_TestTime", s, n);
            }
        }
    
        [Test]
        public void TheEffectiveAlpha_IsTheProductOfTheGroupsAboveIt()
        {
            _root = new GameObject("AlphaRoot", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            _root.GetComponent<CanvasGroup>().alpha = 0.5f;
            var mid = new GameObject("Mid", typeof(RectTransform), typeof(CanvasGroup)); mid.transform.SetParent(_root.transform, false); mid.GetComponent<CanvasGroup>().alpha = 0.5f;
            var img = new GameObject("Img", typeof(RectTransform), typeof(Image)); img.transform.SetParent(mid.transform, false);
            Assert.AreEqual(0.25f, MotionShaderMaterials.EffectiveAlpha(img.GetComponent<Image>()), 1e-5f);
            _root.GetComponent<CanvasGroup>().alpha = 0f;
            Assert.AreEqual(0f, MotionShaderMaterials.EffectiveAlpha(img.GetComponent<Image>()), "a screen still at the start of its fade-in is invisible");
        }

        [Test]
        public void TheScreenRect_IsInThe1920By1080Frame_OriginTopLeft()
        {
            _root = new GameObject("FrameRoot", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1920f, 1080f);
            var img = new GameObject("Img", typeof(RectTransform), typeof(Image));
            img.transform.SetParent(_root.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(100f, -200f); rt.sizeDelta = new Vector2(300f, 400f);
            Rect r = MotionShaderMaterials.ScreenRect1080(img.GetComponent<Image>());
            Assert.AreEqual(100f, r.xMin, 0.5f);
            Assert.AreEqual(200f, r.yMin, 0.5f);
            Assert.AreEqual(300f, r.width, 0.5f);
            Assert.AreEqual(400f, r.height, 0.5f);
        }
    }
}
