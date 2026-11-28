using System.Collections.Generic;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-72: the squad of a mission and the merged Missions and Cargo entry. Compile-checked only; NOT RUN (no-test-runs order).</summary>
    public class MissionSquadTests
    {
        private static readonly string[] Options = { "c1", "c3", "c4", "c6" };

        [Test]
        public void TheHash_IsTheDeckContractHash_OverTheLaneOrderedIds_PlusTheMissionType()
        {
            string expected = BattleAttestationHasher.DeckSnapshotHash(new[] { "c1", "c3", "c4", Cc10MissionType.NpcPatrol });
            Assert.AreEqual(expected, Cc10MissionSquad.Hash(new[] { "c1", "c3", "c4" }, Cc10MissionType.NpcPatrol));
        }

        [Test]
        public void TheHash_FollowsTheLaneOrder_TheMissionType_AndSkipsAnEmptyLane()
        {
            string a = Cc10MissionSquad.Hash(new[] { "c1", "c3", "c4" }, Cc10MissionType.NpcPatrol);
            Assert.AreNotEqual(a, Cc10MissionSquad.Hash(new[] { "c3", "c1", "c4" }, Cc10MissionType.NpcPatrol), "Front and Middle swapped");
            Assert.AreNotEqual(a, Cc10MissionSquad.Hash(new[] { "c1", "c3", "c4" }, Cc10MissionType.RelicRescue), "another mission");
            Assert.AreEqual(Cc10MissionSquad.Hash(new[] { "c1", "c4" }, Cc10MissionType.VeinConvoy), Cc10MissionSquad.Hash(new[] { "c1", null, "c4" }, Cc10MissionType.VeinConvoy), "an empty lane adds nothing");
            StringAssert.IsMatch("^[0-9a-f]{64}$", a);
        }

        [Test]
        public void AutoFill_PutsTheFirstThreeCardsInTheThreeLanes()
        {
            CollectionAssert.AreEqual(new[] { "c1", "c3", "c4" }, Cc10MissionSquad.AutoFill(Options));
            CollectionAssert.AreEqual(new string[] { "c1", null, null }, Cc10MissionSquad.AutoFill(new[] { "c1" }));
            CollectionAssert.AreEqual(new string[3], Cc10MissionSquad.AutoFill(null));
        }

        [Test]
        public void TappingALane_GoesThroughTheCardsNoOtherLaneHolds_ThenEmpty_ThenRoundAgain()
        {
            var squad = new[] { "c1", "c3", "c4" };
            Assert.AreEqual("c6", Cc10MissionSquad.NextCard(Options, squad, 0), "Front: c3 and c4 are taken, c6 is free");
            squad[0] = "c6";
            Assert.IsNull(Cc10MissionSquad.NextCard(Options, squad, 0), "then empty");
            squad[0] = null;
            Assert.AreEqual("c1", Cc10MissionSquad.NextCard(Options, squad, 0), "then round again");
        }

        [Test]
        public void NoCardIsEverInTwoLanes_WhateverIsTapped()
        {
            var squad = new[] { "c1", "c3", "c4" };
            for (int tap = 0; tap < 40; tap++)
            {
                int lane = tap % 3;
                squad[lane] = Cc10MissionSquad.NextCard(Options, squad, lane);
                var seen = new HashSet<string>();
                foreach (string id in squad) if (!string.IsNullOrEmpty(id)) Assert.IsTrue(seen.Add(id), "tap " + tap + ": " + id + " twice");
            }
        }

        [Test]
        public void ThereAreNoOptions_NothingIsPicked()
        {
            Assert.IsNull(Cc10MissionSquad.NextCard(new string[0], new string[3], 1));
            Assert.IsNull(Cc10MissionSquad.NextCard(null, new string[3], 1));
        }

        [Test]
        public void TheMergedTileLabel_IsInAllSevenTables_WithRealTranslations()
        {
            string en = null;
            foreach (string code in new[] { "en", "ja", "ko", "pt-BR", "es-419", "de", "ms" })
            {
                var table = StringTable.Parse(Resources.Load<TextAsset>("Localization/" + code).text);
                Assert.IsTrue(table.ContainsKey("vanguard.missions_cargo"), code);
                if (code == "en") en = table["vanguard.missions_cargo"]; else Assert.AreNotEqual(en, table["vanguard.missions_cargo"], code + " is translated");
            }
            Assert.AreEqual("MISSIONS & CARGO", en);
        }

        [Test]
        public void TheMergedTile_KeepsTheMissionsHowItWorksCopy()
        {
            string merged = StringTable.T("vanguard.missions_cargo", "MISSIONS & CARGO");
            Assert.IsNotNull(HowItWorksCopy.For(merged));
            Assert.AreSame(HowItWorksCopy.For("MISSIONS"), HowItWorksCopy.For(merged));
        }
    }
}
