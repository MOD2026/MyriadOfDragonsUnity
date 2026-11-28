using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-68: lists every visible sprite on the Shop (all three tabs) with the asset folder it comes from, so the remaining 2D pieces are known and removed.</summary>
    public class Wh68ShopInventoryTests
    {
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _saveDir;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDWh68_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t != null && t != root.parent; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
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

        [Test]
        public void Shop_CapturesEveryTab_IntoTheMockProofFolder()
        {
            var go = new GameObject("Wh68ShopCapture"); _spawned.Add(go);
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _saveDir);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(new PlayerProfile(), onBackToHome: null, telemetryOutbox: outbox);
            Canvas canvas = shop.CanvasObjectForTests.GetComponent<Canvas>();
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "mock_shop_" + tag);
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("Wh68Camera"); _spawned.Add(camGo);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            var audits = new StringBuilder();
            var names = new[] { ("ShopV2Visuals/TabPlateV2_1", "packs"), ("ShopV2Visuals/TabPlateV2_2", "supplies"), ("ShopV2Visuals/TabPlateV2_0", "featured") };      // MT-76: the V2 plates are the tabs
            foreach (var (tab, shot) in names)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.transform.Find(tab).GetComponent<Button>().onClick.Invoke();
                Settle(canvas.gameObject);
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
                foreach (CanvasGroup cg in canvas.GetComponentsInChildren<CanvasGroup>(true)) cg.alpha = 1f; // the entry fade is frame-timed; the proof shows the settled screen
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, shot + ".png"), tex.EncodeToPNG());
                File.WriteAllText(Path.Combine(dir, "rects_" + shot + ".txt"), MockProofCapture.DumpRects(canvas));
                LayoutAudit.Report audit = LayoutAudit.Scan(canvas.transform);
                audits.AppendLine(shot + ": texts=" + audit.TextCount + " overlaps=" + audit.TextOverlaps + " outsidePlate=" + audit.TextOutsidePlate + " buttonLabelsOutside=" + audit.ButtonLabelsOutside + " activeOldLayers=" + audit.ActiveOldLayers);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllText(Path.Combine(dir, "layout_audit.txt"), audits.ToString());
            Assert.IsTrue(File.Exists(Path.Combine(dir, "packs.png")));
        }

        [Test]
        public void Shop_EveryVisibleSprite_OnEveryTab_IsAShopV2Or3DKitPiece()
        {
            var go = new GameObject("Wh68Shop"); _spawned.Add(go);
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _saveDir);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(new PlayerProfile(), onBackToHome: null, telemetryOutbox: outbox);
            Transform canvas = shop.CanvasObjectForTests.transform;
            var sb = new StringBuilder();
            var offenders = new List<string>();
            string[] tabs = { "ShopV2Visuals/TabPlateV2_0", "ShopV2Visuals/TabPlateV2_1", "ShopV2Visuals/TabPlateV2_2" };
            foreach (string tab in tabs)
            {
                canvas.Find(tab).GetComponent<Button>().onClick.Invoke();
                sb.AppendLine("=== " + tab);
                foreach (Image img in canvas.GetComponentsInChildren<Image>(false))
                {
                    if (img.sprite == null || !img.enabled || img.color.a <= 0.01f || !img.gameObject.activeInHierarchy) continue;
                    string asset = "";
#if UNITY_EDITOR
                    asset = UnityEditor.AssetDatabase.GetAssetPath(img.sprite);
#endif
                    string line = PathOf(img.transform, canvas) + " | " + img.sprite.name + " | " + asset;
                    sb.AppendLine(line);
                    if (PathOf(img.transform, canvas).Contains("AmbientParticles")) continue;
                    if (asset.Contains("/UI/ShopV2/") || asset.Contains("3DV1/")) continue;
                    offenders.Add(tab + ": " + line);
                }
            }
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "wh68_shop_inventory.txt"), sb.ToString());
            CollectionAssert.IsEmpty(offenders, "Legacy (non-ShopV2, non-3D-kit) sprites are still drawn: " + string.Join(" || ", offenders));
        }
    }
}
