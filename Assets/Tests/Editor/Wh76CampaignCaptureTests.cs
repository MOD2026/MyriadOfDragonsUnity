using System;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-76.1 capture harness (asserts nothing): renders the Campaign level 1 map and the level 2 map with its floating stage card at 1920x1080 into artifacts/campaign_&lt;MOCK_TAG&gt;/.</summary>
    public class Wh76CampaignCaptureTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWh76c_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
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

        private void Shot(string name, Canvas canvas, string dir)
        {
            var camGo = new GameObject("Wh76Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            CanvasGroup rootCg = canvas.GetComponent<CanvasGroup>(); if (rootCg != null) rootCg.alpha = 1f; // the entry fade only (other groups hide layers on purpose)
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
        public void Campaign_Captures_Level1_Level2_AndTheStageCard()
        {
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "campaign_" + tag);
            Directory.CreateDirectory(dir);

            var profile = new PlayerProfile { stamina = 80, maxStamina = 100 };
            CollectionSchemaMigration.Apply(profile);
            profile.unlockedStageIds = CampaignMapPresenter.GetAllStagesForTests().Where(s => s.stageId.StartsWith("1-")).Select(s => s.stageId).ToList();
            SaveSystem.Save(profile);
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("Wh76Campaign");
            var p = _host.AddComponent<CampaignMapPresenter>();
            p.Initialize(null, _ => CampaignLaunchOutcome.Launched);
            p.OpenChapterViewForTests(1);
            GameObject canvasGo = GameObject.Find("CampaignMapCanvas");
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            Settle(canvasGo);
            Shot("level1", canvas, dir);

            Button node = canvasGo.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "BigStage_1");
            if (node != null)
            {
                node.onClick.Invoke();
                Settle(canvasGo);
                Shot("level2_stage1", canvas, dir);
                Button second = canvasGo.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name.StartsWith("Spot_") && b.name != "Spot_1-1");
                if (second != null) { second.onClick.Invoke(); Settle(canvasGo); Shot("level2_stage2", canvas, dir); }
            }
            Assert.Pass();
        }
    }
}
