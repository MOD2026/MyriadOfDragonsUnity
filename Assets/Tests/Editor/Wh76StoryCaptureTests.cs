using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-76.2 capture harness (asserts nothing): the Story dialogue and the two-choice prompt at 1920x1080 into artifacts/story_&lt;MOCK_TAG&gt;/.</summary>
    public class Wh76StoryCaptureTests
    {
        private string _dir;
        private StoryOverlayPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWh76s_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_presenter != null) UnityEngine.Object.DestroyImmediate(_presenter.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void Settle(GameObject canvas)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                Canvas.ForceUpdateCanvases();
                foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
        }

        private static void Shot(string name, Canvas canvas, string dir)
        {
            var camGo = new GameObject("Wh76Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            File.WriteAllText(Path.Combine(dir, "rects_" + name + ".txt"), MockProofCapture.DumpRects(canvas));
            LayoutAudit.Report a = LayoutAudit.Scan(canvas.transform);
            File.AppendAllText(Path.Combine(dir, "layout_audit.txt"), name + ": texts=" + a.TextCount + " overlaps=" + a.TextOverlaps + " outsidePlate=" + a.TextOutsidePlate + " buttonLabelsOutside=" + a.ButtonLabelsOutside + "\n");
            cam.targetTexture = null; rt.Release();
            UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(camGo);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [Test]
        public void Story_Captures_Dialogue_AndChoices()
        {
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "story_" + tag);
            Directory.CreateDirectory(dir);

            StorySequence seq = StoryDatabase.GetSequence("1-4_pre") ?? StoryDatabase.GetSequence("1-1_pre");
            Assert.IsNotNull(seq);
            _presenter = StoryOverlayPresenter.CreateForTests(seq, () => { });
            GameObject canvasGo = GameObject.Find("StoryCanvas");
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            Settle(canvasGo);
            Shot("dialogue", canvas, dir);

            for (int i = 0; i < 40 && !_presenter.ChoicePendingForTests && !_presenter.IsCompletedForTests; i++) _presenter.AdvanceForTests();
            if (_presenter.ChoicePendingForTests)
            {
                Settle(canvasGo);
                Shot("choices", canvas, dir);
            }
            Assert.Pass();
        }
    }
}
