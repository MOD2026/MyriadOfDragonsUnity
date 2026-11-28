using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class BackdropTreatmentTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private Canvas _canvas;
        private bool _savedEnabled;

        [SetUp]
        public void SetUp()
        {
            _savedEnabled = BackdropTreatment.Enabled;
            BackdropTreatment.Enabled = true;
            var go = new GameObject("BackdropTestCanvas", typeof(RectTransform), typeof(Canvas));
            _owned.Add(go);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace; // sizeDelta is settable in EditMode
            ((RectTransform)go.transform).sizeDelta = new Vector2(1920f, 1080f);
        }

        [TearDown]
        public void TearDown()
        {
            BackdropTreatment.Enabled = _savedEnabled;
            foreach (Image im in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                BackdropTreatment.Revert(im);
            foreach (Object o in _owned) if (o != null) Object.DestroyImmediate(o);
            _owned.Clear();
        }

        private Sprite MakeSprite(int w, int h, string name = "TestArt")
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32((byte)(60 + 190 * x / w), (byte)(40 + 180 * y / h), 30, 255); // bright + saturated
            tex.SetPixels32(px);
            tex.Apply(false, false);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s.name = name;
            _owned.Add(tex); _owned.Add(s);
            return s;
        }

        private Image MakeImage(string name, Transform parent, Sprite sprite, bool stretch = true, Vector2? size = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (stretch) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
            else { rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = size ?? new Vector2(300, 200); }
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        private static float EffectiveLuminance(Image i) =>
            BackdropTreatment.MeanLuminance(i.sprite) * (0.2126f * i.color.r + 0.7152f * i.color.g + 0.0722f * i.color.b);

        [Test]
        public void Treated_Backdrop_IsDarker_AndLessSaturated()
        {
            Sprite src = MakeSprite(960, 540);
            float lum0 = BackdropTreatment.MeanLuminance(src), sat0 = BackdropTreatment.MeanSaturation(src);
            Image bd = MakeImage("Backdrop", _canvas.transform, src);

            Assert.IsTrue(BackdropTreatment.Apply(bd));

            Assert.Less(EffectiveLuminance(bd), lum0, "mean luminance must drop");
            Assert.Less(EffectiveLuminance(bd), lum0 * 0.7f, "must be clearly dimmer, not marginally");
            Assert.Less(BackdropTreatment.MeanSaturation(bd.sprite), sat0, "saturation must drop");
            Assert.AreEqual(BackdropTreatment.DownWidth, (int)bd.sprite.rect.width, "treated copy is the small downsample");
            Assert.NotNull(bd.GetComponentInChildren<BackdropVignetteMarker>(), "vignette overlay present");
        }

        [Test]
        public void Apply_IsIdempotent()
        {
            Image bd = MakeImage("Background", _canvas.transform, MakeSprite(640, 360));
            BackdropTreatment.Apply(bd);
            Sprite s1 = bd.sprite; Color c1 = bd.color; int cache1 = BackdropTreatment.CachedSpriteCount;

            Assert.IsFalse(BackdropTreatment.Apply(bd), "second apply is a no-op");
            BackdropTreatment.Apply(bd);

            Assert.AreSame(s1, bd.sprite);
            Assert.AreEqual(c1, bd.color, "not darkened twice");
            Assert.AreEqual(cache1, BackdropTreatment.CachedSpriteCount);
            Assert.AreEqual(1, bd.GetComponentsInChildren<BackdropVignetteMarker>().Length, "one vignette only");
        }

        [Test]
        public void ScanCanvas_TreatsOnce_ThenNothingMore()
        {
            MakeImage("Backdrop", _canvas.transform, MakeSprite(640, 360));
            Assert.AreEqual(1, BackdropTreatment.ScanCanvas(_canvas));
            Assert.AreEqual(0, BackdropTreatment.ScanCanvas(_canvas));
        }

        [TestCase("ArenaBackdrop")]
        [TestCase("StoryBackdrop")]
        [TestCase("SplashBackground")]
        public void ExemptNames_AreUntouched(string name)
        {
            Sprite src = MakeSprite(640, 360);
            Image bd = MakeImage(name, _canvas.transform, src);
            Assert.IsFalse(BackdropTreatment.Apply(bd));
            Assert.AreSame(src, bd.sprite);
            Assert.AreEqual(Color.white, bd.color);
            Assert.IsNull(bd.GetComponent<BackdropTreated>());
        }

        [Test]
        public void ExemptAncestor_AndOptOutComponent_AreUntouched()
        {
            var story = new GameObject("StoryScene", typeof(RectTransform));
            story.transform.SetParent(_canvas.transform, false);
            var srt = (RectTransform)story.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            Image underStory = MakeImage("Background", story.transform, MakeSprite(640, 360));

            Image optOut = MakeImage("Backdrop", _canvas.transform, MakeSprite(640, 360, "Other"));
            optOut.gameObject.AddComponent<NoBackdropTreatment>();

            Assert.IsFalse(BackdropTreatment.Apply(underStory));
            Assert.IsFalse(BackdropTreatment.Apply(optOut));
            Assert.AreEqual(Color.white, underStory.color);
            Assert.AreEqual(Color.white, optOut.color);
        }

        [Test]
        public void SmallImage_NamedBackground_IsNotABackdrop()
        {
            Image small = MakeImage("Background", _canvas.transform, MakeSprite(64, 36), stretch: false, size: new Vector2(300, 200));
            Assert.IsFalse(BackdropTreatment.Apply(small));
            Assert.AreEqual(Color.white, small.color);
        }

        [Test]
        public void ScreenSizedSprite_FirstSibling_IsDetected_WithoutNameHint()
        {
            Image art = MakeImage("Art", _canvas.transform, MakeSprite(1672, 941, "Screen"));
            Assert.IsTrue(BackdropTreatment.Apply(art));
            Image second = MakeImage("Art2", _canvas.transform, MakeSprite(1672, 941, "Screen2"));
            Assert.IsFalse(BackdropTreatment.Apply(second), "only the first sibling counts for the size rule");
        }

        [Test]
        public void Disabled_TreatsNothing_AndRevertRestoresOriginal()
        {
            Sprite src = MakeSprite(640, 360);
            Image bd = MakeImage("Backdrop", _canvas.transform, src);
            BackdropTreatment.Enabled = false;
            Assert.IsFalse(BackdropTreatment.Apply(bd));
            Assert.AreEqual(0, BackdropTreatment.ScanCanvas(_canvas));

            BackdropTreatment.Enabled = true;
            int before = BackdropTreatment.CachedSpriteCount;
            BackdropTreatment.Apply(bd);
            Assert.AreEqual(before + 1, BackdropTreatment.CachedSpriteCount);

            BackdropTreatment.Revert(bd);
            Assert.AreSame(src, bd.sprite);
            Assert.AreEqual(Color.white, bd.color);
            Assert.AreEqual(before, BackdropTreatment.CachedSpriteCount, "cache released on revert");
            Assert.AreEqual(0, bd.GetComponentsInChildren<BackdropVignetteMarker>().Length);
        }

        [Test]
        public void Vignette_IsDarkerAtEdgesThanCentre()
        {
            Texture2D t = (Texture2D)BackdropTreatment.VignetteSprite().texture;
            Color32 centre = t.GetPixel(t.width / 2, t.height / 2);
            Color32 edge = t.GetPixel(0, t.height / 2);
            Assert.Greater(edge.a, centre.a);
            Assert.AreEqual(0, centre.a);
            Assert.AreEqual(BackdropTreatment.VignetteEdgeAlpha, edge.a / 255f, 0.02f);
        }

        [Test]
        public void ExternalColorChange_IsReSourced_NotCompounded()
        {
            Image bd = MakeImage("Backdrop", _canvas.transform, MakeSprite(640, 360));
            BackdropTreatment.Apply(bd);
            bd.color = new Color(1f, 1f, 1f, 0.5f); // a presenter fades it
            BackdropTreatment.Apply(bd);
            Assert.AreEqual(BackdropTreatment.Brightness, bd.color.r, 1e-4f);
            Assert.AreEqual(0.5f, bd.color.a, 1e-4f);
        }
    }
}
