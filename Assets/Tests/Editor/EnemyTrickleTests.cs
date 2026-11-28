using System.Collections.Generic;
using System.Linq;
using MyriadOfDragons.Battle;
using MyriadOfDragons.Cards;
using NUnit.Framework;

namespace MyriadOfDragons.Tests
{
    /// <summary>CR-1988 (r6 step 4): the pure enemy trickle. Written, NOT run.</summary>
    public class EnemyTrickleTests
    {
        [TearDown] public void TearDown() { EnemyTrickle.ResetCacheForTests(); }

        private static Card Make(string id, int rarity = 3) => Card.FromData(new CardData { id = id, name = id, art_file = id + ".png", element = "Andras", type = "knight", rarity = rarity, attack = rarity == 3 ? 3 : 6, health = rarity == 3 ? 3 : 6 });
        private static Card Resolve(string id) => id.StartsWith("none") ? null : Make(id, id.StartsWith("big") ? 5 : 3);
        private static TrickleSchedule Sched(params (int clash, string[] ids)[] waves) => new TrickleSchedule
        {
            StageId = "t", Waves = waves.Select(w => new TrickleWaveDef { Clash = w.clash, Arrivals = w.ids.Select(i => new TrickleArrivalDef { CardId = i }).ToArray() }).ToArray()
        };
        private static bool Room(Lane l, int slots) => slots <= 3;

        [Test] public void Parse_MissingOrMalformedJson_IsAnEmptySchedule() { Assert.IsTrue(EnemyTrickle.Parse(null).IsEmpty); Assert.IsTrue(EnemyTrickle.Parse("").IsEmpty); Assert.IsTrue(EnemyTrickle.Parse("{oops").IsEmpty); }

        [Test]
        public void Parse_ReadsWavesArrivalsAndLanes()
        {
            TrickleSchedule s = EnemyTrickle.Parse("{\"stageId\":\"1-4\",\"waves\":[{\"clash\":4,\"arrivals\":[{\"cardId\":\"a\",\"lanes\":[\"Middle\",\"Back\"]},{\"cardId\":\"b\",\"lanes\":[]}]}]}");
            Assert.AreEqual("1-4", s.StageId); Assert.AreEqual(4, s.Waves[0].Clash); Assert.AreEqual(2, s.Waves[0].Arrivals.Length);
            CollectionAssert.AreEqual(new[] { Lane.Middle, Lane.Back }, s.Waves[0].Arrivals[0].LanePreference); Assert.AreEqual(0, s.Waves[0].Arrivals[1].LanePreference.Length);
        }

        [Test] public void ForStage_UnlistedStageOrMissingFile_IsEmpty() { EnemyTrickle.SetFileTextForTests(null); Assert.IsTrue(EnemyTrickle.ForStage("9-9").IsEmpty); EnemyTrickle.SetFileTextForTests("{\"stages\":[{\"stageId\":\"1-4\",\"waves\":[{\"clash\":4,\"arrivals\":[{\"cardId\":\"a\"}]}]}]}"); Assert.IsFalse(EnemyTrickle.ForStage("1-4").IsEmpty); Assert.IsTrue(EnemyTrickle.ForStage("9-9").IsEmpty); Assert.IsTrue(EnemyTrickle.ForStage(null).IsEmpty); }

        private static bool Exists(string id) => id != "ghost";

        [Test] public void Validate_NonBossStage_AtMostTwoWaves() { Assert.IsEmpty(EnemyTrickle.Validate(Sched((4, new[] { "a" }), (8, new[] { "b" })), false, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((2, new[] { "a" }), (4, new[] { "b" }), (8, new[] { "c" })), false, 12, Exists)); }
        [Test] public void Validate_Boss_FirstWaveHasAtMostTwoWaves_TheSecondWaveIsItsOwnBlock() { Assert.IsEmpty(EnemyTrickle.Validate(Sched((4, new[] { "a" }), (8, new[] { "b" })), true, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((2, new[] { "a" }), (4, new[] { "b" }), (8, new[] { "c" })), true, 12, Exists)); }
        [Test] public void Validate_ClashesStrictlyIncreasing_AndInsideTheCap() { Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((8, new[] { "a" }), (4, new[] { "b" })), true, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((4, new[] { "a" }), (4, new[] { "b" })), true, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((13, new[] { "a" })), false, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((0, new[] { "a" })), false, 12, Exists)); Assert.IsEmpty(EnemyTrickle.Validate(Sched((12, new[] { "a" })), false, 12, Exists)); }
        [Test] public void Validate_MoreThanThreeArrivalsInAWave_IsReported() { Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((4, new[] { "a", "b", "c", "d" })), false, 12, Exists)); Assert.IsEmpty(EnemyTrickle.Validate(Sched((4, new[] { "a", "b", "c" })), false, 12, Exists)); }
        [Test] public void Validate_UnknownCardId_IsReported() => Assert.IsNotEmpty(EnemyTrickle.Validate(Sched((4, new[] { "ghost" })), false, 12, Exists));
        [Test] public void Validate_EmptySchedule_IsValid() => Assert.IsEmpty(EnemyTrickle.Validate(new TrickleSchedule(), false, 12, Exists));

        [Test] public void Step_EmptySchedule_ReturnsNothing_AndLeavesTheStateAlone() { TrickleState st = EnemyTrickle.NewState(); Assert.IsEmpty(EnemyTrickle.Step(new TrickleSchedule(), st, 4, Resolve, Room, 3)); Assert.AreEqual(0, st.NextWave); Assert.AreEqual(0, st.Applied); Assert.AreEqual(0, st.Dropped); Assert.IsEmpty(st.Deferred); }

        [Test]
        public void Step_WaveDueAtItsClash_ArrivesInAuthoredOrder()
        {
            var r = EnemyTrickle.Step(Sched((4, new[] { "a", "b" })), EnemyTrickle.NewState(), 4, Resolve, Room, 3);
            CollectionAssert.AreEqual(new[] { "a", "b" }, r.Select(x => x.Card.Id).ToArray());
        }

        [Test]
        public void Step_WaveBeforeOrAfterItsClash_ArrivesNothing()
        {
            TrickleSchedule s = Sched((4, new[] { "a" }));
            Assert.IsEmpty(EnemyTrickle.Step(s, EnemyTrickle.NewState(), 3, Resolve, Room, 3));
            Assert.IsEmpty(EnemyTrickle.Step(s, EnemyTrickle.NewState(), 5, Resolve, Room, 3));
        }

        [Test]
        public void Step_TakesTheFirstPreferredLaneWithRoom()
        {
            var s = new TrickleSchedule { Waves = new[] { new TrickleWaveDef { Clash = 4, Arrivals = new[] { new TrickleArrivalDef { CardId = "a", LanePreference = new[] { Lane.Back, Lane.Front } } } } } };
            Assert.AreEqual(Lane.Back, EnemyTrickle.Step(s, EnemyTrickle.NewState(), 4, Resolve, Room, 3)[0].Lane);
            Assert.AreEqual(Lane.Front, EnemyTrickle.Step(s, EnemyTrickle.NewState(), 4, Resolve, (l, n) => l != Lane.Back && n <= 3, 3)[0].Lane);
        }

        [Test] public void Step_WithoutAPreference_UsesFrontMiddleBackOrder() { var r = EnemyTrickle.Step(Sched((4, new[] { "a", "b", "c" })), EnemyTrickle.NewState(), 4, Resolve, (l, n) => n <= 1, 3); CollectionAssert.AreEqual(new[] { Lane.Front, Lane.Middle, Lane.Back }, r.Select(x => x.Lane).ToArray()); }

        [Test] public void Step_NeverPlacesIntoAFullLane() { var r = EnemyTrickle.Step(Sched((4, new[] { "a", "b", "c" })), EnemyTrickle.NewState(), 4, Resolve, (l, n) => l == Lane.Back && n <= 2, 3); Assert.AreEqual(2, r.Count); Assert.IsTrue(r.All(x => x.Lane == Lane.Back)); }

        [Test] public void Step_ATwoSlotCardNeedsTwoFreeSlots() { Assert.IsEmpty(EnemyTrickle.Step(Sched((4, new[] { "big1" })), EnemyTrickle.NewState(), 4, Resolve, (l, n) => n <= 1, 3)); Assert.AreEqual(1, EnemyTrickle.Step(Sched((4, new[] { "big1" })), EnemyTrickle.NewState(), 4, Resolve, (l, n) => n <= 2, 3).Count); }

        [Test]
        public void Step_NoRoomAnywhere_DefersToTheNextClash()
        {
            TrickleSchedule s = Sched((4, new[] { "a" })); TrickleState st = EnemyTrickle.NewState();
            Assert.IsEmpty(EnemyTrickle.Step(s, st, 4, Resolve, (l, n) => false, 3)); Assert.AreEqual(1, st.Deferred.Count);
            Assert.AreEqual(1, EnemyTrickle.Step(s, st, 5, Resolve, Room, 3).Count); Assert.IsEmpty(st.Deferred);
        }

        [Test]
        public void Step_DeferredArrival_LandsAsSoonAsASlotFrees_BeforeNewOnes()
        {
            TrickleSchedule s = Sched((4, new[] { "a" }), (5, new[] { "b" })); TrickleState st = EnemyTrickle.NewState();
            EnemyTrickle.Step(s, st, 4, Resolve, (l, n) => false, 3);
            var r = EnemyTrickle.Step(s, st, 5, Resolve, Room, 3);
            CollectionAssert.AreEqual(new[] { "a", "b" }, r.Select(x => x.Card.Id).ToArray());
        }

        [Test]
        public void Step_DeferredPastTheLimit_IsDroppedAndCounted()
        {
            TrickleSchedule s = Sched((4, new[] { "a" })); TrickleState st = EnemyTrickle.NewState();
            EnemyTrickle.Step(s, st, 4, Resolve, (l, n) => false, 2);
            EnemyTrickle.Step(s, st, 5, Resolve, (l, n) => false, 2); Assert.AreEqual(1, st.Deferred.Count);
            EnemyTrickle.Step(s, st, 6, Resolve, (l, n) => false, 2);
            Assert.AreEqual(0, st.Deferred.Count); Assert.AreEqual(1, st.Dropped); Assert.AreEqual(0, st.Applied);
        }

        [Test] public void Step_UnknownCard_IsDroppedAndCounted_NeverThrows() { TrickleState st = EnemyTrickle.NewState(); Assert.IsEmpty(EnemyTrickle.Step(Sched((4, new[] { "none1" })), st, 4, Resolve, Room, 3)); Assert.AreEqual(1, st.Dropped); }

        [Test]
        public void Step_IsDeterministic_SameInputsGiveTheSameOutput_OverManyRuns()
        {
            TrickleSchedule s = Sched((4, new[] { "a", "b", "c" }), (8, new[] { "d", "e" }));
            string Run() { TrickleState st = EnemyTrickle.NewState(); var o = new List<string>(); for (int t = 1; t <= 12; t++) o.AddRange(EnemyTrickle.Step(s, st, t, Resolve, (l, n) => n <= 1 || (t > 6 && n <= 2), 3).Select(x => t + x.Card.Id + x.Lane)); return string.Join(",", o); }
            string first = Run(); for (int i = 0; i < 50; i++) Assert.AreEqual(first, Run());
        }

        [Test]
        public void Step_TotalArrivalsNeverExceedTheSchedule()
        {
            TrickleSchedule s = Sched((4, new[] { "a", "b" }), (8, new[] { "c" })); TrickleState st = EnemyTrickle.NewState(); int got = 0;
            for (int t = 1; t <= 28; t++) got += EnemyTrickle.Step(s, st, t, Resolve, Room, 3).Count;
            Assert.AreEqual(3, got); Assert.AreEqual(EnemyTrickle.TotalArrivals(s), got + st.Dropped + st.Deferred.Count);
        }

        [Test] public void Step_ASecondWaveIsOnlyPossibleWhenTheScheduleHasOne() { TrickleSchedule one = Sched((4, new[] { "a" })); TrickleState st = EnemyTrickle.NewState(); int got = 0; for (int t = 1; t <= 28; t++) got += EnemyTrickle.Step(one, st, t, Resolve, Room, 3).Count; Assert.AreEqual(1, got); }

        [Test]
        public void EnemyTrickleJson_EveryStage_IsValid_ForItsBossFlag_AndItsCardsExist()
        {
            string cards = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/card_data").text;
            bool Exists2(string id) => System.Text.RegularExpressions.Regex.IsMatch(cards, "\"id\":\\s*\"" + System.Text.RegularExpressions.Regex.Escape(id) + "\"");
            var rows = BetaStageData.Current.stages; Assert.AreEqual(63, rows.Length);
            Assert.AreEqual(63, EnemyTrickle.ListedStages().Count, "every one of the 63 stages is listed");
            foreach (BetaStageRow row in rows)
            {
                TrickleSchedule s = EnemyTrickle.ForStage(row.stageId);
                Assert.IsFalse(s.IsEmpty, row.stageId);
                Assert.IsEmpty(EnemyTrickle.Validate(s, row.isBoss, BattleRules.HardCap, Exists2), row.stageId + ": " + string.Join("; ", EnemyTrickle.Validate(s, row.isBoss, BattleRules.HardCap, Exists2)));
                CollectionAssert.AreEqual(EarlyClockStages.Contains(row.stageId) ? new[] { 3, 7 } : new[] { 4, 8 }, s.Waves.Select(w => w.Clash).ToArray(), row.stageId + ": the arrival groups come at clashes 4 and 8 (3 and 7 on the early-clock stages, CC14 / VS P2141)");
                if (row.stageId != "1-8") Assert.AreEqual(row.isBoss ? 13 : 4, EnemyTrickle.TotalArrivals(s), row.stageId + (row.isBoss ? ": 4 + the second wave of 9" : string.Empty));      // CR-1988 (P2072): 1-8 is the one stage with a lighter schedule (see Stage1_8_HasFewerArrivals...)
                Assert.AreEqual(row.isBoss, s.Second != null, row.stageId + ": only the three bosses have a second wave");
            }
        }

        [Test]
        public void EnemyTrickleJson_EachChapterUsesItsOwnNineIdBoard()
        {
            string Ids(string stage) => string.Join(",", EnemyTrickle.ForStage(stage).Waves.SelectMany(w => w.Arrivals).Select(a => a.CardId));
            Assert.AreEqual("cursed_soldier,fire_worm,tribal_warrior,bunny", Ids("1-6")); Assert.AreEqual(Ids("1-1"), Ids("1-12"));
            Assert.AreEqual("succubus,undead_pirate,warrior,werewolf", Ids("2-10")); Assert.AreEqual("griffin,headhunter,minotaur,pirate_captain", Ids("3-1"));
        }

        // ----- CR-1988 (P2031): the boss second wave -----

        private static TrickleSchedule WithSecond() { TrickleSchedule s = Sched((4, new[] { "a" }), (8, new[] { "b" })); s.Second = new TrickleSecondWave { Start = new[] { new TrickleArrivalDef { CardId = "s1" }, new TrickleArrivalDef { CardId = "s2" } }, Waves = new[] { new TrickleWaveDef { Clash = 2, Arrivals = new[] { new TrickleArrivalDef { CardId = "s3" } } }, new TrickleWaveDef { Clash = 4, Arrivals = new[] { new TrickleArrivalDef { CardId = "s4" } } } } }; return s; }

        [Test]
        public void SecondWave_NotStarted_WhileTheFirstWaveHasWavesLeft_EvenIfTheBoardIsClear()
        {
            TrickleSchedule s = WithSecond(); TrickleState st = EnemyTrickle.NewState();
            Assert.IsEmpty(EnemyTrickle.Step(s, st, 1, Resolve, Room, 3, true)); Assert.AreEqual(0, st.SecondStart);
            EnemyTrickle.Step(s, st, 4, Resolve, Room, 3, true);
            Assert.AreEqual(0, EnemyTrickle.Step(s, st, 5, Resolve, Room, 3, true).Count(x => x.Card.Id.StartsWith("s")), "the wave at clash 8 is still to come"); Assert.AreEqual(0, st.SecondStart);
        }

        [Test]
        public void SecondWave_StartsAtTheFirstBoundaryAfterTheFirstWaveIsDone_AndTheBoardIsCleared()
        {
            TrickleSchedule s = WithSecond(); TrickleState st = EnemyTrickle.NewState();
            EnemyTrickle.Step(s, st, 4, Resolve, Room, 3); EnemyTrickle.Step(s, st, 8, Resolve, Room, 3);
            Assert.IsEmpty(EnemyTrickle.Step(s, st, 9, Resolve, Room, 3, false), "the board is not cleared yet"); Assert.AreEqual(0, st.SecondStart);
            var r = EnemyTrickle.Step(s, st, 10, Resolve, Room, 3, true);
            CollectionAssert.AreEqual(new[] { "s1", "s2" }, r.Select(x => x.Card.Id).ToArray()); Assert.AreEqual(10, st.SecondStart);
        }

        [Test]
        public void SecondWave_ItsOwnWaves_CountFromItsOwnStartClash()
        {
            TrickleSchedule s = WithSecond(); TrickleState st = EnemyTrickle.NewState();
            EnemyTrickle.Step(s, st, 4, Resolve, Room, 3); EnemyTrickle.Step(s, st, 8, Resolve, Room, 3); EnemyTrickle.Step(s, st, 10, Resolve, Room, 3, true);
            Assert.IsEmpty(EnemyTrickle.Step(s, st, 11, Resolve, Room, 3, false));
            CollectionAssert.AreEqual(new[] { "s3" }, EnemyTrickle.Step(s, st, 12, Resolve, Room, 3, false).Select(x => x.Card.Id).ToArray(), "relative clash 2");
            CollectionAssert.AreEqual(new[] { "s4" }, EnemyTrickle.Step(s, st, 14, Resolve, Room, 3, false).Select(x => x.Card.Id).ToArray(), "relative clash 4");
        }

        [Test]
        public void SecondWave_NeverStartsTwice() { TrickleSchedule s = WithSecond(); TrickleState st = EnemyTrickle.NewState(); EnemyTrickle.Step(s, st, 4, Resolve, Room, 3); EnemyTrickle.Step(s, st, 8, Resolve, Room, 3); EnemyTrickle.Step(s, st, 10, Resolve, Room, 3, true); Assert.IsEmpty(EnemyTrickle.Step(s, st, 11, Resolve, Room, 3, true)); Assert.AreEqual(10, st.SecondStart); }

        [Test]
        public void SecondWave_WaitsForADeferredFirstWaveArrival()
        {
            TrickleSchedule s = WithSecond(); TrickleState st = EnemyTrickle.NewState();
            EnemyTrickle.Step(s, st, 4, Resolve, (l, n) => false, 3); Assert.AreEqual(1, st.Deferred.Count);
            EnemyTrickle.Step(s, st, 8, Resolve, (l, n) => false, 3);
            Assert.AreEqual(0, st.SecondStart, "a first-wave arrival is still deferred: the first wave is not done");
        }

        [Test]
        public void SecondWave_Validate_OnlyForABoss_StartAtMostFive_KnownCards()
        {
            Assert.IsEmpty(EnemyTrickle.Validate(WithSecond(), true, 12, Exists)); Assert.IsNotEmpty(EnemyTrickle.Validate(WithSecond(), false, 12, Exists));
            TrickleSchedule bad = WithSecond(); bad.Second.Start = Enumerable.Range(0, 6).Select(i => new TrickleArrivalDef { CardId = "x" + i }).ToArray(); Assert.IsNotEmpty(EnemyTrickle.Validate(bad, true, 12, Exists));
            TrickleSchedule ghost = WithSecond(); ghost.Second.Start[0].CardId = "ghost"; Assert.IsNotEmpty(EnemyTrickle.Validate(ghost, true, 12, Exists));
        }

        [Test]
        public void SecondWave_Parse_ReadsStartAndWaves()
        {
            TrickleSchedule s = EnemyTrickle.Parse("{\"stageId\":\"x\",\"waves\":[{\"clash\":4,\"arrivals\":[{\"cardId\":\"a\"}]}],\"second\":{\"start\":[{\"cardId\":\"s1\"}],\"waves\":[{\"clash\":4,\"arrivals\":[{\"cardId\":\"s2\"}]}]}}");
            Assert.IsNotNull(s.Second); Assert.AreEqual("s1", s.Second.Start[0].CardId); Assert.AreEqual(4, s.Second.Waves[0].Clash);
            Assert.IsNull(EnemyTrickle.Parse("{\"stageId\":\"x\",\"waves\":[]}").Second);
        }

        [Test]
        public void EnemyTrickleJson_TheThreeBosses_HaveASecondWave_DifferentFromTheirFirstWave_AndTheCardsExist()
        {
            string cards = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/card_data").text;
            bool Exists2(string id) => System.Text.RegularExpressions.Regex.IsMatch(cards, "\"id\":\\s*\"" + System.Text.RegularExpressions.Regex.Escape(id) + "\"");
            var firstWave = new System.Collections.Generic.Dictionary<string, string[]>
            {
                { "1-12", new[] { "undead_pirate", "werewolf", "wood_wizard", "butcher", "corrupted_warrior", "cursed_soldier", "fire_worm", "tribal_warrior", "bunny" } },
                { "2-21", new[] { "elven_high_lord", "forest", "goblin_witch", "ogre", "owl_keeper", "succubus", "undead_pirate", "warrior", "werewolf" } },
                { "3-30", new[] { "cyclops", "dark_elf_witch", "forest_fairy", "barbarian", "centaur", "griffin", "headhunter", "minotaur", "pirate_captain" } },
            };
            foreach (var kv in firstWave)
            {
                TrickleSchedule s = EnemyTrickle.ForStage(kv.Key);
                Assert.IsNotNull(s.Second, kv.Key + " has a second wave");
                string[] ids = s.Second.Start.Concat(s.Second.Waves.SelectMany(w => w.Arrivals)).Select(a => a.CardId).ToArray();
                Assert.AreEqual(9, ids.Length, kv.Key + ": 5 + 2 + 2"); Assert.AreEqual(5, s.Second.Start.Length);
                CollectionAssert.AreEqual(new[] { 4, 8 }, s.Second.Waves.Select(w => w.Clash).ToArray());
                CollectionAssert.IsEmpty(ids.Intersect(kv.Value).ToArray(), kv.Key + ": no second-wave id repeats a first-wave id of the same stage");
                foreach (string id in ids) Assert.IsTrue(Exists2(id), kv.Key + ": " + id + " exists in card_data.json");
                Assert.IsEmpty(EnemyTrickle.Validate(s, true, BattleRules.HardCap, Exists2));
            }
        }

        // ----- CR-1988 (P2072): stage 1-8 uses +1 / +1 instead of +2 / +2 (relationships, not numbers) -----

        [Test]
        public void Stage1_8_HasFewerArrivals_ThanItsNeighbours1_7And1_9()
        {
            int a8 = EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage("1-8")), a7 = EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage("1-7")), a9 = EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage("1-9"));
            Assert.Greater(a8, 0, "1-8 still has a trickle");
            Assert.Less(a8, a7); Assert.Less(a8, a9);
        }

        /// <summary>CR-1988 (P2169): stages whose two arrival groups come EARLIER (clashes 3 and 7 instead of 4 and 8; same units, same counts). VS P2141 table C.</summary>
        private static readonly string[] EarlyClockStages = { "1-7", "1-10" };

        [Test]
        public void EarlyClockStages_ArriveEarlierThanTheChapterTemplate_AndCarryTheSameUnits()
        {
            foreach (string id in EarlyClockStages)
            {
                string chapter = id.Split('-')[0];
                BetaStageRow reference = BetaStageData.Current.stages.First(r => r.stageId.StartsWith(chapter + "-") && !r.isBoss && !EarlyClockStages.Contains(r.stageId) && r.stageId != "1-8");
                TrickleSchedule early = EnemyTrickle.ForStage(id), template = EnemyTrickle.ForStage(reference.stageId);
                Assert.AreEqual(template.Waves.Length, early.Waves.Length, id + ": the same number of groups (no third wave)");
                for (int i = 0; i < template.Waves.Length; i++)
                {
                    Assert.Less(early.Waves[i].Clash, template.Waves[i].Clash, id + ": group " + i + " arrives earlier than on " + reference.stageId);
                    CollectionAssert.AreEqual(template.Waves[i].Arrivals.Select(a => a.CardId).ToArray(), early.Waves[i].Arrivals.Select(a => a.CardId).ToArray(), id + ": group " + i + " carries the same units as " + reference.stageId);
                }
                Assert.AreEqual(EnemyTrickle.TotalArrivals(template), EnemyTrickle.TotalArrivals(early), id + ": the same count of arrivals");
                Assert.IsEmpty(EnemyTrickle.Validate(early, false, BattleRules.HardCap, _ => true), id + " is still a valid schedule (clashes increasing, inside the cap)");
            }
        }

        [Test]
        public void Stage1_8_KeepsTheSameClashes_AndTakesTheFirstUnitOfEachGroupOfTheChapterBoard()
        {
            TrickleSchedule s8 = EnemyTrickle.ForStage("1-8"), s7 = EnemyTrickle.ForStage("1-6");      // CR-1988 (P2169): the chapter template stage (1-7 has the early clock now)
            CollectionAssert.AreEqual(s7.Waves.Select(w => w.Clash).ToArray(), s8.Waves.Select(w => w.Clash).ToArray(), "same clashes as the rest of chapter 1");
            for (int i = 0; i < s7.Waves.Length; i++) CollectionAssert.AreEqual(s7.Waves[i].Arrivals.Take(s8.Waves[i].Arrivals.Length).Select(a => a.CardId).ToArray(), s8.Waves[i].Arrivals.Select(a => a.CardId).ToArray(), "the first units of the +2 group, in the same order");
        }

        [Test]
        public void EveryOtherStage_HasTheSameArrivalsAsItsSiblings_Stage1_8IsTheOnlyOverride()
        {
            var rows = BetaStageData.Current.stages;
            foreach (var group in rows.GroupBy(r => r.stageId.Split('-')[0]))
            {
                var counts = group.Where(r => r.stageId != "1-8").Select(r => new { r.stageId, r.isBoss, n = EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage(r.stageId)) }).ToList();
                foreach (var c in counts.Where(x => !x.isBoss)) Assert.AreEqual(counts.First(x => !x.isBoss).n, c.n, c.stageId + ": the chapter schedule is the same on every non-boss stage");
            }
            Assert.AreEqual(1, rows.Count(r => EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage(r.stageId)) < EnemyTrickle.TotalArrivals(EnemyTrickle.ForStage("1-7")) && !r.isBoss), "only one stage has a lighter schedule than 1-7");
        }
    }
}
