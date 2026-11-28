using System;
using System.Collections.Generic;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Empire
{
    /// <summary>
    /// CR-120b (locked D378 / D313): the Castle rotation, the same-tier gates and the first-build access rules as PLAIN logic over a <see cref="Facts"/> snapshot. Every answer is the text the player reads
    /// ("Requires Academy Lv 1", "Requires Castle Lv 5", "Requires stage 1-3 cleared") or null when nothing is missing; there is no bare "Locked".
    ///
    /// SINGLE SOURCE: <see cref="CastleNeedBuilding"/> is the BS-43b table (docs/CASTLE_INTERLOCK_TABLE_BS43B_2026-10-15.md): Castle target N needs the named building at level N-1. A test parses the doc and compares.
    /// Gate and Barracks keep their own Castle floors (PlayerEmpireData); Guild Hall stays flat. Costs, timers and the Materials ladder are not touched here.
    /// </summary>
    public static class EmpireInterlockRules
    {
        /// <summary>Index = Castle target level (2..30); the building that must be at level target-1. Index 0 and 1 are unused.</summary>
        private static readonly EmpireBuildingId[] CastleNeedBuilding =
        {
            EmpireBuildingId.None, EmpireBuildingId.None,
            EmpireBuildingId.Academy,         // 2
            EmpireBuildingId.Quarry,          // 3
            EmpireBuildingId.Storage,         // 4
            EmpireBuildingId.Embassy,         // 5
            EmpireBuildingId.Barracks,        // 6
            EmpireBuildingId.Academy,         // 7
            EmpireBuildingId.Quarry,          // 8
            EmpireBuildingId.Storage,         // 9
            EmpireBuildingId.Embassy,         // 10
            EmpireBuildingId.Barracks,        // 11
            EmpireBuildingId.TrainingGrounds, // 12
            EmpireBuildingId.TreeOfKnowledge, // 13
            EmpireBuildingId.Prison,          // 14
            EmpireBuildingId.Academy,         // 15
            EmpireBuildingId.Barracks,        // 16
            EmpireBuildingId.Quarry,          // 17
            EmpireBuildingId.Storage,         // 18
            EmpireBuildingId.Embassy,         // 19
            EmpireBuildingId.TrainingGrounds, // 20
            EmpireBuildingId.TreeOfKnowledge, // 21
            EmpireBuildingId.Prison,          // 22
            EmpireBuildingId.Academy,         // 23
            EmpireBuildingId.Quarry,          // 24
            EmpireBuildingId.Storage,         // 25
            EmpireBuildingId.Embassy,         // 26
            EmpireBuildingId.TrainingGrounds, // 27
            EmpireBuildingId.TreeOfKnowledge, // 28
            EmpireBuildingId.Prison,          // 29
            EmpireBuildingId.Academy,         // 30
        };

        /// <summary>The stage that closes each chapter (checked against the real campaign data by a test).</summary>
        public const string Chapter1FinalStage = "1-12";
        public const string Chapter2FinalStage = "2-21";

        /// <summary>Everything a rule may read, as functions so tests need no profile and the profile adapter reads the real state.</summary>
        public sealed class Facts
        {
            public int Castle = 1;
            public Func<EmpireBuildingId, int> LevelOf = id => 1;
            public Func<string, bool> StageCleared = id => false;
            /// <summary>False for a building that cannot be upgraded in this build (CD-83 / D156), so the Castle rotation cannot demand a level the player has no way to reach.</summary>
            public Func<EmpireBuildingId, bool> Enforced = id => true;

            public static Facts Of(PlayerProfile p)
            {
                return new Facts
                {
                    Castle = p != null ? p.castleLevel : 1,
                    LevelOf = id =>
                    {
                        EmpireBuildingKind? kind = EmpireBuildingIdMap.KindOf(id);
                        return kind.HasValue ? EmpireBuildingLevels.LevelOf(p, kind.Value) : 0;
                    },
                    StageCleared = stageId => p?.claimedStageRewardIds != null && p.claimedStageRewardIds.Contains(stageId),
                    Enforced = id => !EmpireUpgradeAvailability.SkippedByCastleRotation(id),      // CR-1764: not tied to the building_ladders_v2 flag
                };
            }
        }

        /// <summary>One missing requirement: the text and, when it is a Castle level, that level (so the screen can keep its Castle-first handling).</summary>
        public sealed class Requirement
        {
            public string Text;
            public string Body;      // P2628: the requirement without the "Requires" lead-in (the detail row prints its own REQUIRES: label)
            public int CastleLevel;
            public static Requirement Make(string body, int castleLevel = 0) => new Requirement { Body = body, Text = MyriadOfDragons.UI.StringTable.F("empireinterlock.requires", "Requires {0}", body), CastleLevel = castleLevel };
        }

        public static string DisplayName(EmpireBuildingId id)
        {
            EmpireBuildingKind? kind = EmpireBuildingIdMap.KindOf(id);
            return kind.HasValue ? EmpireBuildingRoster.Get(kind.Value).DisplayName : id.ToString();
        }

        public static string DisplayName(EmpireBuildingKind kind) => EmpireBuildingRoster.Get(kind).DisplayName;

        /// <summary>The BS-43b row for a Castle target (2..30): the building and the level it must have. False outside the table.</summary>
        public static bool TryCastleNeed(int castleTarget, out EmpireBuildingId building, out int level)
        {
            building = EmpireBuildingId.None; level = 0;
            if (castleTarget < 2 || castleTarget >= CastleNeedBuilding.Length) return false;
            building = CastleNeedBuilding[castleTarget]; level = castleTarget - 1;
            return true;
        }

        /// <summary>The seven buildings whose target level may not pass the Castle level.</summary>
        public static bool IsSameTier(EmpireBuildingId id) =>
            id == EmpireBuildingId.Storage || id == EmpireBuildingId.TrainingGrounds || id == EmpireBuildingId.Quarry || id == EmpireBuildingId.Academy ||
            id == EmpireBuildingId.Embassy || id == EmpireBuildingId.TreeOfKnowledge || id == EmpireBuildingId.Prison;

        private static Requirement Castle(int level) => Requirement.Make(MyriadOfDragons.UI.StringTable.F("empireinterlock.castle_lv", "Castle Lv {0}", level), level);
        private static Requirement Level(EmpireBuildingId id, int level) => Requirement.Make(MyriadOfDragons.UI.StringTable.F("empireinterlock.building_lv", "{0} Lv {1}", DisplayName(id), level));
        private static Requirement Stage(string stageId) => Requirement.Make(MyriadOfDragons.UI.StringTable.F("empireinterlock.stage_cleared", "stage {0} cleared", stageId));

        /// <summary>The first thing missing before <paramref name="building"/> may be upgraded to <paramref name="target"/>, or null when nothing is.</summary>
        public static Requirement ForUpgrade(Facts f, EmpireBuildingId building, int target)
        {
            switch (building)
            {
                case EmpireBuildingId.Castle:
                    if (TryCastleNeed(target, out EmpireBuildingId need, out int level) && f.Enforced(need) && f.LevelOf(need) < level)
                        return Level(need, level);
                    return null;
                case EmpireBuildingId.Barracks:
                {
                    int floor = PlayerEmpireData.MinimumCastleForBarracksLevel(target);
                    return floor > 0 && f.Castle < floor ? Castle(floor) : null;
                }
                case EmpireBuildingId.Gate:
                {
                    int floor = PlayerEmpireData.MinimumCastleForGateLevel(target);
                    return floor > 0 && f.Castle < floor ? Castle(floor) : null;
                }
                default:
                    return IsSameTier(building) && target > f.Castle ? Castle(target) : null;
            }
        }

        /// <summary>D313: what the FIRST build of a building needs (Quarry, Storage, Training Grounds, Tree of Knowledge, Prison, Guild Hall); null for Academy and Embassy (available at start) and when everything is met.</summary>
        public static Requirement ForFirstBuild(Facts f, EmpireBuildingKind kind)
        {
            switch (kind)
            {
                case EmpireBuildingKind.Quarry:
                    if (f.Castle < 2) return Castle(2);
                    return f.StageCleared("1-1") ? null : Stage("1-1");
                case EmpireBuildingKind.Storage:
                    if (f.Castle < 3) return Castle(3);
                    return f.StageCleared("1-3") ? null : Stage("1-3");
                case EmpireBuildingKind.TrainingGrounds:
                    if (f.LevelOf(EmpireBuildingId.Barracks) < 5) return Level(EmpireBuildingId.Barracks, 5);
                    return f.StageCleared("1-6") ? null : Stage("1-6");
                case EmpireBuildingKind.TreeOfKnowledge:
                    return f.StageCleared(Chapter1FinalStage) ? null : Requirement.Make(MyriadOfDragons.UI.StringTable.T("empireinterlock.chapter1", "Chapter 1 cleared"));
                case EmpireBuildingKind.Prison:
                    if (f.LevelOf(EmpireBuildingId.Gate) < 3) return Level(EmpireBuildingId.Gate, 3);
                    return f.StageCleared("2-3") ? null : Stage("2-3");
                case EmpireBuildingKind.GuildHall:
                    if (f.Castle < 10) return Castle(10);
                    return f.StageCleared(Chapter2FinalStage) ? null : Requirement.Make(MyriadOfDragons.UI.StringTable.T("empireinterlock.chapter2", "Chapter 2 cleared"));
                default:
                    return null;
            }
        }

        public static Requirement ForFirstBuild(PlayerProfile p, EmpireBuildingKind kind) => ForFirstBuild(Facts.Of(p), kind);
    }
}
