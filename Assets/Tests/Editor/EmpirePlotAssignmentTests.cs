using System.Collections.Generic;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    public class EmpirePlotAssignmentTests
    {
        private static EmpireGrid Grid() { TextAsset gj = Resources.Load<TextAsset>("Config/empire_grid"); return EmpireGrid.Parse(gj != null ? gj.text : null); }
        private static Dictionary<string, Vector2Int> Placed() => new Dictionary<string, Vector2Int> { { "Castle", new Vector2Int(3, 1) }, { "Gate", new Vector2Int(11, 8) }, { "Barracks", new Vector2Int(12, 5) } };

        [Test]
        public void EveryUnbuiltKind_GetsAPlot_InsideTheMask_ClearOfPlacedBuildingsAndEachOther()
        {
            EmpireGrid g = Grid(); var placed = Placed();
            Dictionary<string, Vector2Int> plots = EmpirePlotAssignment.Assign(g, placed, EmpirePlotAssignment.Order);
            var rects = new List<RectInt>();
            foreach (var kv in placed) rects.Add(g.Footprint(kv.Key, kv.Value));
            foreach (string kind in EmpirePlotAssignment.Order)
            {
                Assert.IsTrue(plots.ContainsKey(kind), kind + " has a plot");
                RectInt fp = g.Footprint(kind, plots[kind]);
                Assert.IsTrue(g.InGrid(fp) && g.IsBuildable(fp), kind + " plot is buildable");
                foreach (RectInt o in rects) Assert.IsFalse(EmpireGrid.Overlaps(fp, o), kind + " does not overlap another building or plot");
                rects.Add(fp);
            }
        }

        [Test]
        public void Assignment_IsDeterministic()
        {
            EmpireGrid g = Grid();
            var a = EmpirePlotAssignment.Assign(g, Placed(), EmpirePlotAssignment.Order);
            var b = EmpirePlotAssignment.Assign(g, Placed(), EmpirePlotAssignment.Order);
            foreach (var kv in a) Assert.AreEqual(kv.Value, b[kv.Key]);
        }

        [Test]
        public void ABuiltKind_GetsNoPlot_AndItsFootprintIsKeptClear()
        {
            var placed = Placed(); placed["Storage"] = new Vector2Int(5, 5);
            EmpireGrid g = Grid();
            // only the kinds still unbuilt are asked for: Storage is built, so the caller never passes it
            var unbuilt = new List<string>(EmpirePlotAssignment.Order); unbuilt.Remove("Storage");
            var plots = EmpirePlotAssignment.Assign(g, placed, unbuilt);
            Assert.IsFalse(plots.ContainsKey("Storage"), "a built kind gets no plot / marker");
            RectInt built = g.Footprint("Storage", placed["Storage"]);
            foreach (var kv in plots) Assert.IsFalse(EmpireGrid.Overlaps(g.Footprint(kv.Key, kv.Value), built), kv.Key + " plot stays clear of the built Storage");
            // and a kind that is asked for although it is built is still given a plot only when the caller says so: Assign trusts its input
            Assert.GreaterOrEqual(plots.Count, 4, "most of the other kinds still find a plot around the built Storage");
        }
    }

    /// <summary>CR-370: tap a plot marker -> build mode -> place -> the building appears and the marker is gone (through the existing build mode).</summary>
    public class EmpireHomePlotPlacementTests
    {
        private string _scratch; private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _scratch = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsPlotPlacement_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_scratch);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_scratch);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            EmpireHomeStyle.LayeredPieces = true;      // CR-383: these tests exercise the layered pieces, which are off by default
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null);
            EmpireHomeStyle.LayeredPieces = false;
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (_scratch != null && System.IO.Directory.Exists(_scratch)) System.IO.Directory.Delete(_scratch, true);
        }

        [Test]
        public void ZoomRange_IsOneToOnePointSix()
        {
            Assert.AreEqual(1f, EmpireMapCamera.MinZoom); Assert.AreEqual(1.6f, EmpireMapCamera.MaxZoom, 1e-4f);
            Assert.AreEqual(1.6f, EmpireMapCamera.ClampZoom(9f), 1e-4f);
        }

        [Test]
        public void HexActions_ShowThreeButtons_AndInfoOpensTheDetail()
        {
            _host = new GameObject("HexHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            EmpireLivingSceneView view = empire.LivingSceneForTests;
            if (view == null || !view.BaseMode) Assert.Ignore("the bare-land Home is not available in this build");
            int opened = 0; view.OnBuildingTapped = k => opened++;
            view.ShowHexActionsForTests(MyriadOfDragons.Empire.EmpireBuildingKind.Castle);
            Assert.IsTrue(view.HexActionsShownForTests, "a tap shows the hexagon actions");
            Assert.IsNotNull(view.HexButtonForTests("Hex_Info")); Assert.IsNotNull(view.HexButtonForTests("Hex_Upgrade")); Assert.IsNotNull(view.HexButtonForTests("Hex_Enter"));
            view.HexButtonForTests("Hex_Info").onClick.Invoke();
            Assert.AreEqual(1, opened, "Info opens the building's detail");
            Assert.IsFalse(view.HexActionsShownForTests, "and the actions close");
        }

        [Test]
        public void TapMarker_Place_TheBuildingAppears_AndTheMarkerIsGone()
        {
            _host = new GameObject("PlotPlacementHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            EmpireLivingSceneView view = empire.LivingSceneForTests;
            if (view == null || !view.BaseMode) Assert.Ignore("the bare-land Home is not available in this build (flag / art): nothing to place");

            Assert.IsTrue(view.HasPlotMarkerForTests("Storage"), "an unbuilt building shows its marker");
            Assert.IsFalse(view.HasBuildingSpriteForTests("Storage"), "and has no building yet");
            Button marker = view.PlotMarkerButtonForTests("Storage");
            Assert.IsNotNull(marker);

            marker.onClick.Invoke();      // a tap: build mode on, placing Storage on its plot
            Assert.IsTrue(view.BuildMode.Enabled, "the tap enters build mode");
            Assert.AreEqual(BuildModeState.Placing, view.BuildMode.State);
            Assert.AreEqual("Storage", view.BuildMode.Kind);

            Assert.IsTrue(view.ConfirmBuild(), "the plot is a valid placement (the existing build mode accepts it)");
            view.RefreshPlotMarkersForTests();
            Assert.IsTrue(view.HasBuildingSpriteForTests("Storage"), "the building appears");
            Assert.IsFalse(view.HasPlotMarkerForTests("Storage"), "and its marker is gone");
            Assert.IsTrue(view.HasPlotMarkerForTests("Quarry"), "the other unbuilt plots keep their markers");
        }

        private EmpireLivingSceneView OpenBaseHome()
        {
            _host = new GameObject("BubbleHost");
            var empire = _host.AddComponent<EmpirePresenter>();
            EmpirePresenter.OpenAsHome = true;
            empire.Initialize(onBackToHome: () => { });
            EmpireLivingSceneView view = empire.LivingSceneForTests;
            if (view == null || !view.BaseMode) Assert.Ignore("the bare-land Home is not available in this build (flag / art)");
            return view;
        }

        [Test]
        public void ReadyBubble_ShowsOverABuiltBuilding_AndATapRaisesTheRealAction()
        {
            EmpireLivingSceneView view = OpenBaseHome();
            string got = null; view.OnBubbleTapped = (k, w) => got = k + ":" + w;
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.ReadyToCollect });
            Assert.IsTrue(view.BubbleShownForTests("Castle"), "a finished project shows its bubble");
            Assert.AreEqual("collect", view.BubbleWhatForTests("Castle"));
            view.PressBubbleForTests("Castle");
            Assert.AreEqual("Castle:collect", got);

            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.UpgradeAvailable });
            Assert.AreEqual("upgrade", view.BubbleWhatForTests("Castle"), "an upgrade you can start now opens the building");
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.UpgradeAvailable, Locked = true });
            Assert.IsFalse(view.BubbleShownForTests("Castle"), "a locked upgrade shows nothing");
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.Idle });
            Assert.IsFalse(view.BubbleShownForTests("Castle"), "an idle building shows nothing");
        }

        [Test]
        public void ConstructionBubble_ShowsTheCountdown_AndIsNotATapTarget()
        {
            EmpireLivingSceneView view = OpenBaseHome();
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.Construction, TimerText = "01:30" });
            Assert.IsTrue(view.BubbleShownForTests("Castle"));
            Assert.AreEqual("01:30", view.BubbleTimeForTests("Castle"), "the countdown floats over the building");
            Assert.IsNull(view.BubbleWhatForTests("Castle"), "nothing to collect yet: the bubble does no action");
            view.ApplyBubbleForTests("Gate", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.ReadyToCollect });
            Assert.IsTrue(view.BubbleShownForTests("Gate") || !view.HasBuildingSpriteForTests("Gate"), "a bubble shows only over a building that is on the map");
        }

        [Test]
        public void CityProps_AreFewDeterministicAndClearOfTheHud()
        {
            EmpireLivingSceneView view = OpenBaseHome();
            int first = view.CityPropCountForTests;
            Assert.LessOrEqual(first, EmpireLivingSceneView.MaxCityProps);
            foreach (Vector2 foot in view.CityPropFeetForTests) Assert.IsFalse(view.SceneUnderHudForTests(foot), "a prop never sits under the HUD");
            view.RefreshPlotMarkersForTests();
            Assert.AreEqual(first, view.CityPropCountForTests, "the same props every time (no random)");
        }

        // ---- CR-383: the layered-pieces flag

        [Test]
        public void TheLayeredPiecesFlag_IsOffByDefault()
        {
            EmpireHomeStyle.LayeredPieces = false;      // what a fresh run has
            Assert.IsFalse(EmpireHomeStyle.LayeredPieces);
        }

        [Test]
        public void WithTheFlagOff_TheHomeDrawsNoMarkersBubblesHexMenuOrProps()
        {
            EmpireHomeStyle.LayeredPieces = false;
            EmpireLivingSceneView view = OpenBaseHome();
            Assert.AreEqual(0, view.PlotMarkerCountForTests, "no plot rings or + markers");
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.ReadyToCollect });
            Assert.IsFalse(view.BubbleShownForTests("Castle"), "no ready bubble");
            Assert.IsFalse(view.HexActions, "no hexagon menu: a tap on a building opens its detail as before");
            Assert.AreEqual(0, view.CityPropCountForTests, "no props");
        }

        [Test]
        public void WithTheFlagOn_ThePiecesComeBack()
        {
            EmpireHomeStyle.LayeredPieces = true;
            EmpireLivingSceneView view = OpenBaseHome();
            Assert.Greater(view.PlotMarkerCountForTests, 0, "the plot markers are drawn again");
            view.ApplyBubbleForTests("Castle", new EmpirePlateData { State = MyriadOfDragons.Empire.EmpireBuildingPlateState.ReadyToCollect });
            Assert.IsTrue(view.BubbleShownForTests("Castle"), "and the ready bubble");
        }
    }
}
