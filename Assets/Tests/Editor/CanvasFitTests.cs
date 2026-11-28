using System.IO;
using System.Text.RegularExpressions;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-77: every canvas scales with the window from 1920x1080 and the whole frame always fits (16:9, 16:10, 20:9, 4:3). Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class CanvasFitTests
    {
        private static readonly (string name, float w, float h)[] Screens =
        {
            ("16:9 small", 1280f, 720f), ("16:9 odd window", 1295f, 712f), ("16:9", 1920f, 1080f), ("16:10", 1920f, 1200f), ("20:9 phone", 2400f, 1080f), ("4:3", 1600f, 1200f), ("19.5:9 phone", 2340f, 1080f),
        };

        [Test]
        public void TheWholeReferenceFrame_FitsInsideTheCanvas_OnEveryAspect()
        {
            foreach (var s in Screens)
            {
                Vector2 canvas = CanvasFit.CanvasSize(s.w, s.h);
                Assert.GreaterOrEqual(canvas.x, CanvasFit.RefW - 0.01f, s.name + ": the frame's width fits");
                Assert.GreaterOrEqual(canvas.y, CanvasFit.RefH - 0.01f, s.name + ": the frame's height fits");
                Vector2 extra = CanvasFit.ExtraRoom(s.w, s.h);
                Assert.IsTrue(extra.x < 0.01f || extra.y < 0.01f, s.name + ": the extra room is on one axis only");
            }
        }

        [Test]
        public void Wider_ExtendsTheWidth_Narrower_ExtendsTheHeight()
        {
            Assert.Greater(CanvasFit.ExtraRoom(2400f, 1080f).x, 300f, "20:9 has extra width");
            Assert.AreEqual(0f, CanvasFit.ExtraRoom(2400f, 1080f).y, 0.01f);
            Assert.Greater(CanvasFit.ExtraRoom(1920f, 1200f).y, 100f, "16:10 has extra height");
            Assert.Greater(CanvasFit.ExtraRoom(1600f, 1200f).y, 200f, "4:3 has extra height");
            Assert.AreEqual(0f, CanvasFit.ExtraRoom(1280f, 720f).x, 0.01f);
            Assert.AreEqual(0f, CanvasFit.ExtraRoom(1280f, 720f).y, 0.01f);
        }

        [Test]
        public void TheMatch_IsHeightOnWiderScreens_WidthOnNarrowerOnes()
        {
            Assert.AreEqual(1f, CanvasFit.Match(2400f, 1080f));
            Assert.AreEqual(0f, CanvasFit.Match(1920f, 1200f));
            Assert.AreEqual(0f, CanvasFit.Match(1600f, 1200f));
            Assert.AreEqual(0.5f, CanvasFit.Match(1920f, 1080f));
            Assert.AreEqual(1f, CanvasFit.Match(1295f, 712f), "1295x712 is a hair wider than 16:9");
        }

        [Test]
        public void TheScale_NeverCropsAButtonAtTheFrameEdge()
        {
            foreach (var s in Screens)
            {
                float scale = CanvasFit.FitScale(s.w, s.h);
                Assert.LessOrEqual(CanvasFit.RefW * scale, s.w + 0.01f, s.name);
                Assert.LessOrEqual(CanvasFit.RefH * scale, s.h + 0.01f, s.name);
            }
        }

        [Test]
        public void SafeInsets_AreInReferencePixels_AndZeroWithoutACutOut()
        {
            Vector4 none = CanvasFit.SafeInsets(new Rect(0f, 0f, 2400f, 1080f), 2400f, 1080f);
            Assert.AreEqual(Vector4.zero, none);
            Vector4 notch = CanvasFit.SafeInsets(new Rect(132f, 0f, 2400f - 132f - 66f, 1080f - 0f), 2400f, 1080f);
            Assert.AreEqual(132f, notch.x, 0.01f, "left inset");
            Assert.AreEqual(66f, notch.z, 0.01f, "right inset");
        }

        [Test]
        public void CreateScreenCanvas_ScalesWithTheScreenFromTheReference()
        {
            Canvas c = UISharedFoundation.CreateScreenCanvas("MT77Probe", new Vector2(1920f, 1080f));
            try
            {
                CanvasScaler s = c.GetComponent<CanvasScaler>();
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, s.uiScaleMode);
                Assert.AreEqual(new Vector2(1920f, 1080f), s.referenceResolution);
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, s.screenMatchMode);
                Assert.IsTrue(CanvasFit.IsManaged(s));
            }
            finally { Object.DestroyImmediate(c.gameObject); }
        }

        [Test]
        public void AnOptedOutCanvas_IsLeftAlone_ByApplyAll()
        {
            var go = new GameObject("MT77OptOut", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            try
            {
                go.AddComponent<CanvasFitOptOut>();
                CanvasScaler s = go.GetComponent<CanvasScaler>();
                s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920f, 1080f); s.matchWidthOrHeight = 0.37f;
                Assert.IsFalse(CanvasFit.IsManaged(s));
                CanvasFit.ApplyAll(2400f, 1080f);
                Assert.AreEqual(0.37f, s.matchWidthOrHeight, 0.0001f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ApplyAll_CorrectsAManagedCanvas_WhenTheWindowChanges()
        {
            Canvas c = UISharedFoundation.CreateScreenCanvas("MT77Resize", new Vector2(1920f, 1080f));
            try
            {
                CanvasScaler s = c.GetComponent<CanvasScaler>();
                s.matchWidthOrHeight = 0.5f;
                CanvasFit.ApplyAll(2400f, 1080f);
                Assert.AreEqual(1f, s.matchWidthOrHeight, 0.0001f);
                CanvasFit.ApplyAll(1600f, 1200f);
                Assert.AreEqual(0f, s.matchWidthOrHeight, 0.0001f);
            }
            finally { Object.DestroyImmediate(c.gameObject); }
        }

        /// <summary>Every place in the game that builds a CanvasScaler sets ScaleWithScreenSize from a 1920x1080-class reference. A scaler left at Constant Pixel Size is the 1:1, cropped-at-small-windows defect.</summary>
        [Test]
        public void EveryCanvasScalerInTheSource_ScalesWithTheScreen()
        {
            var site = new Regex(@"AddComponent<CanvasScaler>\(\)|typeof\(CanvasScaler\)");
            var offenders = new System.Collections.Generic.List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!site.IsMatch(lines[i])) continue;
                    string window = string.Join("\n", lines, i, Mathf.Min(24, lines.Length - i));
                    bool ok = window.Contains("ScaleWithScreenSize") || window.Contains("CanvasFit.Configure");
                    if (!ok) offenders.Add(Path.GetFileName(file) + ":" + (i + 1));
                }
            }
            CollectionAssert.IsEmpty(offenders, "scalers not set to ScaleWithScreenSize within 24 lines: " + string.Join(", ", offenders));
        }
    }
}
