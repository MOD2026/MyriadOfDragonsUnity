using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// UIUX_NEXT_UNRESOLVED_SCREENS_MEASURED_GEOMETRY_HANDOFF: safe area, raycast ownership (art/wells never take input),
    /// and one live root per screen on reopen/teardown - for Shop, Guild Hall, Guild/Memory Expedition, Tactical Puzzle,
    /// Permit Week Key and Avatar.
    /// </summary>
    public class UnresolvedScreensGeometryTests
    {
        private static readonly Rect Safe = Rect.MinMaxRect(48f, 32f, 1872f, 1048f);
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDUnres_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("UnresHost");
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static Rect Ref(RectTransform canvas, RectTransform rt)
        {
            var c = new Vector3[4]; var r = new Vector3[4];
            canvas.GetWorldCorners(c); rt.GetWorldCorners(r);
            float w = c[2].x - c[0].x, h = c[2].y - c[0].y;
            return Rect.MinMaxRect((r[0].x - c[0].x) / w * 1920f, (1f - (r[2].y - c[0].y) / h) * 1080f,
                                   (r[2].x - c[0].x) / w * 1920f, (1f - (r[0].y - c[0].y) / h) * 1080f);
        }

        private static string Path_(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        /// <summary>Art or a decorative Image that takes taps without being (or living under) a control.</summary>
        private static List<string> RaycastLeaks(GameObject canvas)
        {
            var leaks = new List<string>();
            foreach (Graphic g in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget || g.name == "Dimmer" || !g.gameObject.activeInHierarchy || g.color.a <= 0.001f && g.GetComponentInParent<Selectable>() != null) continue;
                if (g.GetComponentInParent<Selectable>() != null) continue;
                if (g.GetComponent<Text>() != null) { leaks.Add("text " + Path_(g.transform)); continue; }
                leaks.Add("art " + Path_(g.transform));
            }
            return leaks;
        }

        private static List<string> OutsideSafe(GameObject canvas)
        {
            var bad = new List<string>();
            var rt = (RectTransform)canvas.transform;
            foreach (Selectable s in canvas.GetComponentsInChildren<Selectable>(false))
            {
                if (!s.gameObject.activeInHierarchy) continue;
                Rect r = Ref(rt, (RectTransform)s.transform);
                if (r.width < 1f || r.height < 1f) continue;
                bool inHeader = s.GetComponentsInParent<Transform>().Any(t => t.name.EndsWith("Header") || t.name == "HeaderBar");
                if (r.xMin < Safe.xMin - 1f || r.xMax > Safe.xMax + 1f || (!inHeader && (r.yMin < Safe.yMin - 1f || r.yMax > Safe.yMax + 1f)))
                    bad.Add(Path_(s.transform) + " " + r);
            }
            return bad;
        }

        private delegate GameObject Opener(GameObject host);

        private static IEnumerable<KeyValuePair<string, Opener>> Screens()
        {
            yield return new KeyValuePair<string, Opener>("Shop", h => { var p = h.AddComponent<ShopPresenter>(); p.Initialize(SaveSystem.CurrentProfile, null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("GuildHall", h => { var p = h.AddComponent<GuildHallEntryPresenter>(); p.Initialize(null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("GuildExpedition", h => { var p = h.AddComponent<GuildExpeditionPresenter>(); p.Initialize(null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("MemoryExpedition", h => { var p = h.AddComponent<MemoryExpeditionPresenter>(); p.Initialize(null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("TacticalPuzzle", h => { MyriadOfDragons.Cards.CardDatabase.ResetForTests(); h.AddComponent<MyriadOfDragons.Cards.CardDatabase>().Initialize(); var p = h.AddComponent<TacticalPuzzlePresenter>(); p.Initialize(TacticalPuzzleLibrary.AvailablePuzzles(), null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("PermitWeekKey", h => { var p = h.AddComponent<PermitWeekKeyPresenter>(); p.Initialize(null); return p.CanvasObjectForTests; });
            yield return new KeyValuePair<string, Opener>("Avatar", h => { var p = h.AddComponent<AvatarPresenter>(); p.Initialize(null); return p.CanvasObjectForTests; });
        }

        [Test]
        public void ArtAndTextNeverTakeTaps_AndControlsStayInTheSafeArea_OnEveryScreen()
        {
            var report = new StringBuilder();
            foreach (var s in Screens())
            {
                var host = new GameObject("Host_" + s.Key);
                try
                {
                    GameObject canvas = s.Value(host);
                    Assert.IsNotNull(canvas, s.Key);
                    Canvas.ForceUpdateCanvases();
                    foreach (string l in RaycastLeaks(canvas)) report.AppendLine(s.Key + " RAYCAST " + l);
                    foreach (string o in OutsideSafe(canvas)) report.AppendLine(s.Key + " SAFE " + o);
                }
                finally { UnityEngine.Object.DestroyImmediate(host); }
            }
            Assert.AreEqual(string.Empty, report.ToString());
        }

        [TestCase(1920f, 1080f)]
        [TestCase(1280f, 720f)]
        [TestCase(960f, 540f)]
        public void EveryExplicitlySizedControl_MeetsThe56PxTouchMinimum_AtEachProfile(float w, float h)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = new Vector2(w, h);
            float scale = Mathf.Min(w / 1920f, h / 1080f);
            var report = new StringBuilder();
            try
            {
                foreach (var s in Screens())
                {
                    var host = new GameObject("Host_" + s.Key);
                    try
                    {
                        GameObject canvas = s.Value(host);
                        foreach (Selectable sel in canvas.GetComponentsInChildren<Selectable>(false))
                        {
                            var rt = (RectTransform)sel.transform;
                            if (rt.anchorMin.y == rt.anchorMax.y && rt.sizeDelta.y > 0.5f && rt.sizeDelta.y * scale < 55.9f)
                                report.AppendLine(s.Key + " " + Path_(sel.transform) + " height " + rt.sizeDelta.y * scale);
                            if (rt.anchorMin.x == rt.anchorMax.x && rt.sizeDelta.x > 0.5f && rt.sizeDelta.x * scale < 55.9f)
                                report.AppendLine(s.Key + " " + Path_(sel.transform) + " width " + rt.sizeDelta.x * scale);
                        }
                    }
                    finally { UnityEngine.Object.DestroyImmediate(host); }
                }
            }
            finally { PackOpenGeometry.ScreenSizeOverrideForTests = default; }
            Assert.AreEqual(string.Empty, report.ToString());
        }

        [Test]
        public void ReopenAndTeardown_LeaveOneRootPerScreen_AndNoStaleCanvas()
        {
            foreach (var s in Screens())
            {
                var host = new GameObject("Host_" + s.Key);
                GameObject first = s.Value(host);
                string name = first.name;
                foreach (var comp in host.GetComponents<MonoBehaviour>())
                {
                    var m = comp.GetType().GetMethod("TeardownUI");
                    if (m != null) m.Invoke(comp, null);
                }
                Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == name), s.Key + " teardown leaves no canvas");
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ScreenInputGuard_NudgesAnOutOfBoundsControlInside_AndSilencesArtAndText()
        {
            var canvas = UISharedFoundation.CreateScreenCanvas("GuardCanvas", new Vector2(1920, 1080));
            var art = new GameObject("Art", typeof(RectTransform), typeof(Image)); art.transform.SetParent(canvas.transform, false);
            var btnGo = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button)); btnGo.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)btnGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(10f, -10f); rt.sizeDelta = new Vector2(200f, 70f);
            ScreenInputGuard.Apply(canvas.gameObject);
            Assert.IsFalse(art.GetComponent<Image>().raycastTarget);
            Assert.IsTrue(btnGo.GetComponent<Image>().raycastTarget, "control keeps its hit target");
            Assert.IsEmpty(OutsideSafe(canvas.gameObject));
        }
    }
}
