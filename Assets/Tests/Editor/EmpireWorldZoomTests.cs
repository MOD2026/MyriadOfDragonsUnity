using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-23 (D51): Empire zoom (DETAIL / OVERVIEW) and the activity markers on the terrain layer. Relationships only.</summary>
    public class EmpireWorldZoomTests
    {
        private static readonly Vector2 Content = new Vector2(5760f, 3240f);
        private static readonly Vector2 View = new Vector2(1856f, 872f);

        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = true;     // CR-129: this class reads the classic EmpireConstructionRoot rows, which the living scene does not build
            _dir = Path.Combine(Path.GetTempPath(), "MoDEmpireZoom_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.UI.EmpirePresenter.ForceClassicMapForTests = false;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private EmpirePresenter Open()
        {
            _host = new GameObject("EmpireZoomHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            empire.Initialize(onBackToHome: null);
            return empire;
        }

        [Test]
        public void OverviewFitsTheWholeTerrain_DetailIsOneToOne()
        {
            Assert.AreEqual(1f, EmpireWorldZoom.ScaleFor(EmpireZoomStop.Detail, Content, View), 1e-5f);
            float fit = EmpireWorldZoom.ScaleFor(EmpireZoomStop.Overview, Content, View);
            Assert.Less(fit, 1f);
            Assert.LessOrEqual(Content.x * fit, View.x + 0.01f, "the whole terrain fits horizontally");
            Assert.LessOrEqual(Content.y * fit, View.y + 0.01f, "the whole terrain fits vertically");
            Assert.AreEqual(EmpireZoomStop.Overview, EmpireWorldZoom.NearestStop(fit, Content, View));
            Assert.AreEqual(EmpireZoomStop.Detail, EmpireWorldZoom.NearestStop(1f, Content, View));
        }

        [Test]
        public void PanIsClampedAtBothStops_AndCentredWhereTheTerrainFits()
        {
            Vector2 d = EmpireWorldZoom.ClampOffset(new Vector2(-500f, 99999f), 1f, Content, View);
            Assert.AreEqual(0f, d.x); Assert.AreEqual(Content.y - View.y, d.y, 0.01f, "DETAIL clamps to the terrain edges");

            float fit = EmpireWorldZoom.FitScale(Content, View);
            Vector2 o = EmpireWorldZoom.ClampOffset(new Vector2(300f, 300f), fit, Content, View);
            Assert.AreEqual((Content.x * fit - View.x) * 0.5f, o.x, 0.01f, "OVERVIEW centres the axis where the terrain is narrower than the view");
            Assert.AreEqual((Content.y * fit - View.y) * 0.5f, o.y, 0.01f);
        }

        [Test]
        public void OffsetAndAnchoredPosition_RoundTrip_AndZoomingKeepsTheViewCentre()
        {
            var off = new Vector2(2100f, 700f);
            Vector2 a = EmpireWorldZoom.AnchoredFromOffset(off, 1f, Content, View);
            Vector2 back = EmpireWorldZoom.OffsetFromAnchored(a, 1f, Content, View);
            Assert.AreEqual(off.x, back.x, 0.01f); Assert.AreEqual(off.y, back.y, 0.01f);

            float fit = EmpireWorldZoom.FitScale(Content, View);
            Vector2 o2 = EmpireWorldZoom.OffsetKeepingCenter(off, 1f, fit, View);
            Vector2 centreBefore = (off + View * 0.5f) / 1f, centreAfter = (o2 + View * 0.5f) / fit;
            Assert.AreEqual(centreBefore.x, centreAfter.x, 0.01f); Assert.AreEqual(centreBefore.y, centreAfter.y, 0.01f);
        }

        [Test]
        public void TheTween_ReachesTheTargetInAboutTheTweenTime_InBothDirections()
        {
            float fit = EmpireWorldZoom.FitScale(Content, View);
            foreach (var pair in new[] { (1f, fit), (fit, 1f) })
            {
                float z = pair.Item1, prev = z, t = 0f;
                while (!Mathf.Approximately(z, pair.Item2) && t < 2f) { z = EmpireWorldZoom.Step(z, pair.Item2, 1f / 60f); t += 1f / 60f; Assert.GreaterOrEqual(Mathf.Abs(Mathf.Log(prev / pair.Item2)), Mathf.Abs(Mathf.Log(z / pair.Item2)) - 1e-5f, "monotonic"); prev = z; }
                Assert.AreEqual(pair.Item2, z, 1e-5f, "lands exactly on the stop");
                Assert.Less(t, EmpireWorldZoom.TweenSeconds * 2f, "a short tween");
            }
        }

        [Test]
        public void PlateTextIsHiddenInOverview_AndShownAtDetail()
        {
            Assert.IsTrue(EmpireWorldZoom.PlateTextVisible(1f));
            Assert.IsFalse(EmpireWorldZoom.PlateTextVisible(EmpireWorldZoom.FitScale(Content, View)));
        }

        [Test]
        public void TheEmpire_SwitchesBetweenTheTwoStops_HidesPlateTextInOverview_AndKeepsTheTapAreas()
        {
            EmpirePresenter empire = Open();
            Assert.AreEqual(EmpireZoomStop.Detail, empire.ZoomStopForTests);
            Transform castle = empire.WorldContentForTests.Find("WorldMarker_Castle");
            Assert.IsTrue(castle.Find("MarkerLabel").gameObject.activeSelf, "DETAIL shows the plate text");

            empire.SetEmpireZoomImmediateForTests(EmpireZoomStop.Overview);
            float fit = EmpireWorldZoom.FitScale(Content, View);
            Assert.AreEqual(fit, empire.WorldContentForTests.localScale.x, 1e-4f);
            // CR-56: building names are ALWAYS shown; each label is counter-scaled so its text keeps about its native size at any zoom (1 at DETAIL, up to 3.8 when zoomed out)
            Assert.IsTrue(castle.Find("MarkerLabel").gameObject.activeSelf, "OVERVIEW keeps the names, counter-scaled");
            Assert.AreEqual(Mathf.Clamp(1f / fit, 1f, 3.8f), castle.Find("MarkerLabel").localScale.x, 1e-3f, "the label is counter-scaled by the inverse of the zoom");
            Assert.IsTrue(castle.GetComponent<Button>().interactable, "the building tap area stays");
            foreach (string id in EmpirePresenter.ActivityMarkerIds)
            {
                Button marker = empire.ActivityMarkerForTests(id);
                if (marker != null) Assert.IsTrue(marker.transform.Find("MarkerLabel").gameObject.activeSelf, id + " keeps its name in OVERVIEW");      // a release build draws no activity marker (CR-71)
            }

            empire.SetEmpireZoomImmediateForTests(EmpireZoomStop.Detail);
            Assert.AreEqual(1f, empire.WorldContentForTests.localScale.x, 1e-4f);
            Assert.IsTrue(castle.Find("MarkerLabel").gameObject.activeSelf);
        }

        [Test]
        public void TheZoomControl_SitsInsideTheSafeArea_AndReflectsTheCurrentStop()
        {
            EmpirePresenter empire = Open();
            Transform control = empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/ZoomControl");
            Assert.IsNotNull(control);
            var corners = new Vector3[4];
            ((RectTransform)control).GetWorldCorners(corners);
            RectTransform canvasRt = (RectTransform)empire.CanvasObjectForTests.transform;
            var cc = new Vector3[4]; canvasRt.GetWorldCorners(cc);
            float w = cc[2].x - cc[0].x, h = cc[2].y - cc[0].y;
            float x1 = (corners[2].x - cc[0].x) / w * 1920f, y1 = (1f - (corners[0].y - cc[0].y) / h) * 1080f;
            Assert.LessOrEqual(x1, 1872f + 1f); Assert.LessOrEqual(y1, 1048f + 1f);

            Button zin = control.Find("Btn_ZoomIn").GetComponent<Button>(), zout = control.Find("Btn_ZoomOut").GetComponent<Button>();
            // CR-56: the zoom is continuous between OVERVIEW and MaxScale; at DETAIL the view can still zoom in and out, at OVERVIEW it can only zoom in
            Assert.IsTrue(zout.interactable, "DETAIL can zoom out");
            empire.SetEmpireZoomImmediateForTests(EmpireZoomStop.Overview);
            Assert.AreEqual(EmpireZoomStop.Overview, empire.ZoomStopForTests);
            Assert.IsTrue(zin.interactable); Assert.IsFalse(zout.interactable, "OVERVIEW is the widest view");
        }

        [Test]
        public void TheFrontierEntryMovedOntoTheTerrain_AndEveryActivityHasAMarker()
        {
            EmpirePresenter empire = Open();
            // CR-56: the letter markers are gone; expeditions, War Room, Command Circuit and Memory live in the Field Operations hub and only the Guild Hall stays on the terrain (CR-71: and only in a build with the social features)
            CollectionAssert.AreEquivalent(new[] { "GuildHall" }, EmpirePresenter.ActivityMarkerIds);
            Assert.IsNull(empire.CanvasObjectForTests.transform.Find("EmpireConstructionRoot/VariantStrip"), "no fixed Frontier overlay");
            foreach (string id in EmpirePresenter.ActivityMarkerIds)
            {
                Button marker = empire.ActivityMarkerForTests(id);
                if (marker != null) Assert.AreSame(empire.WorldContentForTests, marker.transform.parent, id + " scrolls and zooms with the terrain");
            }
        }

        [Test]
        public void ActivityMarkers_OpenTheRoutesEmpireOwns()
        {
            EmpirePresenter empire = Open();
            // CR-56 / CR-71: the Guild Hall is the one activity marker left on the terrain, and a release build draws none
            Button guild = empire.ActivityMarkerForTests("GuildHall");
            if (guild == null) Assert.Ignore("CR-49 (N-58) / CR-71: the Guild Hall marker is drawn only in a demo build with the social features on");
            guild.onClick.Invoke();
            Assert.IsNotNull(_host.GetComponent<GuildHallEntryPresenter>(), "Guild Hall marker opens the Guild Hall entry");
        }

        [Test]
        public void TheStartWindow_StillClearsEveryPlate_AtDetail()
        {
            EmpirePresenter empire = Open();
            RectTransform content = empire.WorldContentForTests;
            Vector2 off = EmpireWorldZoom.OffsetFromAnchored(content.anchoredPosition, 1f, Content, View);
            Assert.GreaterOrEqual(off.x, 0f); Assert.LessOrEqual(off.x, Content.x - View.x);
            Assert.GreaterOrEqual(off.y, 0f); Assert.LessOrEqual(off.y, Content.y - View.y);
        }
    }
}
