using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-504: the detail-surface crop of the Empire shell survives any texture size (the MT-119 budget caps Empire textures at 1024x576). Relationships only. Written, NOT run.</summary>
    public class EmpireDetailSurfaceCropTests
    {
        [TestCase(1024, 576)]
        [TestCase(1920, 1080)]
        [TestCase(2048, 1152)]
        [TestCase(512, 288)]
        public void TheCrop_IsInsideTheTexture_ForAnySize_AndSpriteCreateAcceptsIt(int w, int h)
        {
            Rect r = EmpireBuildingDetailPresenter.SurfaceCropRect(w, h);
            Assert.GreaterOrEqual(r.xMin, 0f); Assert.GreaterOrEqual(r.yMin, 0f);
            Assert.LessOrEqual(r.xMax, w + 0.001f); Assert.LessOrEqual(r.yMax, h + 0.001f);
            Assert.Greater(r.width, 0f); Assert.Greater(r.height, 0f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Sprite s = null;
                Assert.DoesNotThrow(() => s = Sprite.Create(tex, r, new Vector2(0.5f, 0.5f), 100f));
                Assert.NotNull(s);
                Assert.GreaterOrEqual(s.rect.xMin, 0f); Assert.LessOrEqual(s.rect.xMax, tex.width + 0.001f); Assert.LessOrEqual(s.rect.yMax, tex.height + 0.001f);
                Object.DestroyImmediate(s);
            }
            finally { Object.DestroyImmediate(tex); }
        }

        [Test]
        public void TheCrop_KeepsTheSameFractionOfTheComposition_AtEverySize()
        {
            Rect a = EmpireBuildingDetailPresenter.SurfaceCropRect(1920, 1080), b = EmpireBuildingDetailPresenter.SurfaceCropRect(1024, 576);
            Assert.AreEqual(a.xMin / 1920f, b.xMin / 1024f, 0.01f);
            Assert.AreEqual(a.width / 1920f, b.width / 1024f, 0.01f);
            Assert.AreEqual(a.height / 1080f, b.height / 576f, 0.01f);
            Assert.AreEqual(a.yMin / 1080f, b.yMin / 576f, 0.01f);
        }
    }
}
