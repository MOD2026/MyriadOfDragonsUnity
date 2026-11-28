using System;
using System.Collections.Generic;
using MyriadOfDragons.Empire;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Save
{
    /// <summary>Reserved. Rotation is not part of slice 1, so every record carries Default.</summary>
    public enum EmpireBuildingOrientation
    {
        Default = 0,
    }

    /// <summary>
    /// Where one building stands, and nothing else. Level, construction state and cost already live
    /// elsewhere on the profile and are deliberately not duplicated here. (gridX, gridY) is the building's
    /// TOP-LEFT cell on the Empire grid, the same anchor convention as <c>EmpireGrid.Footprint</c>.
    /// </summary>
    [Serializable]
    public sealed class EmpireBuildingPlacement
    {
        public EmpireBuildingKind buildingId;
        public int gridX;
        public int gridY;
        public EmpireBuildingOrientation orientation = EmpireBuildingOrientation.Default;

        public EmpireBuildingPlacement()
        {
        }

        public EmpireBuildingPlacement(EmpireBuildingKind buildingId, int gridX, int gridY)
        {
            this.buildingId = buildingId;
            this.gridX = gridX;
            this.gridY = gridY;
        }
    }

    /// <summary>
    /// Building placement on the Empire grid (owner-approved 2026-10-14, D310): one additive record array on
    /// <c>PlayerProfile.buildingPlacements</c>, at most one record per <see cref="EmpireBuildingKind"/>.
    ///
    /// NO GEOMETRY CONSTANTS LIVE HERE. Everything is read from the files CR's build mode reads, composed the way
    /// CR composes them: <c>Config/empire_grid.json</c> (cell size, grid size, footprints, buildable mask) with the
    /// sprite footprints applied from <c>Config/empire_base_map.json</c>, and the fixed Castle and Gate cells from
    /// that map. The legacy layout is CR's own <c>EmpireBaseMap.DefaultLayout</c>. A placement is valid when its
    /// footprint lies inside the grid, inside the buildable mask (the nine placeable buildings; Castle and Gate are
    /// fixed), and overlaps no other footprint. If either config file is missing nothing is guessed: geometry
    /// checks are skipped, bare land and the legacy layout are empty, and the version is not stamped.
    ///
    /// The version-1 and version-2 tables below are historical (they were written by earlier builds) and exist only
    /// so a profile that still holds exactly one of them can be recognised and moved on once.
    /// </summary>
    public static class EmpireBuildingPlacements
    {
        /// <summary>3 = CR-109's final grid (16 x 16, mask, fixed anchors). 2 was the 30 x 17 grid, 1 a provisional 16 x 16.</summary>
        public const int CurrentVersion = 3;

        public const int MaxRecords = 11;

        public const string GridResource = "Config/empire_grid";
        public const string MapResource = "Config/empire_base_map";

        private static EmpireGrid _grid;
        private static EmpireBaseMap _map;
        private static bool _loaded;

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            TextAsset gridAsset = Resources.Load<TextAsset>(GridResource);
            TextAsset mapAsset = Resources.Load<TextAsset>(MapResource);
            if (gridAsset != null && mapAsset != null)
            {
                _map = EmpireBaseMap.Parse(mapAsset.text);
                _grid = EmpireGrid.Parse(gridAsset.text);
                _map.ApplyFootprints(_grid);
            }

            _loaded = true;
        }

        /// <summary>The Empire grid exactly as the build mode composes it, or null when the config is unavailable.</summary>
        public static EmpireGrid Grid
        {
            get
            {
                EnsureLoaded();
                return _grid;
            }
        }

        /// <summary>The base map (fixed anchors, sprite footprints, default layout), or null when unavailable.</summary>
        public static EmpireBaseMap Map
        {
            get
            {
                EnsureLoaded();
                return _map;
            }
        }

        public static bool ConfigAvailable => Grid != null && Map != null;

        /// <summary>Forgets the cached config so the next access reloads it.</summary>
        public static void ResetConfigForTests()
        {
            _grid = null;
            _map = null;
            _loaded = false;
        }

        /// <summary>Substitutes a grid and map, to prove every bound, footprint, mask and fixed cell comes from them.</summary>
        public static void SetConfigForTests(EmpireGrid grid, EmpireBaseMap map)
        {
            _grid = grid;
            _map = map;
            _loaded = true;
        }

        private static readonly EmpireBuildingKind[] AllKinds =
        {
            EmpireBuildingKind.Castle, EmpireBuildingKind.Barracks, EmpireBuildingKind.Storage,
            EmpireBuildingKind.TrainingGrounds, EmpireBuildingKind.Quarry, EmpireBuildingKind.Gate,
            EmpireBuildingKind.Academy, EmpireBuildingKind.Embassy, EmpireBuildingKind.TreeOfKnowledge,
            EmpireBuildingKind.Prison, EmpireBuildingKind.GuildHall,
        };

        public static IReadOnlyList<EmpireBuildingKind> Kinds => AllKinds;

        public static bool IsFixed(EmpireBuildingKind kind) =>
            kind == EmpireBuildingKind.Castle || kind == EmpireBuildingKind.Gate;

        /// <summary>The fixed anchor (top-left cell) of Castle or Gate, from the base map. False when unavailable.</summary>
        public static bool TryFixedCell(EmpireBuildingKind kind, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (!IsFixed(kind) || !ConfigAvailable) return false;
            Vector2Int a = _map.FixedAnchor(_grid, kind.ToString());
            x = a.x;
            y = a.y;
            return true;
        }

        /// <summary>The footprint rectangle (cells) of a building at a top-left cell, per the composed grid.</summary>
        public static RectInt Footprint(EmpireBuildingKind kind, int x, int y)
        {
            EmpireGrid grid = Grid;
            return grid != null ? grid.Footprint(kind.ToString(), new Vector2Int(x, y)) : new RectInt(x, y, 1, 1);
        }

        /// <summary>True when the footprint is inside the grid and, for a placeable building, inside the buildable mask.</summary>
        public static bool Fits(EmpireBuildingKind kind, int x, int y)
        {
            if (!ConfigAvailable) return x >= 0 && y >= 0;
            RectInt fp = Footprint(kind, x, y);
            if (!_grid.InGrid(fp)) return false;
            return IsFixed(kind) || _map.Buildable(_grid, fp);
        }

        public static bool Overlaps(EmpireBuildingPlacement a, EmpireBuildingPlacement b) =>
            EmpireGrid.Overlaps(Footprint(a.buildingId, a.gridX, a.gridY), Footprint(b.buildingId, b.gridX, b.gridY));

        /// <summary>A new profile: the fixed Castle and Gate plus the default Barracks (empty when the config is unavailable).</summary>
        public static EmpireBuildingPlacement[] BareLand()
        {
            var list = new List<EmpireBuildingPlacement>();
            foreach (EmpireBuildingKind kind in new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Gate })
                if (TryFixedCell(kind, out int x, out int y)) list.Add(new EmpireBuildingPlacement(kind, x, y));
            // CR-131 (D394): a new profile also starts with its Barracks placed (the grid file's default layout); the other eight are placed by the player
            if (ConfigAvailable)
                foreach (var kv in _grid.DefaultAnchors)
                    if (Enum.TryParse(kv.Key, out EmpireBuildingKind dk) && !IsFixed(dk)) list.Add(new EmpireBuildingPlacement(dk, kv.Value.x, kv.Value.y));
            return list.ToArray();
        }

        /// <summary>The table every existing profile is given exactly once: CR's <c>EmpireBaseMap.DefaultLayout</c> on the
        /// composed grid, ordered by building id. Deterministic: the same files give the same table on every machine.
        /// Empty when the config is unavailable.</summary>
        public static EmpireBuildingPlacement[] LegacyLayout()
        {
            var list = new List<EmpireBuildingPlacement>();
            if (!ConfigAvailable) return list.ToArray();

            Dictionary<string, Vector2Int> layout = _map.DefaultLayout(_grid);
            foreach (EmpireBuildingKind kind in AllKinds)
                if (layout.TryGetValue(kind.ToString(), out Vector2Int a)) list.Add(new EmpireBuildingPlacement(kind, a.x, a.y));
            return list.ToArray();
        }

        // Historical tables (earlier builds wrote these; recognised once, never produced again).
        private static EmpireBuildingPlacement[] TableV2() => new[]
        {
            new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 11, 5),
            new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, 3, 1),
            new EmpireBuildingPlacement(EmpireBuildingKind.Storage, 11, 8),
            new EmpireBuildingPlacement(EmpireBuildingKind.TrainingGrounds, 3, 5),
            new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 4, 10),
            new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 25, 10),
            new EmpireBuildingPlacement(EmpireBuildingKind.Academy, 25, 3),
            new EmpireBuildingPlacement(EmpireBuildingKind.Embassy, 15, 5),
            new EmpireBuildingPlacement(EmpireBuildingKind.TreeOfKnowledge, 19, 2),
            new EmpireBuildingPlacement(EmpireBuildingKind.Prison, 22, 8),
            new EmpireBuildingPlacement(EmpireBuildingKind.GuildHall, 26, 13),
        };

        private static EmpireBuildingPlacement[] BareV2() => new[]
        {
            new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 11, 5),
            new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 25, 10),
        };

        private static EmpireBuildingPlacement[] TableV1() => new[]
        {
            new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 8, 8),
            new EmpireBuildingPlacement(EmpireBuildingKind.Barracks, 5, 6),
            new EmpireBuildingPlacement(EmpireBuildingKind.Storage, 11, 6),
            new EmpireBuildingPlacement(EmpireBuildingKind.TrainingGrounds, 4, 9),
            new EmpireBuildingPlacement(EmpireBuildingKind.Quarry, 12, 9),
            new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 8, 0),
            new EmpireBuildingPlacement(EmpireBuildingKind.Academy, 6, 12),
            new EmpireBuildingPlacement(EmpireBuildingKind.Embassy, 10, 12),
            new EmpireBuildingPlacement(EmpireBuildingKind.TreeOfKnowledge, 8, 13),
            new EmpireBuildingPlacement(EmpireBuildingKind.Prison, 3, 3),
            new EmpireBuildingPlacement(EmpireBuildingKind.GuildHall, 13, 3),
        };

        private static EmpireBuildingPlacement[] BareV1() => new[]
        {
            new EmpireBuildingPlacement(EmpireBuildingKind.Castle, 8, 8),
            new EmpireBuildingPlacement(EmpireBuildingKind.Gate, 8, 0),
        };

        /// <summary>Replaces the profile's placements with the legacy table (then validates it under the current
        /// config). Used once, for a save that was written before this field existed.</summary>
        public static void ApplyLegacyLayout(PlayerProfile profile)
        {
            if (profile == null) return;
            profile.buildingPlacements = LegacyLayout();
            profile.buildingPlacementsVersion = CurrentVersion;
            Repair(profile);
        }

        public static bool TryGet(PlayerProfile profile, EmpireBuildingKind kind, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (profile?.buildingPlacements == null) return false;
            foreach (EmpireBuildingPlacement p in profile.buildingPlacements)
            {
                if (p == null || p.buildingId != kind) continue;
                x = p.gridX;
                y = p.gridY;
                return true;
            }

            return false;
        }

        /// <summary>
        /// The migration entry point (called from SaveMigration.Normalize). A profile below the current version is moved
        /// on ONCE: one still holding exactly what version 1 or 2 wrote (their table, or their bare land) becomes the
        /// current table / bare land; any other arrangement keeps the placements that still fit the grid and mask
        /// without overlap and drops the rest (never relocating a building), via <see cref="Repair"/>. A newer version
        /// is left untouched.
        /// </summary>
        public static void Migrate(PlayerProfile profile)
        {
            if (profile == null) return;
            if (profile.buildingPlacementsVersion > CurrentVersion) return;

            if (profile.buildingPlacementsVersion < CurrentVersion)
            {
                if (SameSet(profile.buildingPlacements, TableV2()) || SameSet(profile.buildingPlacements, TableV1()))
                    profile.buildingPlacements = LegacyLayout();
                else if (SameSet(profile.buildingPlacements, BareV2()) || SameSet(profile.buildingPlacements, BareV1()))
                    profile.buildingPlacements = BareLand();
            }

            Repair(profile);
        }

        /// <summary>
        /// Idempotent structural + geometric repair. Keeps the first valid record per building, drops records with an
        /// undefined building, a footprint outside the grid or the buildable mask, or a footprint overlapping one
        /// already kept; forces the fixed Castle and Gate onto their fixed cells (evicting anything overlapping them);
        /// forces orientation to Default; writes the result ordered by building id. Never invents a position for a
        /// building. A newer version is left untouched. With no config it repairs structure only and does not stamp
        /// the version.
        /// </summary>
        public static void Repair(PlayerProfile profile)
        {
            if (profile == null) return;
            if (profile.buildingPlacementsVersion > CurrentVersion) return;

            bool geometry = ConfigAvailable;
            var kept = new List<EmpireBuildingPlacement>();
            var kinds = new HashSet<EmpireBuildingKind>();

            if (geometry)
            {
                foreach (EmpireBuildingKind fixedKind in new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Gate })
                {
                    TryFixedCell(fixedKind, out int fx, out int fy);
                    kept.Add(new EmpireBuildingPlacement(fixedKind, fx, fy));
                    kinds.Add(fixedKind);
                }
            }

            if (profile.buildingPlacements != null)
            {
                foreach (EmpireBuildingPlacement p in profile.buildingPlacements)
                {
                    if (p == null || !Enum.IsDefined(typeof(EmpireBuildingKind), p.buildingId)) continue;
                    if (kinds.Contains(p.buildingId)) continue;
                    if (geometry && IsFixed(p.buildingId)) continue;

                    var candidate = new EmpireBuildingPlacement(p.buildingId, p.gridX, p.gridY);
                    if (geometry && (!Fits(p.buildingId, p.gridX, p.gridY) || kept.Exists(k => Overlaps(k, candidate)))) continue;

                    kept.Add(candidate);
                    kinds.Add(p.buildingId);
                }
            }

            kept.Sort((a, b) => ((int)a.buildingId).CompareTo((int)b.buildingId));
            profile.buildingPlacements = kept.ToArray();
            if (geometry) profile.buildingPlacementsVersion = CurrentVersion;
        }

        /// <summary>Problems in a placement array, empty when valid: unknown or duplicate building, footprint outside the
        /// grid or (for a placeable building) the mask, overlapping footprints, non-default orientation, more than
        /// <see cref="MaxRecords"/>, a fixed building off its fixed cell, or a missing Castle/Gate. Reports
        /// "config unavailable" when the grid files cannot be read.</summary>
        public static List<string> Validate(EmpireBuildingPlacement[] placements)
        {
            var problems = new List<string>();
            if (placements == null)
            {
                problems.Add("placements is null");
                return problems;
            }

            if (!ConfigAvailable) problems.Add("grid config unavailable");
            if (placements.Length > MaxRecords) problems.Add("more than " + MaxRecords + " records");

            var kinds = new HashSet<EmpireBuildingKind>();
            for (int i = 0; i < placements.Length; i++)
            {
                EmpireBuildingPlacement p = placements[i];
                if (p == null)
                {
                    problems.Add("null record");
                    continue;
                }

                if (!Enum.IsDefined(typeof(EmpireBuildingKind), p.buildingId)) problems.Add("unknown building " + (int)p.buildingId);
                if (!kinds.Add(p.buildingId)) problems.Add("duplicate building " + p.buildingId);
                if (!Fits(p.buildingId, p.gridX, p.gridY)) problems.Add(p.buildingId + " does not fit the grid/mask at (" + p.gridX + "," + p.gridY + ")");
                if (p.orientation != EmpireBuildingOrientation.Default) problems.Add(p.buildingId + " orientation is not Default");
                if (IsFixed(p.buildingId) && TryFixedCell(p.buildingId, out int fx, out int fy) && (p.gridX, p.gridY) != (fx, fy))
                    problems.Add(p.buildingId + " is not on its fixed cell");

                for (int j = 0; j < i; j++)
                {
                    EmpireBuildingPlacement q = placements[j];
                    if (q != null && Overlaps(p, q)) problems.Add(p.buildingId + " overlaps " + q.buildingId);
                }
            }

            foreach (EmpireBuildingKind fixedKind in new[] { EmpireBuildingKind.Castle, EmpireBuildingKind.Gate })
                if (!kinds.Contains(fixedKind)) problems.Add("missing " + fixedKind);

            return problems;
        }

        private static bool SameSet(EmpireBuildingPlacement[] a, EmpireBuildingPlacement[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            foreach (EmpireBuildingPlacement x in b)
            {
                bool found = false;
                foreach (EmpireBuildingPlacement y in a)
                {
                    if (y != null && y.buildingId == x.buildingId && y.gridX == x.gridX && y.gridY == x.gridY)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found) return false;
            }

            return true;
        }
    }
}
