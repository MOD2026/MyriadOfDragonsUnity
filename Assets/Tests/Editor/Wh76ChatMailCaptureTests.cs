using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-76.3 capture harness (asserts nothing): the Chat screen and the Mail inbox at 1920x1080 into artifacts/chatmail_&lt;MOCK_TAG&gt;/.</summary>
    public class Wh76ChatMailCaptureTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWh76m_" + Guid.NewGuid().ToString("N"));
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

        private static void Shot(string name, Canvas canvas, string dir)
        {
            var camGo = new GameObject("Wh76Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            CanvasGroup rootCg = canvas.GetComponent<CanvasGroup>(); if (rootCg != null) rootCg.alpha = 1f;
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

        /// <summary>The capture shows the Mail inbox the way the Demo build does (a few obviously fake messages); a release build has no mail gateway in the editor, so only its unavailable state would draw.</summary>
        private sealed class FakeMailGateway : IMailGateway
        {
            private readonly List<MailDetailDto> _mail = new List<MailDetailDto>();
            public FakeMailGateway()
            {
                string[] subjects = { "Welcome, Thorne", "Guild notice: new officers", "Event reminder: Dragon Festival", "Patch notes 0.1.1", "A note from Aldric" };
                string[] kinds = { "System", "Guild", "Event", "System", "System" };
                for (int i = 0; i < subjects.Length; i++)
                    _mail.Add(new MailDetailDto { messageId = "demo-mail-" + (i + 1), kind = kinds[i], subject = subjects[i], body = "Commander, the realm has new things for you. Open the Guild and Events screens to see what changed this week.", createdUtcMs = 1760000000000L + i * 7200000L, expiresUtcMs = 1762600000000L, read = i >= 3 });
            }
            public Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : MailResult
            {
                object r;
                if (endpoint == MailEndpoints.FetchMailInbox)
                {
                    var rows = _mail.Select(m => new MailSummaryDto { messageId = m.messageId, kind = m.kind, subject = m.subject, createdUtcMs = m.createdUtcMs, expiresUtcMs = m.expiresUtcMs, read = m.read }).ToArray();
                    r = new FetchMailInboxResult { success = true, messages = rows, unreadCount = _mail.Count(m => !m.read) };
                }
                else if (endpoint == MailEndpoints.FetchMailDetail) { string id = request != null && request.TryGetValue("messageId", out object v) ? v as string : null; MailDetailDto m = _mail.Find(x => x.messageId == id); r = m == null ? new FetchMailDetailResult { errorCode = MailErrors.MailNotFound } : new FetchMailDetailResult { success = true, message = m }; }
                else r = new MarkMailReadResult { success = true };
                return Task.FromResult((T)r);
            }
        }

        [Test]
        public void ChatAndMail_Capture()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "chatmail_" + tag);
            Directory.CreateDirectory(dir);

            _host = new GameObject("Wh76Chat");
            var chat = _host.AddComponent<ChatSocialPresenter>();
            chat.Initialize(onBack: null);
            Settle(chat.CanvasObjectForTests);
            Shot("chat", chat.CanvasObjectForTests.GetComponent<Canvas>(), dir);
            UnityEngine.Object.DestroyImmediate(_host); _host = null;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();

            _host = new GameObject("Wh76Mail");
            var mail = _host.AddComponent<MailInboxPresenter>();
            var client = new MailClient(new FakeMailGateway());
            mail.Initialize(onBack: null, clientOrNull: client);
            client.RefreshInboxAsync().GetAwaiter().GetResult(); // the fake gateway completes inline, so this stays on the main thread
            Canvas.ForceUpdateCanvases();
            Settle(mail.CanvasObjectForTests);
            Shot("mail", mail.CanvasObjectForTests.GetComponent<Canvas>(), dir);
            Assert.Pass();
        }
    }
}
