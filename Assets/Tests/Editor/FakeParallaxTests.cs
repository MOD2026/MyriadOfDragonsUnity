using System.Collections.Generic;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using MyriadOfDragons.WorldMap;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-431 (owner standing order NO FAKE PARALLAX): no screen slides, drifts, sways or scales a flat 2D layer to imitate depth or camera motion. One test per screen that used to: the background layer's position and scale do not change with time.</summary>
    public class FakeParallaxTests
    {
        readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear();
        }

        static void AssertSame(Vector2[] a, Vector2[] b, string what)
        {
            Assert.AreEqual(a.Length, b.Length, what);
            for (int i = 0; i < a.Length; i++) Assert.AreEqual(a[i], b[i], what + " layer " + i + " did not move");
        }

        [Test]
        public void Story_TheBackdropDoesNotZoomOrMoveOverTime()
        {
            StorySequence sequence = StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId);
            Assert.IsNotNull(sequence);
            var p = StoryOverlayPresenter.CreateForTests(sequence, () => { });
            _spawned.Add(p.gameObject);
            RectTransform bg = p.BackdropRectForTests; Assert.IsNotNull(bg);
            Vector2 pos = bg.anchoredPosition, size = bg.sizeDelta; Vector3 scale = bg.localScale;
            for (int i = 0; i < 40; i++) p.TickBackdropForTests(1f);
            Assert.AreEqual(pos, bg.anchoredPosition); Assert.AreEqual(size, bg.sizeDelta); Assert.AreEqual(scale, bg.localScale);
            Assert.AreEqual(Vector3.one, bg.localScale);
        }

        [Test]
        public void WorldMap_TheCloudShadowAndFogDoNotSlide()
        {
            var host = new GameObject("host", typeof(RectTransform)); _spawned.Add(host);
            WorldMapRealmView v = WorldMapRealmView.Build(host.transform, WorldMapServices.Gateway(), 50, 50); Assert.IsNotNull(v);
            v.ApplyMotion(0f); Vector2[] a = v.AtmospherePositionsForTests();
            foreach (float t in new[] { 3f, 17.5f, 120f }) { v.ApplyMotion(t); AssertSame(a, v.AtmospherePositionsForTests(), "world map at t=" + t); }
        }

        [Test]
        public void Empire_TheMistAndCloudsDoNotDrift()
        {
            var root = new GameObject("amb", typeof(RectTransform)); _spawned.Add(root);
            var layer = new EmpireAmbientLayer((RectTransform)root.transform, EmpireAmbientData.Parse(null), 7);
            layer.Tick(0.016f, false, 0f); Vector2[] a = layer.SkyLayerPositionsForTests();
            Assert.Greater(a.Length, 0);
            for (int i = 1; i <= 200; i++) layer.Tick(0.5f, false, i * 0.5f);
            AssertSame(a, layer.SkyLayerPositionsForTests(), "empire sky");
        }

        [Test]
        public void Cinematic_TheLayersStayAtTheirAuthoredPosition()
        {
            // the layer-offset code path itself (GameBootstrap.PinCinematicLayers, what RunCinematic calls every frame), without a running cinematic
            var layers = new List<UnityEngine.UI.Image>();
            for (int i = 0; i < 3; i++)
            {
                var g = new GameObject("layer" + i, typeof(RectTransform), typeof(UnityEngine.UI.Image)); _spawned.Add(g);
                g.GetComponent<RectTransform>().anchoredPosition = new Vector2(9f * i, 4f); layers.Add(g.GetComponent<UnityEngine.UI.Image>());
            }
            foreach (float t in new[] { 0f, 2f, 5f, 9f, 40f })
            {
                GameBootstrap.PinCinematicLayers(layers, t);
                foreach (var l in layers) Assert.AreEqual(Vector2.zero, l.rectTransform.anchoredPosition, "cinematic layer at t=" + t);
            }
        }
    }
}
