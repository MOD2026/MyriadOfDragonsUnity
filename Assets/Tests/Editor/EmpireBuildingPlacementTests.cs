using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Building placement save field on CR-109's final grid (VS-C, VS-E, VS-E2). Written under the no-run order: NOT
    /// executed. EmpireBuildingPlacements holds no geometry; these tests read the real Config/empire_grid.json and
    /// Config/empire_base_map.json and, in two places, substitute a tiny config to prove nothing is hard-coded.
    /// </summary>
    public class EmpireBuildingPlacementTests
    {
        private const string OldSaveJson = "{\"avatarLevel\":1,\"playerName\":\"Old\",\"gold\":42}";

        // Expected on the real config (the table the owner and CR agreed for the final grid), ordered by building id.
        private const string BareTable = "Castle@3,1;Barracks@12,5;Gate@11,8";      // CR-131 (D394): a new profile has Castle, Gate and Barracks
        private const string RepairedTable = "Castle@3,1;Gate@11,8";      // Repair keeps only the fixed Castle and Gate (CR-131: saved placements are authoritative; Barracks belongs to the default layout of a NEW profile, not to a repair)
        private const string LegacyTable = "Castle@3,1;Barracks@12,5;Gate@11,8";      // CR-131: the default layout is only these three now

        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MOD_Placement_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            AccountSaveSlots.SimulateProcessRestartForTests();
            EmpireBuildingPlacements.ResetConfigForTests();
        }

        [TearDown]
        public void TearDown()
        {
            EmpireBuildingPlacements.ResetConfigForTests();
            SaveSystem.ClearRootDirectoryOverride();
            AccountSaveSlots.SimulateProcessRestartForTests();
            try
            {
                if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
            }
            catch (IOException)
            {
            }
        }

        private static string Describe(IEnumerable<EmpireBuildingPlacement> placements) =>
            string.Join(";", placements.Select(p => $"{p.buildingId}@{p.gridX},{p.gridY}"));

        private static EmpireBuildingPlacement Find(PlayerProfile p, EmpireBuildingKind kind) =>
            p.buildingPlacements.FirstOrDefault(x => x != null && x.buildingId == kind);

        private static IEnumerable<EmpireBuildingPlacement> ByKind(IEnumerable<EmpireBuildingPlacement> placements) =>
            placements.OrderBy(x => (int)x.buildingId);

        /// <summary>A 10x10 grid with every cell buildable and its own fixed anchors, to prove the class reads them.</summary>
        private static void UseTinyConfig(string maskJson = "[[0,0,10,10]]")
        {
            EmpireGrid grid = EmpireGrid.Parse(
                "{\"cellSize\":100,\"cellHeight\":100,\"origin\":[0,0],\"cols\":10,\"rows\":10," +
                "\"footprints\":{\"default\":[2,2],\"Castle\":[4,3],\"Gate\":[3,2]},\"mask\":" + maskJson + "}");
            EmpireBaseMap map = EmpireBaseMap.Parse(
                "{\"base\":{\"res\":\"x\",\"w\":1920,\"h\":1080},\"fixed\":{\"Castle\":[400,200],\"Gate\":[1100,700]}," +
                "\"sprites\":{\"Castle\":{\"fw\":4,\"fh\":3},\"Gate\":{\"fw\":3,\"fh\":2},\"Barracks\":{\"fw\":2,\"fh\":2}}," +
                "\"placeOrder\":\"Barracks\"}");
            map.ApplyFootprints(grid);
            EmpireBuildingPlacements.SetConfigForTests(grid, map);
        }

        // ---------- One source: the files CR reads ----------

        [Test]
        public void TheComposedGrid_IsCRsFinalGrid()
        {
            EmpireGrid g = EmpireBuildingPlacements.Grid;
            Assert.IsNotNull(g, "Config/empire_grid and Config/empire_base_map must load from Resources.");
            Assert.AreEqual(16, g.Cols);
            Assert.AreEqual(16, g.Rows);
            Assert.AreEqual(120f, g.CellSize);
            Assert.AreEqual(60f, g.CellHeight);
            Assert.AreEqual(new Vector2(0f, 60f), g.Origin);
            Assert.IsTrue(g.HasMask);
            Assert.AreEqual(new Vector2Int(2, 2), g.DefaultFootprint);
            Assert.AreEqual(new Vector2Int(4, 3), g.FootprintOf("Castle"));
            Assert.AreEqual(new Vector2Int(3, 2), g.FootprintOf("Gate"));
            Assert.AreEqual(new Vector2Int(3, 3), g.FootprintOf("TrainingGrounds"), "Sprite footprints are applied from the base map.");
            Assert.AreEqual(new Vector2Int(3, 2), g.FootprintOf("Quarry"));
        }

        [Test]
        public void TheFixedCells_ComeFromTheBaseMap()
        {
            Assert.IsTrue(EmpireBuildingPlacements.TryFixedCell(EmpireBuildingKind.Castle, out int cx, out int cy));
            Assert.IsTrue(EmpireBuildingPlacements.TryFixedCell(EmpireBuildingKind.Gate, out int gx, out int gy));
            Assert.AreEqual((3, 1), (cx, cy));
            Assert.AreEqual((11, 8), (gx, gy));
            Assert.IsFalse(EmpireBuildingPlacements.TryFixedCell(EmpireBuildingKind.Barracks, out _, out _));
        }

        [Test]
        public void EveryBoundFootprintMaskAndFixedCell_ComesFromTheConfig_NotFromThisClass()
        {
            UseTinyConfig("[[0,0,10,6]]");
            EmpireGrid grid = EmpireBuildingPlacements.Grid;
            EmpireBaseMap map = EmpireBuildingPlacements.Map;

            EmpireBuildingPlacement[] bare = EmpireBuildingPlacements.BareLand();
            Assert.AreEqual(2, bare.Length);
            Vector2Int castle = map.FixedAnchor(grid, "Castle");
            Vector2Int gate = map.FixedAnchor(grid, "Gate");
            Assert.AreEqual($"Castle@{castle.x},{castle.y};Gate@{gate.x},{gate.y}", Describe(ByKind(bare)));
            Assert.AreNotEqual("Castle@3,1;Gate@11,8", Describe(ByKind(bare)), "The substituted config must change the answer.");

            Assert.IsFalse(EmpireBuildingPlacements.Fits(EmpireBuildingKind.Quarry, 9, 0), "A 2x2 at x=9 leaves a 10-wide grid.");
            Assert.IsTrue(EmpireBuildingPlacements.Fits(EmpireBuildingKind.Quarry, 8, 0));
            Assert.IsFalse(EmpireBuildingPlacements.Fits(EmpireBuildingKind.Quarry, 0, 5), "Row 6 is outside the substituted mask.");

            var p = new PlayerProfile
            {
                buildingPlacements = new[]
                {
                    new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 0, 5),    // leaves the mask
                    new EmpireBuildingPlacement(EmpireBuildingKind.Academy, 8, 0),   // fits
                },
            };
            EmpireBuildingPlacements.Repair(p);
            Assert.IsNull(Find(p, EmpireBuildingKind.Quarry));
            Assert.IsNotNull(Find(p, EmpireBuildingKind.Academy));
        }

        [Test]
        public void Repair_EvictsAPlaceableBuildingThatOverlapsAFixedOne()
        {
            UseTinyConfig();
            Vector2Int castle = EmpireBuildingPlacements.Map.FixedAnchor(EmpireBuildingPlacements.Grid, "Castle");
            var p = new PlayerProfile
            {
                buildingPlacements = new[]
                {
                    new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, castle.x + 1, castle.y),   // inside the Castle footprint
                    new EmpireBuildingPlacement(EmpireBuildingKind.Academy, 8, 0),
                },
            };

            EmpireBuildingPlacements.Repair(p);

            Assert.IsNull(Find(p, EmpireBuildingKind.Barracks), "The fixed Castle wins its cells.");
            Assert.IsNotNull(Find(p, EmpireBuildingKind.Academy));
        }

        [Test]
        public void WithNoConfig_NothingIsGuessed_GeometryIsSkippedAndTheVersionIsNotStamped()
        {
            EmpireBuildingPlacements.SetConfigForTests(null, null);

            Assert.IsEmpty(EmpireBuildingPlacements.BareLand());
            Assert.IsEmpty(EmpireBuildingPlacements.LegacyLayout());
            Assert.IsFalse(EmpireBuildingPlacements.ConfigAvailable);
            CollectionAssert.Contains(EmpireBuildingPlacements.Validate(new EmpireBuildingPlacement[0]), "grid config unavailable");

            var p = new PlayerProfile { buildingPlacementsVersion = 2 };
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 5, 5),
                new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 6, 6),   // duplicate building still removed
                new EmpireBuildingPlacement((EmpireBuildingKind)77, 1, 1),      // not a building
            };
            EmpireBuildingPlacements.Repair(p);
            Assert.AreEqual("Quarry@5,5", Describe(p.buildingPlacements));
            Assert.AreEqual(2, p.buildingPlacementsVersion, "Without the config the data was not re-validated, so it is not stamped.");
        }

        // ---------- New profiles ----------

        [Test]
        public void ANewProfile_IsBareLand_OnlyTheFixedCastleAndGate()
        {
            var p = new PlayerProfile();
            Assert.AreEqual(BareTable, Describe(ByKind(p.buildingPlacements)));
            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion, p.buildingPlacementsVersion);
            Assert.IsEmpty(EmpireBuildingPlacements.Validate(p.buildingPlacements));
        }

        [Test]
        public void ANewProfileThatWasSavedAndReloaded_StaysBareLand_NotGivenTheLegacyLayout()
        {
            var p = new PlayerProfile();
            PlayerProfile loaded = SaveSystem.Deserialize(SaveSystem.Serialize(p), out SaveLoadStatus status);
            Assert.AreEqual(SaveLoadStatus.Loaded, status);
            Assert.AreEqual(BareTable, Describe(loaded.buildingPlacements));
        }

        // ---------- Round trip ----------

        [Test]
        public void Placements_SurviveASerializeDeserializeRoundTrip()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 3, 1),
                new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 11, 8),
                new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 5, 5),     // 3x2 inside mask rect (5,5)-(8,7)
                new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, 1, 5),   // 2x2 inside mask rect (1,5)-(4,7)
            };

            PlayerProfile loaded = SaveSystem.Deserialize(SaveSystem.Serialize(p), out _);

            Assert.AreEqual(Describe(ByKind(p.buildingPlacements)), Describe(loaded.buildingPlacements));
            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion, loaded.buildingPlacementsVersion);
        }

        [Test]
        public void Placements_SurviveASaveToDiskAndLoad()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 3, 1),
                new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 11, 8),
                new EmpireBuildingPlacement(EmpireBuildingKind.Academy, 5, 5),
            };
            Assert.IsTrue(SaveSystem.Save(p));
            SaveSystem.ResetCurrentProfileForTests();

            Assert.AreEqual("Castle@3,1;Gate@11,8;Academy@5,5", Describe(SaveSystem.Load().buildingPlacements));
        }

        // ---------- Old-save migration ----------

        [Test]
        public void AnOldSaveWithoutTheField_GetsCRsDefaultLayoutOnce()
        {
            PlayerProfile p = SaveSystem.Deserialize(OldSaveJson, out SaveLoadStatus status);

            Assert.AreEqual(SaveLoadStatus.Loaded, status);
            Assert.AreEqual(LegacyTable, Describe(p.buildingPlacements));
            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion, p.buildingPlacementsVersion);
            Assert.AreEqual(42, p.gold, "Migration must not touch anything else.");
        }

        [Test]
        public void TheLegacyLayout_IsCRsDefaultLayout_AndDeterministic()
        {
            Dictionary<string, Vector2Int> crs = EmpireBuildingPlacements.Map.DefaultLayout(EmpireBuildingPlacements.Grid);
            EmpireBuildingPlacement[] ours = EmpireBuildingPlacements.LegacyLayout();

            Assert.AreEqual(crs.Count, ours.Length);
            foreach (EmpireBuildingPlacement p in ours)
                Assert.AreEqual(crs[p.buildingId.ToString()], new Vector2Int(p.gridX, p.gridY), p.buildingId.ToString());

            Assert.AreEqual(LegacyTable, Describe(ours));
            Assert.AreEqual(Describe(ours), Describe(EmpireBuildingPlacements.LegacyLayout()));
        }

        [Test]
        public void AMigratedSave_WrittenAndReloaded_IsNotMigratedAgain()
        {
            PlayerProfile first = SaveSystem.Deserialize(OldSaveJson, out _);
            EmpireBuildingPlacement embassy = first.buildingPlacements.First(x => x.buildingId == EmpireBuildingKind.Barracks);      // CR-131: the default layout holds Castle, Barracks, Gate only
            embassy.gridY = 6;   // (12,6): still inside the mask, clear of the Gate at (11,8)

            PlayerProfile second = SaveSystem.Deserialize(SaveSystem.Serialize(first), out _);

            Assert.AreEqual(Describe(first.buildingPlacements), Describe(second.buildingPlacements),
                "The player's own arrangement must survive; only a save with no key gets the table.");
            Assert.AreEqual("Barracks@12,6", Describe(second.buildingPlacements.Where(x => x.buildingId == EmpireBuildingKind.Barracks)));
        }

        [Test]
        public void AnOldGuestSave_LoadedFromDisk_GetsTheLegacyLayout()
        {
            File.WriteAllText(SaveSystem.SavePath, OldSaveJson);
            SaveSystem.ResetCurrentProfileForTests();
            Assert.AreEqual(LegacyTable, Describe(SaveSystem.Load().buildingPlacements));
        }

        [Test]
        public void LinkingTheGuestToAnAccount_GivesTheAccountSlotTheLegacyLayout()
        {
            File.WriteAllText(SaveSystem.SavePath, OldSaveJson);
            AccountSaveSlots.SimulateProcessRestartForTests();

            AccountActivationResult r = AccountSaveSlots.ConfirmLinkGuest("acct-placement-01", "env-placement");

            Assert.AreEqual(AccountActivationStatus.Activated, r.Status, r.Message);
            Assert.IsFalse(AccountSaveSlots.IsGuestActive);
            Assert.AreEqual(LegacyTable, Describe(SaveSystem.CurrentProfile.buildingPlacements),
                "The copied guest bytes still have no placement key, so the slot load must migrate them.");
        }

        // ---------- Earlier versions move on once ----------

        private static string SavedJson(int version, string placementsJson) =>
            "{\"avatarLevel\":1,\"playerName\":\"Old\",\"buildingPlacementsVersion\":" + version + ",\"buildingPlacements\":" + placementsJson + "}";

        private static string Rec(int kind, int x, int y) =>
            "{\"buildingId\":" + kind + ",\"gridX\":" + x + ",\"gridY\":" + y + ",\"orientation\":0}";

        private static string Table(params (int kind, int x, int y)[] rows) =>
            "[" + string.Join(",", rows.Select(r => Rec(r.kind, r.x, r.y))) + "]";

        private const int Castle = 0, Barracks = 1, Storage = 2, Training = 3, Quarry = 4, Gate = 5, Academy = 6, Embassy = 7, Tree = 8, Prison = 9, GuildHall = 10;

        [Test]
        public void AVersionTwoSaveHoldingExactlyTheVsETable_GetsTheNewTable()
        {
            string v2 = Table((Castle, 11, 5), (Barracks, 3, 1), (Storage, 11, 8), (Training, 3, 5), (Quarry, 4, 10), (Gate, 25, 10),
                (Academy, 25, 3), (Embassy, 15, 5), (Tree, 19, 2), (Prison, 22, 8), (GuildHall, 26, 13));

            PlayerProfile p = SaveSystem.Deserialize(SavedJson(2, v2), out _);

            Assert.AreEqual(LegacyTable, Describe(p.buildingPlacements));
            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion, p.buildingPlacementsVersion);
        }

        [Test]
        public void AVersionTwoSaveHoldingBareLand_BecomesTheNewBareLand()
        {
            PlayerProfile p = SaveSystem.Deserialize(SavedJson(2, Table((Castle, 11, 5), (Gate, 25, 10))), out _);
            Assert.AreEqual(BareTable, Describe(p.buildingPlacements));
            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion, p.buildingPlacementsVersion);
        }

        [Test]
        public void AVersionOneSaveHoldingTheProvisionalTableOrBareLand_AlsoMovesOn()
        {
            string v1 = Table((Castle, 8, 8), (Barracks, 5, 6), (Storage, 11, 6), (Training, 4, 9), (Quarry, 12, 9), (Gate, 8, 0),
                (Academy, 6, 12), (Embassy, 10, 12), (Tree, 8, 13), (Prison, 3, 3), (GuildHall, 13, 3));
            Assert.AreEqual(LegacyTable, Describe(SaveSystem.Deserialize(SavedJson(1, v1), out _).buildingPlacements));
            Assert.AreEqual(BareTable, Describe(SaveSystem.Deserialize(SavedJson(1, Table((Castle, 8, 8), (Gate, 8, 0))), out _).buildingPlacements));
        }

        [Test]
        public void AVersionTwoSaveWithAnyOtherArrangement_KeepsWhatFitsTheMaskWithoutOverlap_AndDropsTheRest()
        {
            string json = Table((Castle, 11, 5), (Gate, 25, 10),
                (Barracks, 9, 2),     // inside the mask, clear: kept
                (Quarry, 5, 5),       // 3x2 inside the mask, clear: kept
                (Storage, 29, 14),    // outside the 16x16 grid: dropped
                (Academy, 0, 0),      // inside the grid but outside the mask: dropped
                (Embassy, 10, 2));    // overlaps Barracks (kept first): dropped

            PlayerProfile p = SaveSystem.Deserialize(SavedJson(2, json), out _);

            Assert.AreEqual("Castle@3,1;Barracks@9,2;Quarry@5,5;Gate@11,8", Describe(p.buildingPlacements));
            Assert.IsNull(Find(p, EmpireBuildingKind.Storage), "A dropped building is never relocated.");
        }

        // ---------- Validity under the real grid ----------

        [Test]
        public void TheLegacyLayout_IsValid_FootprintsInsideTheGrid_PlaceablesInsideTheMask_NoOverlap()
        {
            EmpireBuildingPlacement[] layout = EmpireBuildingPlacements.LegacyLayout();
            EmpireGrid grid = EmpireBuildingPlacements.Grid;

            Assert.IsEmpty(EmpireBuildingPlacements.Validate(layout));
            Assert.LessOrEqual(layout.Length, EmpireBuildingPlacements.MaxRecords);
            Assert.AreEqual(layout.Length, layout.Select(x => x.buildingId).Distinct().Count(), "At most one record per building.");
            CollectionAssert.IsSubsetOf(new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Barracks, EmpireBuildingKind.Gate }, layout.Select(x => x.buildingId).ToArray(), "CR-131 (D394): the default layout holds Castle, Barracks and Gate.");

            for (int i = 0; i < layout.Length; i++)
            {
                RectInt a = grid.Footprint(layout[i].buildingId.ToString(), new Vector2Int(layout[i].gridX, layout[i].gridY));
                Assert.IsTrue(grid.InGrid(a), layout[i].buildingId + " must sit fully inside the grid.");
                if (!EmpireGrid.IsFixed(layout[i].buildingId.ToString()))
                    Assert.IsTrue(grid.IsBuildable(a), layout[i].buildingId + " must sit fully inside the buildable mask.");
                for (int j = i + 1; j < layout.Length; j++)
                {
                    RectInt b = grid.Footprint(layout[j].buildingId.ToString(), new Vector2Int(layout[j].gridX, layout[j].gridY));
                    Assert.IsFalse(EmpireGrid.Overlaps(a, b), layout[i].buildingId + " overlaps " + layout[j].buildingId);
                }
            }

            Assert.IsTrue(layout.All(x => x.orientation == EmpireBuildingOrientation.Default));
        }

        [Test]
        public void Repair_DropsInvalidRecords_ButNeverInventsAPositionForABuilding()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, 9, 2),
                new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, 1, 5),               // duplicate building
                new EmpireBuildingPlacement(EmpireBuildingKind.Storage, 15, 15),              // 2x2 leaves the grid
                new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 10, 2),                // overlaps Barracks at (9,2)
                new EmpireBuildingPlacement((EmpireBuildingKind)77, 3, 3),                    // not a building
                null,
                new EmpireBuildingPlacement(EmpireBuildingKind.Academy, -1, 0),              // outside the grid
                new EmpireBuildingPlacement(EmpireBuildingKind.Embassy, 5, 5) { orientation = (EmpireBuildingOrientation)5 },
            };

            EmpireBuildingPlacements.Repair(p);

            Assert.AreEqual("Castle@3,1;Barracks@9,2;Gate@11,8;Embassy@5,5", Describe(p.buildingPlacements));
            Assert.IsTrue(p.buildingPlacements.All(x => x.orientation == EmpireBuildingOrientation.Default));
            Assert.IsEmpty(EmpireBuildingPlacements.Validate(p.buildingPlacements));
        }

        [Test]
        public void Repair_KeepsTheCastleAndGateOnTheirFixedCells()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 1, 1),
                new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 2, 2),
            };

            EmpireBuildingPlacements.Repair(p);

            Assert.AreEqual(RepairedTable, Describe(p.buildingPlacements));
        }

        [Test]
        public void ANullArray_IsRepairedToBareLand()
        {
            var p = new PlayerProfile { buildingPlacements = null };
            EmpireBuildingPlacements.Repair(p);
            Assert.AreEqual(RepairedTable, Describe(p.buildingPlacements));
        }

        [Test]
        public void Migration_IsIdempotent()
        {
            var p = new PlayerProfile();
            p.buildingPlacements = new[]
            {
                new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 5, 5),
                new EmpireBuildingPlacement(EmpireBuildingKind.Prison, 4, 7),
            };

            SaveMigration.Normalize(p);
            string once = SaveSystem.Serialize(p);
            SaveMigration.Normalize(p);
            SaveMigration.Normalize(p);

            Assert.AreEqual(once, SaveSystem.Serialize(p));
            Assert.AreEqual("Castle@3,1;Quarry@5,5;Gate@11,8;Prison@4,7", Describe(p.buildingPlacements));
        }

        [Test]
        public void ANewerVersion_IsLeftUntouched()
        {
            var p = new PlayerProfile { buildingPlacementsVersion = EmpireBuildingPlacements.CurrentVersion + 1 };
            p.buildingPlacements = new[] { new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 99, 99) };

            SaveMigration.Normalize(p);

            Assert.AreEqual(EmpireBuildingPlacements.CurrentVersion + 1, p.buildingPlacementsVersion);
            Assert.AreEqual("Quarry@99,99", Describe(p.buildingPlacements));
        }

        // ---------- Shape ----------

        [Test]
        public void ARecord_StoresPlacementOnly_NoLevelConstructionOrCost()
        {
            string[] fields = typeof(EmpireBuildingPlacement)
                .GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { "buildingId", "gridX", "gridY", "orientation" }, fields);
        }

        [Test]
        public void Placement_DoesNotChangeAnyOtherField()
        {
            PlayerProfile before = SaveSystem.Deserialize(OldSaveJson, out _);
            PlayerProfile after = SaveSystem.Deserialize(OldSaveJson, out _);
            after.buildingPlacements = EmpireBuildingPlacements.BareLand();

            Assert.AreEqual(before.gold, after.gold);
            Assert.AreEqual(before.castleLevel, after.castleLevel);
            Assert.AreEqual(before.barracksLevel, after.barracksLevel);
            CollectionAssert.AreEqual(before.activeDeckCardIds, after.activeDeckCardIds);
        }

        [Test]
        public void TryGet_ReadsAPlacement_AndReportsAMissingOne()
        {
            var p = new PlayerProfile();
            Assert.IsTrue(EmpireBuildingPlacements.TryGet(p, EmpireBuildingKind.Castle, out int x, out int y));
            Assert.AreEqual((3, 1), (x, y));
            Assert.IsFalse(EmpireBuildingPlacements.TryGet(p, EmpireBuildingKind.Embassy, out _, out _), "a building the new profile has not placed reads as missing");
        }
    }
}
