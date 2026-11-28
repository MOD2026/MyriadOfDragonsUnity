using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-78: a full-screen backdrop keeps its aspect and covers the window at 20:9 and 4:3. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class BackdropCoverFitTests
    {
        private GameObject _root;
        private Texture2D _tex;
        private Sprite _sprite;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_sprite != null) Object.DestroyImmediate(_sprite);
            if (_tex != null) Object.DestroyImmediate(_tex);
        }

        private Image Backdrop(Vector2 canvasSize, string name = "Backdrop")
        {
            _root = new GameObject("MT78Canvas", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;      // a world-space canvas takes the size set here
            var crt = (RectTransform)_root.transform;
            crt.sizeDelta = canvasSize;
            _tex = new Texture2D(192, 108);
            _sprite = Sprite.Create(_tex, new Rect(0, 0, 192, 108), new Vector2(0.5f, 0.5f), 100f);      // a 1920x1080-class (16:9) picture
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root.transform, false);
            Image img = go.GetComponent<Image>();
            img.sprite = _sprite;
            UISharedFoundation.StretchFull(img.rectTransform);
            return img;
        }

        [Test]
        public void CoverSize_KeepsTheAspect_AndCoversTheParent()
        {
            foreach (var screen in new[] { new Vector2(2400f, 1080f), new Vector2(1600f, 1200f), new Vector2(1920f, 1200f), new Vector2(1920f, 1080f), new Vector2(1280f, 720f) })
            {
                Vector2 parent = CanvasFit.CanvasSize(screen.x, screen.y);
                Vector2 c = BackdropCoverFit.CoverSize(parent.x, parent.y, 16f / 9f);
                Assert.AreEqual(16f / 9f, c.x / c.y, 0.0005f, screen + ": the displayed aspect is the sprite's");
                Assert.GreaterOrEqual(c.x, parent.x - 0.01f, screen + ": covers the width");
                Assert.GreaterOrEqual(c.y, parent.y - 0.01f, screen + ": covers the height");
            }
        }

        [Test]
        public void At2400x1080_TheBackdropIsNotStretched_ItOverflowsTheHeightEquallyNowhere()
        {
            Vector2 canvas = CanvasFit.CanvasSize(2400f, 1080f);
            Image img = Backdrop(canvas);
            BackdropCoverFit.Apply(img);
            Vector2 s = img.rectTransform.sizeDelta;
            Assert.AreEqual(_sprite.rect.width / _sprite.rect.height, s.x / s.y, 0.0005f);
            Assert.AreEqual(canvas.x, s.x, 0.01f, "the width fills the wider canvas");
            Assert.Greater(s.y, canvas.y, "the overflow is vertical and cropped by the screen edge");
        }

        [Test]
        public void At1600x1200_TheBackdropIsNotStretched_AndOverflowsTheWidth()
        {
            Vector2 canvas = CanvasFit.CanvasSize(1600f, 1200f);
            Image img = Backdrop(canvas);
            BackdropCoverFit.Apply(img);
            Vector2 s = img.rectTransform.sizeDelta;
            Assert.AreEqual(_sprite.rect.width / _sprite.rect.height, s.x / s.y, 0.0005f);
            Assert.AreEqual(canvas.y, s.y, 0.01f, "the height fills the taller canvas");
            Assert.Greater(s.x, canvas.x, "the overflow is horizontal");
            Assert.AreEqual(Vector2.zero, img.rectTransform.anchoredPosition, "centred");
        }

        [Test]
        public void AtExactly16x9_ItIsThePlainFullScreen()
        {
            Image img = Backdrop(new Vector2(1920f, 1080f));
            BackdropCoverFit.Apply(img);
            Assert.AreEqual(1920f, img.rectTransform.sizeDelta.x, 0.01f);
            Assert.AreEqual(1080f, img.rectTransform.sizeDelta.y, 0.01f);
        }

        [Test]
        public void TheSweep_RecognisesABackdrop_ByNameAndFill_NotAControl()
        {
            Image img = Backdrop(new Vector2(1920f, 1080f));
            Assert.IsTrue(BackdropCoverFit.LooksLikeBackdrop(img), "a full-canvas image named Backdrop");
            img.name = "Btn_Continue";
            Assert.IsFalse(BackdropCoverFit.LooksLikeBackdrop(img), "a button plate is not a backdrop");
            img.name = "Background";
            img.gameObject.AddComponent<BackdropCoverFitOptOut>();
            Assert.IsFalse(BackdropCoverFit.LooksLikeBackdrop(img), "an opted-out plate stays stretched");
        }

        [Test]
        public void ApplyingTwice_KeepsOneComponent()
        {
            Image img = Backdrop(new Vector2(2400f, 1080f));
            BackdropCoverFit a = BackdropCoverFit.Apply(img), b = BackdropCoverFit.Apply(img);
            Assert.AreSame(a, b);
            Assert.AreEqual(1, img.GetComponents<BackdropCoverFit>().Length);
        }
    }
}
