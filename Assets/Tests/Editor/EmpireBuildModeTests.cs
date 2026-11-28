using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-101: written, NOT run (owner order). Relationships of the Empire build / move logic.</summary>
    public class EmpireBuildModeTests
    {
        private static EmpireBuildMode Make(out InMemoryEmpirePlacementStore store)
        {
            var grid = new EmpireGrid { CellSize = 64f, Cols = 30, Rows = 17, DefaultFootprint = new Vector2Int(2, 2) };
            grid.Footprints["Castle"] = new Vector2Int(4, 3);
            grid.Footprints["Gate"] = new Vector2Int(3, 2);
            store = new InMemoryEmpirePlacementStore();
            store.Seed("Castle", new Vector2Int(12, 0)); store.Seed("Gate", new Vector2Int(16, 6));
            store.Seed("Barracks", new Vector2Int(2, 2)); store.Seed("Quarry", new Vector2Int(4, 12));
            var mode = new EmpireBuildMode(grid, store); mode.SetEnabled(true); return mode;
        }

        [Test]
        public void Grid_SnapsToWholeCells_AndReadsConfig()
        {
            EmpireGrid g = EmpireGrid.Parse("{\"cellSize\":32,\"origin\":[10,20],\"cols\":5,\"rows\":4,\"footprints\":{\"default\":[1,1],\"Castle\":[3,3]}}");
            Assert.AreEqual(32f, g.CellSize); Assert.AreEqual(new Vector2Int(3, 3), g.FootprintOf("Castle")); Assert.AreEqual(new Vector2Int(1, 1), g.FootprintOf("Quarry"));
            Assert.AreEqual(new Vector2Int(1, 0), g.CellOf(new Vector2(10f + 40f, 20f + 5f)));
            Assert.AreEqual(g.CellMin(new Vector2Int(1, 0)), new Vector2(42f, 20f));
        }

        [Test]
        public void Drag_NeverSaves_ConfirmSavesOnce()
        {
            EmpireBuildMode m = Make(out var store);
            Assert.IsTrue(m.BeginMoving("Barracks"));
            for (int i = 0; i < 20; i++) m.MoveGhostTo(new Vector2(300f + i * 20f, 700f));
            Assert.AreEqual(0, store.SetCount);
            Assert.IsTrue(m.Confirm());
            Assert.AreEqual(1, store.SetCount);
            Assert.AreEqual(BuildModeState.Idle, m.State);
        }

        [Test]
        public void Cancel_LeavesTheBuildingWhereItWas()
        {
            EmpireBuildMode m = Make(out var store);
            store.TryGet("Barracks", out Vector2Int before);
            m.BeginMoving("Barracks"); m.MoveGhostTo(new Vector2(900f, 900f)); m.Cancel();
            store.TryGet("Barracks", out Vector2Int after);
            Assert.AreEqual(before, after); Assert.AreEqual(0, store.SetCount);
        }

        [Test]
        public void InvalidGhost_CannotBeConfirmed()
        {
            EmpireBuildMode m = Make(out var store);
            m.BeginMoving("Barracks");
            m.SetGhostAnchor(new Vector2Int(4, 12));                                   // on the Quarry
            Assert.AreEqual(PlacementCheck.Overlap, m.GhostCheck); Assert.IsFalse(m.Confirm()); Assert.AreEqual(0, store.SetCount);
            m.SetGhostAnchor(new Vector2Int(29, 16));                                  // sticks out of the grid
            Assert.AreEqual(PlacementCheck.OutOfGrid, m.GhostCheck); Assert.IsFalse(m.Confirm());
            m.SetGhostAnchor(new Vector2Int(13, 1));                                   // on the Castle cells
            Assert.AreEqual(PlacementCheck.OnFixed, m.GhostCheck); Assert.IsFalse(m.Confirm());
        }

        [Test]
        public void MovingBuilding_DoesNotCollideWithItsOwnOldCell()
        {
            EmpireBuildMode m = Make(out _);
            m.BeginMoving("Barracks"); m.SetGhostAnchor(new Vector2Int(3, 2));        // one cell over: still overlaps only its own old footprint
            Assert.AreEqual(PlacementCheck.Ok, m.GhostCheck);
        }

        [Test]
        public void CastleAndGate_CannotBePickedUp()
        {
            EmpireBuildMode m = Make(out _);
            Assert.IsFalse(m.BeginMoving("Castle")); Assert.IsFalse(m.BeginMoving("Gate"));
            Assert.AreEqual(BuildModeState.Idle, m.State);
            Assert.AreEqual(PlacementCheck.FixedBuilding, m.Check("Castle", new Vector2Int(0, 0)));
        }

        [Test]
        public void Placing_OnlyForABuildingWithNoCell()
        {
            EmpireBuildMode m = Make(out var store);
            Assert.IsFalse(m.BeginPlacing("Barracks", new Vector2Int(8, 8)));          // already placed
            Assert.IsTrue(m.BeginPlacing("Storage", new Vector2Int(8, 8)));
            Assert.IsTrue(m.Confirm()); Assert.IsTrue(store.TryGet("Storage", out _));
        }

        [Test]
        public void DisabledMode_RefusesEverything()
        {
            EmpireBuildMode m = Make(out _); m.SetEnabled(false);
            Assert.IsFalse(m.BeginMoving("Barracks"));
        }

        [Test]
        public void Offset_MovesEveryAnchorByTheSameDelta()
        {
            var b = new LivingBuilding { Key = "Barracks", Badge = new Vector2(10f, 10f), NamePlate = new Vector2(0f, 0f), TapPolygon = new[] { new Vector2(0f, 0f), new Vector2(5f, 5f) }, WorkSpots = new[] { new Vector2(1f, 1f) }, WorkRect = new Rect(0f, 0f, 4f, 4f), HasWorkRect = true };
            LivingBuilding c = EmpireLayoutMath.Offset(b, new Vector2(64f, -64f));
            Assert.AreEqual(new Vector2(74f, -54f), c.Badge); Assert.AreEqual(new Vector2(65f, -63f), c.WorkSpots[0]); Assert.AreEqual(new Vector2(69f, -59f), c.TapPolygon[1]);
            Assert.AreEqual(new Vector2(10f, 10f), b.Badge);                           // the source is never edited
        }
    }
}
